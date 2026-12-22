using System.Diagnostics;
using System.Net.Http.Headers;
using Microsoft.Win32.SafeHandles;

namespace Relay.Core;

public sealed partial class HttpTransfer
{
    // Lanes describe only unissued intervals [Next,End). Active writes have
    // already been removed. A failed lease fails the entire private transfer.
    private sealed class Lane(long next,long end)
    {
        public long Next=next;
        public long End=end;
        public long Remaining => End-Next;
    }

    private static bool Claim(Lane[] lanes, int worker, long preferred, out long start, out long end)
    {
        const int minimum=512*1024;
        lock (lanes)
        {
            var own=lanes[worker];
            if (own.Remaining==0)
            {
                Lane largest=own;
                foreach (var lane in lanes)
                    if (lane.Remaining>largest.Remaining) largest=lane;
                if (largest.Remaining<2*minimum)
                {
                    start=end=0;
                    return false;
                }
                // Split only the unclaimed tail. Leave each owner a useful piece.
                own.End=largest.End;
                largest.End-=largest.Remaining/2;
                own.Next=largest.End;
            }
            start=own.Next;
            own.Next=own.Remaining-preferred<minimum ? own.End : own.Next+preferred;
            end=own.Next-1;
            return true;
        }
    }

    private async Task SplitRanges(TransferRequest job,RateBudget.Flow budgets,SafeFileHandle file,
        EntityTagHeaderValue tag,long total,Action<int> report,int count,Func<int,long> boundary,
        CancellationToken token)
    {
        var lanes=Enumerable.Range(0,count).Select(i=>new Lane(boundary(i),boundary(i+1))).ToArray();
        await Parallel.ForEachAsync(Enumerable.Range(0,count),
            new ParallelOptions {MaxDegreeOfParallelism=count,CancellationToken=token},
            async (worker,ct)=>{
                int preferred=1024*1024, streak=0;
                while (Claim(lanes,worker,preferred,out long start,out long end))
                {
                    ct.ThrowIfCancellationRequested();
                    long then=Stopwatch.GetTimestamp();
                    await WriteRange(job,budgets,file,tag,start,end,total,report,ct);
                    // Two consecutive fast or slow full leases before resizing.
                    double ms=Stopwatch.GetElapsedTime(then).TotalMilliseconds;
                    if (end-start+1!=preferred) streak=0;
                    else if (ms<250) streak=Math.Max(0,streak)+1;
                    else if (ms>1000) streak=Math.Min(0,streak)-1;
                    else streak=0;
                    if (Math.Abs(streak)==2)
                    {
                        preferred=Math.Clamp(streak>0 ? preferred*2 : preferred/2,512*1024,4*1024*1024);
                        streak=0;
                    }
                }
            });
    }
}
