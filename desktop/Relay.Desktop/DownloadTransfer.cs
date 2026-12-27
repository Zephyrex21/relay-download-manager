using System.Security.Cryptography;
using Relay.Core;

namespace Relay.Desktop;

internal sealed class TransferMeter
{
    public long Received, Total, Saved, Reused;
}

internal static class DownloadTransfer
{
    public static async Task<VerifiedFile> RunAsync(Download item, TransferMeter meter,
        Action<long, string> verifyBeforePublish, CancellationToken token, int connections = 4,
        long rate = 0)
    {
        if (MacStorage.CanonicalDirectory(item.Folder) != item.Folder)
            throw new IOException("The download folder changed. Reconnect the original location.");
        token.ThrowIfCancellationRequested();
        var stage = MacStorage.PrivateDirectory(item.Folder, item.StageName);
        var payload = Path.Combine(stage, "payload");
        if (Path.Exists(item.Output))
        {
            if (!Path.Exists(payload) && item.VerifiedLength != null && item.VerifiedHash != null)
            {
                var recovered = await VerifyAsync(item.Output, item, token);
                TryClear(stage);
                return recovered;
            }
            throw new IOException("A file already exists with this name. Move it or choose a different name.");
        }

        VerifiedFile result;
        if (Path.Exists(payload)) result = await VerifyAsync(payload, item, token);
        else
        {
            var desktop = new DesktopTransfer(
                (length, _, _) => Interlocked.Exchange(ref meter.Total, length),
                chunk => Interlocked.Add(ref meter.Received, chunk),
                (prefix, _) => {
                    Interlocked.Exchange(ref meter.Reused, prefix);
                    Interlocked.Exchange(ref meter.Received, prefix);
                    Interlocked.Exchange(ref meter.Saved, prefix);
                },
                "Relay/9.2", "", 15, _ => { }, verifyBeforePublish);
            var progress = new CheckpointMeter(meter);
            using var transfer = new HttpTransfer(desktop: desktop, allowMacDirectHttp: true);
            result = await transfer.DownloadAsync(new TransferRequest(new Uri(item.Url), payload,
                item.ExpectedHash, connections, Resume: true, FileBytesPerSecond: rate, Retries: 2), progress, token);
        }
        token.ThrowIfCancellationRequested();
        MacStorage.Quarantine(payload);
        token.ThrowIfCancellationRequested();
        MacStorage.MoveNew(payload, item.Output);
        TryClear(stage);
        return result;
    }

    private static async Task<VerifiedFile> VerifyAsync(string path, Download item, CancellationToken token)
    {
        if (item.VerifiedLength is not long length || item.VerifiedHash is not string digest)
            throw new InvalidDataException("Relay cannot verify this staged file.");
        using var stream = MacStorage.OpenFile(path, FileMode.Open, FileAccess.Read);
        if (stream.Length != length ||
            !string.Equals(Convert.ToHexString(await SHA256.HashDataAsync(stream, token)), digest, StringComparison.Ordinal))
            throw new InvalidDataException("Saved output no longer matches its recorded SHA-256.");
        return new(length, digest);
    }

    public static void Discard(Download item)
    {
        var path = Path.Combine(item.Folder, item.StageName);
        if (!Path.Exists(path)) return;
        if (MacStorage.CanonicalDirectory(item.Folder) != item.Folder)
            throw new IOException("The download folder changed. Reconnect the original location.");
        Clear(MacStorage.PrivateDirectory(item.Folder, item.StageName));
    }

    private static void Clear(string stage)
    {
        foreach (var name in new[] { "payload", "payload.partial", "payload.partial.json", "payload.partial.lock" })
            File.Delete(Path.Combine(stage, name));
        // Interrupted atomic journal commits can leave sibling temporary files.
        foreach (var path in Directory.EnumerateFiles(stage, "payload.partial.json.*.new"))
            File.Delete(path);
        Directory.Delete(stage);
    }

    private static void TryClear(string stage)
    {
        try { Clear(stage); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private sealed class CheckpointMeter(TransferMeter meter) : IProgress<ProgressSnapshot>
    {
        public void Report(ProgressSnapshot snapshot)
        {
            if (snapshot.Stage == TransferStage.Checkpointed)
                Interlocked.Exchange(ref meter.Saved, snapshot.Bytes);
        }
    }
}
