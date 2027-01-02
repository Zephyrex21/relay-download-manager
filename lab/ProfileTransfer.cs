using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Relay;
class ProfileTransfer {
    static int Main(string[] a) {
        Console.ReadLine();
        var engine=new Engine(a[0]);
        engine.Data.Connections=4;
        engine.Data.Retries=0;
        engine.Data.Adaptive=true;
        var job=a[3]=="Standard"?engine.Add(a[1],a[0],"output.bin"):
            engine.AddHyperion(new[]{Engine.Parse(a[1])},a[0],"output.bin",null,"Main",false,false).Single();
        job.Expected=a[2];
        var time=Stopwatch.StartNew();
        engine.Pump();
        while(job.Busy && time.Elapsed.TotalSeconds<80)Thread.Sleep(5);
        Console.WriteLine("{0},{1},{2}",job.State,time.Elapsed.TotalSeconds,job.Output);
        engine.Shutdown();
        return job.State=="Completed" && job.Workers==0 && job.ReservedBytes==0?0:1;
    }
}
