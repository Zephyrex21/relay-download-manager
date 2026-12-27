using Relay.Core;
using System.Text.Json;
using System.Text;
using System.Collections.Concurrent;
using System.Globalization;

internal sealed class DirectDownload : IProgress<ProgressSnapshot>
{
    // Framework's redirected writer can emit an encoding preamble on startup.
    // The protocol itself is ASCII (base64 followed by acknowledgment lines).
    private readonly StreamReader input = new(Console.OpenStandardInput(), Encoding.UTF8,
        detectEncodingFromByteOrderMarks:true);
    private readonly BlockingCollection<bool> permits = new(1);
    private readonly CancellationTokenSource stop = new();
    private readonly object sync = new();

    // Read acknowledgments independently of HTTP. Closing the parent pipe
    // cancels blocked reads even when the server isn't sending anything.
    private void Listen()
    {
        try
        {
            while (input.ReadLine()=="ok") permits.Add(true,stop.Token);
        }
        catch (IOException) { }
        catch (OperationCanceledException) { }
        finally { stop.Cancel(); }
    }

    private void Send(string line)
    {
        lock(sync)
        {
            stop.Token.ThrowIfCancellationRequested();
            Console.WriteLine(line);
            permits.Take(stop.Token);
        }
    }

    public void Report(ProgressSnapshot p)
    {
        if(p.Stage==TransferStage.Checkpointed) Send($"saved {p.Bytes}");
    }

    public static async Task<int> Run()
    {
        CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
        var session=new DirectDownload();
        try
        {
            var line=session.input.ReadLine();
            if (line==null || line.Length>131072) return 2;
            var fields=JsonSerializer.Deserialize<string[]>(Convert.FromBase64String(line));
            if (fields is not [var url,var folder,var hash,var connections,var retries,
                               var agent,var proxy,var timeout,var idle,.. var extra] || extra.Length>1) return 2;
            var source=new Uri(url);
            if (!source.IsAbsoluteUri || !Path.IsPathFullyQualified(folder)) return 2;
            var output=Path.Combine(folder,"hyperion.bin");
            string? origin=null;
            if(extra is [var id]){
                if(id.Length!=32 || id.Any(c=>!(c is >= '0' and <= '9' or >= 'a' and <= 'f')))return 2;
                // A migrated ID changes checkpoint matching only. The worker still opens the new staging directory.
                origin=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(folder))!,".relay-"+id,"hyperion.bin");
            }
            var request=new TransferRequest(source,output,string.IsNullOrEmpty(hash)?null:hash,
                int.Parse(connections),Resume:true,Retries:int.Parse(retries),CheckpointOrigin:origin);
            var policy=new DesktopTransfer(
                (size,workers,date)=>session.Send($"plan {size} {workers} {date}"),
                n=>session.Send($"bytes {n}"),(n,left)=>session.Send($"reuse {n} {left}"),
                agent,proxy,int.Parse(timeout),until=>session.Send($"retry {until}"),
                (length,digest)=>session.Send($"verified {length} {digest}"));
            using var engine=new HttpTransfer(TimeSpan.FromSeconds(int.Parse(idle)),desktop:policy);
            new Thread(session.Listen){IsBackground=true}.Start();
            var result=await engine.DownloadAsync(request,session,session.stop.Token);
            session.Send($"done {result.Length} {result.Sha256}");
            return 0;
        }
        catch(OperationCanceledException) { return 5; }
        catch(InvalidDataException) { return 6; }
        catch(HttpRequestException) { return 7; }
        catch(RedirectRequiredException) { return 9; }
        catch(IOException) { return 8; }
        catch(Exception) { return 4; }
    }
}
