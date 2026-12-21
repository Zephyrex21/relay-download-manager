using Relay.Core;
using System.Diagnostics;

if (args.Length != 5 || args[0] is not ("--loopback" or "--resume" or "--measure" or "--file" or "--global" or "--queue" or "--retry" or "--split" or "--measure-split" or "--fair")) return 2;
const int rate=2*1024*1024;
using var engine = new HttpTransfer(global:args[0] is "--global" or "--fair"?new RateBudget(rate):null);
using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(30));
var request = new TransferRequest(new Uri(args[1]),args[2],args[3],int.Parse(args[4]),args[0]=="--resume",
    args[0]=="--file"?rate:0,args[0]=="--queue"?new RateBudget(rate):null,args[0]=="--retry"?1:0,
    args[0] is "--split" or "--measure-split");
var watch = new WatchProgress(cancel);
try
{
    if (args[0]=="--fair")
    {
        var first=new ByteCounter();
        var second=new ByteCounter();
        var a=engine.DownloadAsync(request,first,cancel.Token);
        var b=engine.DownloadAsync(request with {Connections=1,Destination=request.Destination+".second"},
                                   second,cancel.Token);
        await Task.WhenAny(a,b);
        Console.WriteLine($"{first.Bytes},{second.Bytes}");
        await Task.WhenAll(a,b);
        return 0;
    }
    if (args[0] is "--queue" or "--global")
    {
        var other=request with {Destination=request.Destination+".second"};
        var tasks=new[]{engine.DownloadAsync(request,null,cancel.Token),
                        engine.DownloadAsync(other,null,cancel.Token)};
        await Task.WhenAll(tasks);
        return 0;
    }
    if (args[0] is "--measure" or "--measure-split")
    {
        using var process = Process.GetCurrentProcess();
        var before = process.TotalProcessorTime;
        long peak = process.WorkingSet64;
        int handles = process.HandleCount;
        var elapsed=Stopwatch.StartNew();
        var completed=engine.DownloadAsync(request,null,cancel.Token);
        while (!completed.IsCompleted)
        {
            process.Refresh();
            peak=Math.Max(peak,process.WorkingSet64);
            handles=Math.Max(handles,process.HandleCount);
            Thread.Sleep(5);
        }
        await completed;
        elapsed.Stop();
        long cpu=(long)(process.TotalProcessorTime-before).TotalMilliseconds;
        Console.WriteLine($"Completed,{elapsed.ElapsedMilliseconds},{cpu},{peak},{handles},{request.Connections}");
        return 0;
    }
    var result = await engine.DownloadAsync(request,watch,cancel.Token);
    Console.WriteLine($"{result.Length} {result.Sha256}");
    return 0;
}
catch (OperationCanceledException) { return 5; }
catch (Exception e) when (e is IOException or UnauthorizedAccessException or HttpRequestException or InvalidDataException)
{
    Console.Error.WriteLine(e.GetType().Name);
    return 4;
}

sealed class ByteCounter : IProgress<ProgressSnapshot>
{
    private long bytes;
    public long Bytes => Interlocked.Read(ref bytes);
    public void Report(ProgressSnapshot snapshot) => Interlocked.Exchange(ref bytes,snapshot.Bytes);
}

sealed class WatchProgress(CancellationTokenSource cancel) : IProgress<ProgressSnapshot>
{
    public void Report(ProgressSnapshot snapshot)
    {
        if (snapshot.Stage==TransferStage.Checkpointed && Environment.GetEnvironmentVariable("RELAY_LAB_PAUSE")=="1")
            cancel.Cancel();
        if (snapshot.Stage==TransferStage.Checkpointed && Environment.GetEnvironmentVariable("RELAY_LAB_HOLD")=="1")
        {
            Console.WriteLine("checkpoint");
            Console.Out.Flush();
            Thread.Sleep(TimeSpan.FromSeconds(15));
        }
        if (snapshot.Stage==TransferStage.Transferring && Environment.GetEnvironmentVariable("RELAY_LAB_CANCEL")=="1")
            cancel.Cancel();
    }
}
