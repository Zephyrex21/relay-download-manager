using System;
using System.IO;
using Relay;
using System.Threading;
class PublicLink {
    static int Main(string[] args){
        var engine=new Engine(args[0]);
        engine.Data.Retries=0;
        var j=engine.Add(args[2],args[0]);
        var meta=engine.Inspect(j.Url);
        Console.WriteLine("Size "+meta.Item1+" resumable "+meta.Item2);
        if(meta.Item1>=0 && meta.Item1!=new FileInfo(args[1]).Length)return 3;
        engine.Pump();
        while(j.Busy)Thread.Sleep(30);
        Console.WriteLine(j.State+" "+j.Error+" bytes="+j.Done);
        if(j.State!="Completed")return 1;
        return Tools.Digest(j.Output)==Tools.Digest(args[1])?0:2;
    }
}
