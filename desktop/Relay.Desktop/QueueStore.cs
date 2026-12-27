using System.Text;
using System.Text.Json;
using Relay.Core;

namespace Relay.Desktop;

internal enum DownloadStatus { Queued, Downloading, Paused, Failed, Completed, Canceled }

internal sealed record Download(
    Guid Id, string Url, string Folder, string Name, string? ExpectedHash,
    DownloadStatus Status = DownloadStatus.Queued, string? Detail = null,
    long? VerifiedLength = null, string? VerifiedHash = null, long SavedBytes = 0, long TotalBytes = 0)
{
    public string Output => Path.Combine(Folder, Name);
    public string StageName => ".relay-" + Id.ToString("N");

    public static Download Create(string address, string folder, string filename, string hash)
    {
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var url) ||
            url.Scheme is not ("http" or "https") || url.UserInfo.Length != 0 || url.Host.Length == 0)
            throw new ArgumentException("Enter a direct HTTP or HTTPS link without credentials.");
        var name = filename.Trim();
        if (name.Length == 0)
        {
            var suggestion = Uri.UnescapeDataString(url.AbsolutePath.Split('/')[^1]);
            name = ValidName(suggestion) ? suggestion : "download";
        }
        if (!ValidName(name)) throw new ArgumentException("Choose a valid filename without slashes or a leading dot.");
        var expected = hash.Trim();
        if (expected.Length > 0 && (expected.Length != 64 || !expected.All(Uri.IsHexDigit)))
            throw new ArgumentException("Enter a 64-character SHA-256 checksum.");
        return new(Guid.NewGuid(), new UriBuilder(url) { Fragment = "" }.Uri.AbsoluteUri,
            MacStorage.CanonicalDirectory(folder), name, expected.Length == 0 ? null : expected.ToUpperInvariant());
    }

    public static bool ValidName(string name) => name.Length > 0 && name[0] != '.' &&
        Encoding.UTF8.GetByteCount(name) <= 240 && !name.Any(c => char.IsControl(c) || c is '/' or '\\' or ':');
}

internal sealed record QueueIndex(string Theme, Download[] Downloads);

internal sealed class QueueStore : IDisposable
{
    private readonly object gate = new();
    private readonly IDisposable lease;
    private readonly string path;
    private QueueIndex index;

    public QueueStore(string directory)
    {
        directory = MacStorage.CanonicalDirectory(directory);
        path = Path.Combine(directory, "queue.json");
        lease = MacStorage.Lease(Path.Combine(directory, "queue.lock"));
        try
        {
            if (!Path.Exists(path)) index = new("System", []);
            else
            {
                using var stream = MacStorage.OpenFile(path, FileMode.Open, FileAccess.Read);
                index = JsonSerializer.Deserialize<QueueIndex>(stream) ??
                    throw new InvalidDataException("Relay could not read its download history.");
                if (index.Downloads.Select(x => x.Id).Distinct().Count() != index.Downloads.Length ||
                    index.Downloads.Any(x => x.Id == Guid.Empty || !Download.ValidName(x.Name) || !Path.IsPathFullyQualified(x.Folder)))
                    throw new InvalidDataException("Relay found an invalid download history entry.");
            }
            if (index.Downloads.Any(x => x.Status is DownloadStatus.Queued or DownloadStatus.Downloading))
                Commit(index with { Downloads = index.Downloads.Select(x =>
                    x.Status is DownloadStatus.Queued or DownloadStatus.Downloading
                        ? x with { Status = DownloadStatus.Paused, Detail = "Resume to continue." } : x).ToArray() });
        }
        catch { lease.Dispose(); throw; }
    }

    public string Theme { get { lock (gate) return index.Theme; } }
    public Download[] Snapshot() { lock (gate) return index.Downloads; }

    public void Add(Download item) { lock (gate) Commit(index with { Downloads = [..index.Downloads, item] }); }

    public void Update(Guid id, Func<Download, Download> change)
    {
        lock (gate) Commit(index with { Downloads = index.Downloads.Select(x => x.Id == id ? change(x) : x).ToArray() });
    }

    public void SetTheme(string value) { lock (gate) Commit(index with { Theme = value }); }

    private void Commit(QueueIndex value)
    {
        var pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        bool created = false;
        try
        {
            using (var stream = MacStorage.OpenFile(pending, FileMode.CreateNew, FileAccess.Write))
            {
                created = true;
                JsonSerializer.Serialize(stream, value);
                stream.Flush(true);
            }
            File.Move(pending, path, overwrite: true);
            index = value;
        }
        finally { if (created && File.Exists(pending)) File.Delete(pending); }
    }

    public void Dispose() => lease.Dispose();
}
