using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Windows.Forms;
using System.Reflection;
using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.Win32;
[assembly: AssemblyTitle("Relay Setup")]
[assembly: AssemblyProduct("Relay 9")]

class RelaySetup {
    static string app, setup, desktop, menu, key, root;
    static string sample;
    static string self = Application.ExecutablePath;
    static bool test;
    static string Hash(byte[] data) {
        using(var sha=SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(data));
    }
    static string Folder(Environment.SpecialFolder location) {
        string path=Environment.GetFolderPath(location);
        if(String.IsNullOrEmpty(path)) throw new IOException("Unable to locate "+location);
        return path;
    }
    static void Paths() {
        string uid="RelayTest-"+Guid.NewGuid().ToString("N");
        root=test?Path.Combine(Path.GetTempPath(),uid):Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData),"Programs",Release.Profile);
        app=Path.Combine(root,"Relay.exe");
        sample=Path.Combine(root,"Relay.Hyperion.exe");
        setup=Path.Combine(root,"RelaySetup.exe");
        desktop=Path.Combine(test?root:Folder(Environment.SpecialFolder.DesktopDirectory),Release.Product+".lnk");
        menu=Path.Combine(test?root:Folder(Environment.SpecialFolder.Programs),Release.Product+".lnk");
        key=test?@"Software\"+uid:@"Software\Microsoft\Windows\CurrentVersion\Uninstall\"+Release.Profile;
    }
    static dynamic Link(string path) {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        return shell.CreateShortcut(path);
    }
    static bool Owned(string path) {
        return File.Exists(path) && String.Equals((string)Link(path).TargetPath,app,StringComparison.OrdinalIgnoreCase);
    }
    static void Shortcut(string path) {
        if(File.Exists(path))return;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        dynamic link=Link(path);
        link.TargetPath=app;
        link.WorkingDirectory=root;
        link.IconLocation=app+",0";
        link.Description="Relay 9";
        link.Save();
    }
    static byte[] Sample() {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Relay.sample.gz")){
            if(stream==null)return null;
            using(var gzip=new GZipStream(stream,CompressionMode.Decompress))
            using(var data=new MemoryStream()) {
                gzip.CopyTo(data);
                return data.ToArray();
            }
        }
    }
    static byte[] Payload() {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Relay.payload"))
        using(var buffer=new MemoryStream()) {
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
    static void Verify(string path,byte[] data) {
        if(File.Exists(path) && Hash(File.ReadAllBytes(path))!=Hash(data))
            throw new IOException("A different file already exists at "+path+". No replacement was made.");
    }
    static void Write(string path,byte[] data) {
        if(File.Exists(path))return;
        using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write)) f.Write(data,0,data.Length);
    }
#if RELAY_STABLE94
    // Published 9.4.0 desktop, installer and worker hashes, by architecture.
    static readonly string[] Stable940Hashes=Release.Architecture=="arm64"?new[]{
        "2AAB606190B66F49FA332A4AD3263C4969B63B3030984F5EE972B46AAB7951FE",
        "996486E77E5B7BDD031D93540A3202AE4F9EEC822E91BBFBA8E29FECBCFE9496",
        "50ECEB3CC63E2F121150D9DBE2B9B32E9593C1E6ECB9EFCD0B4496D983542CAC"
    }:Release.Architecture=="x64"?new[]{
        "8A23F7E3CA0E574DEBFE0B41FDD970236C370F8D8F543898747226B6204FC38E",
        "EF0E0064D3554C77B3DEEC4DE63EF45662A3623C243B84833BD1AA3F8291E0BD",
        "DE3DE6B910B166F0F5E9155F5F49D74EE6EA053A79AC2B385D3916D0F87EE06E"
    }:new[]{
        "151D14E3648D783F56188AF4A7278D3ED8D29F6E5E7EC0945C32E26E4C0B4467",
        "8C0E5DCAC05018E63E1DF866A4C46C57BF6394676629BB8569D7D74BD2235E02",
        "7D8F9260BBEBDA016254BA44E5A26F4E25DF9F20AACB520D4E4BBFBC775ECE75"
    };
