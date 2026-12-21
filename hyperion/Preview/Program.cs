using Relay.Core;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

if (args is ["--direct"]) return await DirectDownload.Run();

// The local sample runs the real range engine against
// an ephemeral, deterministic sample on this PC.
if (args is not ["--sample"]) return 2;
using var lifetime=new CancellationTokenSource(TimeSpan.FromSeconds(30));
using var listener=new TcpListener(IPAddress.Loopback,0);
var folder=Directory.CreateTempSubdirectory("RelayPreview-");
var output=Path.Combine(folder.FullName,"sample.bin");
try
{
    byte[] data=new byte[8*1024*1024];
    new Random(903).NextBytes(data);
    string digest=Convert.ToHexString(SHA256.HashData(data));
    string route="/"+Guid.NewGuid().ToString("N");
    listener.Start(8);
    var url=new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}{route}");
    using var engine=new HttpTransfer();
    var workers=Enumerable.Range(0,4).Select(_=>Serve(listener,data,route,lifetime.Token)).ToArray();
    try
    {
        var job=new TransferRequest(url,output,digest,4,FileBytesPerSecond:2*1024*1024,Split:true);
        var file=await engine.DownloadAsync(job,new Reporter(),lifetime.Token);
        if (file.Length!=data.Length || file.Sha256!=digest) return 4;
        Console.WriteLine("verified");
        return 0;
    }
    finally
    {
        lifetime.Cancel();
        try { await Task.WhenAll(workers); }
        catch (OperationCanceledException) { }
    }
}
catch (Exception e)
{
    Console.Error.WriteLine(e.GetType().Name);
    return 1;
}
finally
{
    listener.Stop();
    File.Delete(output);
    folder.Delete();
}

static async Task Serve(TcpListener listener,byte[] data,string route,CancellationToken token)
{
    while (!token.IsCancellationRequested)
    {
        using var client=await listener.AcceptTcpClientAsync(token);
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        var ct=deadline.Token;
        try
        {
            using var stream=client.GetStream();
            var bytes=new byte[4096];
            int length=0;
            while (length<bytes.Length)
            {
                int n=await stream.ReadAsync(bytes.AsMemory(length),ct);
                if (n==0) break;
                length+=n;
                if (bytes.AsSpan(0,length).EndsWith("\r\n\r\n"u8)) break;
            }
            string headers=Encoding.ASCII.GetString(bytes,0,length);
            if (!headers.StartsWith("GET "+route+" HTTP/1.1\r\n",StringComparison.Ordinal) ||
                !headers.EndsWith("\r\n\r\n",StringComparison.Ordinal)) continue;
            var span=Regex.Match(headers,@"\r\nRange: bytes=(\d{1,8})-(\d{1,8})\r\n",RegexOptions.IgnoreCase);
            if (!span.Success || !int.TryParse(span.Groups[1].Value,out int a) ||
                !int.TryParse(span.Groups[2].Value,out int b) || b<a || b>=data.Length) continue;
            string response="HTTP/1.1 206 Partial Content\r\nConnection: close\r\nETag: \"sample-v1\"\r\n"+
                $"Content-Range: bytes {a}-{b}/{data.Length}\r\nContent-Length: {b-a+1}\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(response),ct);
            await stream.WriteAsync(data.AsMemory(a,b-a+1),ct);
        }
        catch (IOException) { }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
    }
}

sealed class Reporter : IProgress<ProgressSnapshot>
{
    private int last=-1;
    public void Report(ProgressSnapshot p)
    {
        if (p.Stage!=TransferStage.Transferring || p.Total is not long total) return;
        int percent=(int)(p.Bytes*100/total);
        if (percent==last) return;
        Console.WriteLine(percent);
        last=percent;
    }
}
