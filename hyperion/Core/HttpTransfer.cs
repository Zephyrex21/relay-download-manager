using System.Buffers;
using System.Net;
using System.Security.Cryptography;

namespace Relay.Core;

// Test-only transport. No production queue entry point or URL log.
public sealed partial class HttpTransfer : ITransferEngine, IDisposable
{
    private readonly HttpClient client;
    private readonly TimeSpan idleTimeout;
    public HttpTransfer(TimeSpan? idleTimeout = null)
    {
        this.idleTimeout = idleTimeout ?? TimeSpan.FromSeconds(15);
        client = new HttpClient(new SocketsHttpHandler {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.None,
            UseCookies = false,
            MaxConnectionsPerServer = 8,
            ConnectTimeout = TimeSpan.FromSeconds(5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        }) { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("identity");
    }

    public void Dispose() => client.Dispose();

    public async Task<VerifiedFile> DownloadAsync(TransferRequest job,
        IProgress<ProgressSnapshot>? progress, CancellationToken cancellation)
    {
        if (!job.Source.IsAbsoluteUri || job.Source.Scheme is not ("http" or "https") ||
            job.Source.UserInfo.Length != 0 || !job.Source.IsLoopback)
            throw new ArgumentException("This development transport only accepts loopback fixtures.");
        if (job.Connections is < 1 or > 8) throw new ArgumentOutOfRangeException(nameof(job));
        var expected = job.ExpectedSha256 is null ? null : Convert.FromHexString(job.ExpectedSha256);
        if (expected != null && expected.Length != SHA256.HashSizeInBytes)
            throw new ArgumentException("Supply a complete SHA-256 value.");
        cancellation.ThrowIfCancellationRequested();
        string target = Path.GetFullPath(job.Destination);
        if (Path.Exists(target)) throw new IOException("Destination exists.");
        string staging = Path.Combine(Path.GetDirectoryName(target)!, ".relay-" + Guid.NewGuid().ToString("N"));
        bool owned = false;
        try
        {
            progress?.Report(new(TransferStage.Inspecting, 0, null));
            byte[] digest;
            long total;
            await using (var output = new FileStream(staging, FileMode.CreateNew, FileAccess.ReadWrite,
                FileShare.None, 65536, FileOptions.Asynchronous))
            {
                owned = true;
                total = job.Connections == 1
                    ? await Single(job,output,progress,cancellation)
                    : await Ranged(job,output,progress,cancellation);
                if (output.Length != total) throw new InvalidDataException("Incomplete staged file.");
                progress?.Report(new(TransferStage.Verifying, total, total));
                output.Flush(true);
                output.Position = 0;
                digest = await SHA256.HashDataAsync(output, cancellation);
                if (expected != null && !digest.AsSpan().SequenceEqual(expected))
                    throw new InvalidDataException("SHA-256 mismatch.");
            }
            cancellation.ThrowIfCancellationRequested();
            File.Move(staging, target, false);
            owned = false;
            progress?.Report(new(TransferStage.Completed, total, total));
            return new(total, Convert.ToHexString(digest));
        }
        finally
        {
            if (owned) File.Delete(staging);
        }
    }

    private static void ValidateEncoding(HttpResponseMessage response)
    {
        if (response.Content.Headers.ContentEncoding.Any(c =>
            !c.Equals("identity",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Unexpected content encoding.");
    }

    private async Task<long> Single(TransferRequest job, FileStream file,
        IProgress<ProgressSnapshot>? progress, CancellationToken token)
    {
        using var response = await client.GetAsync(job.Source,HttpCompletionOption.ResponseHeadersRead,token);
        return await FullBody(job,file,response,progress,token);
    }

    private async Task<long> FullBody(TransferRequest job, FileStream file, HttpResponseMessage response,
        IProgress<ProgressSnapshot>? progress, CancellationToken token)
    {
        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentRange != null)
            throw new InvalidDataException("Expected a full response.");
        ValidateEncoding(response);
        var length = response.Content.Headers.ContentLength;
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
                idle.CancelAfter(idleTimeout);
                int read = await body.ReadAsync(buffer.AsMemory(),idle.Token);
                idle.CancelAfter(Timeout.InfiniteTimeSpan);
                if (read == 0) break;
                if (length.HasValue && read > length.Value-done)
                    throw new InvalidDataException("Unexpected body length.");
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
