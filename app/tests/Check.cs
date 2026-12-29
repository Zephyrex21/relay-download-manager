using System;
using System.IO;
using System.Linq;
using System.Threading;
using Relay;
class Check {
    static void Assert(bool b,string msg){ if(!b) throw new Exception(msg); Console.WriteLine("PASS "+msg); }
    static void Until(Engine e, Func<bool> condition){
        var until=DateTime.UtcNow.AddSeconds(40);
        while(!condition()){
            if(DateTime.UtcNow>until) throw new Exception("Timeout "+String.Join(",",e.Data.Items.Select(j=>j.State+" "+j.Error)));
            e.Pump(); Thread.Sleep(25);
        }
    }
    static void Complete(Engine e,Job j,byte[] bytes){
        Until(e,()=>!j.Busy && (j.State=="Completed" || j.State=="Failed"));
        Assert(j.State=="Completed" && File.ReadAllBytes(j.Output).SequenceEqual(bytes),j.Name+" "+j.Error);
    }
    static bool Message(string url,string channel) {
        var bytes=System.Text.Encoding.UTF8.GetBytes("{\"url\":\""+url+"\"}");
        var frame=new MemoryStream();
        var writer=new BinaryWriter(frame);
        writer.Write(bytes.Length);writer.Write(bytes);frame.Position=0;
        return BrowserBridge.Receive(frame,new MemoryStream(),channel,false);
    }
    static string Handoff(string url,string channel,string id,string action=null,bool rejected=false,string name=null,string size=null){
        var json=new System.Web.Script.Serialization.JavaScriptSerializer();
        var fields=new System.Collections.Generic.Dictionary<string,string>();
        if(url!=null)fields.Add("url",url);
        if(id!=null)fields.Add("requestId",id);
        if(action!=null)fields.Add("action",action);
        if(name!=null)fields.Add("name",name);
        if(size!=null)fields.Add("size",size);
        var bytes=System.Text.Encoding.UTF8.GetBytes(json.Serialize(fields));
        using(var input=new MemoryStream())
        using(var output=new MemoryStream()){
            var writer=new BinaryWriter(input);
            writer.Write(bytes.Length);writer.Write(bytes);input.Position=0;
            if(!BrowserBridge.Receive(input,output,channel,false) && !rejected)return null;
            output.Position=0;
            var reader=new BinaryReader(output);
            return System.Text.Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
        }
    }
    static void Main(string[] args) {
        string root=Path.GetFullPath(args[0]),url=args[1];
        byte[] data=File.ReadAllBytes(Path.Combine(root,"fixture"));
        var e=new Engine(root);
        var inspect=e.Inspect(url+"/check");var plain=e.Inspect(url+"/plain");
        Assert(inspect.Item1==data.Length&&inspect.Item2&&!plain.Item2&&plain.Item1==data.Length,"range and single stream metadata");
        var routedRoot=Path.Combine(root,"routed");
        var routed=new Engine(routedRoot);
        routed.Data.DownloadRules.Add(new DownloadRule{Name="Test route",Domain="127.0.0.1",Extensions="zip",MinMB=1,Folder=Path.Combine(routedRoot,"output"),LimitKB=8192});
        var linksToRoute=new[]{Engine.Parse(url+"/check")};
        var actualSizes=new System.Collections.Generic.Dictionary<string,long>{{linksToRoute[0].AbsoluteUri,inspect.Item1}};
        var routes=routed.PreviewRules(linksToRoute,routedRoot,"test.zip","Main",true,actualSizes);
        var routedFile=routed.AddList(linksToRoute,routedRoot,"test.zip",null,"Main",false,true,null,routes).Single();
        Assert(routedFile.Folder==Path.Combine(routedRoot,"output") && routedFile.LimitKB==8192,"size-aware routing");
        Complete(routed,routedFile,data);
        Assert(!routedFile.CanUndoRule,"completed file protected from undo");
        e.Data.Parallel=1;
        Job a=e.Add(url+"/slow",root), b=e.Add(url+"/plain",root);
        Until(e,()=>a.Done>100000 || !a.Busy && a.State=="Failed");
        Assert(a.Parts==4 && b.State=="Queued","4 ranges and queue limit "+a.Error);
        e.Pause(a);
        while(a.Busy) Thread.Sleep(10);
        long old=a.Done;
        Assert(old>0 && old<data.Length,"pause");
        e=new Engine(root); a=e.Data.Items.Last(); b=e.Data.Items.First();
        Assert(a.State=="Paused" && a.Done==old,"persistent progress");
        e.Edit(a,url+"/404",a.Name,a.Group,1,0,"","");
        e.Resume(a);
        Until(e,()=>a.State=="Failed" && !a.Busy);
        e=new Engine(root); a=e.Data.Items.Last(); b=e.Data.Items.First();
        Assert(a.Url==url+"/slow" && a.PendingUrl==url+"/404" && a.Done==old,"invalid replacement retains original link and saved ranges");
        e.Edit(a,url+"/signin",a.Name,a.Group,1,0,"","");
        e.Resume(a);Until(e,()=>a.State=="Failed" && !a.Busy);
        Assert(a.Done==old && a.Error.Contains("web page") && !File.Exists(a.Output),"HTML response blocked");
        e.Edit(a,url+"/impostor",a.Name,a.Group,1,0,"","");
        e.Resume(a);Until(e,()=>a.State=="Failed" && !a.Busy);
        Assert(a.Done==old && a.Error.Contains("verify") && !File.Exists(a.Output),"no cross-resource reuse without saved checksum");
        e.Edit(a,a.Url,a.Name,a.Group,1,0,"","");
        string moved=a.Temp+"-offline";
        Directory.Move(a.Temp,moved);
        e=new Engine(root);a=e.Data.Items.Last();b=e.Data.Items.First();
        Assert(a.State=="Failed" && a.Done==old,"unavailable drive preserves progress metadata");
        Directory.Move(moved,a.Temp);
        e.Data.ServerDate=true;e.Data.MaxNetwork=1;
        e.Resume(a); Complete(e,a,data);
        e.Resume(b); Complete(e,b,data);
        var date=new DateTime(1994,11,6,8,49,37,DateTimeKind.Utc);
        Assert(File.GetLastWriteTimeUtc(a.Output)==date&&File.GetLastWriteTimeUtc(b.Output)==date&&a.CompletedUtc>date,"server timestamp on ranges and single stream");
        Assert(Engine.ShouldScan("APP.EXE","exe .msi")&&!Engine.ShouldScan("notes.txt","exe")&&Engine.ShouldScan("noext",""),"scan extension matching");
        e.Data.ServerDate=false;e.Data.MaxNetwork=32;
        Assert(b.Parts==1,"stream fallback");
        Complete(e,e.Add(url+"/drop",root),data);
        Complete(e,e.Add(url+"/empty",root),new byte[0]);
        Complete(e,e.Add(url+"/plain",root),data);
        var c=e.Add(url+"/changed",root);
        Until(e,()=>c.Done>100000);
        e.Pause(c); while(c.Busy) Thread.Sleep(10);
        File.WriteAllText(Path.Combine(root,"switch"),"go");
        long before=c.Done;
        e.Resume(c);Until(e,()=>!c.Busy && c.State=="Failed");
        Assert(c.Done==before && !File.Exists(c.Output),"changed original requires a separate restart");
        var separate=e.SeparateCopy(c,c.Url);Complete(e,separate,data.Reverse().ToArray());
        Assert(c.Done==before && c.State=="Paused" && c.Output!=separate.Output,"separate copy preserves original");
        e.Remove(c);

        var recover=e.Add(url+"/slow/protected",root);
        string expectedHash=Tools.Digest(Path.Combine(root,"fixture"));
        e.Edit(recover,recover.Url,recover.Name,"Main",1,0,"",expectedHash);
        Until(e,()=>recover.Done>50000);
        e.Pause(recover);while(recover.Busy)Thread.Sleep(10);
        var pieces=Enumerable.Range(0,recover.Parts).Select(i=>recover.Existing(i)>0?Tools.Digest(recover.Piece(i)):"").ToArray();
        long saved=recover.Done;
        e.Edit(recover,url+"/slow/replacement",recover.Name,"Main",1,0,"",expectedHash);
        e.Resume(recover);Until(e,()=>recover.Done>saved);
        e.Pause(recover);while(recover.Busy)Thread.Sleep(10);
        Assert(recover.Done==saved && !File.Exists(Path.Combine(recover.Temp,"assembled.tmp")),"cancelled replacement rolls back staging");
        e.Edit(recover,url+"/impostor",recover.Name,"Main",1,0,"",expectedHash);
        e.Resume(recover);Until(e,()=>recover.State=="Failed"&&!recover.Busy);
        Assert(!File.Exists(recover.Output) && recover.Error.Contains("SHA") && recover.Done==saved &&
               pieces.SequenceEqual(Enumerable.Range(0,recover.Parts).Select(i=>recover.Existing(i)>0?Tools.Digest(recover.Piece(i)):"")),
               "same ETag and size on another resource cannot publish mixed bytes");
        e.Edit(recover,url+"/fresh",recover.Name,"Main",1,0,"",expectedHash);
        e=new Engine(root);recover=e.Data.Items.First();
        e.Resume(recover);Complete(e,recover,data);
        Assert(recover.Url==url+"/fresh" && recover.PendingUrl==null && recover.Reused==saved,"verified replacement reuses saved parts after restart");
        Assert(Engine.PeakAdditional(1000,400,4)==1600 && Engine.PeakAdditional(1000,400,1)==600 &&
            Engine.PeakAdditional(1000,400,4,true)==1000 && Engine.PeakAdditional(-1,0,1)==-1,"peak storage includes assembly and staged recovery");

        var cooldown=System.Diagnostics.Stopwatch.StartNew();
        Complete(e,e.Add(url+"/limited-once",root),data);
        Assert(cooldown.ElapsedMilliseconds>=1950,"server Retry-After observed");
        var waiting=e.Add(url+"/wait",root);
        Until(e,()=>waiting.RetryAfterTicks>0);
        e.Pause(waiting);Until(e,()=>!waiting.Busy);
        Assert(waiting.State=="Paused" && new Engine(root).Data.Items.First().RetryAfterTicks>0,"manual pause overrides retry and preserves deadline");
        var longWait=e.Add(url+"/long-wait",root);
        Until(e,()=>!longWait.Busy && longWait.State=="Failed");
        Assert(longWait.Error.Contains("longer wait") && longWait.RetryMessage!="","long retry releases slot");
        e.Remove(waiting);e.Remove(longWait);
        var bad=e.Add(url+"/bad",root);
        Until(e,()=>!bad.Busy && bad.State=="Failed");
        Assert(!File.Exists(bad.Output),"invalid range rejected");
        e.Remove(bad); e.Remove(a);
        Assert(File.Exists(a.Output) && !Directory.Exists(bad.Temp),"remove preserves output");
        Assert(Engine.Clean("CON.exe")=="_CON.exe" && !Engine.Clean("../x").Contains("/"),"name safety");
        e.Data.LimitKB=1600;
        var later=e.Add(url+"/later",root,null,DateTime.UtcNow.AddMilliseconds(850));
        e=new Engine(root); later=e.Data.Items.First();
        e.Pump();
        Assert(later.State=="Scheduled" && !later.Busy,"scheduled job restored, no early start");
        Until(e,()=>later.State=="Downloading");
        var watch=System.Diagnostics.Stopwatch.StartNew();
        Complete(e,later,data);
        Assert(watch.ElapsedMilliseconds>=1350,"aggregate rate cap");
        e.Data.LimitKB=0;
        var q=e.Add(url+"/slow/restart",root);
        Until(e,()=>q.Done>100000);
        e.Shutdown();
        while(q.Busy) Thread.Sleep(10);
        e=new Engine(root); q=e.Data.Items.First();
        Assert(q.State=="Paused" && q.Done>0,"shutdown preserves unfinished transfer");
        e.Resume(q); Complete(e,q,data);
        var expected=File.ReadAllBytes(Path.Combine(root,"big"));
        long[] times=new long[2];
        for(int mode=0;mode<2;mode++){
            e.Data.Adaptive=mode==1;
            var job=e.Add(url+"/bench"+mode,root);
            watch.Restart();Complete(e,job,expected);
            times[mode]=watch.ElapsedMilliseconds;
            Assert(job.Parts==(mode==0?4:12),"range count "+job.Parts);
        }
        Console.WriteLine("Skewed server elapsed ms: fixed="+times[0]+" adaptive="+times[1]);
        var adaptive=e.Add(url+"/bench-resume",root);
        Until(e,()=>adaptive.Done>1000000);
        e.Pause(adaptive);while(adaptive.Busy)Thread.Sleep(10);
        e=new Engine(root);adaptive=e.Data.Items.First();
        e.Data.Connections=2;
        e.Resume(adaptive);Complete(e,adaptive,expected);
        Assert(adaptive.Parts==12,"preserve boundaries across changed connection count");
        var channel="relay-test-"+Guid.NewGuid().ToString("N");
        Job sent=null;
        BrowserBridge.Export(Path.Combine(root,"extension"));
        e.Data.Folder=root;
        BrowserBridge.Listen(channel,(link,messageId,automatic,name,length)=>sent=link==null?e.PauseBrowserCapture(messageId):e.AcceptBrowserLink(link,messageId,automatic,name,length),()=>{},id=>e.BrowserCaptureCompleted(id),e.BrowserQueue);
        Assert(Handoff(null,channel,null,"ping").Contains(Release.Label),"native host status without queue mutation");
        Assert(!Message("file:///C:/sample",channel),"reject local path");
        Assert(Handoff(null,channel,null,"open").Contains("true"),"open routes to the desktop");
        Assert(Handoff(url+"/item.zip",channel,"capture:1","unknown")==null &&
               Handoff(url+"/item.zip?token=1",channel,"capture:1","capture")==null &&
               Handoff(url+"/item.zip",channel,"invalid","capture")==null &&
               Handoff(url+"/item.zip",channel,null,"open")==null,"native request schema rejects unsupported actions and links");
        Assert(Handoff(url+"/tone.wav",channel,"capture:wave:fixture","media",name:"tone.wav")!=null,"PCM media accepted");
        var wave=sent;
        Until(e,()=>!wave.Busy && wave.State=="Completed");
        Assert(wave.Events.Contains("8000 Hz") && wave.Events.Contains("0.1 s") && new FileInfo(wave.Output).Length==1644,"PCM analysis and original output");
        string decoder=Environment.GetEnvironmentVariable("RELAY_TEST_WAVE_DECODER");
        if(!String.IsNullOrEmpty(decoder)){
            var verify=typeof(Engine).GetMethod("VerifyWave",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            string decoded=(string)verify.Invoke(null,new object[]{wave,wave.Output,decoder});
            using(var sha=System.Security.Cryptography.SHA256.Create())
                Assert(decoded=="Decoded audio SHA256="+BitConverter.ToString(sha.ComputeHash(new byte[1600])).Replace("-","").ToLowerInvariant(),"verified optional PCM decoder output");
        }
        var captured=Handoff(url+"/attachment?id=12",channel,"capture:automatic","capture",name:"resolved.zip",
            size:data.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Assert(captured.Contains("Standard") && captured.Contains("resolved.zip"),"HTTP browser capture uses resolved metadata");
        var collision=Handoff(url+"/attachment?id=12",channel,"capture:automatic","capture",true,name:"resolved.zip",size:"1");
        Assert(collision.Contains("\"code\":\"conflict\"") &&
            e.Data.Items.Count(j=>j.BrowserRequestId=="capture:automatic")==1,
            "conflicting capture metadata never acknowledges or creates another job");
        Assert(Handoff(null,channel,"capture:automatic","checkCapture").Contains("\"completed\":false"),"queued capture is not confirmed");
        var capturedJob=sent;
        var snapshot=Handoff(null,channel,"capture:automatic","queueStatus");
        Assert(snapshot.Contains("\"done\":0") && !snapshot.Contains("/attachment") && !snapshot.Contains("resolved.zip"),
            "queue status discloses only progress for the accepted request");
        Assert(Handoff(null,channel,"capture:unknown","queueStatus",true).Contains("missing"),"unknown queue request rejected");
        Complete(e,capturedJob,data);
        Assert(Handoff(null,channel,"capture:automatic","queueCancel",true).Contains("blocked") &&
            File.Exists(capturedJob.Output),"popup cannot delete completed output");
        Assert(Handoff(null,channel,"capture:automatic","checkCapture").Contains("\"completed\":true"),"completed browser capture is confirmed");
        int afterAutomatic=e.Data.Items.Count;
        Assert(Handoff(url+"/attachment?id=12",channel,"capture:duplicate","capture",true).Contains("duplicate") &&
            e.Data.Items.Count==afterAutomatic,"duplicate automatic URL does not create a second Relay job");
        e.Archive(new[]{capturedJob});
        Assert(Handoff(null,channel,"capture:automatic","checkCapture").Contains("\"completed\":true"),"archived capture is confirmed while its output exists");
        File.Delete(capturedJob.Output);
        Assert(Handoff(null,channel,"capture:automatic","checkCapture").Contains("\"completed\":false"),"missing browser capture output is not confirmed");
        e.Restore(capturedJob);
        Assert(Handoff(null,channel,"capture:missing","pauseCapture",true).Contains("missing"),"missing browser capture can be handed back");
        e.Remove(e.Data.Items.Single(j=>j.BrowserRequestId=="capture:automatic"));
        Assert(Handoff(url+"/attachment",channel,"capture:unsafe-name","capture",name:"..\\outside.zip")==null,
            "browser filename cannot supply a destination path");
        Assert(Handoff(url+"/wrong-size?id=1",channel,"capture:wrong-size","capture",size:"1")!=null,"capture declared size");
        var mismatch=sent;
        Until(e,()=>!mismatch.Busy && mismatch.State=="Failed");
        Assert(!File.Exists(mismatch.Output) && mismatch.Error.Contains("size changed"),"changed browser response size is withheld");
        e.Remove(mismatch);
        Assert(Handoff(url+"/redirect",channel,"capture:re-redirect","capture")!=null,"accept the observed browser URL only");
        var redirect=sent;
        Until(e,()=>!redirect.Busy && redirect.State=="Failed");
        Assert(!File.Exists(redirect.Output),"additional desktop redirect is withheld");
        e.Remove(redirect);
        Assert(Handoff(url+"/signin",channel,"capture:signin","capture")!=null,"accept direct browser URL for verification");
        var login=sent;
        e.Resume(login);
        Until(e,()=>!login.Busy && login.State=="Failed");
        Assert(!File.Exists(login.Output) && login.Error.Contains("web page"),"browser sign-in page is withheld");
        e.Remove(login);
        Assert(Message(url+"/bridge.pdf",channel),"browser native messaging to queue");
        Complete(e,sent,data);
        e.Data.HoldBrowser=true;
        int countBefore=e.Data.Items.Count;
        string address=url+"/item.zip?private=secret",key="capture:91:2026-12-21T10:00:00.000Z";
        var receipt=Handoff(address,channel,key);
        Assert(receipt!=null && receipt.Contains("item.zip") && receipt.Contains("Paused") && !receipt.Contains("secret"),"handoff receipt reports disposition without URL");
        e=new Engine(root);
        Assert(Handoff(address,channel,key)==receipt && e.Data.Items.Count==countBefore+1,"handoff replay across restart does not duplicate");
        Assert(Handoff(url+"/other.zip",channel,key)==null && e.Data.Items.Count==countBefore+1,"reject ID reused for another link");
        e.Resume(sent);
        Assert(Handoff(null,channel,"unrelated","pauseCapture")==null && sent.State=="Queued","handback rejects unrelated request");
        Assert(Handoff(null,channel,key,"pauseCapture").Contains("Paused") && sent.State=="Paused","browser handback waits for a paused job");
        e.Data.HoldBrowser=false;
        e.Remove(sent);
        Assert(Tools.Expand(url+"/x-*.zip",1,3,3)[1].EndsWith("002.zip"),"numbered batch");
        Assert(Tools.Links(url+"/a "+url+"/b "+url+"/b").Length==2,"link extraction");
        var night=new QueueRule{Name="Night",Days="1",From=1320,Until=120,Timed=true,Slots=1};
        var monday=new DateTime(2026,1,5,22,0,0);
        Assert(night.Open(monday)&&night.Open(monday.AddHours(3))&&!night.Open(monday.AddHours(4))&&!night.Open(monday.AddDays(1)),"overnight weekly rule");
        night.Timed=false;night.Held=true;e.Data.Queues.Add(night);
        e.Data.Folder=root;e.Data.AutoFolders=true;
        var one=e.Add(url+"/slow/paper.pdf",root,null,null,"Night");
        var two=e.Add(url+"/slow/first.pdf",root,null,null,"Night");
        e.Edit(two,two.Url,two.Name,"Night",2,0,"priority test",Tools.Digest(Path.Combine(root,"fixture")));
        e.Pump(); Assert(!one.Busy&&!two.Busy && one.Folder==Path.Combine(root,"Documents"),"hold and route");
        night.Held=false;e.Pump();
        Assert(two.Busy&&!one.Busy,"priority and queue slots");
        Complete(e,two,data);Complete(e,one,data);
        var wrong=e.Add(url+"/wrong.pdf",root);
        e.Edit(wrong,wrong.Url,wrong.Name,"Main",1,0,"",new string('0',64));
        Until(e,()=>wrong.State=="Failed"&&!wrong.Busy);
        Assert(!File.Exists(wrong.Output)&&wrong.Error.Contains("SHA"),"hash failure withholds output");
        e.Edit(wrong,wrong.Url,"updated.pdf","Night",1,0,"new link",expectedHash);
        var corrected=e.SeparateCopy(wrong,url+"/fresh.pdf");
        Complete(e,corrected,data);
        e=new Engine(root);Assert(e.Data.Queues.Count==2&&e.Data.Categories.Count==7&&e.Data.Items.First().Note=="new link","upgrade preferences persist");
        Complete(e,e.Add(args[2],root),data);
        e.Data.Proxy=url;
        Complete(e,e.Add("http://fixture.invalid/through-proxy",root),data);
        e.Data.Proxy="";
        Job limited=e.Add(url+"/limited",root);
        e.Edit(limited,limited.Url,limited.Name,"Main",1,1600,"","");
        watch.Restart();Complete(e,limited,data);
        Assert(watch.ElapsedMilliseconds>1400,"per-file speed cap");
        var list=Enumerable.Range(1,50).Select(i=>Engine.Parse(url+"/list-"+i)).ToList();
        list.Add(list[1]);
        Assert(e.AddList(list.ToArray(),root,null,null,"Night",true,true).Count==50,"batch de-duplication");
        Assert(new Engine(root).Data.Items.Take(50).All(item=>item.State=="Paused" && item.Group=="Night"),"batch saved");
        e.Data.Connections=32;
        var large=e.Add(url+"/large",root);
        Complete(e,large,expected.Concat(expected).ToArray());
        Assert(large.Parts==32,"32 parallel ranges");
        Assert(File.Exists(large.Output),"output retained");
        e.Archive(new[]{large});e=new Engine(root);
        Assert(e.Data.History.Count==1 && File.Exists(large.Output),"archive survives restart");
        e.Restore(e.Data.History.First());
        Assert(e.Data.History.Count==0 && e.Data.Items.First().Id==large.Id,"restore history");
        e.Data.LimitWindow=true; e.Data.WindowLimit=1800;e.Data.LimitKB=0;
        e.Data.WindowStart=1380;e.Data.WindowEnd=75;
        Assert(e.LimitAt(monday)==0 && e.LimitAt(monday.AddHours(1))==1800 &&
          e.LimitAt(monday.AddHours(3))==1800 && e.LimitAt(monday.AddHours(3.25))==0,"scheduled speed including midnight and boundaries");
        e.Data.WindowStart=0;e.Data.WindowEnd=0;
        var timed=e.Add(url+"/timed",root);
        watch.Restart();Complete(e,timed,data);
        Assert(watch.ElapsedMilliseconds>1200,"scheduled speed measured");
        e.Data.LimitWindow=false;e.Data.ReserveMB=1000000;
        var disk=e.Add(url+"/disk",root);
        Until(e,()=>disk.State=="Failed"&&!disk.Busy);
        Assert(disk.Error.Contains("reserve")&&!File.Exists(disk.Output),"disk reserve prevents publication");
        e.Data.ReserveMB=0;e.Data.Parallel=3;e.Data.PerHost=1;e.Data.Connections=2;
        var same=e.Add(url+"/slow/same1",root);var next=e.Add(url+"/slow/same2",root);
        e.Pump();Assert(same.Busy&&!next.Busy,"per-site cap");
        e.Pause(next);Complete(e,same,data);
        e.Data.ResumeOnOpen=true;
        var rejoin=e.Add(url+"/slow/rejoin",root);Until(e,()=>rejoin.Done>60000);e.Shutdown();
        while(rejoin.Busy)Thread.Sleep(10);
        e=new Engine(root);rejoin=e.Data.Items.First();
        Assert(rejoin.State=="Queued"&&rejoin.Done>0,"automatic resume after shutdown");
        Complete(e,rejoin,data);
        Complete(e,e.Add(url+"/redirect",root),data);
        Complete(e,e.Add(url+"/unknown",root),data);
        e.Data.Retries=0;
        var missing=e.Add(url+"/404",root);
        Until(e,()=>missing.State=="Failed"&&!missing.Busy);
        Assert(!File.Exists(missing.Output),"HTTP error withheld");
        var refused=e.Inspect(url+"/refuse-range");
        Assert(refused.Item1==data.Length&&!refused.Item2,"metadata fallback on range rejection");
        Complete(e,e.Add(url+"/refuse-range",root),data);
        e.Data.PerHost=3;e.Data.Parallel=3;
        var study=new QueueRule{Name="Study",Slots=2,LimitKB=1900};
        e.Data.Queues.Add(study);
        var qa=e.Add(url+"/qa",root,null,null,study.Name);
        var qb=e.Add(url+"/qb",root,null,null,study.Name);
        watch.Restart();e.Pump();Assert(qa.Busy&&qb.Busy,"shared queue concurrency");
        Complete(e,qa,data);Complete(e,qb,data);
        Assert(watch.ElapsedMilliseconds>=2800,"combined queue speed cap");
        Assert(new Engine(root).Rule("Study").LimitKB==1900,"queue cap saved");
        e.Shutdown();
        if(Environment.GetEnvironmentVariable("RELAY_TRIALS")=="100"){
            var rand=new Random(810);
            for(int n=0;n<100;n++){
                string dir=Path.Combine(root,"trial-"+n);
                var engine=new Engine(dir);
                var job=engine.Add(url+"/trial-"+n,dir,null,null,"Main",true);
                job.Parts=4;job.Total=262144;job.Source=job.Url;job.Validator="\"test\"";
                Directory.CreateDirectory(job.Temp);
                for(int i=0;i<4;i++){
                    int count=i==0?65536:rand.Next(0,65536);
                    File.WriteAllBytes(job.Piece(i),data.Skip(i*65536).Take(count).ToArray());
                }
                engine.Save();
                engine=new Engine(dir);job=engine.Data.Items.Single();
                engine.Resume(job);Complete(engine,job,data.Take(262144).ToArray());
                engine.Shutdown();
            }
        }
    }
}
