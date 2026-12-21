using System;
using System.IO;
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
    public const string Origin="chrome-extension://nfafenilfiomajbmlliplijjjpknikmf/";
    const string Host="com.relaydownloads.hyperion";
    static readonly string Exe=Assembly.GetExecutingAssembly().Location;
    static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RelayHyperionDev");
    public static readonly string Extension=Path.Combine(Root,"Browser");
    static readonly string Manifest=Path.Combine(Root,"native-host.json");
    static readonly string[] Keys={@"Software\Google\Chrome\NativeMessagingHosts\"+Host,@"Software\Microsoft\Edge\NativeMessagingHosts\"+Host};
    public static bool Enabled {
        get { return File.Exists(Manifest) && Array.TrueForAll(Keys,k=>
            (string)Registry.GetValue(@"HKEY_CURRENT_USER\"+k,"",null)==Manifest); }
    }
    public static void Export(string folder) {
        Directory.CreateDirectory(folder);
        foreach(var name in new[]{"manifest.json","worker.js","popup.html","popup.js"}) {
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
        get {return "RelayHyperionDev-"+WindowsIdentity.GetCurrent().User.Value+"-"+Process.GetCurrentProcess().SessionId;}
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
    public static void Listen(string channel,Func<string,string,Job> accept){
        var acl=new PipeSecurity();
        acl.SetAccessRuleProtection(true,false);
        acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
        var worker=new Thread(()=>{
            while(true) {
                try {
                    using(var server=new NamedPipeServerStream(channel,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,acl)){
                        server.WaitForConnection();
                        using(var deadline=new Timer(_=>server.Dispose(),null,10000,Timeout.Infinite)){
                            string frame=Read(server);
                            if(frame.StartsWith("{")){
                                var serializer=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=4};
                                var message=serializer.Deserialize<System.Collections.Generic.Dictionary<string,string>>(frame);
                                bool handback=message.ContainsKey("action") && message["action"]=="pauseCapture";
                                var job=accept(handback?null:Engine.Parse(message["url"]).AbsoluteUri,message["requestId"]);
                                if(handback){
                                    var timeout=Stopwatch.StartNew();
                                    while(job.Busy && timeout.ElapsedMilliseconds<7000)Thread.Sleep(50);
                                    if(job.Busy || (job.State!="Paused" && job.State!="Failed"))throw new IOException("Transfer still active.");
                                }
                                Write(server,serializer.Serialize(new {ok=true,requestId=job.BrowserRequestId,
                                    name=job.Name,folder=Path.GetFileName(job.Folder.TrimEnd('\\')),state=job.State}));
                            }else{
                                accept(Engine.Parse(frame).AbsoluteUri,null);
                                server.WriteByte(1);server.Flush();
                            }
                        }
                    }
                }catch(Exception){Thread.Sleep(100);}
            }
        }){IsBackground=true};
        worker.Start();
    }
    public static void Start(Func<string,string,Job> accept) {
        if(Enabled)Listen(Channel,accept);
        else ListenAfterEnable=()=>Listen(Channel,accept);
    }
    public static Action ListenAfterEnable;
    public static bool Receive(Stream input,Stream output,string channel,bool launch){
        bool ok=false;
        string receipt=null;
        try {
            var request=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=4}.DeserializeObject(Read(input)) as System.Collections.Generic.Dictionary<string,object>;
            object action;
            request.TryGetValue("action",out action);
            if((string)action=="ping"){
                bool ready=!launch || Enabled;
                Write(output,new JavaScriptSerializer().Serialize(new {ok=ready,version=Release.Label,arch=Release.Architecture}));
                return ready;
            }
            bool handback=(string)action=="pauseCapture";
            string url=handback?"":(string)request["url"];
            string requestId=request.ContainsKey("requestId")?(string)request["requestId"]:null;
            if(requestId!=null && (requestId.Length==0 || requestId.Length>96))throw new InvalidDataException();
            if(url.Length>8192 || url.IndexOfAny(new[]{'\n','\r','\0'})>=0)throw new InvalidDataException();
            if(handback){
                if(requestId==null || !requestId.StartsWith("capture:",StringComparison.Ordinal))
                    throw new InvalidDataException();
            }else url=Engine.Parse(url).AbsoluteUri;
            if(launch) {
                if(!Enabled)throw new InvalidOperationException();
                Mutex running;
                if(Mutex.TryOpenExisting("Local\\Relay.Hyperion.Dev1",out running))running.Dispose();
                else Process.Start(new ProcessStartInfo(Exe,"--from-browser"){UseShellExecute=false});
            }
            using(var client=new NamedPipeClientStream(".",channel,PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification)){
                client.Connect(8000);
                using(var deadline=new Timer(_=>client.Dispose(),null,12000,Timeout.Infinite)){
                    if(requestId==null){
                        Write(client,url);
                        ok=client.ReadByte()==1;
                    }else{
                        var serializer=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=4};
                        Write(client,serializer.Serialize(new {url,requestId,action}));
                        receipt=Read(client);
                        var reply=serializer.Deserialize<System.Collections.Generic.Dictionary<string,object>>(receipt);
                        ok=(bool)reply["ok"] && (string)reply["requestId"]==requestId;
                    }
                }
            }
        } catch(Exception) {ok=false;}
        Write(output,ok?(receipt??"{\"ok\":true}"):"{\"ok\":false}");
        return ok;
    }
    public static int RunHost(){
        try {Receive(Console.OpenStandardInput(),Console.OpenStandardOutput(),Channel,true);return 0;}
        catch {return 1;}
    }
}
}
