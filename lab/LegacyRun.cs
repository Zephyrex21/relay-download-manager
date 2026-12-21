using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Relay;

internal static class LegacyRun {
    static int Main(string[] args) {
        var engine = new Engine(args[0]);
        engine.Data.Parallel = 1;
        engine.Data.Adaptive = false;
        engine.Data.Connections = int.Parse(args[2]);
        engine.Data.Retries = 0;
        var job = engine.Add(args[1], args[0], "fixture.bin");
        job.Expected = args[3];
        using (var process = Process.GetCurrentProcess()) {
            var before = process.TotalProcessorTime;
            long peak = process.WorkingSet64;
            int handles = process.HandleCount;
            var elapsed = Stopwatch.StartNew();
            engine.Pump();
            while (job.Busy) {
                if (elapsed.Elapsed.TotalSeconds > 90) throw new TimeoutException();
                process.Refresh();
                peak = Math.Max(peak, process.WorkingSet64);
                handles = Math.Max(handles, process.HandleCount);
                Thread.Sleep(5);
            }
            elapsed.Stop();
            long cpu = (long)(process.TotalProcessorTime - before).TotalMilliseconds;
            Console.WriteLine("{0},{1},{2},{3},{4},{5}", job.State, elapsed.ElapsedMilliseconds,
                              cpu, peak, handles, job.Parts);
            return job.State == "Completed" && job.Workers == 0 && job.Error == null ? 0 : 1;
        }
    }
}
