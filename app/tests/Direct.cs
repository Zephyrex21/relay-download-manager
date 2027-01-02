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
    static void Library(string[] args){
        var engine=new Engine(args[0]);
        string mode=args[2],url=args[1];
        if(mode=="seed-library"){
            engine.Data.Dark=true;
            engine.Data.HoldBrowser=true;
            engine.Data.Connections=1;
            engine.Data.LimitKB=1024;
            engine.Data.Queues.Add(new QueueRule{Name="Study",Held=true,Slots=1});
            var standard=engine.Add(url,args[0],"standard.bin",null,"Study",true);
            standard.Total=4096;standard.Parts=1;
            Directory.CreateDirectory(standard.Temp);
            File.WriteAllBytes(standard.Piece(0),new byte[]{1,2,3,4});
            var history=engine.Add(url,args[0],"finished.txt",null,"Study",true);
            File.WriteAllText(history.Output,"retained");
            history.State="Completed";
            engine.Archive(new[]{history});
            var job=engine.AddHyperion(new[]{Engine.Parse(url)},args[0],"test.bin",null,"Main",false,false).Single();
            job.BrowserRequestId="capture:migration-test";
            engine.Pump();
            var timer=Stopwatch.StartNew();
            while(job.Busy && timer.Elapsed.TotalSeconds<15 && Interlocked.Read(ref job.HyperionSaved)==0)Thread.Sleep(20);
            Require(job.Busy,"Worker stopped before migration fixture pause: "+job.Error);
            engine.Pause(job);Wait(job);
            Require(job.State=="Paused" && job.HyperionSaved>0 && job.HyperionSaved<job.Total,"Invalid migration fixture");
            engine.Shutdown();
            return;
        }
        if(mode=="migrate-library" || mode=="reject-library"){
            string source=args[3];
            var import=typeof(Engine).GetMethod("ImportStableLibrary",
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            if(mode=="reject-library"){
                bool rejected=false;
                try{import.Invoke(engine,new object[]{source,true});}
                catch(System.Reflection.TargetInvocationException ex){rejected=ex.InnerException is IOException;}
                Require(rejected && !File.Exists(Path.Combine(args[0],"library.xml")) &&
                    engine.Data.Items.Count==0,"Missing checkpoint must leave the new library empty");
                return;
            }
            import.Invoke(engine,new object[]{source,true});
            engine=new Engine(args[0]);
            var prior=new Engine(source);
            var old=prior.Data.Items.Single(j=>j.Hyperion);
            var copy=engine.Data.Items.Single(j=>j.Hyperion);
            Require(copy.Id!=old.Id && copy.HyperionSaved==old.HyperionSaved && copy.BrowserRequestId==old.BrowserRequestId,
                "Checkpoint metadata or request ID was lost");
            var standard=engine.Data.Items.Single(j=>!j.Hyperion);
            Require(standard.Id!=prior.Data.Items.Single(j=>!j.Hyperion).Id && standard.Group=="Study" &&
                File.ReadAllBytes(standard.Piece(0)).SequenceEqual(new byte[]{1,2,3,4}),"Standard partial lost");
            Require(engine.Data.Dark && engine.Data.HoldBrowser && engine.Data.Queues.Single(q=>q.Name=="Study").Held &&
                engine.Data.History.Single().Name=="finished.txt","Settings, queue or history lost");
        }
        var pending=engine.Data.Items.Single(j=>j.Hyperion);
        engine.Data.LimitKB=0;
        engine.Resume(pending);engine.Pump();Wait(pending);
        Require(pending.State=="Completed" && pending.Reused>0,pending.Error??"No recovered blocks");
        engine.Shutdown();
        Console.WriteLine("PASS "+mode+" reused "+pending.Reused+" bytes");
    }
    static void Run(string[] args) {
        string path=args[0],url=args[1],mode=args[2];
        if(mode=="seed-library" || mode=="migrate-library" || mode=="reject-library" || mode=="rollback-library"){
            Library(args);return;
        }
        var engine=new Engine(path);
        engine.Data.Connections=4;
        engine.Data.Retries=0;
        if(mode=="access-denied"){
            engine.Data.Retries=3;
            var denied=engine.Add(url,path,"test.bin");
            engine.Pump();
            Wait(denied);
            Require(denied.State=="Failed" && denied.Error.Contains("HTTP 401") && denied.Error.Contains("browser copy"),
                "Access errors must explain browser fallback");
            return;
        }
        if(mode=="origin-cooldown"){
            engine.Data.Parallel=1;
            var first=engine.Add(url,path,"throttled.bin");
            engine.Pump();
            Wait(first);
            Require(first.State=="Failed" && first.RetryAfterTicks>DateTime.UtcNow.Ticks,"Missing server deadline");
            var peer=engine.Add(new Uri(new Uri(url),"/range").AbsoluteUri,path,"test.bin");
            var alternate=engine.SeparateCopy(first,args[3]);
            Require(alternate.RetryAfterTicks==0 && first.RetryAfterTicks>0,
                "A distinct origin inherited the original deadline");
            engine.Pump();
            Require(!peer.Busy && peer.State=="Queued" && peer.RetryMessage!="" && alternate.Busy,
                "A same-origin peer ignored the cooldown or a distinct origin could not start");
            Wait(alternate);
            Require(alternate.State=="Completed",alternate.Error);
            var watch=Stopwatch.StartNew();
            while(!peer.Busy && peer.State=="Queued" && watch.ElapsedMilliseconds<5000){Thread.Sleep(20);engine.Pump();}
            Wait(peer);
            Require(peer.State=="Completed",peer.Error);
            return;
        }
        if(mode=="queue-aging"){
            engine.Data.Parallel=1;
            var old=engine.Add(url,path,"test.bin");
            old.Priority=0;
            var recent=engine.Add(url,path,"later.bin");
            recent.Priority=2;
            old.AddedUtc=DateTime.UtcNow.AddMinutes(-11);
            engine.Pump();
            Require(old.Busy && !recent.Busy && old.Priority==0 && old.Events.Contains("Long queue wait"),
                "An old entry was starved or its configured priority changed");
            Wait(old);
            Require(old.State=="Completed",old.Error);
            var fresh=engine.Add(url,path,"fresh.bin");
            fresh.Priority=0;
            engine.Pump();
            Require(recent.Busy && !fresh.Busy,"A newly queued item bypassed manual priority");
            Wait(recent);
            Require(recent.State=="Completed",recent.Error);
            return;
        }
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
        if(mode=="resume" || mode=="resume-low-space"){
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
        if(mode=="browser-size"){
            // This source also builds against the published assemblies for migration.
            var length=typeof(Job).GetField("BrowserLength");
            Require(length!=null && length.FieldType==typeof(long),"Current test build lacks the browser length field");
            length.SetValue(job,1L);
        }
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
        }else if(mode=="resume-low-space"){
            Require(job.State=="Failed" && !File.Exists(job.Output) &&
                (job.Error??"").StartsWith("Low disk space."),job.Error??"Expected real low disk space to stop resume");
            Require(job.HyperionSaved>0 && File.Exists(Path.Combine(job.Temp,"hyperion.bin.partial.json")),
                "Missing saved checkpoint after refusing resume");
        }else if(mode=="browser-size"||mode=="bad-digest"||mode=="invalid"||mode=="reject"||mode=="reserve"||mode=="corrupt"||mode=="resized"||mode=="missing-part"||mode=="worker-mismatch"){
            Require(job.State=="Failed" && !File.Exists(job.Output),"Unexpected success");
            if(mode=="missing-part"){
                Require(job.Error.StartsWith("Missing partial file."),"Missing recovery guidance");
                Require(job.HyperionSaved==1048576 && File.ReadAllText(Path.Combine(job.Temp,"hyperion.bin.partial.json"))=="{}",
                    "Missing partial file changed saved state");
            }
            if(mode=="browser-size")Require(job.Error.Contains("response size changed") && job.Done==0,"Changed browser size was not rejected before transfer");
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
