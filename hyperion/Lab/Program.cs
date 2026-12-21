using Relay.Core;

if (args.Length != 5 || args[0] != "--loopback") return 2;
using var engine = new HttpTransfer();
using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(30));
var request = new TransferRequest(new Uri(args[1]),args[2],args[3],int.Parse(args[4]));
var watch = new WatchProgress(cancel);
try
{
    var result = await engine.DownloadAsync(request,watch,cancel.Token);
    Console.WriteLine($"{result.Length} {result.Sha256}");
    return 0;
}
catch (OperationCanceledException) { return 5; }
catch (Exception e) when (e is IOException or HttpRequestException or InvalidDataException)
{
    Console.Error.WriteLine(e.GetType().Name);
    return 4;
}

sealed class WatchProgress(CancellationTokenSource cancel) : IProgress<ProgressSnapshot>
{
    public void Report(ProgressSnapshot snapshot)
    {
        if (snapshot.Stage==TransferStage.Transferring && Environment.GetEnvironmentVariable("RELAY_LAB_CANCEL")=="1")
            cancel.Cancel();
    }
}
