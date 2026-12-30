// Test-only native host. Load the packaged bridge with an isolated library,
// without registering the production host, touching preferences or starting downloads.
using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Reflection;
using Microsoft.Win32;
using Relay;
class NativeHost {
    static int Main(string[] args){
        var bridge=typeof(Engine).Assembly.GetType("Relay.BrowserBridge",true);
        if(args.Length==1 && (args[0]=="--arm64-registration" || args[0]=="--desktop-startup")){
            bool startup=args[0]=="--desktop-startup";
            var name=(string)bridge.GetField("Host",BindingFlags.NonPublic|BindingFlags.Static).GetRawConstantValue();
            string manifest=(string)bridge.GetField("Manifest",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
            string profile=Path.GetDirectoryName(manifest);
            if(startup && Directory.Exists(profile))
                throw new InvalidOperationException("Desktop startup requires a disposable clean profile.");
            var keys=new[]{@"Google\Chrome",@"Microsoft\Edge",@"BraveSoftware\Brave-Browser"};
            foreach(string browser in keys)
                using(var key=Registry.CurrentUser.OpenSubKey(@"Software\"+browser+@"\NativeMessagingHosts\"+name))
                    if(key!=null)throw new InvalidOperationException("ARM64 registration fixture requires a clean profile.");
            try{
                bridge.GetMethod("Enable").Invoke(null,null);
                if(!(bool)bridge.GetProperty("Enabled").GetValue(null,null))throw new InvalidOperationException("ARM64 host registration failed.");
                string extension=(string)bridge.GetField("Extension").GetValue(null);
                foreach(string script in new[]{"worker.js","popup.js"})
                    if(!File.ReadAllText(Path.Combine(extension,script)).Contains(name))
                        throw new InvalidDataException("Bundled Companion targets the wrong native host.");
                if(startup)StartDesktop(bridge);
            }finally{
                bridge.GetMethod("Disable").Invoke(null,null);
                if(startup && Directory.Exists(profile))
                    Directory.Move(profile,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"startup-profile"));
            }
            if((bool)bridge.GetProperty("Enabled").GetValue(null,null))throw new InvalidOperationException("ARM64 host was not disconnected.");
            Console.WriteLine("PASS isolated native registration, bundled extension and disconnect");
            return 0;
        }
        var channel="relay-fixture-"+Guid.NewGuid().ToString("N");
        var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Inbox");
        var engine=new Engine(folder);
        engine.Data.Folder=folder;
        // Each browser message creates a new fixture process. Keep queued
        // transfers queued between those launches until handback pauses them.
        engine.Data.ResumeOnOpen=true;
        Func<string,string,bool,string,long,Job> accept=(url,id,automatic,name,length)=>url==null?engine.PauseBrowserCapture(id):engine.AcceptBrowserLink(url,id,automatic,name,length);
        bridge.GetMethod("Listen").Invoke(null,new object[]{channel,accept,new Action(()=>{}),new Func<string,bool>(engine.BrowserCaptureCompleted), new Func<string,string,object>(engine.BrowserQueue)});
        bridge.GetMethod("Receive").Invoke(null,new object[]{Console.OpenStandardInput(),Console.OpenStandardOutput(),channel,false});
        return 0;
    }
    static void StartDesktop(Type bridge){
        string exe=typeof(Engine).Assembly.Location;
        using(var desktop=Process.Start(new ProcessStartInfo(exe,"--from-browser"){UseShellExecute=false})){
            try{
                var clock=Stopwatch.StartNew();
                while(desktop.MainWindowHandle==IntPtr.Zero && !desktop.HasExited && clock.ElapsedMilliseconds<18000){
                    Thread.Sleep(100);
                    desktop.Refresh();
                }
                if(desktop.HasExited || desktop.MainWindowHandle==IntPtr.Zero)
                    throw new InvalidOperationException("Desktop window did not open.");
                byte[] frame=Encoding.UTF8.GetBytes(@"{""action"":""open""}");
                using(var input=new MemoryStream())
                using(var output=new MemoryStream()){
                    var writer=new BinaryWriter(input);
                    writer.Write(frame.Length);writer.Write(frame);input.Position=0;
                    var channel=(string)bridge.GetProperty("Channel",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null,null);
                    if(!(bool)bridge.GetMethod("Receive").Invoke(null,new object[]{input,output,channel,true}))
                        throw new InvalidOperationException("The running desktop did not answer the real native pipe.");
                }
                if(!desktop.CloseMainWindow() || !desktop.WaitForExit(10000) || desktop.ExitCode!=0)
                    throw new InvalidOperationException("The desktop did not exit cleanly.");
                Console.WriteLine("PASS desktop startup, real pipe activation and clean exit");
            }finally{if(!desktop.HasExited){desktop.Kill();desktop.WaitForExit(5000);}}
        }
    }

}
