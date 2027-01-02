using System.Buffers;
using System.Security.Cryptography;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.Win32.SafeHandles;

namespace Relay.Core;

public sealed class RedirectRequiredException : IOException { }

public sealed partial class HttpTransfer
{
    private static void ValidateRange(HttpResponseMessage message, long start, long end, long total,
        EntityTagHeaderValue tag)
    {
        var range = message.Content.Headers.ContentRange;
        if (message.StatusCode != HttpStatusCode.PartialContent ||
            range == null || !range.Unit.Equals("bytes", StringComparison.OrdinalIgnoreCase) ||
            range.From != start || range.To != end || range.Length != total ||
            !tag.Equals(message.Headers.ETag) || tag.IsWeak || tag.Tag=="*" ||
            (message.Content.Headers.ContentLength is long length && length != end-start+1))
            throw new InvalidDataException("Unverified interval or changed representation.");
        ValidateEncoding(message);
    }

    private async Task<long> Ranged(TransferRequest job, FileStream file, string staging, bool reopening,
        IProgress<ProgressSnapshot>? progress, RateBudget.Flow budgets, CancellationToken token)
    {
        long total;
        EntityTagHeaderValue tag;
        using (var response = await Send(job,0,0,null,token))
        {
            if (desktop != null && !reopening && response.Headers.Location != null &&
                (int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
                throw new RedirectRequiredException();
            if (job.Resume && (desktop==null || reopening) && (response.StatusCode != HttpStatusCode.PartialContent ||
                response.Headers.ETag is not { IsWeak:false }))
                throw new InvalidDataException("Resume requires verified range support.");
            if (response.StatusCode == HttpStatusCode.OK)
                return await FullBody(job,file,response,progress,budgets,token);
            if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable ||
                (response.StatusCode == HttpStatusCode.PartialContent &&
                 response.Headers.ETag is not { IsWeak:false }))
            {
                response.Dispose();
                return await Single(job,file,progress,budgets,token);
            }
            tag = response.Headers.ETag ?? throw new InvalidDataException("Missing validator.");
            total = response.Content.Headers.ContentRange?.Length ?? 0;
            if (total<=0) throw new InvalidDataException("Unknown range length.");
            ValidateRange(response,0,0,total,tag);
            Plan(response,total,Math.Min(job.Connections,(int)Math.Min(4096,1+(total-1)/1048576)));
            using var probeTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            probeTimeout.CancelAfter(idleTimeout);
            await using var probe = await response.Content.ReadAsStreamAsync(probeTimeout.Token);
            byte[] one = new byte[1];
            if (await probe.ReadAsync(one,probeTimeout.Token)!=1 ||
                await probe.ReadAsync(one,probeTimeout.Token)!=0)
                throw new InvalidDataException("Malformed probe.");
        }
        if (job.Resume)
            return await RecoverRanges(job,file,staging+".json",tag,total,reopening,progress,budgets,token);
        // Length reservation is not a durable checkpoint or proof of free space.
        file.SetLength(total);
        long written = 0;
        int count = (int)Math.Min(job.Connections,Math.Max(1,total/(512*1024)));
        long Boundary(int index) => total/count*index + total%count*index/count;
        var handle = file.SafeFileHandle;
        var reportGate = new object();
        void Report(int n)
        {
            lock (reportGate)
            {
                written += n;
                progress?.Report(new(TransferStage.Transferring,written,total));
            }
        }
        // Exactly one owner per disjoint interval. Wait for every owner before
        // disposing the file, even when a peer fails or the user cancels.
        if (job.Split)
            await SplitRanges(job,budgets,handle,tag,total,Report,count,Boundary,token);
        else
            await Parallel.ForEachAsync(Enumerable.Range(0,count),
                new ParallelOptions{ MaxDegreeOfParallelism=count, CancellationToken=token },
                async (index,ct) => await WriteRange(job,budgets,handle,tag,Boundary(index),
                    Boundary(index+1)-1,total,Report,ct));
        if (written!=total) throw new InvalidDataException("Incomplete transfer.");
        return total;
    }

    private async Task WriteRange(TransferRequest job, RateBudget.Flow budgets, SafeFileHandle handle, EntityTagHeaderValue tag,
        long start, long end, long total, Action<int> report,CancellationToken token,
        IncrementalHash? checkpoint=null
#if RELAY_LAB_CONTIGUOUS
        , long pieceSize=0, Func<long,Task>? savePiece=null
#endif
        )
    {
        var buffer = ArrayPool<byte>.Shared.Rent(65536);
        long position=start;
#if RELAY_LAB_CONTIGUOUS
        long boundary = savePiece == null ? end + 1 : Math.Min(end + 1, start + pieceSize);
#endif
        int remaining=job.Retries;
        try
        {
            while (!await ReadSuffix())
            {
                token.ThrowIfCancellationRequested();
                int delay=250 << (job.Retries-remaining);
                remaining--;
                await Task.Delay(delay+Random.Shared.Next(100),token);
            }
        }
        finally { ArrayPool<byte>.Shared.Return(buffer,true); }

        // Only retry a broken network read. Disk failures, cancellation and
        // mismatched responses must escape without being retried.
        async Task<bool> ReadSuffix()
        {
            using var response=await Send(remaining==job.Retries?job:job with { Retries=remaining },position,end,tag,token,
                used=>remaining-=used);
            ValidateRange(response,position,end,total,tag);
            await using var body=await response.Content.ReadAsStreamAsync(token);
            using var idle=CancellationTokenSource.CreateLinkedTokenSource(token);
            while (true)
            {
                idle.CancelAfter(idleTimeout);
                int n;
                try
                {
                    int size=budgets.Limited?RateBudget.Quantum:buffer.Length;
#if RELAY_LAB_CONTIGUOUS
                    // At the response end still read once to verify EOF.
                    if (savePiece != null && position < boundary)
                        size=(int)Math.Min(size,boundary-position);
#endif
                    n=await body.ReadAsync(buffer.AsMemory(0,size),idle.Token);
                }
                catch (IOException) when (CanRetry()) { return false; }
                catch (OperationCanceledException) when (idle.IsCancellationRequested && CanRetry()) { return false; }
                idle.CancelAfter(Timeout.InfiniteTimeSpan);
                if (n==0)
                {
                    if (position==end+1) return true;
                    if (CanRetry()) return false;
                    throw new InvalidDataException("Short range.");
                }
                if (n>end-position+1) throw new InvalidDataException("Range overflow.");
                desktop?.Debit(n);
                if (budgets.Limited) await budgets.Charge(n,token);
                await RandomAccess.WriteAsync(handle,buffer.AsMemory(0,n),position,token);
                checkpoint?.AppendData(buffer,0,n);
                position+=n;
#if RELAY_LAB_CONTIGUOUS
                if (savePiece != null && position==boundary && boundary<=end)
                {
                    await savePiece(position);
                    boundary+=Math.Min(pieceSize,end+1-boundary);
                }
#endif
                report(n);
            }
        }

        bool CanRetry() => desktop!=null && remaining>0 && position<=end && !token.IsCancellationRequested;
    }
}
