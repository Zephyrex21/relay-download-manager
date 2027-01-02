using System.Buffers;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace Relay.Core;

public sealed partial class HttpTransfer
{
    // Opt-in recovery is bounded to at most 4096 commitments per file.
    private sealed record Map(int Version, string Identity, long Length, long PieceSize,
                              int Generation, Dictionary<int,string> Pieces);

    static async Task<string> HashRange(SafeFileHandle file, long offset, long length, CancellationToken token)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var bytes = ArrayPool<byte>.Shared.Rent(65536);
        try
        {
            while (length>0)
            {
                int n = await RandomAccess.ReadAsync(file,bytes.AsMemory(0,(int)Math.Min(length,bytes.Length)),offset,token);
                if (n==0) throw new EndOfStreamException();
                hash.AppendData(bytes,0,n);
                offset+=n;
                length-=n;
            }
            return Convert.ToHexString(hash.GetHashAndReset());
        }
        finally { ArrayPool<byte>.Shared.Return(bytes,true); }
    }

    private static void PublishMap(string path, Map map, bool replace)
    {
        var pending = path + "." + Guid.NewGuid().ToString("N") + ".new";
        bool created=false;
        try
        {
            using (var stream = StorageGuard.Open(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                created=true;
                JsonSerializer.Serialize(stream,map);
                stream.Flush(true);
            }
            File.Move(pending,path,replace);
            created=false;
        }
        finally
        {
            if (created) File.Delete(pending);
        }
    }

    private async Task<long> RecoverRanges(TransferRequest job, FileStream file, string path, EntityTagHeaderValue tag,
        long total, bool reopening, IProgress<ProgressSnapshot>? progress, RateBudget.Flow budgets, CancellationToken token)
    {
        var handle=file.SafeFileHandle;
        string Identity(string destination) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(new[]{job.Source.AbsoluteUri,tag.Tag,Path.GetFullPath(destination),job.ExpectedSha256}))));
        var identity=Identity(job.Destination);
        const long MiB=1048576;
        long legacy=Math.Max(MiB,1+(total-1)/4096);
        // Keep at least two rounds of work for eight connections at each transition.
        long preferred = total switch
        {
            >= 2048 * MiB => 8 * MiB,
            >= 64 * MiB => 4 * MiB,
            >= 32 * MiB => 2 * MiB,
            _ => MiB
        };
        long block = desktop == null ? legacy : Math.Max(legacy, preferred);
        int count=checked((int)(1+(total-1)/block));
        long Length(int i) => Math.Min(block,total-block*i);
        Map map;
        long completed=0;
        // Preserve the decision made under the lease before probing the server.
        // Losing a journal must never convert an existing file into fresh staging.
        if (reopening)
        {
            using (var journal=StorageGuard.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                StorageGuard.CheckExclusive(journal.SafeFileHandle);
                if (journal.Length > 1048576) throw new InvalidDataException("Oversized checkpoint.");
                try
                {
                    map=await JsonSerializer.DeserializeAsync<Map>(journal,cancellationToken:token)
                        ?? throw new InvalidDataException("Empty checkpoint.");
                }
                catch (JsonException e) { throw new InvalidDataException("Unreadable checkpoint.",e); }
            }
            // Old journals keep their exact byte boundaries, even across a tier change.
            bool dev6Block = desktop != null && total >= 128 * MiB && total < 512 * MiB
                && map.PieceSize == 2 * MiB;
            if (map.PieceSize == legacy || dev6Block)
            {
                block = map.PieceSize;
                count=checked((int)(1+(total-1)/block));
            }
            bool migrated = map.Identity!=identity && job.CheckpointOrigin is { } origin && map.Identity==Identity(origin);
            if (map.Version!=1 || (map.Identity!=identity && !migrated) || map.Length!=total || map.PieceSize!=block ||
                file.Length!=total || map.Generation<0 || map.Pieces==null || map.Pieces.Count>count ||
                map.Pieces.Keys.Any(i=>i<0 || i>=count))
                throw new InvalidDataException("Checkpoint does not describe this file.");
            // Dictionary.Remove preserves an active enumerator on .NET 10.
            foreach (var (index,value) in map.Pieces)
            {
                if (await HashRange(handle,index*block,Length(index),token)==value)
                    completed+=Length(index);
                else map.Pieces.Remove(index);
            }
            // Commit the new identity only after checking the copied bytes.
            if (migrated)
            {
                map=map with { Identity=identity, Generation=checked(map.Generation+1) };
                PublishMap(path,map,true);
            }
        }
        else
        {
            if (Path.Exists(path)) throw new IOException("Checkpoint appeared during probe.");
            map=new Map(1,identity,total,block,0,new());
            file.SetLength(total);
            RandomAccess.FlushToDisk(handle);
            PublishMap(path,map,false);
        }
        // Freeze the work set before mutating the map. A completed block is
        // immutable, so a single serialized publisher can safely flush it.
        var missing=Enumerable.Range(0,count).Where(i=>!map.Pieces.ContainsKey(i)).ToArray();
        desktop?.Reuse(completed,missing.Length);
        using var writer=new SemaphoreSlim(1);
#if RELAY_LAB_CONTIGUOUS
        // Coalesce only adjacent missing pieces. Keep at least two waves of work
        // in a fresh transfer and cap each request independently of journal size.
        int groupLimit=(int)Math.Clamp(Math.Min(32 * MiB / block, missing.Length / (2 * job.Connections)),1,8);
        var spans=new List<(int First,int Last)>();
        foreach (int piece in missing)
        {
            if (spans.Count>0 && piece==spans[^1].Last+1 && piece-spans[^1].First<groupLimit)
                spans[^1]=(spans[^1].First,piece);
            else spans.Add((piece,piece));
        }
        await Parallel.ForEachAsync(spans,new ParallelOptions {
            MaxDegreeOfParallelism=job.Connections,CancellationToken=token
        }, async (span,ct) => {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long offset=span.First*block,end=span.Last*block+Length(span.Last)-1;
            await WriteRange(job,budgets,handle,tag,offset,end,total,_=>{},ct,hash,block,
                next=>SavePiece((int)((next-1)/block),Convert.ToHexString(hash.GetHashAndReset()),ct));
            await SavePiece(span.Last,Convert.ToHexString(hash.GetHashAndReset()),ct);
        });
#else
        await Parallel.ForEachAsync(missing,new ParallelOptions {
            MaxDegreeOfParallelism=job.Connections,CancellationToken=token
        }, async (i,ct) => {
            long offset=i*block, length=Length(i);
            // Append only successfully written bytes, including retried suffixes.
            string digest;
            using (var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                await WriteRange(job,budgets,handle,tag,offset,offset+length-1,total,_=>{},ct,hash);
                digest=Convert.ToHexString(hash.GetHashAndReset());
            }
            await SavePiece(i,digest,ct);
        });
#endif
        if (completed!=total || map.Pieces.Count!=count) throw new InvalidDataException("Incomplete checkpoint.");
        return total;

        async Task SavePiece(int i,string digest,CancellationToken ct)
        {
            await writer.WaitAsync(ct);
            try
            {
                RandomAccess.FlushToDisk(handle);
                map.Pieces.Add(i,digest);
                map=map with { Generation=checked(map.Generation+1) };
                PublishMap(path,map,true);
                completed+=Length(i);
                progress?.Report(new(TransferStage.Checkpointed,completed,total));
            }
            finally { writer.Release(); }
        }
    }
}
