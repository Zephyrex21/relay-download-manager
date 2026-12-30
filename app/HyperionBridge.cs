using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Relay {
public partial class Engine {
    internal static readonly string WorkerPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Relay.Hyperion.exe");

    // Both paths share the desktop's connection budget. Claim slots as a unit
    // so separate jobs cannot deadlock while acquiring their last worker.
    int ClaimWorkers(Job j){
        lock(networkGate){
            while(networkCount>=Math.Max(1,Data.MaxNetwork)){
                j.Check(); Monitor.Wait(networkGate,150);
            }
            j.Check();
            int count=Math.Max(1,Math.Min(Math.Min(Data.Connections,8),Data.MaxNetwork-networkCount));
            networkCount+=count;
            return count;
        }
    }
    sealed class HyperionRedirect : IOException { }

    string DownloadHyperion(Job j){
        if(j.Parts!=0 || j.PendingUrl!=null)
            throw new InvalidDataException("Keep this transfer on its original link or start a separate copy.");
        var target=Path.Combine(j.Temp,"hyperion.bin");
        if(File.Exists(target)){
            if((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0 ||
                String.IsNullOrEmpty(j.HyperionDigest) || new FileInfo(target).Length!=j.Total ||
                !String.Equals(Tools.Digest(target),j.HyperionDigest,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unconfirmed staged file. Start a separate copy.");
            j.Done=j.Total;
            return target;
        }
        if(j.HyperionSaved>0){
            if(!File.Exists(target+".partial.json"))
                throw new InvalidDataException("Missing checkpoint. Reconnect the original drive or start a separate copy.");
            if(!File.Exists(target+".partial"))
                throw new InvalidDataException("Missing partial file. Reconnect the original drive or start a separate copy.");
        }
        if(!File.Exists(WorkerPath))
            throw new IOException("The Hyperion worker is missing. Run the matching Relay installer, then retry.");
        Directory.CreateDirectory(j.Temp);
        WaitForServer(j);
        int slots=ClaimWorkers(j);
        try{
            j.Record("Hyperion · Direct transfer");
            // Hash the entire worker before launch. Keep the same read share
            // until it exits so the verified executable cannot be replaced.
            using(var file=new FileStream(WorkerPath,FileMode.Open,FileAccess.Read,FileShare.Read,
                128*1024,FileOptions.SequentialScan))
            using(var sha=System.Security.Cryptography.SHA256.Create()){
                if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=SampleBuild.Hash)
                    throw new InvalidDataException("The Hyperion worker does not match this build. Run the matching Relay installer, then retry.");
                var info=new ProcessStartInfo(WorkerPath,"--direct"){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
                };
                using(var child=Process.Start(info)){
                    try{DriveWorker(j,child,ref slots);}
                    finally{
                        lock(j.Requests){
                            j.StopWorker=null;
                            try{child.StandardInput.Close();}catch(IOException){}
                        }
                        if(!child.WaitForExit(10000)){child.Kill();child.WaitForExit();}
                    }
                    j.Check();
                    if(child.ExitCode!=0 || j.HyperionDigest==null || !File.Exists(target)){
                        if(child.ExitCode==2 || child.ExitCode==4)
                            throw new IOException("Hyperion could not process the download request. Check your link and connection settings.");
                        if(child.ExitCode==9){
                            if(j.AutomaticHyperion && j.HyperionSaved==0 &&
                                !File.Exists(target+".partial") && !File.Exists(target+".partial.json"))
                                throw new HyperionRedirect();
                            throw new InvalidDataException("Hyperion needs a direct link. Start a separate copy with the standard engine to follow redirects.");
                        }
                        if(child.ExitCode==8)throw new IOException("Hyperion could not read or write the staged file. Check free space and access to the destination drive.");
                        if(child.ExitCode==7)throw new IOException("Hyperion connection interrupted or stalled. Retry to recover verified blocks.");
                        throw new InvalidDataException("Hyperion could not verify the response. Check the direct link and checksum, or start a separate copy.");
                    }
                }
            }
            return target;
        }finally{
            j.Workers=0;
            lock(networkGate){networkCount-=slots;Monitor.PulseAll(networkGate);}
        }
    }
    void TrimSlots(Job j,ref int slots,int needed){
        if(needed<0)throw new InvalidDataException("Invalid remaining block count.");
        int keep=Math.Min(slots,needed);
        if(keep<slots){
            lock(networkGate){
                networkCount-=slots-keep;
                slots=keep;
                Monitor.PulseAll(networkGate);
            }
        }
        j.Workers=slots;
    }
    void DriveWorker(Job j,Process child,ref int slots){
        var fields=new[]{j.Url,j.Temp,j.Expected??"",slots.ToString(),Math.Min(4,Math.Max(0,Data.Retries)).ToString(),
            String.IsNullOrWhiteSpace(Data.Agent)?"Relay/"+Release.Version:Data.Agent,Data.Proxy??"",
            Math.Max(1,Data.TimeoutSeconds).ToString(),Math.Max(1,Data.ReadSeconds).ToString()};
        if(j.CheckpointOriginId!=null){
            int count=fields.Length;
            Array.Resize(ref fields,count+1);
            fields[count]=j.CheckpointOriginId;
        }
        string input=Convert.ToBase64String(Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(fields)));
        if(input.Length>131072)throw new ArgumentException("The link is too long.");
        j.Check();
        child.StandardInput.WriteLine(input);
        lock(j.Requests){
            j.Check();
            j.StopWorker=()=>{try{child.StandardInput.Close();}catch(IOException){}};
        }
        int pending=0;
        j.HyperionDigest=null;
        string line;
        while((line=child.StandardOutput.ReadLine())!=null){
            j.Check();
            var msg=line.Split(' ');
            long value;
            if(msg.Length<2 || !Int64.TryParse(msg[1],NumberStyles.None,CultureInfo.InvariantCulture,out value))
                throw new InvalidDataException("Invalid progress message.");
            switch(msg[0]){
                case "plan":
                    if(j.BrowserLength>=0 && value!=j.BrowserLength)
                        throw new InvalidDataException("The response size changed. Resume the browser copy.");
                    if(j.HyperionSaved>0 && value!=j.Total)
                        throw new InvalidDataException("File size changed. Start a separate copy to keep the original checkpoint.");
                    j.Total=value;
                    int planned=Int32.Parse(msg[2],CultureInfo.InvariantCulture);
                    if(planned<1 || planned>slots)throw new InvalidDataException("Invalid connection plan.");
                    TrimSlots(j,ref slots,planned);
                    long ticks=Int64.Parse(msg[3],CultureInfo.InvariantCulture);
                    j.ServerUtc=ticks>0?new DateTime(ticks,DateTimeKind.Utc):DateTime.MinValue;
                    j.Done=j.Written[0]=j.Reused=0;
                    Reserve(j,Math.Max(0,j.Total-j.HyperionSaved));
                    break;
                case "reuse":
                    pending=Int32.Parse(msg[2],CultureInfo.InvariantCulture);
                    TrimSlots(j,ref slots,pending);
                    j.Done=j.Written[0]=j.Reused=j.HyperionSaved=value;
                    if(value>0)j.Record("Hyperion · Rechecked saved blocks");
                    break;
                case "bytes":
                    if(value>65536 || value>j.Total-j.Done)throw new IOException("Unexpected transfer size.");
                    for(int left=(int)value;left>0;left-=16384){
                        int n=Math.Min(left,16384); PerFile(j,n); Throttle(j,n);
                    }
                    j.Written[0]=Interlocked.Add(ref j.Done,value);
                    Interlocked.Add(ref j.ReservedBytes,-value);
                    break;
                case "saved":
                    // One durable checkpoint retires exactly one outstanding block.
                    TrimSlots(j,ref slots,--pending);
                    j.HyperionSaved=value;
                    break;
                case "retry":
                    Interlocked.Exchange(ref j.RetryAfterTicks,value);
                    break;
                case "verified":
                    if(value!=j.Total || j.Done!=value || msg.Length!=3 || msg[2].Length!=64)
                        throw new InvalidDataException("Hyperion transfer incomplete.");
                    j.HyperionDigest=msg[2];
                    Save();
                    break;
                case "done":
                    if(value!=j.Total || msg.Length!=3 || j.HyperionDigest!=msg[2])
                        throw new InvalidDataException("Hyperion verification incomplete.");
                    j.HyperionSaved=value;
                    j.Record("Hyperion · Transfer verified");
                    Save();
                    break;
                default: throw new InvalidDataException("Unknown transfer message.");
            }
            lock(j.Requests){j.Check();child.StandardInput.WriteLine("ok");}
        }
    }
}
}
