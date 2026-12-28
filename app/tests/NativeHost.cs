// Test-only native host. Load the packaged bridge with an isolated library,
// without registering the production host, touching preferences or starting downloads.
using System;
using System.IO;
using System.Reflection;
using Microsoft.Win32;
using Relay;
class NativeHost {
    static int Main(string[] args){
        var bridge=typeof(Engine).Assembly.GetType("Relay.BrowserBridge",true);
        if(args.Length==1 && args[0]=="--arm64-registration"){
            var keys=new[]{@"Google\Chrome",@"Microsoft\Edge",@"BraveSoftware\Brave-Browser"};
            foreach(string browser in keys)
                using(var key=Registry.CurrentUser.OpenSubKey(@"Software\"+browser+@"\NativeMessagingHosts\com.relaydownloads.companion92arm"))
                    if(key!=null)throw new InvalidOperationException("ARM64 preview registration fixture requires a clean profile.");
            try{
                bridge.GetMethod("Enable").Invoke(null,null);
                if(!(bool)bridge.GetProperty("Enabled").GetValue(null,null))throw new InvalidOperationException("Preview host registration failed.");
                string extension=(string)bridge.GetField("Extension").GetValue(null);
                if(!File.ReadAllText(Path.Combine(extension,"worker.js")).Contains("com.relaydownloads.companion92arm"))
                    throw new InvalidDataException("Bundled Companion targets the wrong native host.");
            }finally{
                bridge.GetMethod("Disable").Invoke(null,null);
            }
            if((bool)bridge.GetProperty("Enabled").GetValue(null,null))throw new InvalidOperationException("Preview host was not disconnected.");
            Console.WriteLine("PASS isolated ARM64 preview registration, bundled extension and disconnect");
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
}
