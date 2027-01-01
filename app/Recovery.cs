using System;
using System.Collections.Generic;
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
    [XmlIgnore] internal long SharedRetryTicks;
    [XmlIgnore] public string RequestUrl { get { return PendingUrl??Url; } }
    [XmlIgnore] public string RetryMessage {
        get {
            long ticks=Math.Max(Interlocked.Read(ref SharedRetryTicks),
                Math.Max(Interlocked.Read(ref RetryTicks),Interlocked.Read(ref RetryAfterTicks)));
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
            if(url.GetLeftPart(UriPartial.Authority).Equals(Parse(original.RequestUrl).GetLeftPart(UriPartial.Authority),
                StringComparison.OrdinalIgnoreCase))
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

    sealed class TransferReadFailure : IOException {
        public TransferReadFailure(string message,Exception cause=null):base(message,cause){}
    }

    readonly Dictionary<string,long> originCooldowns=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
    void RememberOriginCooldown(Uri address,DateTime now,DateTime until){
        // A short origin-wide pause prevents sibling jobs from immediately
        // sending more requests. The affected job keeps its full deadline.
        if(address==null || until<=now)return;
        foreach(var key in originCooldowns.Where(pair=>pair.Value<=now.Ticks).Select(pair=>pair.Key).ToArray())
            originCooldowns.Remove(key);
        string origin=address.GetLeftPart(UriPartial.Authority);
        long ticks=Math.Min(until.Ticks,now.AddSeconds(5).Ticks),previous;
        if(!originCooldowns.TryGetValue(origin,out previous) || previous<ticks)originCooldowns[origin]=ticks;
    }
    long OriginCooldown(Uri address,DateTime now){
        long ticks;
        string origin=address.GetLeftPart(UriPartial.Authority);
        if(!originCooldowns.TryGetValue(origin,out ticks))return 0;
        if(ticks>now.Ticks)return ticks;
        originCooldowns.Remove(origin);
        return 0;
    }
    void WaitForServer(Job j,Uri address=null){
        while(true){
            j.Check();
            var now=DateTime.UtcNow;
            long deadline=Interlocked.Read(ref j.RetryAfterTicks);
            lock(gate){
                if(originCooldowns.Count>0)
                    deadline=Math.Max(deadline,OriginCooldown(address??new Uri(j.RequestUrl),now));
            }
            double remaining=(deadline-now.Ticks)/(double)TimeSpan.TicksPerSecond;
            if(remaining<=0)return;
            if(remaining>60)throw new InvalidDataException("The server requested a longer wait. "+j.RetryMessage+".");
            Thread.Sleep(100);
        }
    }

    static bool IsTransient(WebException error,int status){
        if(error==null)return false;
        if(status!=0)return status==408 || status==429 || status==500 || status==502 || status==503 || status==504;
        switch(error.Status){
            case WebExceptionStatus.Timeout:
            case WebExceptionStatus.ConnectionClosed:
            case WebExceptionStatus.ConnectFailure:
            case WebExceptionStatus.ReceiveFailure:
            case WebExceptionStatus.SendFailure:
            case WebExceptionStatus.KeepAliveFailure:
            case WebExceptionStatus.NameResolutionFailure:
            case WebExceptionStatus.ProxyNameResolutionFailure:return true;
            default:return false;
        }
    }
    static string Explain(Exception ex){
        var web=ex as WebException;
        if(web!=null){
            var response=web.Response as HttpWebResponse;
            if(response!=null){
                switch((int)response.StatusCode){
                    case 401:case 403:return "Access denied (HTTP "+(int)response.StatusCode+"). Refresh the link in your browser or use the browser copy.";
                    case 404:case 410:return "Link unavailable (HTTP "+(int)response.StatusCode+"). Check for a fresh link.";
                    case 429:return "The server is limiting requests. Try again later.";
                    case 503:return "The server is temporarily unavailable (HTTP 503). Retry after the server's waiting period.";
                }
                return "The server returned HTTP "+(int)response.StatusCode+".";
            }
            if(web.Status==WebExceptionStatus.Timeout)return "The server did not respond in time. Retry to continue from verified progress.";
            if(web.Status==WebExceptionStatus.TrustFailure || web.Status==WebExceptionStatus.SecureChannelFailure)
                return "A secure connection could not be established. Check the server or refresh the link.";
            return "Connection interrupted. Check your network and retry.";
        }
        if(ex is UnauthorizedAccessException)return "The destination could not be accessed. Check its permissions and reconnect the drive if needed.";
        if(ex is IOException && !(ex is TransferReadFailure)){
            switch(ex.HResult&65535){
                case 39:case 112:return "The destination drive is full. Free space and retry to recover the saved parts.";
                case 32:case 33:return "A staged file is in use. Close the other application, then retry.";
                case 21:case 1117:return "The destination drive is unavailable. Reconnect it before retrying.";
            }
        }
        return ex.Message;
    }
}
}
