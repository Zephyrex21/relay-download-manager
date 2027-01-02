using System;
using System.Linq;
using System.IO;
using System.Net;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Security.Cryptography;

namespace Relay {
public class QueueRule {
    public string Name="Main";
    public int Slots=2;
    public volatile int LimitKB;
    internal double Budget;
    internal long LastBudgetTick;
    public bool Held, Timed;
    public int From=0, Until=0;
    public string Days="1234567";
    public bool Open(DateTime now) {
        if(Held)return false;
        if(!Timed)return true;
        int t=now.Hour*60+now.Minute;
        if(From>Until && t<Until)now=now.AddDays(-1);
        int day=now.DayOfWeek==DayOfWeek.Sunday?7:(int)now.DayOfWeek;
        return Days.Contains(day.ToString()) && (From==Until || (From<Until?t>=From && t<Until:t>=From || t<Until));
    }
}
public class CategoryRule {
    public string Name,Extensions,Folder;
    string cached;
    HashSet<string> suffixes;
    public bool Matches(string filename) {
        string ext=Path.GetExtension(filename).TrimStart('.');
        if(ext=="")return false;
        string rules=Extensions??"";
        if(cached!=rules){
            suffixes=new HashSet<string>(Regex.Split(rules,@"[\s,;]+").Select(x=>x.TrimStart('.')),StringComparer.OrdinalIgnoreCase);
            cached=rules;
        }
        return suffixes.Contains(ext);
    }
}
public static class Tools {
    public static readonly string[] Kinds={"Documents","Video","Audio","Images","Archives","Apps","Other"};
    public static List<CategoryRule> Defaults(){
        string[] extensions={"pdf doc docx ppt pptx csv xls xlsx txt epub md rtf odt","mp4 mkv mov avi webm m4v mpg mpeg","wav flac mp3 m4a ogg aac opus","png jpg jpeg webp gif svg bmp avif tif tiff","zip 7z rar gz tar bz2 iso xz tgz","exe msi apk msix dmg deb",""};
        return Kinds.Select((k,i)=>new CategoryRule{Name=k,Extensions=extensions[i]}).ToList();
    }
    public static string Digest(string file) {
        using(var s=File.OpenRead(file))using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").ToLowerInvariant();
    }
    internal static string[] SameContent(string original,IEnumerable<string> candidates,CancellationToken token){
        const long limit=1024L*1024*1024;
        var source=DuplicateFile(original);
        if(source==null || source.Length>limit)
            throw new IOException("Choose a local regular file up to 1 GiB for a duplicate check.");
        long length=source.Length, remaining=limit;
        string expected=DuplicateDigest(source.FullName,length);
        var matches=new List<string>();
        foreach(var location in candidates.Distinct(StringComparer.OrdinalIgnoreCase).Take(250)){
            token.ThrowIfCancellationRequested();
            if(String.Equals(location,source.FullName,StringComparison.OrdinalIgnoreCase))continue;
            try{
                var candidate=DuplicateFile(location);
                if(candidate==null || String.Equals(candidate.FullName,source.FullName,StringComparison.OrdinalIgnoreCase) ||
                    candidate.Length!=length)continue;
                if(length>remaining)break;
                remaining-=length;
                if(DuplicateDigest(candidate.FullName,length)==expected)matches.Add(candidate.FullName);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return matches.ToArray();
    }
    static string DuplicateDigest(string path,long length){
        using(var stream=File.OpenRead(path)){
            if(stream.Length!=length)throw new IOException("File changed during the duplicate check.");
            using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(stream));
        }
    }
    static FileInfo DuplicateFile(string path){
        if(!Path.IsPathRooted(path) || path.StartsWith(@"\\",StringComparison.Ordinal))return null;
        var info=new FileInfo(path);
        var root=Path.GetPathRoot(info.FullName);
        if(root.Length!=3 || root[1]!=':' || new DriveInfo(root).DriveType!=DriveType.Fixed ||
            !info.Exists || (info.Attributes&FileAttributes.ReparsePoint)!=0)return null;
        for(var folder=info.Directory;folder!=null;folder=folder.Parent)
            if((folder.Attributes&FileAttributes.ReparsePoint)!=0)return null;
        return info;
    }
    public static string[] Expand(string template,int first,int last,int width) {
        if(!template.Contains("*") || first<0 || last<first || last-first>=500 || width<1 || width>9)throw new ArgumentException("Use * and a range of 1–500 files. Digits must be 1–9.");
        return Enumerable.Range(first,last-first+1).Select(i=>Engine.Parse(template.Replace("*",i.ToString("D"+width))).AbsoluteUri).ToArray();
    }
    public static string[] Links(string text) {
        return Regex.Matches(text,@"(?:https?|ftp)://[^\s""'<>]+",RegexOptions.IgnoreCase).Cast<Match>()
            .Select(m=>m.Value).Where(x=>{try{Engine.Parse(x);return true;}catch{return false;}}).Distinct().Take(501).ToArray();
    }
    public static string[] ClipboardLinks(string text) {
        if(String.IsNullOrEmpty(text) || text.Length>65536)return new string[0];
        return Regex.Matches(text,@"(?:https?|ftp)://[^\s""'<>]+",RegexOptions.IgnoreCase).Cast<Match>()
            .Select(m=>{try{return Engine.Parse(m.Value).AbsoluteUri;}catch(ArgumentException){return null;}})
            .Where(x=>x!=null).Distinct(StringComparer.Ordinal).Take(501).ToArray();
    }
}
public partial class Engine {
    public QueueRule Rule(string name){return Data.Queues.FirstOrDefault(q=>q.Name==name)??Data.Queues.First();}
    public CategoryRule Category(string name){return Data.Categories.FirstOrDefault(c=>c.Matches(name))??Data.Categories.Last();}
    public string Destination(string name,string folder){
        var rule=Category(name);
        if(!Data.AutoFolders || !String.Equals(folder,Data.Folder,StringComparison.OrdinalIgnoreCase))return folder;
        return String.IsNullOrWhiteSpace(rule.Folder)?Path.Combine(folder,rule.Name):rule.Folder;
    }
    public void Update(Action change) {lock(gate){change();Save();}}
    public void SetState(IEnumerable<Job> list,string state){
        lock(gate){
            foreach(var j in list.ToArray()){
                if(state=="Paused"){
                    if(j.Busy)j.Interrupt();
                    else if(j.State=="Scheduled"||j.State=="Queued")j.State="Paused";
                }else if(!j.Busy && (j.State=="Paused"||j.State=="Failed"||j.State=="Scheduled")){
                    j.Stop=false;j.Error=null;j.QueuedUtc=DateTime.UtcNow;j.State="Queued";
                }
            }
            Save();
        }
    }
    public void Edit(Job j,string link,string name,string group,int priority,int limit,string note,string digest) {
        lock(gate){
            if(j.Busy || j.State=="Completed")throw new IOException("Pause the transfer before editing.");
            var url=Parse(link).AbsoluteUri;
            if(limit<0 || limit>1000000)throw new ArgumentException("Invalid speed limit.");
            if(digest!="" && !Regex.IsMatch(digest,"^[0-9a-fA-F]{64}$"))throw new ArgumentException("Enter a 64-character SHA-256 value.");
            if(priority<0||priority>2||!Data.Queues.Any(q=>q.Name==group))throw new ArgumentException("Choose a valid queue and priority.");
            if(j.Hyperion && (url!=j.Url || (Directory.Exists(j.Temp) && !String.Equals(digest,j.Expected,StringComparison.OrdinalIgnoreCase))))
                throw new ArgumentException("Keep this Hyperion transfer intact. Use a separate copy for a different link or checksum.");
            if(j.SegmentedMedia){
                if(url!=j.Url)throw new ArgumentException("Add a new VOD download to change the authorized source.");
                name=Path.ChangeExtension(name,Path.GetExtension(j.Name));
            }
            string filename=Unique(j,Clean(name));
            if(j.Done>0){
                if(url!=j.Url && !String.Equals(j.Expected,digest,StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Keep the original checksum when checking a replacement.");
                j.PendingUrl=url==j.Url?null:url;
                j.Record(j.PendingUrl==null?"Original link selected":"Replacement saved for checking");
                if(j.PendingUrl!=null)j.State="Paused";
            }else if(j.Url!=url){
                j.PendingUrl=null;j.Url=url;j.RecoveryCopy=true;
                Array.Clear(j.Written,0,j.Written.Length);
                j.Validator=null;j.Source=null;j.Total=-1;j.Parts=0;j.Done=0;j.Speed=0;j.Peak=0;Array.Clear(j.Samples,0,j.Samples.Length);
                j.Error=null;if(j.State=="Failed")j.State="Paused";
            }
            if(j.Name!=filename || j.Group!=group || j.LimitKB!=limit)j.AppliedRule=null;
            j.Name=filename;j.Group=group;j.Priority=priority;j.LimitKB=limit;j.Note=note;j.Expected=digest;Save();
        }
    }
    void Proxy(WebRequest r){
        string proxy=Data.Proxy;
        if(!String.IsNullOrWhiteSpace(proxy))r.Proxy=new WebProxy(proxy);
    }
    // Anonymous, passive FTP. Without a strong version identifier restart from zero.
    void Ftp(Job j) {
        j.ClearPieces();Directory.CreateDirectory(j.Temp);
        j.Validator=null;j.Source=null;j.Parts=1;j.Total=-1;j.Done=0;Save();
        Retry(j,()=>{
            var req=(FtpWebRequest)WebRequest.Create(j.Url);
            req.Credentials=new NetworkCredential("anonymous","anonymous@example.invalid");
            req.Method=WebRequestMethods.Ftp.DownloadFile;req.UseBinary=true;req.UsePassive=true;
            req.Proxy=null;req.KeepAlive=false;req.Timeout=req.ReadWriteTimeout=Data.TimeoutSeconds*1000;
            lock(j.Requests){j.Check();j.Requests.Add(req);}
            try{
                using(var r=(FtpWebResponse)req.GetResponse())
                using(var fs=File.Create(j.Piece(0))){
                    j.Total=r.ContentLength;j.Done=0;Reserve(j,j.Total);
                    Copy(j,r.GetResponseStream(),fs,j.Total,true);j.Total=j.Done;
                }
            } finally{lock(j.Requests)j.Requests.Remove(req);}
        });
    }
    static void Scan(Job j,string staging){
        string program=Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432")??Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Windows Defender","MpCmdRun.exe");
        if(!File.Exists(program))throw new IOException("The system scanner is unavailable. File withheld.");
        string before=Tools.Digest(staging);
        j.Check();
        var start=new System.Diagnostics.ProcessStartInfo(program,"-Scan -ScanType 3 -File \""+staging+"\""){
            UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(program)
        };
        using(var scan=System.Diagnostics.Process.Start(start)){
            if(!scan.WaitForExit(300000))throw new IOException("Antivirus scan timed out. File withheld.");
            if(scan.ExitCode!=0 || !File.Exists(staging) || Tools.Digest(staging)!=before)
                throw new IOException("Scan failed or file changed. File withheld. Check your security settings.");
        }
    }
    void PerFile(Job j,int bytes){
        if(j.LimitKB<=0)return;
        long wait;
        lock(j.RateLock){
            double t=elapsed.Elapsed.TotalMilliseconds;
            j.NextWrite=Math.Max(t,j.NextWrite)+bytes*1000.0/(1024.0*j.LimitKB);
            wait=(long)j.NextWrite;
        }
        while(elapsed.ElapsedMilliseconds<wait){
            j.Check();Thread.Sleep((int)Math.Max(1,Math.Min(50,wait-elapsed.ElapsedMilliseconds)));
        }
    }
}
}
