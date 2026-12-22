using System;
using System.IO;
using System.Linq;
using Relay;

// Compiled against an actual 8.x assembly, not the new adapter.
class LegacyFixture {
    static int Main(string[] args) {
        var root=args[1];
        var e=new Engine(root);
        if(args[0]=="seed"){
            e.Data.Folder=root;
            e.Data.Dark=true;
            e.Data.Queues.Add(new QueueRule{Name="Study",Held=true});
            var j=e.Add("https://files.example.invalid/a.zip",root,null,null,"Study",true);
            j.Id="0123456789abcdef0123456789abcdef";
            j.AddedUtc=new DateTime(2026,1,1,12,0,0,DateTimeKind.Utc);
            j.Total=4096;j.Parts=2;j.Done=7;j.Note="Retain this note";
            j.Validator="\"fixture\"";j.Source=j.Url;
            Directory.CreateDirectory(j.Temp);
            File.WriteAllBytes(j.Piece(0),new byte[]{1,2,3,4});
            File.WriteAllBytes(j.Piece(1),new byte[]{5,6,7});
            var archived=e.Add("https://example.invalid/archive",root,"kept.txt",null,"Main",true);
            archived.Id="abcdef0123456789abcdef0123456789";
            archived.AddedUtc=j.AddedUtc;
            archived.State="Completed";
            e.Archive(new[]{archived});
#if RULES
            e.Data.DownloadRules.Add(new DownloadRule{Name="Books",Extensions="pdf",Queue="Study"});
#endif
            e.Save();
        }
        var item=e.Data.Items.Single();
        if(e.Data.History.Single().Name!="kept.txt" || !e.Data.Dark || item.Name!="a.zip" ||
           item.Note!="Retain this note" || !e.Rule("Study").Held || item.Group!="Study" ||
           item.Done!=7 || item.State!="Paused" || item.Validator!="\"fixture\"" ||
           !File.ReadAllBytes(item.Piece(1)).SequenceEqual(new byte[]{5,6,7}))return 1;
#if RULES
        if(e.Data.DownloadRules.Single().Name!="Books")return 1;
#endif
        Console.WriteLine("PASS legacy "+typeof(Engine).Assembly.GetName().Version+" "+args[0]);
        return 0;
    }
}
