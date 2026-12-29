using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.IO.Pipes;
using System.Reflection;
using System.Threading;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Relay {
internal static class BrowserBridge {
    public const string Origin="chrome-extension://bogfcpefoildadpbcnnlhdjikjngejan/";
    const string Host=Release.Host;
    static readonly string Exe=Assembly.GetExecutingAssembly().Location;
    static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Release.Profile);
    public static readonly string Extension=Path.Combine(Root,"Browser");
    static readonly string Manifest=Path.Combine(Root,"native-host.json");
    static readonly string[] Keys={@"Software\Google\Chrome\NativeMessagingHosts\"+Host,@"Software\Microsoft\Edge\NativeMessagingHosts\"+Host,@"Software\BraveSoftware\Brave-Browser\NativeMessagingHosts\"+Host};
    static bool Registered(string manifest){
        return File.Exists(manifest) && Array.TrueForAll(Keys,k=>
            (string)Registry.GetValue(@"HKEY_CURRENT_USER\"+k,"",null)==manifest);
    }
    public static bool Enabled { get {return Registered(Manifest);} }
    public static void Export(string folder) {
        Directory.CreateDirectory(folder);
        foreach(var name in new[]{"manifest.json","worker.js","popup.html","popup.js","policy.js","resolver.js","media.js","icon.png","icon-16.png","icon-32.png","icon-128.png"}) {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Browser."+name))
            using(var f=File.Create(Path.Combine(folder,name)))stream.CopyTo(f);
        }
    }
    public static void Enable(){
        Export(Extension);
        var config=new {name=Host,description="Relay Download Manager",path=Exe,type="stdio",allowed_origins=new[]{Origin}};
        File.WriteAllText(Manifest,new JavaScriptSerializer().Serialize(config),new UTF8Encoding(false));
        foreach(string key in Keys)using(var k=Registry.CurrentUser.CreateSubKey(key))k.SetValue("",Manifest);
    }
    public static void Disable(){
        foreach(string key in Keys) {
            if((string)Registry.GetValue(@"HKEY_CURRENT_USER\"+key,"",null)==Manifest)
                Registry.CurrentUser.DeleteSubKey(key,false);
        }
    }
    static string Channel {
        get {return Release.Profile+"-"+WindowsIdentity.GetCurrent().User.Value+"-"+Process.GetCurrentProcess().SessionId;}
    }
    static string Read(Stream input) {
        var reader=new BinaryReader(input);
        int n=reader.ReadInt32();
        if(n<1 || n>65536)throw new InvalidDataException();
        var bytes=reader.ReadBytes(n);
        if(bytes.Length!=n)throw new EndOfStreamException();
        return new UTF8Encoding(false,true).GetString(bytes);
    }
    static void Write(Stream output,string s){
        var bytes=Encoding.UTF8.GetBytes(s);
        var writer=new BinaryWriter(output);
        writer.Write(bytes.Length);writer.Write(bytes);writer.Flush();
    }
    sealed class Request {
        public string Action,Url,Id,Name;
        public long Length=-1;
        static readonly Dictionary<string,string> QueryRules=new Dictionary<string,string>(StringComparer.Ordinal){
            {"id",@"\d{1,12}"},{"download","(?i:1|true|yes)"},{"raw","(?i:1|true)"},{"attachment","(?i:1|true)"},
            {"format","(?i:pdf|zip|png|jpe?g|webp|mp4|webm|mp3|wav|csv)"},{"width",@"\d{1,5}"},{"height",@"\d{1,5}"},
            {"v",@"\d{1,12}"},{"version",@"\d{1,5}(\.\d{1,5}){0,3}"}
        };
        static bool CaptureQueryAllowed(Uri url){
            if(url.Query.Length==0)return true;
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(string pair in url.Query.Substring(1).Split('&')){
                int at=pair.IndexOf('=');
                if(at<=0)return false;
                string key=Uri.UnescapeDataString(pair.Substring(0,at)),value=Uri.UnescapeDataString(pair.Substring(at+1)),rule;
                if(value.Length>32 || !seen.Add(key) || !QueryRules.TryGetValue(key,out rule) ||
                    !Regex.IsMatch(value,@"\A(?:"+rule.Replace(@"\d","[0-9]")+@")\z",RegexOptions.CultureInvariant))return false;
            }
            return true;
        }
        bool CaptureId {get { return Id!=null && Id.Length>8 && Id.StartsWith("capture:",StringComparison.Ordinal); }}
        public static Request Parse(JavaScriptSerializer serializer,string frame){
            var fields=serializer.DeserializeObject(frame) as Dictionary<string,object>;
            if(fields==null)throw new InvalidDataException();
            foreach(var field in fields)
                if(!(field.Value is string) || (field.Key!="action" && field.Key!="url" && field.Key!="requestId" && field.Key!="name" && field.Key!="size" && field.Key!="protocol"))
                    throw new InvalidDataException();
            object protocol;
            if(fields.TryGetValue("protocol",out protocol) && (string)protocol!="2")throw new InvalidDataException();
            object action,url,id;
            fields.TryGetValue("action",out action);
            fields.TryGetValue("url",out url);
            fields.TryGetValue("requestId",out id);
            var request=new Request{Action=(string)action??"send",Url=(string)url,Id=(string)id};
            if(request.Action!="capture" && request.Action!="media" && request.Action!="stream" && (fields.ContainsKey("name") || fields.ContainsKey("size")))throw new InvalidDataException();
            object name,size;
            if(fields.TryGetValue("name",out name)){
                request.Name=(string)name;
                if(request.Name.Length>255 || request.Name.Length==0 || request.Name=="." || request.Name==".." ||
                    request.Name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new InvalidDataException();
            }
            if(fields.TryGetValue("size",out size) && !Int64.TryParse((string)size,
                System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out request.Length))
                throw new InvalidDataException();
            if(request.Id!=null && !Regex.IsMatch(request.Id,@"\A[A-Za-z0-9:._-]{1,96}\z"))throw new InvalidDataException();
            bool stream=request.Action=="stream";
            bool streamId=Engine.IsSegmentedMediaId(request.Id);
            if(stream && (!streamId || size!=null) ||
                streamId && !stream && request.Action!="checkCapture" && request.Action!="pauseCapture" && !request.Action.StartsWith("queue",StringComparison.Ordinal))
                throw new InvalidDataException();
            switch(request.Action){
                case "ping": case "open":
                    if(url!=null || id!=null)throw new InvalidDataException();
                    break;
                case "queueStatus": case "queuePause": case "queueResume": case "queueCancel":
                    if(url!=null || id==null)throw new InvalidDataException();
                    break;
                case "pauseCapture": case "checkCapture":
                    if(url!=null || !request.CaptureId)throw new InvalidDataException();
                    break;
                case "stream": case "media": case "capture": case "send":
                    if(request.Action!="send" && !request.CaptureId)throw new InvalidDataException();
                    if(request.Url==null || request.Url.Length>8192 || request.Url.IndexOfAny(new[]{'\r','\n','\0'})>=0)
                        throw new InvalidDataException();
                    var link=Engine.Parse(request.Url);
                    if(link.Scheme!="http" && link.Scheme!="https")throw new InvalidDataException();
                    if(request.Action!="send" && !CaptureQueryAllowed(link))throw new InvalidDataException();
                    if(stream && !Engine.IsSegmentedMediaSource(link))throw new InvalidDataException();
                    request.Url=link.AbsoluteUri;
                    break;
                default: throw new InvalidDataException();
            }
            return request;
        }
        public string Frame(JavaScriptSerializer serializer){
            var fields=new Dictionary<string,string>{{"action",Action},{"protocol","2"}};
            if(Url!=null)fields.Add("url",Url);
            if(Id!=null)fields.Add("requestId",Id);
            if(Name!=null)fields.Add("name",Name);
            if(Length>=0)fields.Add("size",Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return serializer.Serialize(fields);
        }
    }
    static JavaScriptSerializer Serializer(){
        return new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=4};
    }
    public static void Listen(string channel,Func<string,string,bool,string,long,Job> accept,Action open,Func<string,bool> completed,Func<string,string,object> queue){
        var acl=new PipeSecurity();
        acl.SetAccessRuleProtection(true,false);
        acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
        var worker=new Thread(()=>{
            var serializer=Serializer();
            while(true) {
                try {
                    using(var server=new NamedPipeServerStream(channel,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,acl)){
                        server.WaitForConnection();
                        using(var deadline=new Timer(_=>server.Dispose(),null,10000,Timeout.Infinite)){
                            var request=Request.Parse(serializer,Read(server));
                            if(request.Action=="open"){
                                if(open==null)throw new InvalidOperationException();
                                open();Write(server,"{\"ok\":true}");continue;
                            }
                            if(request.Action=="ping")throw new InvalidDataException();
                            if(request.Action.StartsWith("queue",StringComparison.Ordinal)){
                                Write(server,serializer.Serialize(queue(request.Action,request.Id)));
                                continue;
                            }
                            if(request.Action=="checkCapture"){
                                Write(server,serializer.Serialize(new {ok=true,requestId=request.Id,completed=completed(request.Id)}));
                                continue;
                            }
                            Job job;
                            try {
                                job=accept(request.Url,request.Id,request.Action=="capture" || request.Action=="media" || request.Action=="stream",request.Name,request.Length);
                            }catch(Engine.BrowserHandoffConflict){
                                Write(server,serializer.Serialize(new {ok=false,code="conflict",requestId=request.Id}));continue;
                            }
                            if(job==null){
                                Write(server,serializer.Serialize(new {ok=false,code=request.Action=="pauseCapture"?"missing":"duplicate",requestId=request.Id}));continue;
                            }
                            if(request.Action=="pauseCapture"){
                                var timeout=Stopwatch.StartNew();
                                while(job.Busy && timeout.ElapsedMilliseconds<7000)Thread.Sleep(50);
                                if(job.Busy || (job.State!="Paused" && job.State!="Failed"))throw new IOException("Transfer still active.");
                            }
                            Write(server,serializer.Serialize(new {ok=true,requestId=job.BrowserRequestId,
                                name=job.Name,folder=Path.GetFileName(job.Folder.TrimEnd('\\')),state=job.State,
                                engine=job.SegmentedMedia?"Media VOD":job.Hyperion?"Hyperion":"Standard"}));
                        }
                    }
                }catch(Exception){Thread.Sleep(100);}
            }
        }){IsBackground=true};
        worker.Start();
    }
    public static void Start(Func<string,string,bool,string,long,Job> accept,Action open,Func<string,bool> completed,Func<string,string,object> queue) {
        if(Enabled)Listen(Channel,accept,open,completed,queue);
        else ListenAfterEnable=()=>Listen(Channel,accept,open,completed,queue);
    }
    public static Action ListenAfterEnable;
    static bool Running(){
        Mutex mutex;
        if(!Mutex.TryOpenExisting(Release.MutexName,out mutex))return false;
        mutex.Dispose();
        return true;
    }
    public static bool Receive(Stream input,Stream output,string channel,bool launch){
        var serializer=Serializer();
        bool sent=false;
        string code="invalid";
        try {
            var request=Request.Parse(serializer,Read(input));
            code="unavailable";
            bool ready=!launch || Enabled;
            bool running=ready && (!launch || Running());
            if(request.Action=="ping"){
                Write(output,serializer.Serialize(new {ok=ready,running,protocol=2,queue=true,mediaProcessing=Engine.MediaProcessingAvailable,version=Release.Label,arch=Release.Architecture}));
                return ready;
            }
            if(!ready)throw new InvalidOperationException();
            if(!running){
                if(request.Action!="send" && request.Action!="media" && request.Action!="stream" && request.Action!="open")throw new InvalidOperationException();
                Process.Start(new ProcessStartInfo(Exe,"--from-browser"){UseShellExecute=false});
            }
            using(var client=new NamedPipeClientStream(".",channel,PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification)){
                client.Connect(request.Action=="capture"?1500:8000);
                using(var deadline=new Timer(_=>client.Dispose(),null,12000,Timeout.Infinite)){
                    sent=true;
                    Write(client,request.Frame(serializer));
                    string receipt=Read(client);
                    var reply=serializer.Deserialize<Dictionary<string,object>>(receipt);
                    bool ok=(bool)reply["ok"];
                    if(request.Id!=null && (string)reply["requestId"]!=request.Id)
                        throw new InvalidDataException();
                    if(!ok && (string)reply["code"]!="duplicate" && (string)reply["code"]!="missing" && (string)reply["code"]!="blocked" && (string)reply["code"]!="conflict")throw new InvalidDataException();
                    Write(output,receipt);
                    return ok;
                }
            }
        } catch(Exception) {
            Write(output,serializer.Serialize(new {ok=false,code=sent?"unconfirmed":code}));
            return false;
        }
    }
    public static int RunHost(){
        try {Receive(Console.OpenStandardInput(),Console.OpenStandardOutput(),Channel,true);return 0;}
        catch {return 1;}
    }
}
}
