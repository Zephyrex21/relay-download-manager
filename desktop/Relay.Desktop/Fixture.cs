using Relay.Core;

namespace Relay.Desktop;

internal static class Fixture
{
    internal static async Task<int> RunAsync(string[] args)
    {
        try
        {
            if (args is ["guard", var path])
            {
                using var file = MacStorage.OpenFile(path, FileMode.Open, FileAccess.Read);
                throw new Exception("A linked file was opened.");
            }
            if (args.Length is not (2 or 5)) return 2;
            string mode = args[0], root = args[1];
            using var store = new QueueStore(root);
            if (mode == "history")
            {
                if (store.Snapshot().Single().Status != DownloadStatus.Completed)
                    throw new Exception("Completed history was lost.");
                Console.WriteLine("PASS persistent completed history");
                return 0;
            }
            Download item;
            if (mode != "resume")
            {
                item = Download.Create(args[2], root, args[3], args[4]);
                store.Add(item);
            }
            else
            {
                item = store.Snapshot().Single();
                if (item.Status != DownloadStatus.Paused) throw new Exception("Interrupted queue did not recover as paused.");
            }
            var meter = new TransferMeter();
            store.Update(item.Id, x => x with { Status = DownloadStatus.Downloading });
            var task = DownloadTransfer.RunAsync(item, meter,
                (length, digest) => store.Update(item.Id, x => x with { VerifiedLength = length, VerifiedHash = digest }),
                CancellationToken.None, rate: mode == "interrupt" ? 2 * 1048576 : 0);
            if (mode == "interrupt")
            {
                while (Interlocked.Read(ref meter.Saved) == 0 && !task.IsCompleted) await Task.Delay(30);
                if (task.IsCompleted || meter.Saved <= 0) throw new Exception("The interrupted fixture could not save a checkpoint.");
                Console.WriteLine("CHECKPOINT");
                Console.Out.Flush();
                await Task.Delay(Timeout.InfiniteTimeSpan);
            }
            var result = await task;
            if (mode == "resume" && meter.Reused <= 0) throw new Exception("Saved blocks were not reused.");
            store.Update(item.Id, x => x with { Status = DownloadStatus.Completed, SavedBytes = result.Length, TotalBytes = result.Length });
            Console.WriteLine($"PASS {mode} {result.Sha256} reused {meter.Reused}");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
