using System.Diagnostics;

namespace Relay.Core;

// One instance per scope. A queue shares its bucket across its jobs.
// All consumers use asynchronous admission, including the uncontended path.
public sealed class RateBudget
{
    internal const int Quantum = 16384;
    private readonly long rate;
    private readonly SemaphoreSlim turn = new(1,1);
    private long last = Stopwatch.GetTimestamp();
    private double available;

    public RateBudget(long bytesPerSecond)
    {
        if (bytesPerSecond<=0) throw new ArgumentOutOfRangeException(nameof(bytesPerSecond));
        rate=bytesPerSecond;
    }

    private async ValueTask Debit(int bytes,CancellationToken token)
    {
        if (bytes>Quantum) throw new ArgumentOutOfRangeException(nameof(bytes));
        await turn.WaitAsync(token);
        try
        {
            while (true)
            {
                long now=Stopwatch.GetTimestamp();
                double capacity=Math.Max(Quantum,rate/10d);
                available=Math.Min(capacity,available+Stopwatch.GetElapsedTime(last,now).TotalSeconds*rate);
                last=now;
                if (available>=bytes)
                {
                    available-=bytes;
                    return;
                }
                int ms=(int)Math.Ceiling(1000d*(bytes-available)/rate);
                await Task.Delay(Math.Max(1,ms),token);
            }
        }
        finally { turn.Release(); }
    }

    internal static async ValueTask Charge(RateBudget[] budgets,int bytes,CancellationToken token)
    {
        // Wait on the narrowest scope first. No shared permit is held while a
        // different bucket waits. Cancellation conservatively forfeits credit.
        foreach (var bucket in budgets) await bucket.Debit(bytes,token);
    }
}
