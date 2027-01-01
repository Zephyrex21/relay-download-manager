using System;
using System.IO;
using System.Linq;
using System.Windows;
using Relay;
class Upgrade {
    [STAThread] static void Main(string[] args){
        var engine=new Engine(args[0]);
#if V4 || V5 || V51 || V60 || V70 || V80 || V82
        if(typeof(Engine).Assembly.GetName().Version.Major>8)throw new Exception("Wrong legacy assembly");
        engine.Data.Folder=args[0];engine.Data.AccentIndex=1;
        engine.Data.Queues.Add(new QueueRule{Name="Study",Held=true});
        var job=engine.Add("https://example.invalid/sample.zip",args[0],null,null,"Study",true);
        job.Total=4096;job.Parts=1;job.Note="Retain this note";
        Directory.CreateDirectory(job.Temp);
        File.WriteAllBytes(job.Piece(0),new byte[]{1,2,3,4});
#if V80 || V82
        engine.Data.Dark=true;
        var archived=engine.Add("https://example.invalid/archive",args[0],"kept.txt",null,"Main",true);
        archived.State="Completed";
        File.WriteAllText(archived.Output,"retained");
        engine.Archive(new[]{archived});
#endif
        engine.Save();
#if V5
        string name=new string('b',156)+".zip";
        engine.Add("https://example.invalid/one",args[0],name,null,"Main",true);
        engine.Add("https://example.invalid/two",args[0],name,null,"Main",true);
#endif
        Console.WriteLine("PASS "+typeof(Engine).Assembly.GetName().Version+" saved a test library and partial file");
#else
#if STABLE94
        const string expectedVersion="9.4.1.0";
#elif DEV94
        const string expectedVersion="9.4.0.0";
#else
        const string expectedVersion="9.2.0.0";
#endif
        if(typeof(Engine).Assembly.GetName().Version.ToString()!=expectedVersion)throw new Exception("Wrong release assembly");
        string oldLibrary=null,oldPiece=null;
#if COPY82
        oldLibrary=Path.Combine(args[0],"library.xml");
        var original=File.ReadAllBytes(oldLibrary);
        oldPiece=engine.Data.Items.Single(i=>i.Group=="Study").Piece(0);
        engine=new Engine(args[1]);
        typeof(Engine).GetMethod("ImportStableLibrary",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)
            .Invoke(engine,new object[]{args[0],false});
        if(!File.ReadAllBytes(oldLibrary).SequenceEqual(original))throw new Exception("Source library changed");
#endif
        var job=engine.Data.Items.Single(i=>i.Group=="Study");
#if COPY82
        if(job.Piece(0)==oldPiece || !File.ReadAllBytes(oldPiece).SequenceEqual(new byte[]{1,2,3,4}))
            throw new Exception("The imported job shares or damaged the old partial");
#endif
#if FROM4
        if(job.AddedUtc!=DateTime.MinValue)throw new Exception("Unknown dates should stay unknown");
#elif FROM51 || FROM60 || FROM70 || FROM80 || FROM82
        if(job.AddedUtc==DateTime.MinValue)throw new Exception("Lost timestamp");
#else
        if(job.AddedUtc==DateTime.MinValue||engine.Data.Items.Count!=3||!engine.Data.Items.Any(i=>i.Name.Length>160))throw new Exception("Long legacy names");
#endif
        if(job.Done!=4||job.State!="Paused"||engine.Data.OpenView!="All downloads"||
           job.Note!="Retain this note"||job.Group!="Study"||!engine.Rule(job.Group).Held||engine.Data.AccentIndex!=1)throw new Exception("Migration failed");
#if FROM80 || FROM82
        if(!engine.Data.Dark || File.ReadAllText(engine.Data.History.Single().Output)!="retained")
            throw new Exception("Lost preferences or archive");
#endif
        var app=new Application();
        var window=new Desktop(engine,true);
        window.ContentRendered+=(s,e)=>{window.Close();};
        app.Run(window);
        var saved=new Engine(args.Length>1?args[1]:args[0]).Data.Items.Single(i=>i.Group=="Study");
        if(!File.ReadAllBytes(saved.Piece(0)).SequenceEqual(new byte[]{1,2,3,4})||saved.Done!=4)throw new Exception("Partial file changed");
        Console.WriteLine("PASS 9.0 release window rendered offscreen and preserved queue, partial bytes, note and accent after reload");
#endif
    }
}
