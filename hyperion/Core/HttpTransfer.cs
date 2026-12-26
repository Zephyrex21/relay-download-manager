using System.Buffers;
using System.Net;
using System.Security.Cryptography;

namespace Relay.Core;

// The lab stays loopback-only. Desktop mode also accepts direct HTTPS.
public sealed partial class HttpTransfer : ITransferEngine, IDisposable
{
    private readonly HttpClient client;
    private readonly TimeSpan idleTimeout;
    private readonly RateBudget? global;
    public HttpTransfer(TimeSpan? idleTimeout = null, RateBudget? global = null, DesktopTransfer? desktop = null)
    {
        this.desktop = desktop;
        this.global = global;
        this.idleTimeout = idleTimeout ?? TimeSpan.FromSeconds(15);
        client = new HttpClient(new SocketsHttpHandler {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.None,
            UseCookies = false,
            UseProxy = desktop!=null,
            Proxy = string.IsNullOrWhiteSpace(desktop?.Proxy) ? null : new WebProxy(desktop.Proxy),
            MaxConnectionsPerServer = 8,
            ConnectTimeout = TimeSpan.FromSeconds(desktop?.HeaderTimeout??5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        }) { Timeout = TimeSpan.FromSeconds(desktop?.HeaderTimeout??15) };
        if (desktop!=null) client.DefaultRequestHeaders.UserAgent.ParseAdd(desktop.UserAgent);
        client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("identity");
    }

    private async ValueTask<int> ReadWithIdleTimeout(Stream stream, Memory<byte> buffer, CancellationTokenSource idle)
    {
        var read = stream.ReadAsync(buffer, idle.Token);
        if (read.IsCompletedSuccessfully) return read.Result;
        idle.CancelAfter(idleTimeout);
        try { return await read; }
        finally { idle.CancelAfter(Timeout.InfiniteTimeSpan); }
    }

    public void Dispose() => client.Dispose();

    public async Task<VerifiedFile> DownloadAsync(TransferRequest job,
        IProgress<ProgressSnapshot>? progress, CancellationToken cancellation)
    {
        if (!job.Source.IsAbsoluteUri || job.Source.Scheme is not ("http" or "https") ||
            job.Source.UserInfo.Length != 0 || (!job.Source.IsLoopback && (desktop==null || job.Source.Scheme!="https")))
            throw new ArgumentException("Expected a loopback fixture or an opted-in direct HTTPS link.");
        if (job.Connections is < 1 or > 8) throw new ArgumentOutOfRangeException(nameof(job));
        if (job.Split && (job.Resume || job.Connections<2))
            throw new ArgumentException("Splitting requires multiple workers and fresh staging.");
        if (job.FileBytesPerSecond<0 || job.Retries is < 0 or > 4)
            throw new ArgumentOutOfRangeException(nameof(job));
        var budgets = new RateBudget.Flow(new[]{job.FileBytesPerSecond>0 ? new RateBudget(job.FileBytesPerSecond) : null,
            job.QueueBudget,global}.OfType<RateBudget>().Distinct().ToArray());
        var expected = job.ExpectedSha256 is null ? null : Convert.FromHexString(job.ExpectedSha256);
        if (expected != null && expected.Length != SHA256.HashSizeInBytes)
            throw new ArgumentException("Supply a complete SHA-256 value.");
        cancellation.ThrowIfCancellationRequested();
        string target = Path.GetFullPath(job.Destination);
        if (Path.Exists(target)) throw new IOException("Destination exists.");
        if (job.Resume && expected==null && desktop==null)
            throw new ArgumentException("The recovery prototype requires a trusted hash.");
        string staging = job.Resume ? target + ".partial"
            : Path.Combine(Path.GetDirectoryName(target)!, ".relay-" + Guid.NewGuid().ToString("N"));
        using var lease = job.Resume ? new FileStream(staging+".lock",FileMode.CreateNew,
            FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose) : null;
        var mode = job.Resume && File.Exists(staging+".json") ? FileMode.Open : FileMode.CreateNew;
        if (job.Resume && mode==FileMode.Open && (!File.Exists(staging) ||
            File.GetAttributes(staging).HasFlag(FileAttributes.ReparsePoint) ||
            File.GetAttributes(staging+".json").HasFlag(FileAttributes.ReparsePoint)))
            throw new InvalidDataException("Missing or linked recovery file.");
        bool owned = false;
        try
        {
            progress?.Report(new(TransferStage.Inspecting, 0, null));
            byte[] digest;
            long total;
            await using (var output = new FileStream(staging, mode, FileAccess.ReadWrite,
                FileShare.None, 65536, FileOptions.Asynchronous))
            {
                owned = true;
                if (mode==FileMode.Open) StorageGuard.CheckExclusive(output.SafeFileHandle);
                total = job.Connections == 1 && !job.Resume
                    ? await Single(job,output,progress,budgets,cancellation)
                    : await Ranged(job,output,mode==FileMode.Open,progress,budgets,cancellation);
                if (output.Length != total) throw new InvalidDataException("Incomplete staged file.");
                progress?.Report(new(TransferStage.Verifying, total, total));
                output.Flush(true);
                output.Position = 0;
                digest = await SHA256.HashDataAsync(output, cancellation);
                if (expected != null && !digest.AsSpan().SequenceEqual(expected))
                    throw new InvalidDataException("SHA-256 mismatch.");
            }
            // Let the queue persist the digest before the final staging rename.
            // A restart can then recognize either a checkpoint or the verified file.
            string verified = Convert.ToHexString(digest);
            desktop?.Verified(total,verified);
            cancellation.ThrowIfCancellationRequested();
            File.Move(staging, target, false);
            owned = false;
            if (job.Resume)
            {
                try { File.Delete(staging+".json"); }
                catch (IOException) { /* published output takes precedence over stale metadata */ }
                catch (UnauthorizedAccessException) { }
            }
            progress?.Report(new(TransferStage.Completed, total, total));
            return new(total, verified);
        }
        finally
        {
            if (owned && (!job.Resume || mode==FileMode.CreateNew && !File.Exists(staging+".json"))) File.Delete(staging);
        }
    }

    private static void ValidateEncoding(HttpResponseMessage response)
    {
        if (response.Content.Headers.ContentEncoding.Any(c =>
            !c.Equals("identity",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Unexpected content encoding.");
    }

    private async Task<long> Single(TransferRequest job, FileStream file,
        IProgress<ProgressSnapshot>? progress, RateBudget.Flow budgets, CancellationToken token)
    {
        using var response = await Send(job,null,null,null,token);
        return await FullBody(job,file,response,progress,budgets,token);
    }

    private async Task<long> FullBody(TransferRequest job, FileStream file, HttpResponseMessage response,
        IProgress<ProgressSnapshot>? progress, RateBudget.Flow budgets, CancellationToken token)
    {
        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentRange != null)
            throw new InvalidDataException("Expected a full response.");
        ValidateEncoding(response);
        var length = response.Content.Headers.ContentLength;
        Plan(response,length??-1,1);
        if (!length.HasValue && job.ExpectedSha256 == null)
            throw new InvalidDataException("A length or trusted checksum is required.");
        await using var body = await response.Content.ReadAsStreamAsync(token);
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(token);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(65536);
        long done = 0;
        try
        {
            while (true)
            {
                int size = budgets.Limited ? RateBudget.Quantum : buffer.Length;
                int read = await ReadWithIdleTimeout(body, buffer.AsMemory(0, size), idle);
                if (read == 0) break;
                if (length.HasValue && read > length.Value-done)
                    throw new InvalidDataException("Unexpected body length.");
                desktop?.Debit(read);
                if (budgets.Limited) await budgets.Charge(read,token);
                await file.WriteAsync(buffer.AsMemory(0,read),token);
                done = checked(done+read);
                progress?.Report(new(TransferStage.Transferring,done,length));
            }
        }
        finally { ArrayPool<byte>.Shared.Return(buffer,true); }
        if (length.HasValue && done!=length) throw new InvalidDataException("Truncated response.");
        return done;
    }
}
