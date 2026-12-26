using System.Net;
using System.Net.Http.Headers;

namespace Relay.Core;

public sealed partial class HttpTransfer
{
    private static TimeSpan RetryDelay(int attempt) => TimeSpan.FromMilliseconds((250 << attempt) + Random.Shared.Next(100));

    private readonly Dictionary<string,DateTimeOffset> deadlines = new();
    private async Task<HttpResponseMessage> Send(TransferRequest job,long? start,long? end,
        EntityTagHeaderValue? tag,CancellationToken ct, Action<int>? spent=null)
    {
        var origin=job.Source.GetLeftPart(UriPartial.Authority);
        for (int attempt=0;;attempt++)
        {
            while (true)
            {
                TimeSpan wait;
                lock(deadlines)
                {
                    if (!deadlines.TryGetValue(origin,out var until)) break;
                    wait=until-DateTimeOffset.UtcNow;
                    if (wait<=TimeSpan.Zero) {deadlines.Remove(origin);break;}
                }
                if (wait>TimeSpan.FromSeconds(30)) throw new IOException("Server requested a long delay.");
                await Task.Delay(wait,ct);
            }
            using var request=new HttpRequestMessage(HttpMethod.Get,job.Source);
            if (start!=null) request.Headers.Range=new RangeHeaderValue(start,end);
            if (tag!=null) request.Headers.IfRange=new RangeConditionHeaderValue(tag);
            HttpResponseMessage response;
            try
            {
                response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
            }
            catch (HttpRequestException ex) when (attempt<job.Retries &&
                ex.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.ResponseEnded)
            {
                await Task.Delay(RetryDelay(attempt),ct);
                continue;
            }
            if (response.StatusCode is not (HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable))
            {
                spent?.Invoke(attempt);
                return response;
            }
            var retry=response.Headers.RetryAfter;
            var now=DateTimeOffset.UtcNow;
            var untilTime=now+RetryDelay(attempt);
            if (retry?.Delta is TimeSpan delta)
            {
                var target=delta>DateTimeOffset.MaxValue-now?DateTimeOffset.MaxValue:now+delta;
                if (target>untilTime) untilTime=target;
            }
            if (retry?.Date is DateTimeOffset date && date>untilTime) untilTime=date;
            lock(deadlines)
            {
                if (!deadlines.TryGetValue(origin,out var previous) || previous<untilTime)
                    deadlines[origin]=untilTime;
            }
            if (desktop!=null) {
                try { desktop.RetryAt(untilTime.UtcDateTime.Ticks); }
                catch { response.Dispose(); throw; }
            }
            if (attempt>=job.Retries) return response;
            response.Dispose();
        }
    }
}
