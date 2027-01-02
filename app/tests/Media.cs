using System;
using System.IO;
using System.Linq;
using System.Threading;
using Relay;

class MediaCheck {
    static void Require(bool value,string message){
        if(!value)throw new Exception(message);
    }
    static void Wait(Engine engine,Func<bool> ready){
        var deadline=DateTime.UtcNow.AddSeconds(22);
        while(!ready()){
            if(DateTime.UtcNow>deadline)throw new Exception("Timed out waiting for media job.");
            engine.Pump();Thread.Sleep(20);
        }
    }
    static Job Add(Engine engine,string url,string fmt="source"){
        return engine.AcceptBrowserLink(url,"capture:stream:"+fmt+":"+Guid.NewGuid(),true,"fixture");
    }
    static void Test(string root,string url){
        var engine=new Engine(root);
        engine.Data.Folder=root;
        var hls=Add(engine,url+"/vod.m3u8");
        Wait(engine,()=>File.Exists(hls.Piece(0)+".verified") && hls.Busy);
        engine.Pause(hls);
        Wait(engine,()=>!hls.Busy);
        Require(hls.State=="Paused" && File.Exists(hls.Piece(0)),"Paused segment was not kept");
        engine.Shutdown();
        var original=hls.Piece(0);
        var originalProof=File.ReadAllBytes(original+".verified");
        engine=new Engine(Path.Combine(root,"migrated"));
        typeof(Engine).GetMethod("ImportStableLibrary",
            System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)
            .Invoke(engine,new object[]{root,true});
        hls=engine.Data.Items.Single();
        Require(hls.Piece(0)!=original && File.ReadAllBytes(hls.Piece(0)+".verified").SequenceEqual(originalProof),
            "Media migration lost the original validator or proof");
        engine.Resume(hls);
        Wait(engine,()=>!hls.Busy && (hls.State=="Completed" || hls.State=="Failed"));
        byte[] expected=File.ReadAllBytes(Path.Combine(root,"expected.ts"));
        Require(hls.State=="Completed" && hls.Reused==expected.Length/2 && !Directory.Exists(hls.Temp) &&
            hls.Name.EndsWith(".ts") && File.ReadAllBytes(hls.Output).SequenceEqual(expected),hls.Error??"Incorrect HLS output or checkpoint");
        Require(File.Exists(original) && File.ReadAllBytes(original+".verified").SequenceEqual(originalProof),
            "Resuming the copy changed the source checkpoint");
        Console.WriteLine("PASS HLS VOD pause, migration, rollback checkpoint, strong-validator reuse, retry and output");
        var opaque=Add(engine,url+"/path-id.m3u8");
        Wait(engine,()=>!opaque.Busy && (opaque.State=="Completed" || opaque.State=="Failed"));
        Require(opaque.State=="Completed" && !Directory.Exists(opaque.Temp) &&
            File.ReadAllBytes(opaque.Output).SequenceEqual(expected),opaque.Error??"Wrong extensionless HLS output");
        Console.WriteLine("PASS extensionless HLS segment URLs still verify MPEG-TS content");
        foreach(string path in new[]{"/item.mpd","/inherited.mpd","/variants.mpd"}){
            var dash=Add(engine,url+path);
            Wait(engine,()=>!dash.Busy && (dash.State=="Completed" || dash.State=="Failed"));
            Require(dash.State=="Completed" && !Directory.Exists(dash.Temp) &&
                dash.Name.EndsWith(".mp4") && File.ReadAllBytes(dash.Output).SequenceEqual(File.ReadAllBytes(Path.Combine(root,"expected.mp4"))),
                dash.Error??"Incorrect DASH output");
        }
        Console.WriteLine("PASS static DASH: explicit and inherited SegmentList return identical output");
        var changed=Add(engine,url+"/revision.m3u8");
        Wait(engine,()=>File.Exists(changed.Piece(0)+".verified") && changed.Busy);
        engine.Pause(changed);
        Wait(engine,()=>!changed.Busy);
        var earlier=File.ReadAllBytes(changed.Piece(0));
        var proof=File.ReadAllBytes(changed.Piece(0)+".verified");
        File.WriteAllText(Path.Combine(root,"change-segment"),"new version");
        engine.Resume(changed);
        Wait(engine,()=>!changed.Busy && (changed.State=="Failed" || changed.State=="Completed"));
        Require(changed.State=="Failed" && changed.Error.Contains("saved segment changed") &&
            !File.Exists(changed.Output) && File.ReadAllBytes(changed.Piece(0)).SequenceEqual(earlier) &&
            File.ReadAllBytes(changed.Piece(0)+".verified").SequenceEqual(proof),
            "VOD recovery accepted a changed segment or erased its proof");
        Console.WriteLine("PASS changed segment keeps the original bytes and checkpoint");
        File.WriteAllBytes(changed.Piece(0),new byte[]{1,2,3});
        File.WriteAllText(Path.Combine(root,"change-segment"),"wrong checksum");
        engine.Resume(changed);
        Wait(engine,()=>!changed.Busy && (changed.State=="Failed" || changed.State=="Completed"));
        Require(changed.State=="Failed" && changed.Error.Contains("saved segment no longer matches its checksum") &&
            !File.Exists(changed.Output) && File.ReadAllBytes(changed.Piece(0)+".verified").SequenceEqual(proof),
            "VOD recovery accepted different bytes under the saved ETag");
        engine.Remove(changed);
        Console.WriteLine("PASS a reused ETag does not override the saved checksum");
        engine.Data.ReserveMB=Int32.MaxValue;
        var space=Add(engine,url+"/space.m3u8");
        Wait(engine,()=>!space.Busy && (space.State=="Failed" || space.State=="Completed"));
        Require(space.State=="Failed" && space.Error.Contains("Low disk space") && !File.Exists(space.Output),
            "VOD ignored the disk reserve");
        engine.Remove(space);
        engine.Data.ReserveMB=0;
        Console.WriteLine("PASS disk exhaustion withholds VOD output");
        foreach(string path in new[]{"/encrypted.m3u8","/external.m3u8","/live.m3u8","/redirect.m3u8","/coded.mpd","/bad-fragment.mpd","/expired.m3u8","/ambiguous-list.mpd","/external-list.mpd","/bad-path-id.m3u8","/unsafe-variant.mpd","/invalid-bandwidth.mpd"}){
            var job=Add(engine,url+path);
            Wait(engine,()=>!job.Busy && (job.State=="Failed" || job.State=="Completed"));
            Require(job.State=="Failed" && !File.Exists(job.Output),"Published unsupported media "+path);
            engine.Remove(job);
            Require(!Directory.Exists(job.Temp),"Cancel left media staging behind");
        }
        try{
            Add(engine,url+"/vod.m3u8?token=secret");
            throw new Exception("Accepted a private manifest URL");
        }catch(ArgumentException){}
        Console.WriteLine("PASS reject protected, live, cross-origin, redirected and corrupt VOD, and clean failed jobs");
        engine.Shutdown();
    }
    static void Main(string[] args){
        if(args.Length>2){
            var method=typeof(Engine).GetMethod("ProcessMedia",
                System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            string folder=args[0],decoder=args[2];
            method.Invoke(null,new object[]{new Job(),decoder,Path.Combine(folder,"video.mp4"),
                Path.Combine(folder,"audio.mp4"),Path.Combine(folder,"merged.mp4"),false,"mp4",4L*1024*1024});
            method.Invoke(null,new object[]{new Job(),decoder,Path.Combine(folder,"codec.ts"),
                null,Path.Combine(folder,"remux.mkv"),true,"mkv",4L*1024*1024});
            method.Invoke(null,new object[]{new Job(),decoder,Path.Combine(folder,"codec.ts"),
                null,Path.Combine(folder,"audio.m4a"),true,"m4a",4L*1024*1024});
            return;
        }
        Test(args[0],args[1]);
    }
}
