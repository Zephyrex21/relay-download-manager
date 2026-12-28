// Test-only native host. Load the packaged bridge with an isolated library,
// without registering the production host, touching preferences or starting downloads.
using System;
using System.IO;
using System.Reflection;
using Relay;
class NativeHost {
    static int Main(){
        var bridge=typeof(Engine).Assembly.GetType("Relay.BrowserBridge",true);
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
