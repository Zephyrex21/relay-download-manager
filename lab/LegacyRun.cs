using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Relay;

internal static class LegacyRun {
    static int Main(string[] args) {
        var engine = new Engine(args[0]);
        if(args[1]=="--queue-admission" || args[1]=="--queue-saturated"){
            bool saturated=args[1]=="--queue-saturated";
            engine.Data.Parallel=saturated?1:2;
            engine.Data.PerHost=1;
            var active=new Job{Url="https://fixture.invalid/active",Busy=true,State="Downloading"};
            engine.Data.Items.Add(active);
            for(int i=0;i<(saturated?20000:1500);i++)engine.Data.Items.Insert(0,new Job{Url="https://fixture.invalid/"+i});
            engine.Pump();
            var clock=Stopwatch.StartNew();
            for(int i=0;i<(saturated?800:20);i++)engine.Pump();
            clock.Stop();
            if(!engine.Data.Items.TrueForAll(j=>j==active?j.Busy:!j.Busy))return 1;
            Console.WriteLine(clock.Elapsed.TotalMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return 0;
        }
        engine.Data.Parallel = 1;
        engine.Data.Adaptive = Environment.GetEnvironmentVariable("RELAY_BENCH_ADAPTIVE")=="1";
        int limit;
        if(Int32.TryParse(Environment.GetEnvironmentVariable("RELAY_BENCH_LIMIT_KB"),out limit))
            engine.Data.LimitKB=limit;
        engine.Data.Connections = int.Parse(args[2]);
        engine.Data.Retries = 0;
        var job = engine.Add(args[1], args[0], "fixture.bin");
        job.Expected = args[3];
        using (var process = Process.GetCurrentProcess()) {
            var before = process.TotalProcessorTime;
            long peak = process.WorkingSet64;
            int handles = process.HandleCount;
            int workers = job.Workers;
            var elapsed = Stopwatch.StartNew();
            engine.Pump();
            while (job.Busy) {
                if (elapsed.Elapsed.TotalSeconds > 90) throw new TimeoutException();
                process.Refresh();
                peak = Math.Max(peak, process.WorkingSet64);
                handles = Math.Max(handles, process.HandleCount);
                workers = Math.Max(workers, job.Workers);
                Thread.Sleep(5);
            }
            elapsed.Stop();
            long cpu = (long)(process.TotalProcessorTime - before).TotalMilliseconds;
            Console.Write("{0},{1},{2},{3},{4},{5}", job.State, elapsed.ElapsedMilliseconds,
                          cpu, peak, handles, job.Parts);
            if(engine.Data.LimitKB>0)Console.Write(","+workers);
            Console.WriteLine();
            return job.State == "Completed" && job.Workers == 0 && job.Error == null ? 0 : 1;
        }
    }
}
