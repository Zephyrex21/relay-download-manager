using System;
using System.IO;
using System.Linq;
using Relay;
class Regression {
    static int failed;
    static void Test(string name, Action<string> run,string root){
        string dir=Path.Combine(root,Guid.NewGuid().ToString("N"));
        try{run(dir);Console.WriteLine("PASS "+name);}
        catch(Exception ex){failed++;Console.WriteLine("FAIL "+name+" "+ex.Message);}
    }
    static void Need(bool ok){if(!ok)throw new Exception("Unexpected result");}
    static int Main(string[] args){
        string root=args[0];
        Test("filename collision still loads",dir=>{
            var e=new Engine(dir);var name=new string('x',156)+".zip";
            e.Add("https://example.invalid/a",dir,name,null,"Main",true);
            e.Add("https://example.invalid/b",dir,name,null,"Main",true);
            Need(new Engine(dir).Data.Items.Count==2);
        },root);
        Test("archived files count as duplicates only while present",dir=>{
            var e=new Engine(dir);
            var link=Engine.Parse("https://example.invalid/file.zip");
            var first=e.Add(link.AbsoluteUri,dir);
            File.WriteAllText(first.Output,"fixture");
            first.State="Completed";
            e.Archive(new[]{first});
            Need(e.PreviewRules(new[]{link},dir,null,"Main",true,null).Single().Duplicate);
            File.Delete(first.Output);
            Need(!e.PreviewRules(new[]{link},dir,null,"Main",true,null).Single().Duplicate);
        },root);
        Test("browser capture honors configured filename, size and destination rules",dir=>{
            var e=new Engine(dir);e.Data.Folder=dir;e.Data.HoldBrowser=true;
            var destination=Path.Combine(dir,"Installers");
            e.Data.Queues.Add(new QueueRule{Name="Packages"});
            e.Data.DownloadRules.Add(new DownloadRule{Name="Large packages",Extensions="msi",MinMB=8,
                Queue="Packages",Folder=destination,LimitKB=512});
            var result=e.AcceptBrowserLink("https://example.org/attachment","capture:rules-test",true,"setup.msi",10*1048576L);
            Need(result.Group=="Packages" && result.Folder==destination && result.LimitKB==512 && result.Name=="setup.msi");
            var unknown=e.AcceptBrowserLink("https://example.org/other","capture:rules-no-size",true,"other.msi");
            Need(unknown.Group=="Main" && unknown.Folder==dir);
        },root);
        Test("long names keep the extension",dir=>Need(Engine.Clean(new string('a',210)+".pdf").EndsWith(".pdf")),root);
        Test("surrogate pair at truncation point",dir=>{
            var e=new Engine(dir);
            e.Add("https://example.invalid/a",dir,new string('a',159)+"\ud83d\udcc1.pdf",null,"Main",true);
            Need(new Engine(dir).Data.Items.Count==1);
        },root);
        Test("unverified replacement preserves original across restart",dir=>{
            var e=new Engine(dir);
            var j=e.Add("https://example.invalid/a",dir,null,null,"Main",true);
            j.Parts=1;j.Total=1000;j.Done=40;j.Written[0]=40;
            Directory.CreateDirectory(j.Temp);File.WriteAllBytes(j.Piece(0),new byte[40]);
            e.Save();
            e.Edit(j,"https://example.invalid/b",j.Name,j.Group,1,0,"","");
            var saved=new Engine(dir).Data.Items[0];
            Need(saved.Url=="https://example.invalid/a" && saved.Done==40 && saved.Total==1000);
            Need(File.ReadAllBytes(saved.Piece(0)).Length==40);
        },root);
        Test("URL fragments do not duplicate transfers",dir=>{
            var e=new Engine(dir);
            Need(e.AddList(new[]{Engine.Parse("https://example.invalid/x#one"),Engine.Parse("https://example.invalid/x#two")},dir,null,null,"Main",true,true).Count==1);
        },root);
        Test("invalid edit leaves job intact",dir=>{
            var e=new Engine(dir);
            var j=e.Add("https://example.invalid/file",dir,null,null,"Main",true);
            try{e.Edit(j,j.Url,"changed","Missing",9,0,"","");}catch(ArgumentException){}
            Need(j.Name=="file"&&j.Priority==1&&j.Group=="Main");
        },root);
        Test("rules preview, precedence, duplicate and size boundaries",dir=>{
            var e=new Engine(dir);var d=e.Data;
            string dest=Path.Combine(dir,"Video");
            d.Queues.Add(new QueueRule{Name="Large"});
            var primary=new DownloadRule{Name="Movies",Domain="example.org",Extensions="mp4 .MOV",MinMB=2,MaxMB=3,Folder=dest,Queue="Large",LimitKB=512};
            primary.Validate(d);d.DownloadRules.Add(primary);
            d.DownloadRules.Add(new DownloadRule{Name="Everything",Extensions="mov",LimitKB=128});
            var links=new[]{"https://cdn.example.org/file.MOV","https://badexample.org/file.mov","https://cdn.example.org/file.MOV#fragment","https://example.org/a.txt"}.Select(Engine.Parse).ToArray();
            var unknown=e.PreviewRules(links,dir,null,"Main",true,null);
            Need(unknown[0].NeedsSize && unknown[0].LimitKB==128 && !unknown[1].NeedsSize && unknown[2].Duplicate);
            Need(!unknown[3].NeedsSize && unknown[3].LimitKB==0);
            var sizes=new System.Collections.Generic.Dictionary<string,long>();
            foreach(var size in new long[]{2097151,2097152,3145728,3145729}){
                sizes[links[0].AbsoluteUri]=size;
                var plan=e.PreviewRules(links,dir,null,"Main",true,sizes)[0];
                bool both=size>=2097152 && size<=3145728;
                Need(plan.Conflict==both && plan.LimitKB==(both?512:128));
            }
            Need(d.Items.Count==0 && !Directory.Exists(dest));
            primary.Enabled=false;
            Need(!e.PreviewRules(links,dir,null,"Main",true,null)[0].NeedsSize);
        },root);
        Test("rule routing and collision-safe undo survive restart",dir=>{
            var e=new Engine(dir);var d=e.Data;
            string dest=Path.Combine(dir,"Images");
            d.Queues.Add(new QueueRule{Name="Study"});
            d.DownloadRules.Add(new DownloadRule{Name="Artwork",Extensions="png",Folder=dest,Queue="Study",LimitKB=321});
            var links=new[]{Engine.Parse("https://example.org/file.png"),Engine.Parse("https://example.org/file.png")};
            var plans=e.PreviewRules(links,dir,null,"Main",true,null);
            var added=e.AddList(links,dir,null,null,"Main",true,true,null,plans);
            Need(added.Count==1 && Directory.Exists(dest));
            var restored=new Engine(dir);var job=restored.Data.Items.Single();
            Need(restored.Data.DownloadRules.Count==1 && job.CanUndoRule && job.State=="Paused" &&
                job.Group=="Study" && job.LimitKB==321 && job.Folder==dest);
            job.Done=1;
            try{restored.UndoRule(job);Need(false);}catch(InvalidOperationException){}
            job.Done=0;
            File.WriteAllText(Path.Combine(dir,"file.png"),"untouched");
            restored.UndoRule(job);
            var saved=new Engine(dir).Data.Items.Single();
            Need(!saved.CanUndoRule && saved.Group=="Main" && saved.LimitKB==0 && saved.Folder==dir && saved.Name=="file (2).png");
            Need(File.ReadAllText(Path.Combine(dir,"file.png"))=="untouched");
        },root);
        Test("invalid rules and stale plans fail safely",dir=>{
            var e=new Engine(dir);
            foreach(var rule in new[]{new DownloadRule{Domain="https://site/path",LimitKB=1},
                new DownloadRule{Extensions="pdf",Folder="relative"},new DownloadRule{Extensions="zip",Queue="Gone"},
                new DownloadRule{MinMB=7,MaxMB=1,LimitKB=4},new DownloadRule{Domain="a.b"},new DownloadRule{LimitKB=3}}){
                rule.Name="Test";
                try{rule.Validate(e.Data);Need(false);}catch(ArgumentException){}
            }
            e.Data.DownloadRules.Add(new DownloadRule{Name="Second",Extensions="png",LimitKB=4});
            var links=new[]{"https://example.org/document.pdf","https://example.org/image.png"}.Select(Engine.Parse).ToArray();
            var plans=e.PreviewRules(links,dir,null,"Main",true,null);
            e.Data.DownloadRules.Clear();
            try{e.AddList(links,dir,null,null,"Main",false,true,null,plans);Need(false);}catch(InvalidOperationException){}
            Need(e.Data.Items.Count==0);
        },root);
        return failed;
    }
}
