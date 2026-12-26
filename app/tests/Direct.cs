using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using Relay;

class Direct {
    static void Require(bool ok,string message) {
        if(!ok)throw new Exception(message);
    }
    static void Wait(Job j) {
        var clock=Stopwatch.StartNew();
        while(j.Busy && clock.Elapsed.TotalSeconds<75)Thread.Sleep(20);
        Require(!j.Busy,"Worker did not stop");
    }
    static void Main(string[] args) {
        if(args[2]!="utf8"){Run(args);return;}
        // Exercise the UTF-8 preamble emitted by the Framework console writer.
        var previous=Console.InputEncoding;
        try{
            Console.InputEncoding=System.Text.Encoding.UTF8;
            Run(args);
        }finally{Console.InputEncoding=previous;}
    }
    static void Run(string[] args) {
        string path=args[0],url=args[1],mode=args[2];
        var engine=new Engine(path);
        engine.Data.Connections=4;
        engine.Data.Retries=0;
        if(mode=="global-share" || mode=="queue-share"){
            engine.Data.Parallel=engine.Data.PerHost=2;
            engine.Data.Adaptive=false;
            if(mode=="global-share")engine.Data.LimitKB=2048;
            else engine.Data.Queues.Single(q=>q.Name=="Main").LimitKB=2048;
            var multi=engine.Add(url,path,"test.bin");
            var stream=engine.Add(new Uri(new Uri(url),"/ignore").AbsoluteUri,path,"standard.bin");
            var watch=Stopwatch.StartNew();
            engine.Pump();
            Require(multi.Busy && stream.Busy,"Both transfers must start");
            while(multi.Busy && stream.Busy && watch.Elapsed.TotalSeconds<30)Thread.Sleep(10);
            long lesser=Math.Min(multi.Done,stream.Done);
            Console.WriteLine("Bytes at first completion: {0}, {1}",multi.Done,stream.Done);
            Wait(multi);Wait(stream);
            Require(multi.Parts==4 && stream.Parts==1,"Wrong connection mix");
            Require(multi.State=="Completed" && stream.State=="Completed","Incomplete shared transfer");
            Require(lesser>=3*1048576 && watch.Elapsed.TotalSeconds>=3.5,"Unbalanced or uncapped transfers");
            engine.Shutdown();
            return;
        }
        if(mode=="reserve")engine.Data.ReserveMB=Int32.MaxValue;
        if(mode=="limited")engine.Data.LimitKB=2048;
        if(mode=="resume"){
            var saved=engine.Data.Items.Single();
            Require(saved.Hyperion && saved.Done>0 && saved.Done<saved.Total,"Lost saved progress");
            engine.Data.Connections=2;
            engine.Resume(saved);
        }else{
            var added=engine.AddHyperion(new[]{Engine.Parse(url)},path,"test.bin",null,"Main",false,false,autoFallback:mode=="redirect-fallback");
            Require(added.Single().Hyperion,"Wrong engine");
            if(mode=="bad-digest")added.Single().Expected=new string('0',64);
            if(mode=="pause"){engine.Data.LimitKB=1024;engine.Data.Connections=1;}
            if(mode=="collision")File.WriteAllText(added.Single().Output,"keep");
        }
        var job=engine.Data.Items.Single();
        if(mode=="retry")engine.Data.Retries=1;
        if(mode=="suffix" || mode=="reject"){
            engine.Data.Retries=1;
            engine.Data.Connections=1;
        }
        if(mode=="missing-part"){
            Directory.CreateDirectory(job.Temp);
            File.WriteAllText(Path.Combine(job.Temp,"hyperion.bin.partial.json"),"{}");
            job.Total=4194304;
            job.Done=job.HyperionSaved=1048576;
        }
        if(mode=="staged" || mode=="corrupt" || mode=="resized"){
            // Recreate the on-disk state at the final rename or before a resumed probe.
            Directory.CreateDirectory(job.Temp);
            string candidate=Path.Combine(job.Temp,"hyperion.bin");
            if(mode=="resized"){
                job.Total=job.HyperionSaved=5*1048576;
                File.WriteAllText(candidate+".partial.json","{}");
                File.WriteAllText(candidate+".partial","keep");
            }else{
                File.Copy(Path.Combine(path,"fixture"),candidate);
                job.Total=new FileInfo(candidate).Length;
                using(var hash=System.Security.Cryptography.SHA256.Create())
                    job.HyperionDigest=BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(candidate))).Replace("-","");
                if(mode=="corrupt")using(var stream=File.OpenWrite(candidate))stream.WriteByte((byte)(File.ReadAllBytes(Path.Combine(path,"fixture"))[0]^1));
            }
            engine.Pause(job);
            engine.Shutdown();
            engine=new Engine(path);
            job=engine.Data.Items.Single();
            engine.Resume(job);
        }
        Job standard=null;
        if(mode=="tail"){
            engine.Data.Parallel=engine.Data.PerHost=2;
            engine.Data.MaxNetwork=4;
            engine.Pump();
            var limit=Stopwatch.StartNew();
            while(job.Busy && Interlocked.Read(ref job.HyperionSaved)<3*1048576 && limit.Elapsed.TotalSeconds<15)
                Thread.Sleep(10);
            Require(job.Busy && job.Workers==1,"Finished blocks still occupy connection slots");
            standard=engine.Add(new Uri(new Uri(url),"/ignore").AbsoluteUri,path,"standard.bin");
        }
        if(mode=="share"){
            engine.Data.Parallel=engine.Data.PerHost=2;
            engine.Data.MaxNetwork=2;
            job.LimitKB=512;
            engine.Pump();
            var limit=Stopwatch.StartNew();
            while(job.Busy && job.Done==0 && limit.Elapsed.TotalSeconds<15)Thread.Sleep(10);
            Require(job.Busy && job.Workers==1,"Stream plan missing");
            var peer=engine.Add(url,path,"peer.bin");
            engine.Pump();
            Wait(peer);
            Require(peer.State=="Completed" && job.Busy,"Unused connection blocked another download");
            job.LimitKB=0;
        }
        if(mode=="mixed"){
            engine.Data.Parallel=engine.Data.PerHost=2;
            engine.Data.MaxNetwork=3;
            engine.Data.Connections=2;
            engine.Data.Queues.Single(q=>q.Name=="Main").LimitKB=2048;
            standard=engine.Add(url,path,"standard.bin");
        }
        var timer=Stopwatch.StartNew();
        engine.Pump();
        if(standard!=null){
            Require((mode=="tail" || (standard.Busy && job.Busy)) && !standard.Hyperion,"Mixed jobs did not start together");
            Wait(standard);
            Require(standard.State=="Completed",standard.Error??"Standard job stalled");
        }
        if(mode=="pause"||mode=="cancel"){
            while(job.Busy && timer.Elapsed.TotalSeconds<20 &&
                  (mode=="pause"?Interlocked.Read(ref job.HyperionSaved)==0:job.Done==0))
                Thread.Sleep(10);
            Require(job.Busy,"Stopped before pause: "+job.Error);
            engine.Pause(job);
        }
        Wait(job);
        Console.WriteLine("State {0} done {1} saved {2} reused {3} elapsed {4} ms",job.State,job.Done,job.HyperionSaved,job.Reused,timer.ElapsedMilliseconds);
        if(mode=="pause"||mode=="cancel"){
            Require(job.State=="Paused" && !File.Exists(job.Output),"Paused transfer published");
            if(mode=="pause")Require(job.HyperionSaved>0,"No checkpoint");
        }else if(mode=="bad-digest"||mode=="invalid"||mode=="reject"||mode=="reserve"||mode=="corrupt"||mode=="resized"||mode=="missing-part"||mode=="worker-mismatch"){
            Require(job.State=="Failed" && !File.Exists(job.Output),"Unexpected success");
            if(mode=="missing-part"){
                Require(job.Error.StartsWith("Missing partial file."),"Missing recovery guidance");
                Require(job.HyperionSaved==1048576 && File.ReadAllText(Path.Combine(job.Temp,"hyperion.bin.partial.json"))=="{}",
                    "Missing partial file changed saved state");
            }
            if(mode=="worker-mismatch")
                Require(job.Error.StartsWith("The Hyperion worker does not match this build."),"Wrong worker was accepted");
        }else{
            Require(job.State=="Completed" && (mode=="redirect-fallback" || job.HyperionDigest!=null) && job.Total==job.Done,job.Error??"Missing output");
            Require(!Directory.Exists(job.Temp),"Staging left behind");
            if(mode=="resume")Require(job.Reused>0,"No reused blocks");
            if(mode=="redirect-fallback")Require(!job.Hyperion && job.Events.Contains("Redirect uses the standard engine"),"Redirect fallback missing");
            if(mode=="mixed")Require(timer.Elapsed.TotalSeconds>3.5,"Lost shared speed limit");
            if(mode=="limited")Require(timer.Elapsed.TotalSeconds>1.8,"Lost queue speed control");
            if(mode=="collision")Require(File.ReadAllText(Path.Combine(path,"test.bin"))=="keep","Clobbered destination");
        }
        Require(!job.Busy && job.Workers==0 && job.ReservedBytes==0,"Worker accounting");
        engine.Shutdown();
        if(mode=="resized"){
            var restored=new Engine(path);
            Require(restored.Data.Items.Single().Total==5*1048576,"Size change corrupted the library");
            restored.Shutdown();
        }
    }
}
