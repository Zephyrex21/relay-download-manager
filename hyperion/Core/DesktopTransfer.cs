namespace Relay.Core;

// The desktop remains the single owner of space reservations and shared limits.
// A callback must complete before the corresponding staged write is issued.
public sealed record DesktopTransfer(Action<long,int,long> Plan, Action<int> Debit,
    Action<long,int> Reuse, string UserAgent, string Proxy, int HeaderTimeout, Action<long> RetryAt,
    Action<long,string> Verified);

public sealed partial class HttpTransfer
{
    private readonly DesktopTransfer? desktop;

    private void Plan(HttpResponseMessage reply,long length,int workers)
    {
        if (desktop==null) return;
        if (length<0) throw new InvalidDataException("A known length is required in desktop mode.");
        desktop.Plan(length,workers,reply.Content.Headers.LastModified?.UtcDateTime.Ticks??0);
    }
}
