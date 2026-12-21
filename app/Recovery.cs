using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Xml.Serialization;
using System.Globalization;

namespace Relay {
public partial class Job {
    // A candidate is never substituted for the original until publication.
    public string PendingUrl;
    public bool RecoveryCopy;
    public long Reused, RetryAfterTicks;
    public string Events="";
    [XmlIgnore] public long RetryTicks, ReservedBytes;
    [XmlIgnore] public string RequestUrl { get { return PendingUrl??Url; } }
    [XmlIgnore] public string RetryMessage {
        get {
            long ticks=Math.Max(Interlocked.Read(ref RetryTicks),Interlocked.Read(ref RetryAfterTicks));
            if(ticks<=DateTime.UtcNow.Ticks || ticks>DateTime.MaxValue.Ticks)return "";
            return "Retry after "+new DateTime(ticks,DateTimeKind.Utc).ToLocalTime().ToString("MMM d, HH:mm:ss");
        }
    }
    internal void Record(string message){
        lock(RateLock){
            if(!String.IsNullOrEmpty(Events) && Events.Split('\n')[0].EndsWith("   "+message,StringComparison.Ordinal))return;
            Events=String.Join("\n",new[]{DateTime.Now.ToString("MMM d, HH:mm:ss")+"   "+message}
                .Concat((Events??"").Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries)).Take(6));
        }
    }
}

public partial class Engine {
    public static long PeakAdditional(long total,long done,int parts,bool trial=false){
        if(total<0)return -1;
        if(trial)return total;
        long remaining=total-Math.Min(total,Math.Max(0,done));
        return parts<=1?remaining:remaining>long.MaxValue-total?long.MaxValue:remaining+total;
    }

    // Reserve future writes on this drive, including simultaneous assembly files.
    void Reserve(Job j,long bytes){
        lock(gate){
            Space(j,bytes);
            Interlocked.Exchange(ref j.ReservedBytes,Math.Max(0,bytes));
        }
    }

    public Job SeparateCopy(Job original,string text){
        lock(gate){
            if(original.Busy || original.State=="Completed" || !Data.Items.Contains(original))
                throw new InvalidOperationException("Pause the original transfer first.");
            var url=Parse(text);
            var copy=Insert(url.AbsoluteUri,original.Folder,original.Name,null,original.Group,false);
            if(url.Host.Equals(Parse(original.RequestUrl).Host,StringComparison.OrdinalIgnoreCase))
                copy.RetryAfterTicks=original.RetryAfterTicks;
            copy.RecoveryCopy=true;copy.Expected=original.Expected;copy.LimitKB=original.LimitKB;copy.Priority=original.Priority;
            copy.Note=original.Note;
            copy.Record("Started a separate copy");
            var prior=original.State;
            try {
                original.State="Paused";Save();return copy;
            } catch {
                Data.Items.Remove(copy);original.State=prior;throw;
            }
        }
    }

    static bool IsPage(HttpWebResponse response){
        var type=(response.ContentType??"").Split(';')[0].Trim();
        return type.Equals("text/html",StringComparison.OrdinalIgnoreCase) ||
               type.Equals("application/xhtml+xml",StringComparison.OrdinalIgnoreCase);
    }

    // A different resource may have the same length and ETag. Rebuild in isolation
    // and require the saved digest before publishing. No writes to original pieces.
    string RecoverCandidate(Job j,string token,string source){
        string staging=Path.Combine(j.Temp,"assembled.tmp");
        File.Delete(staging);
        Reserve(j,j.Total);
        j.Record("Checking a replacement against the saved SHA-256");
        using(var output=new FileStream(staging,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            for(int i=0;i<j.Parts;i++){
                j.Check();
                long saved=j.Existing(i);
                if(saved>0)using(var input=File.OpenRead(j.Piece(i))) Copy(j,input,output,saved,false);
                long end=j.Boundary(i+1)-1;
                int part=i;
                Retry(j,()=>{
                    long start=output.Position;
                    if(start>end)return;
                    Fetch(j,start,end,token,r=>{
                        CheckRange(r,start,end,j.Total,token,source);
                        if(IsPage(r))throw new InvalidDataException("The replacement returned a web page.");
                        Copy(j,r.GetResponseStream(),output,end-start+1,true,part,j.Boundary(part));
                    });
                });
            }
        }
        return staging;
    }

    static void CheckRange(HttpWebResponse r,long first,long last,long total,string validator,string source){
        string expected="bytes "+first+"-"+last+"/"+total;
        if((int)r.StatusCode!=206 || r.Headers["Content-Range"]!=expected ||
           Identity(r)!=validator || r.ResponseUri.AbsoluteUri!=source ||
           (r.ContentLength>=0 && r.ContentLength!=last-first+1))
            throw new InvalidDataException("The source changed or sent an invalid range. Check the link.");
    }

    static DateTime RetryAfter(string header,DateTime now){
        long seconds;
        if(long.TryParse(header,NumberStyles.None,CultureInfo.InvariantCulture,out seconds))
            return now.AddSeconds(Math.Min(seconds,86400*365L));
        DateTimeOffset value;
        if(DateTimeOffset.TryParseExact(header,"r",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out value))
            return value.UtcDateTime;
        return DateTime.MinValue;
    }

    void WaitForServer(Job j){
        while(true){
            j.Check();
            double remaining=(Interlocked.Read(ref j.RetryAfterTicks)-DateTime.UtcNow.Ticks)/(double)TimeSpan.TicksPerSecond;
            if(remaining<=0)return;
            if(remaining>60)throw new InvalidDataException("The server requested a longer wait. "+j.RetryMessage+".");
            Thread.Sleep(100);
        }
    }

    static string Explain(Exception ex){
        var web=ex as WebException;
        if(web!=null){
            var response=web.Response as HttpWebResponse;
            if(response!=null){
                switch((int)response.StatusCode){
                    case 401:case 403:case 404:case 410:return "Link unavailable (HTTP "+(int)response.StatusCode+"). Check for a fresh link.";
                    case 429:return "The server is limiting requests. Try again later.";
                }
                return "The server returned HTTP "+(int)response.StatusCode+".";
            }
            return "Connection interrupted. Check your network and retry.";
        }
        return ex.Message;
    }
}
}
