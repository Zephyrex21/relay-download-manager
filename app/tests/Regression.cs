using System;
using System.IO;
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
        return failed;
    }
}