#endif
    static bool Upgradeable(string path,byte[] current,string v1Hash) {
        if(!File.Exists(path))return false;
        var bytes=File.ReadAllBytes(path);
        if(Hash(bytes)==Hash(current))return false;
        string actual=BitConverter.ToString(Convert.FromBase64String(Hash(bytes))).Replace("-","");
#if RELAY_STABLE94
        if(actual==Stable940Hashes[path==app?0:1])return true;
#endif
        string v11=path==app?"3475DF3E45B20DFE0E056FB694D885B9D5A0255F70074826BBC7584FFFBAE793":"414BEF11399EDA481F335B5FD35F9ACAACCEDEAF38AF0662451F6EF4D6D2801E";
        string v20=path==app?"C1D2854782AB0461C9AA128E8B756716782D5D4F1F5E46A503085D857DD66EA3":"CCC6789E69892949DFF30910BA868C5707C962E3FE93109031FE066C6677F6F3";
        string v30=path==app?"BB47AE1A0A3B3CEF1DD70A5E7B8A28DA7C7639DEFD06BAC7702CB88B63DDE414":"377C6AE0918317E50844C3146F28831A1684C638031A05FDECB73C5757E32140";
        string v40=path==app?"9164ACB26EAB1B8EAE4F834E52F7D9D78C73629B0973ABD39591A4F1DD1995E7":"73AD35D16FB6459788EAA76B96CB0590F8C1F7FA198F0DA3492819232045C158";
        string v50=path==app?"2AA0A8E4046030C1A7B3543A3A9597038A7B0908E4AE64F7A167AC4421DF35A6":"AAF4E8AF66819A8D4BDFA536E0665150F6A7E7D4B4B6B59C3073F59B7CA9A0E2";
        string v51=path==app?"258C174D4ADD19C2C86EF7673E05DFC58982452DD29B1C835AF9FFE24F21FDCC":"63F5878D20B7EE181B1A5C350884D303C706E339C3969D14432E562387FA7423";
        string v60=path==app?"15477E0C23B85C860FD7207612616C914991B3031BA11ABCE86BF461ED4AB9E8":"9416071040EF2709CD6495516D7A39A42D2C80A8B115CA99419CDF633A5E2CBB";
        string v70=path==app?"C9A6375C82B6B315EF446F60494C54CC04D839478C5D4D2D95FF0FD71E1635C4":"53F11F2A3EC029C7B7F674BAB2BB0CBF846F406B977409B62167930668A12401";
        // Published v8.0.0 and two known local builds.
        // Published 9.1 Stable payloads, identified by their release installer digests.
        string stable91x64=path==app?"507AC004AB840DA377F6B1CD390549B7EF37F5025C6F775DC3FBBF6A1FFFB59E":"E88F48091FF555D1704AFD4F996E3CFD1131C8EC1FA21DEE10B68989D3E1E7F6";
        string stable91x86=path==app?"7BF2F0A9D2DFC3CAD683D1A8409AB085678CEC1D55FB0D1A7D41087FBFA2DE59":"17AF30ABEB97DEE512620F19EF395DC4A0306F1B9D106C8D1E598A23DBBEFBB5";
        if(actual==stable91x64 || actual==stable91x86)return true;
        string v80=path==app?"14F2F4E5567862C253B1D552E2B5E9813816EF8B1C72AE450207248652E9F391":"B9D7FE48409746E3FA75D1276960F39BDA94794DB02B5E1E11AA923CBC804349";
        string v80Local=path==app?"88EA82A30A4AD62594B3418194093487992E474A46EEC141C68C00B76DC853B2":"D5856490C5E86010F059EAE9DD6B9D022B2069770F728B3B757C84032D4B23E3";
        string v80Workspace=path==app?"27368BB65E461E4EBD60966AEF42C17A6DF8161E25495DEDA3A4BB239032EBD1":"BE4AA2BFD0017D46E4542AD47D3DC432E161B3420D199237E2AC62EB7C0E6A16";
        string v81Beta1=path==app?"6F9A9F5E4D6B412B13123DD1D14C4D23B51B6B9D3188A03740F7173119593286":"3DFF447C32B4932E6DE3EAED972E77F563F6407205CA2BFEF75E12B8344CD8C4";
        string v82x64=path==app?"41B882BDD1723502B9012A66EE9FD5CB51F576574D31E3CC51C51AC350C1B8FD":"88FF12A50D5CB363C8155AC607F516A96B0A531B15E361E3B845C539BA0330EF";
        string v82x86=path==app?"91B301D9FD391844057D92FF1988EF676C06C621BBF8902A01B22D39EC04807F":"8DB1DB2D4506A8061FE1204C4F77404F61DEB1998941AAFE469D83CE6C47F834";
        // Published and locally distributed Dev 2 through Dev 7 packages.
        if(Array.IndexOf(path==app?new[]{
            "8D34B25287CC14FADC78FB99C0F598C17D11746336886C98ECF1EFAB6AF338BD",
            "2FE487CD1B12DAF11D0615E7E0E984C7F698ABC656579D38808578E3F12F2589",
            "F20B206D01DB6BCE802F2263C447172CB49B36F72786A1C367D73877487413F0",
            "7EF2D0660A7C1969C9FD8594F4C53DE3A32248BD4898F323803E0B448B6233B0",
            "EF048F0CC01C9928A368478F097984DBE47BA1CF2A12DAFF944373876E35D6E0",
            "A2428B7B86FEFC13767381B6A51B490CD7898529D67A28C4059B41F77C540083",
            "DB4FA66DCC7469F20B58066A9C04B86F5AF0FC5B6B21CD32B97908174EA950FF",
            "9F5D990EE8166E46ECC07846CEA91FA1087365BD8D0F7FF76D86081C0D3C6AAC",
            "D0E607BA1904F00653642C305FE9AFB26922BE261705C7C186BAD70F056C9CE1",
            "0AC4E9A71385F30E77BB3EE2C6D50359DF0CD7129F2C3EA22CF522628B6890CB",
            "C2A398E1D4AF3ACA50ECCC8690D1EE88AFBE45791B86CC9182752BCADDCF663C",
            "092F27793A617462430C069386DFA97C810DDB612A3A19306D251626D77BE8B5",
            "0C08188064ED25E9B2296DACDB1C94075673BA72C187C656C9F2C84E390D66F1",
            "319DFA124B3A79AF1CD2EE1B9DDCB218E517E800F2E5AEEE15870A12C7361CF3",
            "BCB3AEE71202BD7A884AA73F8DF0C11C099CEBEC2200F1C862ADB1A84B03D1B3",
            "9BEE5193BB2D50ACF777CED9EC097BACC86A89B4ABD9172C1810FC4485F0893C",
            "5117C974B1E4AA4EA3A0B7947F01448D7A5DB0E9802D6F9E2F94248F82FF8B07",
            "DA9704059795677B475AF90153D9B642860FEB71C2B0B7652322C642A5DDA1A3"}:new[]{
            "506419F4B1D09D13A492A6FBEA2902E1E5AFC718F8AFAAF9C1D8115E87D5F9D7",
            "ABDDFEE91F66A241D2D5820A359DFC5761562C9275E2FCD59D4F72F0BE90108F",
            "43E2523D338B1EF2A2E0769265B79C451467C58856CB85ABFB96EE9418FF601D",
            "7DABA72DD34EB9D1BEF806213C88A9B4DC69665E4DF2DCBAE73D7943FB66DC30",
            "00FCF76BA325018B63A955AD942643B200F625EC1EA35C01532AFAD51659B779",
            "80361970117ED39B53C3560F450457B7A630EEB27CE75F6FC4CF491C1F99AE79",
            "3F77F56FDF36050A369B1179C6063935D18436C17EC466C810ED54A5FBF79E1F",
            "688B7F38D2DBEBA6343ECA6C1019ED557D463C4E3FBF304CB1B36C2AA6655DF2",
            "ED428E46BB3D4B3353A26315B641311D0595E63FC45ABEA952AC2978C871F7E4",
            "BB95FF08C5FC303C2FF46FAA84EA2EF0CE8053AD0BA67F44FB364F2141312D7B",
            "3356F397767C7926347D7A4A422BBB276AE93C31A96638B4C480FC542FFFBB50",
            "A58061148B8606535DBF8811049CC3C5D8993533F72C32A0AB9E89BE17C3BBEC",
            "6D7AE787E984A0E7751DDA50F0325D4D06E0923E71F1308B074E718AD77DABDF",
            "2C9B8AEA1FD87F71468690C3026DC7BA92338EBACF35145DA67D8C23B4506831",
            "A8506E61083625A98F1FAF417AF47D0635B5A1A21018F0FC14E5F82D07F53F7B",
            "AE4D530FD54666BC6948A2C15ED840D7B50EA3957D535F1DD3407978FFD03EF3",
            "21E07DB7FBD27E59924A8ED9FE7D1EA81CFB733BFA4A11C6CE3974CFABFDDC29",
            "4AB3351ACAFD9F26C31F3134E901C78EB182C6883769BF3B2AD845FD40F4E672"},actual)>=0)return true;
        string dev1x64=path==app?"8FC1C58359F22D59BBCD77D91EC2AC82201B8281E9056EEF4323FE2DC3883F1B":"C0B508BAD2840FCC2DCF5C1DD6624E5587D0DD78CA9E22C46950DF57E1D490C7";
        string dev1x86=path==app?"B912309591EB0AEFAB615CFE51317DB2A2BB58BB866CE1DACEF382E1B92B6B2F":"17DAEC86991B30E890D770EFFAA1B58037A43FEF3F2F954160ACC0A023C3C523";
        if(actual!=dev1x64 && actual!=dev1x86 && actual!=v82x64 && actual!=v82x86 && actual!=v81Beta1 && actual!=v80 && actual!=v80Local && actual!=v80Workspace && actual!=v70 && actual!=v60 && actual!=v51 && actual!=v1Hash && actual!=v11 && actual!=v20 && actual!=v30 && actual!=v40 && actual!=v50)throw new IOException("Unknown version at "+path+". Existing files were preserved.");
        return true;
    }
    static void Replace(string path,byte[] bytes,string backup){
        string next=backup+".new";
        try {
            Write(next,bytes);
            File.Replace(next,path,backup);
        } finally {if(File.Exists(next))File.Delete(next);}
    }
    static void Install(bool addDesktop) {
        var bytes=Payload();
        var preview=Sample();
        bool hadSample=File.Exists(sample);
        bool replaceSample=false;
        if(preview!=null && hadSample){
            var previous=File.ReadAllBytes(sample);
            replaceSample=Hash(previous)!=Hash(preview);
            string digest=BitConverter.ToString(Convert.FromBase64String(Hash(previous))).Replace("-","");
            if(replaceSample
#if RELAY_STABLE94
                && digest!=Stable940Hashes[2]
#endif
                && Array.IndexOf(new[]{
            "8CBF2940AA5ADA0C9A4DE9FB5E3FE47F1DDC7396D8D11CF59D393BF20B2085D5",
            "ECBF0F0A57471FE72DC13DB870710C83C7065ED89D32B6B9E52F3605183D79E4",
            "E94510A608A26694E6C8FB69EAE6E83A3D47FE8779D769B3AF67B8989CFCB461",
            "1D75D006FD6399FC1C975E0A80D5F5D0206D5C04B42CB38DEF57A7046831D2FB",
            "507E2EF69EEAF52B78AA4876E7524EA10DA7ACA4360FB20850AF9D51861ABDD4",
            "237F0E38E9B8B24DFF85B836D4D7B82095E22797B6BDF82B782E326FE6FA4A5C",
            "C7295A9F94A13658A9F444DD6E66CEFA2987BE208238A71492EAD583BBC6A9A1",
            "9DE4017EA25B81C90CEC997708B57771D88B01CDD7469E5682A43916B3646075",
            "4A524309CD97EA14E2DF2403809DB33C6A0CB3B7D9CA2FC7E2F2C8EEB2458254",
            "0C854331EA43DE344A93E6C503CCD73E1332F1E614EF05A819BBCAAD0AF83951",
            "377EE72A3F6CC8EC36BFD2DF6C2B5CB931DE99237CAD7EBEB72E3ADE6DA59D1E",
            "42EBAEE4392C16FF35026490BB51ACA71FD3248C49924B1EDB1F5BBEA56D86AA",
            "52871BFEEF5FA6D4240A7665540814170C3012854AC9C0B0567626ED6C20B0A5",
            "3560C2CC31ECE6474E2D2EDF44CAF51071FF014ACB1B9E9D6377AA1924A2952F",
            "19671EBA2B76D1190781EBFEEC7827ADB7420B8C37E289931A484198E5F9F5E1",
            "34774544B7A30549CB4DAE72F8001B5B307BC394F4042352FF3FE2608BD4B33C",
            "1E208E88E9958367569E18652446C4B05D1849BFE8DE0CE93BDC9E7CE8326A36",
            "B694F0C815ECDEE6FB5CD1F7C44D5EF2F16FC023C30FAC3D8DCC49BE63013B09",
            "215F5DDD211C712F4A317ED6ACCA9AED7FE91A73A67BE10C000A4FE02714A9D5",
            "B215191788DC8804E0EB424758EC5D451A69620C8A8DE0AEE7C428F5307421DF"},digest)<0 && digest!="E7A5283B8C63F6FB9CB7FA5259E2CBF89178D4466C174D8B500033A6EE79B84F" &&
               digest!="4A87E3D3572312843BBF8C9BE89CE090558016F0A961F53FB100B5E329F395CE")
                throw new IOException("Unknown Hyperion component. Existing files were preserved.");
        }
        var launcher=File.ReadAllBytes(self);
        Directory.CreateDirectory(root);
        if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new IOException("The installation folder is a link.");
        bool replaceApp=Upgradeable(app,bytes,"00B5236CAD2C1C5AE02B44DA535B24BAEAF23F7ECA4C786643C0C16D9113708B");
        bool replaceSetup=Upgradeable(setup,launcher,"44F6F8C9F6CC24BB9D2877B274F27E54DB5BB5523B7F5B8CFB90C2F11746320C");
        var suffix="."+Guid.NewGuid().ToString("N")+".bak";
        if(replaceApp) {
            using(var probe=new FileStream(app,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
        }
        using(var old=Registry.CurrentUser.OpenSubKey(key)) {
            if(old!=null && (string)old.GetValue("InstallLocation")!=root)throw new IOException("Another installation uses the same registration.");
        }
        bool hadApp=File.Exists(app),hadSetup=File.Exists(setup),hadMenu=File.Exists(menu),hadDesktop=File.Exists(desktop);
        try {
            if(replaceApp)Replace(app,bytes,app+suffix);else Write(app,bytes);
            if(replaceSetup)Replace(setup,launcher,setup+suffix);else Write(setup,launcher);
            if(replaceSample)Replace(sample,preview,sample+suffix);else if(preview!=null)Write(sample,preview);
            Shortcut(menu);
            if(addDesktop)Shortcut(desktop);
            using(var k=Registry.CurrentUser.CreateSubKey(key)){
                k.SetValue("DisplayName",Release.Product+" ("+Release.Architecture+")");
                k.SetValue("DisplayVersion",Release.Label);
                k.SetValue("DisplayIcon",app);
                k.SetValue("InstallLocation",root);
                k.SetValue("UninstallString","\""+setup+"\" /remove");
                k.SetValue("NoModify",1); k.SetValue("NoRepair",1);
                k.SetValue("EstimatedSize",(bytes.Length+launcher.Length+(preview==null?0:preview.Length)+1023)/1024);
            }
        } catch {
            if(File.Exists(sample+suffix))File.Replace(sample+suffix,sample,null);
            if(File.Exists(app+suffix))File.Replace(app+suffix,app,null);
            if(File.Exists(setup+suffix))File.Replace(setup+suffix,setup,null);
            if(!hadDesktop && Owned(desktop))File.Delete(desktop);
            if(preview!=null&&!hadSample&&File.Exists(sample)&&Hash(File.ReadAllBytes(sample))==Hash(preview))File.Delete(sample);
            if(!hadMenu && Owned(menu))File.Delete(menu);
            if(!hadSetup && File.Exists(setup) && Hash(File.ReadAllBytes(setup))==Hash(launcher))File.Delete(setup);
            if(!hadApp && File.Exists(app) && Hash(File.ReadAllBytes(app))==Hash(bytes))File.Delete(app);
            throw;
        }
        if(File.Exists(sample+suffix))File.Delete(sample+suffix);
        if(File.Exists(app+suffix))File.Delete(app+suffix);
        if(File.Exists(setup+suffix))File.Delete(setup+suffix);
    }
    static void Remove() {
        using(var k=Registry.CurrentUser.OpenSubKey(key)) {
            if(k==null || (string)k.GetValue("InstallLocation")!=root)throw new IOException("No matching installation was found.");
        }
        if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unexpected installation folder link.");
        Verify(app,Payload()); Verify(setup,File.ReadAllBytes(self));
        var preview=Sample();
        if(preview!=null){Verify(sample,preview);File.Delete(sample);}
        File.Delete(app);
        if(!test){
            string manifest=Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData),Release.Profile,"native-host.json");
            foreach(var browser in new[]{@"Google\Chrome",@"Microsoft\Edge",@"BraveSoftware\Brave-Browser"}){
                string branch=@"Software\"+browser+@"\NativeMessagingHosts\"+Release.Host;
                if((string)Registry.GetValue(@"HKEY_CURRENT_USER\"+branch,"",null)==manifest)
                    Registry.CurrentUser.DeleteSubKey(branch,false);
            }
        }
        if(Owned(menu))File.Delete(menu);
        if(Owned(desktop))File.Delete(desktop);
        if(String.Equals(self,setup,StringComparison.OrdinalIgnoreCase)) {
            // The running image stays locked until exit. Move it out of the program folder.
            File.Move(setup,Path.Combine(Path.GetTempPath(),"Relay-"+Guid.NewGuid().ToString("N")+".tmp"));
        } else File.Delete(setup);
        Registry.CurrentUser.DeleteSubKey(key,false);
        if(Directory.GetFileSystemEntries(root).Length==0)Directory.Delete(root);
    }
    static int Check(string fixture) {
        if(fixture!=null){
            Directory.CreateDirectory(root);
            if(File.Exists(Path.Combine(fixture,"Relay.Hyperion.exe")))File.Copy(Path.Combine(fixture,"Relay.Hyperion.exe"),sample);
            File.Copy(Path.Combine(fixture,"Relay.exe"),app);
            File.Copy(Path.Combine(fixture,"Relay-Setup.exe"),setup);
        }
        try {
            Install(true);
            Install(true);
            if(Sample()!=null) {
                if(!File.Exists(sample))return 5;
                Verify(sample,Sample());
                using(var p=Process.Start(new ProcessStartInfo(sample,"--sample"){UseShellExecute=false,CreateNoWindow=true})){
                    if(!p.WaitForExit(45000)||p.ExitCode!=0)return 6;
                }
            }
            using(var k=Registry.CurrentUser.OpenSubKey(key)){
                if(!Owned(menu)||!Owned(desktop)||Hash(Payload())!=Hash(File.ReadAllBytes(app)) ||
                   (string)k.GetValue("DisplayVersion")!=Release.Label || Hash(File.ReadAllBytes(setup))!=Hash(File.ReadAllBytes(self)) ||
                   (string)k.GetValue("UninstallString")!="\""+setup+"\" /remove")return 3;
            }
            Remove();
            if(Directory.Exists(root)||Registry.CurrentUser.OpenSubKey(key)!=null)return 4;
            return 0;
        } finally { Registry.CurrentUser.DeleteSubKey(key,false); }
    }
    [STAThread]
    static int Main(string[] args) {
        test=args.Length>=1 && args[0]=="/test";
        try {
            Paths();
            if(test)return Check(args.Length==2?args[1]:null);
            Application.EnableVisualStyles();
            if(args.Length==1 && args[0]=="/remove") {
                if(MessageBox.Show("Remove Relay? Your downloads, partial files and queue will be kept.","Uninstall Relay",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes) {
                    Remove();MessageBox.Show("Relay was removed.","Uninstall Relay");
                }
                return 0;
            }
            using(var f=new Form()){
                f.Text=Release.Product+"  ·  "+Release.Architecture; f.Icon=Icon.ExtractAssociatedIcon(self);
                f.StartPosition=FormStartPosition.CenterScreen; f.FormBorderStyle=FormBorderStyle.FixedDialog;
                f.MaximizeBox=false; f.MinimizeBox=false; f.BackColor=Color.White;
                f.Font=new Font("Segoe UI",10); f.ClientSize=new Size(530,326);
                f.AutoScaleDimensions=new SizeF(96,96); f.AutoScaleMode=AutoScaleMode.Dpi;
                var mark=new PictureBox{Image=f.Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(30,23,44,44)};
                var title=new Label{Text="Install Relay",Font=new Font("Segoe UI",17,FontStyle.Bold),ForeColor=Color.FromArgb(23,33,58),Bounds=new Rectangle(83,26,423,44)};
#if RELAY_RC || RELAY_RC94
                var info=new Label{Text="Installs alongside Relay Stable. On first launch, you can copy your existing library into the separate RC1 profile.",Bounds=new Rectangle(29,87,471,51)};
#elif RELAY_STABLE93 || RELAY_STABLE94
                var info=new Label{Text="Installs alongside earlier versions. On first launch, you can copy your existing library into Relay "+Release.Version+".",Bounds=new Rectangle(29,87,471,51)};
#elif RELAY_DEV
                var info=new Label{Text="Installs alongside Relay Stable. On first launch, you can copy your previous library into the separate 9.4 Dev profile.",Bounds=new Rectangle(29,87,471,51)};
#else
                var info=new Label{Text="Installs alongside Relay 8. New single HTTPS downloads use Hyperion. Relay can copy your 8.2 library on first launch.",Bounds=new Rectangle(29,87,471,51)};
#endif
                var path=new Label{Text=root,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(10,0,8,0),Bounds=new Rectangle(31,141,467,44),AutoEllipsis=true,ForeColor=Color.FromArgb(68,87,115),BackColor=Color.FromArgb(243,247,254),Font=new Font("Segoe UI",9)};
                var box=new CheckBox{Text="Create a desktop shortcut",Checked=true,Bounds=new Rectangle(32,198,430,30)};
                var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(253,259,104,40)};
                var go=new Button{Text="Install",BackColor=Color.FromArgb(22,99,218),ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Bounds=new Rectangle(369,259,129,40)};
                cancel.FlatStyle=FlatStyle.Flat;cancel.FlatAppearance.BorderColor=Color.FromArgb(216,225,239);
                go.FlatAppearance.BorderSize=0;go.Font=new Font("Segoe UI",10,FontStyle.Bold);
                if(File.Exists(app)){
                    title.Text="Update Relay to "+Release.Label;
                    info.Text="Close Relay before updating. Your queue, settings and partial downloads will be kept.";
                    go.Text="Update";
                } else title.Text="Install Relay "+Release.Label;
                bool ready=false;
                go.Click+=(s,e)=>{
                    try {
                        if(ready){Process.Start(app); f.Close();return;}
                        Install(box.Checked);
                        ready=true; title.Text="Relay is ready";info.Text="Open "+Release.Product+" from your Start menu.";
                        box.Visible=false;cancel.Text="Close";go.Text="Open Relay";
                    } catch(Exception ex) { MessageBox.Show(f,ex.Message,"Relay Setup",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
                };
                f.Controls.AddRange(new Control[]{mark,title,info,path,box,cancel,go});
                f.AcceptButton=go;f.CancelButton=cancel;
                Application.Run(f);
            }
            return 0;
        } catch(Exception ex){
            if(!test)MessageBox.Show(ex.Message,"Relay Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }
}
