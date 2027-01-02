using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Xml.Serialization;
using System.Text.RegularExpressions;
using System.Diagnostics;

#if ARM64_PREVIEW
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8.1")]
#else
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
#endif
namespace Relay {
public partial class Job {
    public string BrowserRequestId;
    [System.ComponentModel.DefaultValue(-1L)] public long BrowserLength=-1;
    [System.ComponentModel.DefaultValue(false)] public bool BrowserObserved;
    internal bool BrowserCapture { get {return BrowserRequestId!=null && BrowserRequestId.StartsWith("capture:",StringComparison.Ordinal);} }
    [XmlIgnore] public bool SegmentedMedia { get {return MediaPlan.Output(BrowserRequestId)!=null;} }
    [System.ComponentModel.DefaultValue(false)] public bool Hyperion;
    [System.ComponentModel.DefaultValue(0L)] public long HyperionSaved;
    [System.ComponentModel.DefaultValue(false)] public bool AutomaticHyperion;
    public string HyperionDigest;
    public string CheckpointOriginId;
    [XmlIgnore] internal Action StopWorker;
    internal readonly object DebitGate=new object();
    internal int PendingDebit;
    public string Id = Guid.NewGuid().ToString("N");
    public string Url, Folder, Name, Validator, Source, Error;
    public volatile string State = "Queued";
    public long Total = -1, Done;
    public int Parts;
    public string Group="Main", Note="", Expected="";
    public int Priority=1,LimitKB;
    [XmlIgnore] public bool WindowPaused;
    [XmlIgnore] public QueueRule ActiveQueue;
    [XmlIgnore] public double NextWrite;
    [XmlIgnore] public readonly object RateLock=new object();
    [XmlIgnore] public int Workers;
    public const int MaxPieces=256;
    [XmlIgnore] public readonly long[] Written=new long[MaxPieces];
    public DateTime StartUtc, AddedUtc, CompletedUtc;
    [XmlIgnore] internal DateTime QueuedUtc;
    [XmlIgnore] public DateTime ServerUtc;
    [XmlIgnore] public volatile bool Stop, Busy;
    [XmlIgnore] public long Speed,Peak;
    [XmlIgnore] public readonly double[] Samples=new double[64];
    [XmlIgnore] public readonly List<WebRequest> Requests = new List<WebRequest>();
    public string Output { get { return Path.Combine(Folder, Name); } }
    public string Temp { get { return Path.Combine(Folder, ".relay-" + Id); } }
    public string Piece(int i) { return Path.Combine(Temp, i.ToString() + ".part"); }
    public long Boundary(int i) { return Total / Parts * i + Total % Parts * i / Parts; }
    public long Existing(int i) {
        var part=new FileInfo(Piece(i));
        if(!part.Exists)return 0;
        if((part.Attributes&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("A saved range is a filesystem link. Restore the original part or start a separate copy.");
        return part.Length;
    }
    public void Interrupt() {
        Stop = true;
        lock(Requests) {
            foreach (var r in Requests) r.Abort();
            if(StopWorker!=null)StopWorker();
        }
    }
    public void Check() { if (Stop) throw new OperationCanceledException(); }
    public void ClearPieces() {
        if (!Directory.Exists(Temp)) return;
        if ((File.GetAttributes(Temp) & FileAttributes.ReparsePoint)!=0) throw new IOException("Unexpected temporary folder link.");
        if(Hyperion){
            foreach(var leaf in new[]{"hyperion.bin.partial.json","hyperion.bin.partial","hyperion.bin"})
                File.Delete(Path.Combine(Temp,leaf));
        }else{
            bool media=SegmentedMedia;
            for (int i=0;i<MaxPieces;i++){
                File.Delete(Piece(i));
                if(media){File.Delete(Piece(i)+".verified");File.Delete(Piece(i)+".verified.tmp");}
            }
            if(media)foreach(string leaf in new[]{"media-main.tmp","media-audio.tmp"})
                File.Delete(Path.Combine(Temp,leaf));
            File.Delete(Path.Combine(Temp,"assembled.tmp"));
        }
        Directory.Delete(Temp);
    }
}
public class Library {
    public List<Job> Items = new List<Job>();
    public List<Job> History = new List<Job>();
    public int Parallel = 2, Connections = 4;
    public bool Adaptive = true;
    public int AccentIndex=1;
    public bool Cards, HideAdded, HideSpeed, HideEta, HideSize, StartMinimized, CloseToTray, AlertFailure, PlaySound;
    public string OpenView="All downloads";
    public int PerHost=6, TimeoutSeconds=20, WindowLimit, WindowStart=540, WindowEnd=1020, ReserveMB;
    public bool LimitWindow,DefaultPaused,HideChart,HideMap,ConfirmExit,ShowExtensions=true,ShowHost=true;
    public string DefaultQueue="Main";
    public bool AutoFolders,Dark,Compact,Tray,Notify,ResumeOnOpen,SkipDuplicates,Scan;
    public bool HoldBrowser;
    [System.ComponentModel.DefaultValue(false)] public bool WatchClipboard;
    public bool FollowSystem, Lightweight, ServerDate, FailureSound, QueueSound;
    public int ReadSeconds=30, MaxNetwork=32, SavedLimit=5120, QuickA=10240, QuickB=2048, QuickC=256;
    public int Volume=50, SuccessTone, ErrorTone=1, QueueTone=2;
    public string CustomColor="#4359BD", Agent="", ScanTypes="", ModelFolder="";
    public int Retries=2;
    public string Proxy="";
    public List<QueueRule> Queues=new List<QueueRule>();
    public List<DownloadRule> DownloadRules=new List<DownloadRule>();
    public List<CategoryRule> Categories=new List<CategoryRule>();
    public volatile int LimitKB;
    public string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
}
public partial class Engine {
    readonly object gate = new object();
    readonly string file;
    public Library Data { get; private set; }
    bool closing;
    readonly object limiter = new object();
    readonly Stopwatch elapsed = Stopwatch.StartNew();
    double budget;
    long lastTick;
    public int LimitAt(DateTime time){
        int m=time.Hour*60+time.Minute,start=Data.WindowStart,end=Data.WindowEnd;
        bool active=start==end || (start<end?m>=start && m<end:m>=start||m<end);
        return Data.LimitWindow && active?Data.WindowLimit:Data.LimitKB;
    }
    internal void Space(Job j,long needed){
        string root=Path.GetPathRoot(j.Folder);
        if(root.Length>3)return;
        var drive=new DriveInfo(root);
        long free=drive.AvailableFreeSpace-(long)Data.ReserveMB*1048576L;
        lock(gate){
            foreach(var other in Data.Items)
                if(other!=j && other.Busy && String.Equals(root,Path.GetPathRoot(other.Folder),StringComparison.OrdinalIgnoreCase))
                    free-=Math.Max(0,Interlocked.Read(ref other.ReservedBytes));
        }
        if(free<Math.Max(0,needed))
            throw new InvalidDataException("Low disk space. Need "+Math.Ceiling(Math.Max(0,needed)/1048576.0)+" MB beyond active transfers and the configured reserve.");
    }
    static void Credit(int limit,long now,ref long last,ref double balance){
        double rate=limit*1024.0;
        balance=Math.Min(Math.Max(16384,rate/10),balance+(now-last)*rate/1000);
        last=now;
    }
    // Each job can have only one pending debit regardless of its worker count.
    // A queue that is out of credit must not hold up unrelated queues.
    readonly List<Job> turns=new List<Job>();
    bool HasTurn(Job j,bool global,long now){
        foreach(var other in turns){
            if(other==j)break;
            if(other.Stop)continue;
            var q=other.ActiveQueue;
            if(q==j.ActiveQueue)return false;
            if(!global)continue;
            int cap=q==null?0:q.LimitKB;
            if(cap<=0)return false;
            Credit(cap,now,ref q.LastBudgetTick,ref q.Budget);
            if(q.Budget>=other.PendingDebit)return false;
        }
        return true;
    }
    void Throttle(Job j,int size) {
        var queue=j.ActiveQueue;
        if(LimitAt(DateTime.Now)<=0 && (queue==null || queue.LimitKB<=0))return;
        lock(j.DebitGate)lock(limiter){
            j.PendingDebit=size;
            turns.Add(j);
            try{
                while(true){
                    j.Check();
                    int global=LimitAt(DateTime.Now), local=queue==null?0:queue.LimitKB;
                    if(global<=0 && local<=0)return;
                    long now=elapsed.ElapsedMilliseconds;
                    if(global>0)Credit(global,now,ref lastTick,ref budget);
                    if(local>0)Credit(local,now,ref queue.LastBudgetTick,ref queue.Budget);
                    if((global<=0 || budget>=size) && (local<=0 || queue.Budget>=size) && HasTurn(j,global>0,now)){
                        if(global>0)budget-=size;
                        if(local>0)queue.Budget-=size;
                        return;
                    }
                    Monitor.Wait(limiter,8);
                }
            }finally{
                turns.Remove(j);
                if(turns.Count>0)Monitor.PulseAll(limiter);
            }
        }
    }
    static readonly XmlSerializer serializer = new XmlSerializer(typeof(Library));
    public Engine(string root) {
        AppContext.SetSwitch("Switch.System.Net.DontEnableSystemDefaultTlsVersions",false);
        AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto",false);
        ServicePointManager.DefaultConnectionLimit = 192;
        ServicePointManager.SecurityProtocol = SecurityProtocolType.SystemDefault;
        Directory.CreateDirectory(root);
        file = Path.Combine(root,"library.xml");
        if (File.Exists(file)) {
            using (var s=File.OpenRead(file)) Data=(Library)serializer.Deserialize(s);
        } else Data=new Library();
        if(Data.Queues.Count==0)Data.Queues.Add(new QueueRule{Slots=6});
        if(Data.Categories.Count==0)Data.Categories=Tools.Defaults();
        foreach(var j in Data.Items) {
            if(!Regex.IsMatch(j.Id,"^[a-f0-9]{32}$") || j.Parts<0 || j.Parts>Job.MaxPieces || !ValidStoredName(j.Name))
                throw new InvalidDataException("Invalid queue entry.");
            j.Url=Parse(j.Url).AbsoluteUri;
            if(j.PendingUrl!=null)j.PendingUrl=Parse(j.PendingUrl).AbsoluteUri;
            j.Priority=Math.Max(0,Math.Min(2,j.Priority));
            if(j.State!="Completed" && j.State!="Failed" && j.State!="Scheduled" && j.State!="Paused") j.State=Data.ResumeOnOpen?"Queued":"Paused";
            if(j.Hyperion && j.State!="Completed"){
                if(j.Parts!=0 || j.HyperionSaved<0 || j.HyperionSaved>Math.Max(0,j.Total) ||
                    j.CheckpointOriginId!=null && !Regex.IsMatch(j.CheckpointOriginId,@"\A[a-f0-9]{32}\z"))
                    throw new InvalidDataException("Inconsistent Hyperion job.");
                j.Done=j.Written[0]=j.HyperionSaved;
            }
            if(j.State!="Completed" && j.Parts>0){
                try{
                    if(Directory.Exists(j.Temp)){
                        if((File.GetAttributes(j.Temp)&FileAttributes.ReparsePoint)!=0)
                            throw new InvalidDataException("The saved-parts folder is a filesystem link. Restore the original folder or start a separate copy.");
                        j.Done=Enumerable.Range(0,j.Parts).Sum(i=>j.Written[i]=j.Existing(i));
                    }else if(j.Done>0)throw new IOException("Saved parts unavailable. Reconnect the destination drive.");
                }catch(InvalidDataException ex){j.State="Failed";j.Error=ex.Message;}
                catch(IOException ex){j.State="Failed";j.Error=Explain(ex);}
                catch(UnauthorizedAccessException ex){j.State="Failed";j.Error=Explain(ex);}
            }
        }
    }
#if TEST_UI
    // The UI harness reopens the library while other transfers may still save.
    internal Library ReloadForTest(){
        lock(gate) return new Engine(Path.GetDirectoryName(file)).Data;
    }
#endif
    // Import only into a new library. Give pending jobs new staging paths
    // so neither version can change the other version's saved bytes.
    internal void ImportStableLibrary(string sourceRoot, bool allowHyperion=false) {
        lock(gate){
            if(File.Exists(file) || Data.Items.Count!=0 || Data.History.Count!=0)
                throw new InvalidOperationException("Relay 9 already has a library.");
            if((File.GetAttributes(sourceRoot)&FileAttributes.ReparsePoint)!=0 ||
                (File.GetAttributes(Path.GetDirectoryName(file))&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("A library directory is a link.");
            var sourceFile=Path.Combine(sourceRoot,"library.xml");
            if(!File.Exists(sourceFile) || (File.GetAttributes(sourceFile)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("The source library file could not be read safely.");
            var incoming=new Engine(sourceRoot).Data;
            var prior=Data;
            var created=new List<string>();
            try{
                foreach(var j in incoming.Items.Where(j=>j.State!="Completed")){
                    string oldTemp=j.Temp;
                    if(j.Hyperion && !allowHyperion)throw new InvalidDataException("Select a Relay 8 library.");
                    string oldId=j.Id;
                    j.Id=Guid.NewGuid().ToString("N");
                    if(j.State=="Queued")j.State="Paused";
                    if(!Directory.Exists(oldTemp)){
                        if(allowHyperion && j.Done>0)
                            throw new IOException("Saved parts are unavailable for "+j.Name+". Reconnect the download drive before copying.");
                        continue;
                    }
                    if((File.GetAttributes(oldTemp)&FileAttributes.ReparsePoint)!=0)
                        throw new InvalidDataException("A source staging directory is a link.");
                    string[] leaves;
                    if(j.Hyperion){
                        string staged=Path.Combine(oldTemp,"hyperion.bin");
                        bool part=File.Exists(staged+".partial"), map=File.Exists(staged+".partial.json"), complete=File.Exists(staged);
                        if(!complete && (part!=map || j.HyperionSaved>0 && !map))
                            throw new IOException("An incomplete Hyperion checkpoint for "+j.Name+" must be recovered in the original library.");
                        if(complete && String.IsNullOrEmpty(j.HyperionDigest))
                            throw new InvalidDataException("The staged output for "+j.Name+" cannot be verified.");
                        if(map)j.CheckpointOriginId=j.CheckpointOriginId??oldId;
                        leaves=new[]{"hyperion.bin.partial","hyperion.bin.partial.json","hyperion.bin"};
                    }else {
                        var parts=Enumerable.Range(0,j.Parts).Select(i=>i.ToString()+".part");
                        leaves=(j.SegmentedMedia?parts.SelectMany(part=>new[]{part,part+".verified"}):parts).ToArray();
                    }
                    foreach(string leaf in leaves){
                        string part=Path.Combine(oldTemp,leaf);
                        if(!File.Exists(part))continue;
                        if((File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)
                            throw new InvalidDataException("A source partial file is a link.");
                        if(!Directory.Exists(j.Temp)){
                            Directory.CreateDirectory(j.Temp);
                            created.Add(j.Temp);
                        }
                        using(var input=new FileStream(part,FileMode.Open,FileAccess.Read,FileShare.Read))
                        using(var output=new FileStream(Path.Combine(j.Temp,leaf),FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                            input.CopyTo(output);
                            output.Flush(true);
                        }
                    }
                }
                Data=incoming;
                Save(true);
            }catch{
                Data=prior;
                foreach(var path in created){
                    try {
                        foreach(var part in Directory.EnumerateFiles(path))File.Delete(part);
                        Directory.Delete(path);
                    }catch(IOException){}catch(UnauthorizedAccessException){}
                }
                throw;
            }
        }
    }

    public void Save() { Save(false); }
    void Save(bool flush) {
        lock(gate) {
            using(var s=File.Create(file+".new")){
                serializer.Serialize(s,Data);
                if(flush)s.Flush(true);
            }
            if(File.Exists(file)) File.Replace(file+".new",file,null);
            else File.Move(file+".new",file);
        }
    }
    // 5.0 could append a collision suffix after truncating to 160 characters.
    // Keep such existing paths intact when loading a library.
    static bool ValidStoredName(string name){
        return !String.IsNullOrWhiteSpace(name) && name.Length<=255 && SafeName(name)==name;
    }
    static readonly HashSet<char> invalidChars=new HashSet<char>(Path.GetInvalidFileNameChars());
    static string SafeName(string input){
        var raw=(input??"").ToCharArray();
        for(int i=0;i<raw.Length;i++){
            char c=raw[i];
            if(char.IsHighSurrogate(c)&&i+1<raw.Length&&char.IsLowSurrogate(raw[i+1])){i++;continue;}
            if(invalidChars.Contains(c)||char.IsControl(c)||char.IsSurrogate(c)||c=='\ufffe'||c=='\uffff'||char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)raw[i]='_';
        }
        string s=new string(raw).Trim().TrimEnd(' ','.');
        if(Regex.IsMatch(s,@"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])\s*(\.|$)",RegexOptions.IgnoreCase))s="_"+s;
        return s.Length==0?"download":s;
    }
    static string FitName(string name,string suffix){
        var ext=Path.GetExtension(name);
        if(ext.Length>40)ext="";
        var stem=name.Substring(0,name.Length-ext.Length);
        int count=Math.Min(stem.Length,160-ext.Length-suffix.Length);
        if(count>0 && char.IsHighSurrogate(stem[count-1]))count--;
        return SafeName(stem.Substring(0,count).TrimEnd(' ','.')+suffix+ext);
    }
    public static string Clean(string input){
        string safe=SafeName(input);
        return safe.Length<=160?safe:FitName(safe,"");
    }
    public static Uri Parse(string url) {
        Uri u;
        if(!Uri.TryCreate(url.Trim(),UriKind.Absolute,out u) || (u.Scheme!="http" && u.Scheme!="https" && u.Scheme!="ftp") || u.UserInfo!="")
            throw new ArgumentException("Enter an HTTP, HTTPS or anonymous FTP link without embedded credentials.");
        return u.Fragment==""?u:new Uri(u.GetLeftPart(UriPartial.Query));
    }
    public static string Suggest(Uri u) { return Clean(Uri.UnescapeDataString(Path.GetFileName(u.AbsolutePath))); }
    string Unique(Job j,string requested) {
        string candidate=requested;
        for(int i=2;;i++) {
            string path=Path.Combine(j.Folder,candidate);
            if(!File.Exists(path) && !Directory.Exists(path) && !Data.Items.Any(other=>other!=j && other.State!="Completed" && String.Equals(other.Output,path,StringComparison.OrdinalIgnoreCase))) return candidate;
            candidate=FitName(requested," ("+i+")");
        }
    }
    public object BrowserQueue(string action,string requestId){
        lock(gate){
            var job=Data.Items.Concat(Data.History).FirstOrDefault(j=>j.BrowserRequestId==requestId);
            if(job==null || closing)return new {ok=false,requestId,code="missing"};
            bool pause=!job.Stop && (job.Busy || job.State=="Queued" || job.State=="Scheduled");
            bool resume=!job.Busy && (job.State=="Paused" || job.State=="Failed" || job.State=="Scheduled");
            bool cancel=!job.Busy && (job.State=="Paused" || job.State=="Queued" || job.State=="Failed" || job.State=="Scheduled");
            switch(action){
                case "queuePause": if(pause)Pause(job);else return new {ok=false,requestId,code="blocked"};break;
                case "queueResume": if(resume)Resume(job);else return new {ok=false,requestId,code="blocked"};break;
                case "queueCancel":
                    if(!cancel)return new {ok=false,requestId,code="blocked"};
                    Remove(job);
                    return new {ok=true,requestId,state="Canceled"};
            }
            return new {ok=true,requestId,state=job.Busy && job.Stop?"Pausing":job.State,
                done=Interlocked.Read(ref job.Done),total=Interlocked.Read(ref job.Total),
                speed=job.Busy?Interlocked.Read(ref job.Speed):0L,
                pause=action=="queueStatus" && pause,resume=action=="queueStatus" && resume,
                cancel=action=="queueStatus" && cancel};
        }
    }

    public bool BrowserCaptureCompleted(string requestId){
        if(String.IsNullOrEmpty(requestId) || !requestId.StartsWith("capture:",StringComparison.Ordinal))return false;
        lock(gate){
            var job=Data.Items.Concat(Data.History).FirstOrDefault(j=>j.BrowserRequestId==requestId);
            if(job==null || job.State!="Completed" || job.Busy || job.Error!=null)return false;
            try {
                var file=new FileInfo(job.Output);
                return file.Exists && (file.Attributes&FileAttributes.ReparsePoint)==0 && file.Length==job.Total;
            } catch(IOException) {return false;}
              catch(UnauthorizedAccessException) {return false;}
        }
    }
    public Job PauseBrowserCapture(string requestId){
        lock(gate){
            if(closing || String.IsNullOrEmpty(requestId) || !requestId.StartsWith("capture:",StringComparison.Ordinal))
                throw new InvalidOperationException("Invalid capture.");
            var job=Data.Items.SingleOrDefault(j=>j.BrowserRequestId==requestId);
            if(job==null){
                if(Data.History.Any(j=>j.BrowserRequestId==requestId))throw new InvalidOperationException("Capture is archived.");
                return null;
            }
            if(job.State=="Completed")throw new InvalidOperationException("Capture already completed.");
            Pause(job);
            return job;
        }
    }
    // Persist the request ID with the job, so a lost acknowledgement can be
    // retried after an app restart without creating another file.
    public sealed class BrowserHandoffConflict : InvalidOperationException { }
    public static bool IsSegmentedMediaId(string requestId){return MediaPlan.Output(requestId)!=null;}
    public static bool IsSegmentedMediaSource(Uri url){return MediaPlan.IsSource(url);}
    public Job AcceptBrowserLink(string text,string requestId,bool automatic=false,string name=null,long length=-1){
        var url=Parse(text);
        string media=MediaPlan.Output(requestId);
        if(media!=null && (!automatic || length>=0 || !MediaPlan.IsSource(url)))
            throw new ArgumentException("Invalid segmented media request.");
        if(url.Scheme=="ftp" || (requestId!=null && !Regex.IsMatch(requestId,@"\A[A-Za-z0-9:._-]{1,96}\z")))
            throw new ArgumentException("Invalid browser request.");
        lock(gate){
            if(closing)throw new InvalidOperationException("Relay is closing.");
            if(requestId!=null){
                var prior=Data.Items.Concat(Data.History).FirstOrDefault(j=>j.BrowserRequestId==requestId);
                if(prior!=null){
                    if(prior.Url!=url.AbsoluteUri || prior.BrowserObserved!=automatic ||
                       automatic && prior.BrowserLength!=length || prior.State=="Failed" ||
                       prior.State=="Completed" && !File.Exists(prior.Output))
                        throw new BrowserHandoffConflict();
                    return prior;
                }
            }
            if((automatic || Data.SkipDuplicates) && Data.Items.Concat(Data.History).Any(j=>j.Url==url.AbsoluteUri && HasDownloadCopy(j)))
                return null;
            if(media!=null)name=Path.ChangeExtension(String.IsNullOrWhiteSpace(name)?Path.GetFileName(url.AbsolutePath):name,MediaPlan.Extension(url,media));
            RoutePreview plan=null;
            if(automatic && media==null && Data.DownloadRules.Any(rule=>rule.Enabled)){
                var sizes=length<0?null:new Dictionary<string,long>{{url.AbsoluteUri,length}};
                plan=PreviewRules(new[]{url},Data.Folder,name,Data.DefaultQueue,false,sizes)[0];
            }
            var added=Insert(url.AbsoluteUri,Data.Folder,automatic?name:null,null,Data.DefaultQueue,Data.HoldBrowser,plan);
            added.BrowserRequestId=requestId;
            added.BrowserObserved=automatic;
            added.BrowserLength=automatic?length:-1;
#if HYPERION
            added.Hyperion=media==null && automatic && url.Scheme=="https" && File.Exists(WorkerPath);
            // For browser capture, the URL is already the final URL seen by Chromium.
            added.AutomaticHyperion=false;
#endif
            try{Save(true);return added;}
            catch{Data.Items.Remove(added);throw;}
        }
    }
    public Job Add(string url,string folder,string name=null,DateTime? startUtc=null,string group="Main",bool held=false) {
        return AddList(new[]{Parse(url)},folder,name,startUtc,group,held,false).First();
    }
    public List<Job> AddList(Uri[] urls,string folder,string name,DateTime? startUtc,string group,bool held,bool skip,Job repeat=null,RoutePreview[] routes=null){
        return AddBatch(urls,folder,name,startUtc,group,held,skip,repeat,routes,false);
    }
    public List<Job> AddHyperion(Uri[] urls,string folder,string name,DateTime? startUtc,string group,bool held,bool skip,Job repeat=null,RoutePreview[] routes=null,bool autoFallback=false){
#if HYPERION
        if(urls.Length!=1 || !(urls[0].Scheme=="https" || (urls[0].Scheme=="http" && urls[0].IsLoopback)))
            throw new ArgumentException("Choose one direct HTTPS link for Hyperion.");
        if(!File.Exists(WorkerPath))throw new IOException("Install the Hyperion setup to use Hyperion.");
        return AddBatch(urls,folder,name,startUtc,group,held,skip,repeat,routes,true,autoFallback);
#else
        throw new InvalidOperationException("Hyperion requires the Relay setup with its worker.");
#endif
    }
    internal Job FindDownload(Uri link) {
        lock(gate) return Data.Items.Concat(Data.History).FirstOrDefault(j=>j.Url==link.AbsoluteUri && HasDownloadCopy(j));
    }
    static bool HasDownloadCopy(Job job){return job.State!="Completed" || File.Exists(job.Output);}
    List<Job> AddBatch(Uri[] urls,string folder,string name,DateTime? startUtc,string group,bool held,bool skip,Job repeat,RoutePreview[] routes,bool hyperion,bool autoFallback=false){
        if(urls.Length>500)throw new ArgumentException("Use at most 500 links at once.");
        lock(gate){
            var added=new List<Job>();
            var existing=skip?KnownDownloadLinks():null;
            try {
                for(int i=0;i<urls.Length;i++){
                    string link=Parse(urls[i].AbsoluteUri).AbsoluteUri;
                    var plan=routes==null?null:routes[i];
                    if(plan!=null && plan.Duplicate)continue;
                    bool explicitRepeat=urls.Length==1 && repeat!=null && repeat.State=="Completed" && repeat.Url==link && Data.Items.Contains(repeat);
                    if(skip && !explicitRepeat && !existing.Add(link))continue;
                    var next=Insert(link,folder,urls.Length==1?name:null,startUtc,group,held,plan);
                    next.Hyperion=hyperion;
                    next.AutomaticHyperion=hyperion && autoFallback;
                    if(explicitRepeat)next.Expected=repeat.Expected;
                    added.Add(next);
                }
                if(added.Count>0)Save();
                return added;
            } catch {
                foreach(var job in added)Data.Items.Remove(job);
                throw;
            }
        }
    }
    Job Insert(string url,string folder,string name,DateTime? startUtc,string group,bool held,RoutePreview plan=null) {
        var u=Parse(url);
        if(!Path.IsPathRooted(folder)) throw new ArgumentException("Choose a full folder path.");
        string requested=String.IsNullOrWhiteSpace(name)?Suggest(u):Clean(name);
        string path=Path.GetFullPath(Destination(requested,folder));
        lock(gate) {
            Job j=new Job {AddedUtc=DateTime.UtcNow,Url=u.AbsoluteUri,Folder=path,Group=Rule(group).Name};
            ApplyRoute(j,requested,path,plan);
            Directory.CreateDirectory(j.Folder);
            if(held)j.State="Paused";
            if(startUtc.HasValue){j.State="Scheduled"; j.StartUtc=startUtc.Value;}
            j.Name=Unique(j,requested);
            if(j.Name!=requested)j.Record("Filename already in use · Saved as "+j.Name);
            Data.Items.Insert(0,j);
            return j;
        }
    }
    public void Archive(IEnumerable<Job> jobs){
        lock(gate){
            foreach(var j in jobs.ToArray()){
                if(j.State=="Completed" && !j.Busy && Data.Items.Remove(j))Data.History.Insert(0,j);
            }
            Save();
        }
    }
    public void Restore(Job j){
        lock(gate){
            if(j.State=="Completed" && Data.History.Remove(j))Data.Items.Insert(0,j);
            Save();
        }
    }
    public void Remove(Job j) {
        lock(gate) {
            if(j.Busy) throw new IOException("Pause this transfer first.");
            if(j.State!="Completed") j.ClearPieces();
            Data.Items.Remove(j); Save();
        }
    }
    public void Pause(Job j) {
        lock(gate) {
            if(j.Busy) j.Interrupt();
            else if(j.State=="Queued" || j.State=="Scheduled") j.State="Paused";
            Save();
        }
    }
    public void Resume(Job j) {
        lock(gate) {
            if(!j.Busy && (j.State=="Paused" || j.State=="Failed" || j.State=="Scheduled")) {
                j.Stop=false; j.Error=null; j.QueuedUtc=DateTime.UtcNow; j.State="Queued"; Save();
            }
        }
    }
    public void Pump() {
        lock(gate) {
            if(closing) return;
            DateTime utc=DateTime.UtcNow;
            DateTime now=utc.ToLocalTime();
            int slots=Data.Parallel;
            foreach(var j in Data.Items){
                if(j.State=="Scheduled" && j.StartUtc<=utc){
                    j.QueuedUtc=j.StartUtc;j.State="Queued";
                }
                if(!j.Busy)continue;
                slots--;
                if(!j.Stop && j.State=="Downloading" && !Rule(j.Group).Open(now)){
                    j.WindowPaused=true;j.Interrupt();
                }
            }
            if(slots<=0)return;
            var active=Data.Items.Where(j=>j.Busy).ToArray();
            var groups=active.GroupBy(j=>j.Group??"").ToDictionary(g=>g.Key,g=>g.Count());
            var hosts=Data.PerHost<Data.Parallel
                ?active.GroupBy(j=>new Uri(j.RequestUrl).Host,StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.OrdinalIgnoreCase)
                :null;
            var openQueues=new Dictionary<string,QueueRule>();
            foreach(var rule in Data.Queues)
                if(!openQueues.ContainsKey(rule.Name??""))openQueues.Add(rule.Name??"",rule.Open(now)?rule:null);
            var fallback=openQueues[Data.Queues[0].Name??""];
            if(!openQueues.Values.Any(q=>q!=null))return;
            Func<string,QueueRule> available=group=>{
                QueueRule rule;
                if(!openQueues.TryGetValue(group??"",out rule))rule=fallback;
                return rule!=null && CountIn(groups,group??"")<rule.Slots?rule:null;
            };
            var waiting=new[]{new List<Job>(),new List<Job>(),new List<Job>()};
            for(int i=Data.Items.Count-1;i>=0;i--){
                var j=Data.Items[i];
                if(j.State!="Queued" || j.Busy || available(j.Group)==null)continue;
                long shared=originCooldowns.Count>0?OriginCooldown(new Uri(j.RequestUrl),utc):0;
                Interlocked.Exchange(ref j.SharedRetryTicks,shared);
                if(Interlocked.Read(ref j.RetryAfterTicks)>utc.Ticks || shared>utc.Ticks)continue;
                if(hosts!=null && CountIn(hosts,new Uri(j.RequestUrl).Host)>=Data.PerHost)continue;
                waiting[QueuePriority(j,utc)].Add(j);
            }
            for(int priority=2;priority>=0;priority--)
            foreach(var j in waiting[priority]) {
                if(slots<=0)break;
                var rule=available(j.Group);
                if(rule==null)continue;
                string host=hosts==null?null:new Uri(j.RequestUrl).Host;
                if(host!=null && CountIn(hosts,host)>=Data.PerHost)continue;
                if(host!=null)hosts[host]=CountIn(hosts,host)+1;
                groups[j.Group??""]=CountIn(groups,j.Group??"")+1;
                slots--;j.ActiveQueue=rule;j.WindowPaused=false;j.Stop=false;j.NextWrite=0;j.QueuedUtc=utc;
                Job target=j;
                j.Record(priority>j.Priority?"Started transfer · Long queue wait":"Started transfer");
                j.Busy=true;j.State="Downloading";
                new Thread(()=>Run(target)){IsBackground=true}.Start();
            }
        }
    }
    static int CountIn(Dictionary<string,int> counts,string key){
        int count;return counts.TryGetValue(key,out count)?count:0;
    }
    static int QueuePriority(Job job,DateTime now){
        var since=job.QueuedUtc==DateTime.MinValue?job.AddedUtc:job.QueuedUtc;
        int age=since==DateTime.MinValue?0:(int)Math.Max(0,Math.Min(2,(now-since).TotalMinutes/5));
        return Math.Min(2,Math.Max(0,job.Priority)+age);
    }
    public void Shutdown() {
        lock(gate) {
            closing=true;
            foreach(var j in Data.Items.Where(x=>x.Busy)) j.Interrupt();
            Save();
        }
    }
    readonly object networkGate=new object();
    int networkCount;
    // Claim Standard requests and Hyperion worker slots from the same budget.
    int ClaimNetwork(Job j,int desired,Uri address=null){
        while(true){
            WaitForServer(j,address);
            lock(networkGate){
                j.Check();
                int free=Math.Max(1,Data.MaxNetwork)-networkCount;
                if(free>0){
                    int count=Math.Min(desired,free);
                    networkCount+=count;
                    return count;
                }
                // A peer can report a cooldown while a request is waiting for
                // capacity. Recheck it outside this lock before claiming slots.
                Monitor.Wait(networkGate,150);
            }
        }
    }
    void Fetch(Job j,long start,long end,string validator,Action<HttpWebResponse> consume,Uri address=null,string cachedTag=null) {
        ClaimNetwork(j,1,address);
        try{Request(j,start,end,validator,consume,address,cachedTag);}
        finally{lock(networkGate){networkCount--;Monitor.PulseAll(networkGate);}}
    }
    void Request(Job j,long start,long end,string validator,Action<HttpWebResponse> consume,Uri address,string cachedTag) {
        var r=(HttpWebRequest)WebRequest.Create(address==null?j.RequestUrl:address.AbsoluteUri);
        Proxy(r);
        r.UserAgent=String.IsNullOrWhiteSpace(Data.Agent)?"Relay/"+Release.Version:Data.Agent;
        r.Timeout=Data.TimeoutSeconds*1000;
        r.ReadWriteTimeout=Data.ReadSeconds*1000;
        r.Headers[HttpRequestHeader.AcceptEncoding]="identity";
        r.MaximumAutomaticRedirections=8;
        if(j.BrowserObserved)r.AllowAutoRedirect=false;
        if(cachedTag!=null)r.Headers[HttpRequestHeader.IfNoneMatch]=cachedTag;
        if(start>=0) r.AddRange(start,end);
        if(!String.IsNullOrEmpty(validator)) r.Headers["If-Range"]=validator;
        lock(j.Requests) { j.Check(); j.Requests.Add(r); }
        try {
            using(var res=(HttpWebResponse)r.GetResponse()) {
                if(j.BrowserObserved && (int)res.StatusCode>=300 && (int)res.StatusCode<400 &&
                    ((int)res.StatusCode!=304 || cachedTag==null))
                    throw new InvalidDataException("The browser link redirected again. Resume the browser copy.");
                if(res.ResponseUri.Scheme!="https" && (res.ResponseUri.Scheme!="http" || Parse(j.RequestUrl).Scheme=="https"))
                    throw new InvalidDataException("Unexpected redirect protocol.");
                if(res.ContentEncoding!="" && !res.ContentEncoding.Equals("identity",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Unexpected content encoding.");
                consume(res);
            }
        } catch(WebException e) {
            var response=e.Response as HttpWebResponse;
            try{
                if(response!=null && cachedTag!=null && (int)response.StatusCode==304){consume(response);return;}
                if(response!=null && ((int)response.StatusCode==429 || (int)response.StatusCode==503)){
                    var now=DateTime.UtcNow;
                    var until=RetryAfter(response.Headers["Retry-After"],now);
                    bool limited=(int)response.StatusCode==429;
                    if(limited && until<=now)until=now.AddMilliseconds(750);
                    lock(gate){
                        if(limited)RememberOriginCooldown(response.ResponseUri,now,until);
                        if(until.Ticks>j.RetryAfterTicks){
                            Interlocked.Exchange(ref j.RetryAfterTicks,until.Ticks);
                            if(j.Busy)Save();
                        }
                    }
                }
            }finally{if(e.Response!=null)e.Response.Close();}
            throw;
        } finally { lock(j.Requests) j.Requests.Remove(r); }
    }
    public Tuple<long,bool,string> Inspect(string text) {
        var info=AnalyzeLink(text);
        return Tuple.Create(info.Bytes,info.Resumable,info.ResponseHost);
    }
    internal sealed class LinkAnalysis {
        public long Bytes;
        public bool Resumable, Hyperion;
        public int Connections;
        public string ResponseHost, Explanation;
    }
    internal LinkAnalysis AnalyzeLink(string text) {
        if(text.IndexOfAny(new[]{'\r','\n'})>=0)throw new ArgumentException("Check one link at a time.");
        var u=Parse(text);
        if(u.Scheme=="ftp")throw new ArgumentException("Link checks require HTTP or HTTPS.");
        LinkAnalysis info=null;
        var job=new Job{Url=u.AbsoluteUri};
        Func<HttpWebResponse,long,bool,LinkAnalysis> analyze=(response,bytes,partial)=>{
            string identity=partial?Identity(response):null;
            bool resumable=identity!=null && bytes>0;
            bool redirected=response.ResponseUri!=u;
            bool hyperion=false;
#if HYPERION
            hyperion=u.Scheme=="https" && !redirected && File.Exists(WorkerPath) &&
                (!partial || identity!=null && response.Headers["ETag"]==identity);
#endif
            int cap=Math.Min(Data.Connections,Math.Max(1,Data.MaxNetwork));
            if(hyperion)cap=Math.Min(cap,8);
            int lanes=resumable?RecommendedConnections(bytes,cap):1;
            string reason=redirected?"Redirect follows the standard engine.":
                !partial?"Server returned a single stream.":
                !resumable?"Range response has no usable version validator.":
                hyperion?"Verified ranges are available.":"Verified ranges are available in the standard engine.";
            return new LinkAnalysis{Bytes=bytes,Resumable=resumable,Hyperion=hyperion,Connections=lanes,
                ResponseHost=response.ResponseUri.Host,Explanation=reason};
        };
        try{Fetch(job,0,0,null,r=>{
            var range=Regex.Match(r.Headers["Content-Range"]??"", @"^bytes 0-0/(\d+)$");
            long bytes=-1;
            bool partial=(int)r.StatusCode==206 && range.Success && long.TryParse(range.Groups[1].Value,out bytes);
            if(!partial && (int)r.StatusCode!=200)throw new InvalidDataException("Invalid metadata response.");
            info=analyze(r,partial?bytes:r.ContentLength,partial);
        });}catch(WebException ex){
            if(!RangeRejected(ex))throw;
            Fetch(job,-1,-1,null,r=>{
                if((int)r.StatusCode!=200)throw new InvalidDataException("Invalid file response.");
                info=analyze(r,r.ContentLength,false);
            });
        }
        return info;
    }
    internal static int RecommendedConnections(long bytes,int limit){
        return (int)Math.Min(Math.Max(1,limit),Math.Max(1,bytes/(1024*1024)));
    }
    static bool RangeRejected(WebException error){
        var response=error.Response as HttpWebResponse;
        return response!=null && new[]{400,403,416}.Contains((int)response.StatusCode);
    }
    static string Identity(HttpWebResponse r) {
        string tag=r.Headers["ETag"];
        if(!String.IsNullOrEmpty(tag) && tag.StartsWith("\"") && tag.EndsWith("\"")) return tag;
        DateTimeOffset date;
        string modified=r.Headers["Last-Modified"];
        if(DateTimeOffset.TryParse(modified,out date) && date<=DateTimeOffset.UtcNow.AddMinutes(-1)) return modified;
        return null;
    }
    void Copy(Job j,Stream src,Stream dst,long count,bool progress,int part=0,long offset=0) {
        byte[] buf=new byte[65536];
        while(count!=0) {
            j.Check();
            int block=progress && (Data.LimitKB>0 || Data.LimitWindow || j.LimitKB>0 || (j.ActiveQueue!=null && j.ActiveQueue.LimitKB>0))?16384:buf.Length;
            int n;
            try{n=src.Read(buf,0,count<0?block:(int)Math.Min(block,count));}
            catch(IOException ex){
                if(!progress)throw;
                throw new TransferReadFailure("The server stopped sending data. Retry to continue verified ranges.",ex);
            }
            if(n==0) {
                if(count>0){
                    if(progress)throw new TransferReadFailure("The connection ended before the expected bytes arrived. Retry to continue verified ranges.");
                    throw new EndOfStreamException("A saved part ended early. Check the destination drive or recover a separate copy.");
                }
                break;
            }
            if(progress){
                if(count<0 && (dst.Position==0 || dst.Position/1048576!=(dst.Position+n)/1048576))Space(j,1048576);
                for(int left=n;left>0;left-=16384){
                    int step=Math.Min(left,16384);PerFile(j,step);Throttle(j,step);
                }
            }
            dst.Write(buf,0,n);
            Interlocked.Add(ref j.ReservedBytes,-n);
            if(progress){ Interlocked.Add(ref j.Done,n);j.Written[part]=dst.Position-offset; }
            if(count>0) count-=n;
        }
    }
    void Retry(Job j,Action work) {
        for(int i=0;;i++) {
            j.Check();
            try { work(); return; }
            catch(Exception e) {
                j.Check();
                var web=e as WebException;
                int status=0;
                var response=web==null?null:web.Response as HttpWebResponse;
                if(response!=null)status=(int)response.StatusCode;
                if(i>=Data.Retries || !(e is TransferReadFailure || IsTransient(web,status)))throw;
                int spread=(int)((uint)(j.Id??"").GetHashCode()%125);
                long next=DateTime.UtcNow.AddMilliseconds(Math.Min(30000,(500<<Math.Min(6,i))+spread)).Ticks;
                lock(j.RateLock)if(j.RetryTicks<next)Interlocked.Exchange(ref j.RetryTicks,next);
                if(j.Done>0 && j.Validator==null)throw;
                j.Record("Retry "+(i+1)+" of "+Data.Retries+(status==429 || status==503?" · Server requested backoff":
                    e is TransferReadFailure || web!=null && web.Status==WebExceptionStatus.Timeout?" · No data from server":""));
                while(DateTime.UtcNow.Ticks<next){j.Check();Thread.Sleep(100);}
                if(web!=null && web.Response==null){
                    // Avoid burning the entire retry budget during a short outage.
                    var deadline=DateTime.UtcNow.AddSeconds(30);
                    while(!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable() && DateTime.UtcNow<deadline){
                        j.Check();Thread.Sleep(200);
                    }
                }
            }
        }
    }
    void Segment(Job j,int i) {
        long last=j.Boundary(i+1)-1;
        Retry(j,()=>{
            long first=j.Boundary(i)+j.Existing(i);
            if(first>last) return;
            Fetch(j,first,last,j.Validator,r=>{
                CheckRange(r,first,last,j.Total,j.Validator,j.Source);
                if((j.RecoveryCopy || j.BrowserCapture) && IsPage(r))throw new InvalidDataException("Expected a file, received a web page.");
                using(var output=new FileStream(j.Piece(i),FileMode.Append,FileAccess.Write,FileShare.Read))
                    Copy(j,r.GetResponseStream(),output,last-first+1,true,i);
            });
        });
    }
    // Preserve the on-disk boundaries of older jobs. For new jobs make extra
    // ranges so a fast worker can claim more of the file as it finishes.
    internal static int PieceCount(long bytes,int connections,bool adaptive) {
        int max=Math.Max(1,Math.Min(32,connections));
        int lanes=(int)Math.Min(max,Math.Max(1,bytes/524288));
        if(!adaptive || lanes==1 || bytes<4194304) return lanes;
        long target=Math.Max(1,bytes/1048576);
        return (int)Math.Max(lanes,Math.Min(Math.Min(Job.MaxPieces,lanes*8),target));
    }
    int TransferLimitKB(Job job){
        int limit=LimitAt(DateTime.Now);
        int queue=job.ActiveQueue==null?0:job.ActiveQueue.LimitKB;
        if(queue>0)limit=limit>0?Math.Min(limit,queue):queue;
        if(job.LimitKB>0)limit=limit>0?Math.Min(limit,job.LimitKB):job.LimitKB;
        return limit;
    }
    void DownloadRanges(Job j) {
        int cursor=-1;
        Exception failure=null;
        var threads=new List<Thread>();
        int count=Math.Min(j.Parts,Math.Max(1,Math.Min(32,Data.Connections)));
        Action start=()=>{
            var t=new Thread(()=>{
                Interlocked.Increment(ref j.Workers);
                try {
                    while(!j.Stop && Interlocked.CompareExchange(ref failure,null,null)==null) {
                        int index=Interlocked.Increment(ref cursor);
                        if(index>=j.Parts)break;
                        Segment(j,index);
                    }
                } catch(Exception ex) { Interlocked.CompareExchange(ref failure,ex,null); }
                finally { Interlocked.Decrement(ref j.Workers); }
            }){IsBackground=true};
            t.Start(); threads.Add(t);
        };
        // Let one lane satisfy a low configured ceiling when it can. A short
        // observation window avoids waiting for a slow lane to finish a part.
        int cap=TransferLimitKB(j);
        if(Data.Adaptive && count>1 && j.Reused==0 && cap>0 && cap<=2048){
            long before=Interlocked.Read(ref j.Done);
            var sample=Stopwatch.StartNew();
            start();
            while(!threads[0].Join(200)){
                long bytes=Interlocked.Read(ref j.Done);
                cap=TransferLimitKB(j);
                bool coolingDown=Interlocked.Read(ref j.RetryAfterTicks)>DateTime.UtcNow.Ticks;
                if(cap<=0 || cap>2048 || (!coolingDown && bytes-before<sample.Elapsed.TotalSeconds*cap*1024*.70))break;
                before=bytes;
                sample.Restart();
            }
        }
        for(int n=threads.Count;n<count && !j.Stop && Volatile.Read(ref cursor)<j.Parts-1 && Volatile.Read(ref failure)==null;n++)start();
        foreach(var t in threads)t.Join();
        if(failure!=null)throw failure;
    }
    void Transfer(Job j) {
        Directory.CreateDirectory(j.Folder);
        if(Directory.Exists(j.Temp) && (File.GetAttributes(j.Temp)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Unexpected temporary folder link.");
        if(j.SegmentedMedia){
            string assembled=DownloadMedia(j);
            Space(j,0);
            Finish(j,assembled);
            return;
        }
        if(j.Hyperion){
#if HYPERION
            string ready=null;
            try { ready=DownloadHyperion(j); }
            catch(HyperionRedirect) {
                j.Check();
                j.Hyperion=j.AutomaticHyperion=false;
                j.Record("Redirect uses the standard engine");
                Save();
            }
            if(ready!=null){
                Space(j,0);
                Finish(j,ready);
                return;
            }
#else
            throw new InvalidDataException("Use the Hyperion setup to resume this transfer.");
#endif
        }
        if(j.Parts>0 && Directory.Exists(j.Temp)){
            long saved=Enumerable.Range(0,j.Parts).Sum(i=>j.Written[i]=j.Existing(i));
            if(saved<j.Done)throw new InvalidDataException("Saved parts unavailable. Reconnect the destination drive.");
            j.Done=saved;
        }
        Space(j,0);
        string candidate=null;
        j.Reused=0;
        if(j.Done>0 && !Directory.Exists(j.Temp))throw new InvalidDataException("Saved parts unavailable. Reconnect the destination drive.");
        if(Parse(j.RequestUrl).Scheme=="ftp"){
            if(j.Done>0 || j.PendingUrl!=null)throw new InvalidDataException("FTP cannot verify saved bytes. Start a separate copy.");
            Ftp(j);
        }else candidate=Http(j);
        Space(j,0);
        Finish(j,candidate);
    }
    static DateTime Modified(HttpWebResponse response){
        DateTimeOffset value;
        if(DateTimeOffset.TryParseExact(response.Headers["Last-Modified"],"r",System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal,out value) && value.Year>=1602)return value.UtcDateTime;
        return DateTime.MinValue;
    }
    string Http(Job j){
        j.ServerUtc=DateTime.MinValue;
        string token=null, source=null;
        long length=-1;
        try {
            Retry(j,()=>Fetch(j,0,0,null,r=>{
                if((j.Done>0 || j.PendingUrl!=null || j.RecoveryCopy || j.BrowserCapture) && IsPage(r))
                    throw new InvalidDataException("The link returned a web page. Check for a fresh download link.");
                var match=Regex.Match(r.Headers["Content-Range"]??"", @"^bytes 0-0/(\d+)$");
                if((int)r.StatusCode==206 && match.Success && long.TryParse(match.Groups[1].Value,out length) && length>0) {
                    j.ServerUtc=Modified(r);token=Identity(r); source=r.ResponseUri.AbsoluteUri;
                }
            }));
        } catch(WebException e) {
            if(!RangeRejected(e) || j.Done>0)throw;
        }
        j.Check();
        bool compatible=token!=null && j.Total==length && j.Parts>0 &&
            Enumerable.Range(0,j.Parts).All(i=>j.Existing(i)<=j.Boundary(i+1)-j.Boundary(i));
        bool reuse=compatible && j.Validator==token && j.Source==source;
        if(j.Done>0 || j.PendingUrl!=null){
            long saved=Enumerable.Range(0,j.Parts).Sum(i=>j.Existing(i));
            if(saved!=j.Done)throw new InvalidDataException("Saved parts have changed. Check the destination drive.");
            if(!reuse){
                if(!compatible || String.IsNullOrEmpty(j.Expected) || j.Validator==null)
                    throw new InvalidDataException("Cannot verify the saved ranges. Try the original link or start a separate copy.");
                j.Reused=saved;
                return RecoverCandidate(j,token,source);
            }
            j.Reused=saved;
        }
        if(!reuse) {
            j.ClearPieces();
            Array.Clear(j.Written,0,j.Written.Length);j.Done=0;
            j.Parts=token==null?1:PieceCount(length,Data.Connections,Data.Adaptive);
            j.Record(token==null?"Single stream · No verifiable byte ranges":
                "Verified ranges · "+Math.Min(j.Parts,Math.Max(1,Data.Connections))+" configured connections");
        }
        Directory.CreateDirectory(j.Temp);
        j.Done=Enumerable.Range(0,j.Parts).Sum(i=>j.Written[i]=j.Existing(i));
        File.Delete(Path.Combine(j.Temp,"assembled.tmp"));
        Reserve(j,PeakAdditional(length,j.Done,j.Parts));
        j.Total=length; j.Validator=token; j.Source=source;
        Save();
        if(token==null) {
            Retry(j,()=>Fetch(j,-1,-1,null,r=>{
                if((int)r.StatusCode!=200) throw new InvalidDataException("Expected a complete response.");
                if((j.RecoveryCopy || j.BrowserCapture) && IsPage(r))throw new InvalidDataException("Expected a file, received a web page.");
                j.ServerUtc=Modified(r);j.Total=r.ContentLength; j.Done=0;Reserve(j,j.Total);
                using(var output=File.Create(j.Piece(0))) Copy(j,r.GetResponseStream(),output,j.Total,true);
                j.Total=j.Done;
            }));
        } else {
            DownloadRanges(j);
        }
        return null;
    }
    public static bool ShouldScan(string name,string extensions){
        return String.IsNullOrWhiteSpace(extensions)||new CategoryRule{Extensions=extensions}.Matches(name);
    }
    void Finish(Job j,string candidate){
        j.Check();
        j.State="Assembling";
        string staging=candidate??j.Piece(0);
        if(candidate==null && j.Parts>1) {
            staging=Path.Combine(j.Temp,"assembled.tmp");
            Space(j,j.Total-(File.Exists(staging)?new FileInfo(staging).Length:0));
            using(var output=File.Create(staging)) {
                for(int i=0;i<j.Parts;i++)
                    using(var input=File.OpenRead(j.Piece(i))) Copy(j,input,output,j.Boundary(i+1)-j.Boundary(i),false);
            }
        }
        if(new FileInfo(staging).Length!=j.Total) throw new IOException("File length mismatch.");
        if(j.BrowserLength>=0 && j.Total!=j.BrowserLength)
            throw new InvalidDataException("The response size changed. Resume the browser copy.");
        // A browser-authenticated file can become a sign-in page when fetched without cookies.
        if(j.BrowserCapture){
            using(var input=new BinaryReader(File.OpenRead(staging))){
                var prefix=System.Text.Encoding.UTF8.GetString(input.ReadBytes(512)).TrimStart('\uFEFF',' ','\t','\r','\n');
                if(Regex.IsMatch(prefix,@"\A(?:<!doctype\s+html\b|<html\b|<head\b|<body\b)",RegexOptions.IgnoreCase))
                    throw new InvalidDataException("The link returned a web page. Resume the original download in the browser.");
            }
        }
        if(!String.IsNullOrEmpty(j.Expected) && !String.Equals(Tools.Digest(staging),j.Expected,StringComparison.OrdinalIgnoreCase)){
            if(candidate==null)j.Validator=null;
            throw new InvalidDataException("SHA-256 mismatch. File withheld. Check the source and expected checksum.");
        }
        if(j.BrowserRequestId!=null && j.BrowserRequestId.StartsWith("capture:wave:",StringComparison.Ordinal)
            && String.Equals(Path.GetExtension(j.Name),".wav",StringComparison.OrdinalIgnoreCase)){
            j.Check();
            string summary=WaveSummary(staging);
            j.Record(summary);
            string decoder=OptionalFFmpeg();
            if(summary.StartsWith("PCM WAV",StringComparison.Ordinal) && Environment.Is64BitOperatingSystem &&
               Release.Architecture!="arm64" && File.Exists(decoder))
                j.Record(VerifyWave(j,staging,decoder));
        }
        if(Data.Scan && ShouldScan(j.Name,Data.ScanTypes)){
            j.State="Scanning";
            Scan(j,staging);
        }
        if(Environment.OSVersion.Platform==PlatformID.Win32NT) {
            using(var zone=new StreamWriter(new FileStream(Zone.Open(staging+":Zone.Identifier",0x40000000,0,IntPtr.Zero,2,0,IntPtr.Zero),FileAccess.Write)))
                zone.Write("[ZoneTransfer]\r\nZoneId=3\r\n");
        }
        lock(gate) {
            j.Check();
            j.Name=Unique(j,j.Name);
            if(Data.ServerDate && j.ServerUtc!=DateTime.MinValue)File.SetLastWriteTimeUtc(staging,j.ServerUtc);
            File.Move(staging,j.Output);
            j.Url=j.RequestUrl;j.PendingUrl=null;
            j.Record(String.IsNullOrEmpty(j.Expected)?"Saved to disk":"SHA-256 verified and saved");
            j.CompletedUtc=DateTime.UtcNow;
            j.State="Completed";
        }
        try { j.ClearPieces(); } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    // Read chunk headers only. Unsupported or incomplete metadata never changes the original file.
    static string WaveSummary(string path){
        const string unknown="WAV metadata unavailable";
        using(var r=new BinaryReader(File.OpenRead(path))){
            var s=r.BaseStream;
            if(s.Length<12 || r.ReadUInt32()!=0x46464952)return unknown;
            long end=8L+r.ReadUInt32();
            if(end>s.Length || r.ReadUInt32()!=0x45564157)return unknown;
            int channels=0, bits=0, align=0; uint rate=0;
            for(int chunk=0;chunk<128 && s.Position+8<=end;chunk++){
                uint id=r.ReadUInt32(), length=r.ReadUInt32();
                long next=s.Position+length+(length%2);
                if(next>end)return unknown;
                if(id==0x20746D66){
                    if(length<16 || r.ReadUInt16()!=1)return unknown;
                    channels=r.ReadUInt16(); rate=r.ReadUInt32(); uint bytesPerSecond=r.ReadUInt32();
                    align=r.ReadUInt16(); bits=r.ReadUInt16();
                    if(channels==0 || rate==0 || bits==0 || bits>32 || align!=channels*((bits+7)/8) ||
                        bytesPerSecond!=(long)rate*align)return unknown;
                }else if(id==0x61746164 && align>0 && length%align==0){
                    return String.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "PCM WAV · {0} Hz · {1} channels · {2} bit · {3:0.###} s",rate,channels,bits,length/(double)align/rate);
                }
                s.Position=next;
            }
            return unknown;
        }
    }
    static string VerifyWave(Job job,string source,string decoder){
        RegularMediaFile(decoder);
        using(var locked=File.Open(decoder,FileMode.Open,FileAccess.Read,FileShare.Read)){
            VerifyFFmpeg(locked);
            job.Check();
            var start=new ProcessStartInfo(decoder,"-nostdin -v quiet -xerror -threads 1 -protocol_whitelist pipe -f wav -i pipe:0 -map 0:a:0 -f hash -hash sha256 pipe:1"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
                WorkingDirectory=Environment.SystemDirectory
            };
            start.EnvironmentVariables.Remove("FFREPORT");
            start.EnvironmentVariables["PATH"]=Environment.SystemDirectory;
            using(var input=File.OpenRead(source))
            using(var child=Process.Start(start)){
                var timer=Stopwatch.StartNew();
                var output=child.StandardOutput.ReadToEndAsync();
                var copy=input.CopyToAsync(child.StandardInput.BaseStream);
                try{
                    bool closed=false;
                    while(!child.WaitForExit(100)){
                        job.Check();
                        if(timer.Elapsed.TotalMinutes>10)throw new IOException("Optional audio verification timed out.");
                        if(!closed && copy.IsCompleted){
                            copy.GetAwaiter().GetResult();
                            child.StandardInput.BaseStream.Close();
                            closed=true;
                        }
                    }
                    job.Check();
                    string hash=output.GetAwaiter().GetResult().Trim();
                    if(child.ExitCode!=0 || !Regex.IsMatch(hash,@"\ASHA256=[0-9a-fA-F]{64}\z"))
                        throw new InvalidDataException("Optional audio verification failed.");
                    return "Decoded audio "+hash;
                }finally{
                    if(!child.HasExited)child.Kill();
                    child.WaitForExit();
                    try{copy.GetAwaiter().GetResult();}catch(IOException){}
                }
            }
        }
    }
    void Run(Job j) {
        try { Transfer(j); }
        catch(Exception ex) {
            j.Error=j.Stop?null:Explain(ex);
            j.Record(j.Stop?"Paused":"Needs attention");
            j.Reused=0;
            j.State=j.Stop?(j.WindowPaused || closing && Data.ResumeOnOpen?"Queued":"Paused"):"Failed";
            try {
                if(j.Hyperion) j.Done=j.Written[0]=j.HyperionSaved;
                else if(Directory.Exists(j.Temp)){
                    j.Done=Enumerable.Range(0,j.Parts).Sum(i=>j.Written[i]=j.Existing(i));
                    if((File.GetAttributes(j.Temp)&FileAttributes.ReparsePoint)==0)
                        File.Delete(Path.Combine(j.Temp,"assembled.tmp"));
                }
            }catch(InvalidDataException){}catch(IOException){}catch(UnauthorizedAccessException){}
        } finally {
            lock(gate) {
                j.Speed=0;j.ReservedBytes=0;j.RetryTicks=0;
                try { Save(); } catch(Exception ex) { j.Error="Queue save failed. "+ex.Message; }
                j.Busy=false;
            }
        }
    }
}
internal static class Zone {
    [System.Runtime.InteropServices.DllImport("kernel32.dll",EntryPoint="CreateFileW",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
    public static extern Microsoft.Win32.SafeHandles.SafeFileHandle Open(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
}
}
