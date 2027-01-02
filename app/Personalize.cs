using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Web.Script.Serialization;
using Forms=System.Windows.Forms;

namespace Relay {
public partial class Desktop {
    DateTime lastBrowser;
    static string Ambient(string baseColor,double weight){
        var c=(Color)ColorConverter.ConvertFromString(baseColor);
        var a=(Color)ColorConverter.ConvertFromString(Accent());
        Func<byte,byte,byte> mix=(x,y)=>(byte)(x+(y-x)*weight);
        return String.Format("#{0:X2}{1:X2}{2:X2}",mix(c.R,a.R),mix(c.G,a.G),mix(c.B,a.B));
    }
    static void SetPalette(Library data){
        accent=Math.Max(0,Math.Min(7,data.AccentIndex));
        dark=data.Dark;
        if(data.FollowSystem){
            try{dark=Convert.ToInt32(Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)??1)==0;}
            catch(System.Security.SecurityException){}
            catch(UnauthorizedAccessException){}
        }
        if(accent==7 && System.Text.RegularExpressions.Regex.IsMatch(data.CustomColor??"","^#[A-Fa-f0-9]{6}$")){
            var c=System.Drawing.ColorTranslator.FromHtml(data.CustomColor);
            LightColors[7]=ColorVariant(c,false);DarkColors[7]=ColorVariant(c,true);
        }
    }
    static string ColorVariant(System.Drawing.Color c,bool light){
        double l=(c.R*.299+c.G*.587+c.B*.114);
        double f=light?Math.Max(0,(170-l)/Math.Max(1,255-l)):Math.Max(0,(l-114)/Math.Max(1,l));
        Func<int,int> mix=x=>(int)(x*(1-f)+(light?255:0)*f);
        return String.Format("#{0:X2}{1:X2}{2:X2}",mix(c.R),mix(c.G),mix(c.B));
    }
    FrameworkElement AppearancePanel(Library data,Action<int> mode,Action<int,string> color,CheckBox low){
        var windowGrid=GridOf(0,14,0,14,0);
        var windows=new List<Button>();var swatches=new List<Button>();var samples=new List<Border>();
        int theme=data.FollowSystem?2:data.Dark?1:0,index=Math.Max(0,Math.Min(7,data.AccentIndex));
        string custom=data.CustomColor;
        Action redraw=()=>{
            string selectedColor=index==7?ColorVariant(System.Drawing.ColorTranslator.FromHtml(custom),false):LightColors[index];
            for(int i=0;i<windows.Count;i++){
                var b=windows[i];b.BorderBrush=i==theme?B(selectedColor):B(line);
                b.Background=i==theme?B("#1A"+selectedColor.Substring(1)):Brushes.Transparent;
                samples[i].Background=B(selectedColor);
            }
            for(int i=0;i<swatches.Count;i++){
                var s=Stack();
                var circle=Box(i==index?Icon("check","#FEFFFF",18):i==7?Icon("pipette","#FEFFFF",17):null,
                    i==7?ColorVariant(System.Drawing.ColorTranslator.FromHtml(custom),false):LightColors[i],17);
                circle.Height=circle.Width=32;circle.HorizontalAlignment=HorizontalAlignment.Center;
                var outline=Box(circle,"Transparent",21);outline.Padding=new Thickness(3);outline.Width=42;
                outline.BorderThickness=new Thickness(2);outline.BorderBrush=i==index?circle.Background:Brushes.Transparent;
                var title=T(AccentNames[i],12,i==index?ink:muted,i==index);
                title.Margin=M(0,4);title.HorizontalAlignment=HorizontalAlignment.Center;
                s.Children.Add(outline);s.Children.Add(title);swatches[i].Content=s;
            }
        };
        for(int i=0;i<3;i++){
            int number=i;
            var name=new[]{"Light","Dark","Match system"}[i];
            var choice=Btn("",null,()=>{theme=number;mode(number);redraw();},false,true);
            choice.Name="Theme"+i;Accessible(choice,name);
            choice.Height=128;choice.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            choice.Padding=new Thickness(5);choice.BorderThickness=new Thickness(2);
            var p=Stack();var panel=Stack();panel.Margin=new Thickness(7);
            Func<string,string,Brush> fill=(a,b)=>{
                if(number<2)return B(number==0?a:b);
                var brush=Wash(a,b,18);
                brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(a),.46));
                brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(b),.46));return brush;
            };
            var header=GridOf(-1,0,-1);header.Height=10;header.Margin=M(0,0,0,5);
            var nameBar=Box(null,"Transparent",3);nameBar.Background=fill("#B2BED0","#55596A");nameBar.Height=5;Put(header,nameBar);
            var action=Box(null,"Transparent",3);samples.Add(action);Put(header,action,2);panel.Children.Add(header);
            var metrics=GridOf(-1.3,5,0,5,0);metrics.Height=22;metrics.Margin=M(0,0,0,5);
            for(int j=0;j<3;j++){
                var tile=Box(null,"Transparent",4);
                tile.Background=j==0?(Brush)Ocean():fill("#FDFDFF","#242636");Put(metrics,tile,2*j);
            }
            panel.Children.Add(metrics);
            var lines=Stack();lines.Margin=M(7,6,7,2);
            for(int n=0;n<2;n++){
                var item=Box(null,"Transparent",2);item.Height=5;item.Margin=M(0,0,n==0?0:14,4);
                item.Background=fill("#DEDFE9","#393A46");lines.Children.Add(item);
            }
            var main=Box(lines,"Transparent",5);main.Background=fill("#FDFDFF","#191A24");panel.Children.Add(main);
            var mock=Box(panel,"Transparent",8);mock.Height=85;mock.Background=number==2?Wash("#DDDFF0","#0D0F16",15):fill("#DDDFF0","#0D0F16");p.Children.Add(mock);
            var caption=T(name,13,ink,true);caption.Margin=M(3,5);p.Children.Add(caption);
            choice.Content=p;windows.Add(choice);Put(windowGrid,choice,i*2);
        }
        var palette=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=8,MaxWidth=620,HorizontalAlignment=HorizontalAlignment.Left};
        for(int i=0;i<8;i++){
            int n=i;
            var b=Btn("",null,()=>{
                if(n==7){
                    using(var picker=new Forms.ColorDialog{FullOpen=true,Color=System.Drawing.ColorTranslator.FromHtml(custom)}){
                        if(picker.ShowDialog()!=Forms.DialogResult.OK)return;
                        custom="#"+(picker.Color.ToArgb()&0xffffff).ToString("X6");
                    }
                }
                index=n;color(n,custom);redraw();
            },false,true);
            Accessible(b,AccentNames[i]);b.Name="Accent"+i;b.Height=70;b.MinWidth=58;b.Padding=M(3);
            swatches.Add(b);palette.Children.Add(b);
        }
        redraw();
        return GroupCard(FullField("Theme",windowGrid),FullField("Accent color",palette),
            SettingRow("Lightweight mode","Reduce graph updates and remove the toolbar shadow.",low));
    }
    void ToggleLimit(){SetLimit(engine.Data.LimitKB==0?Math.Max(1,engine.Data.SavedLimit):0);}
    static readonly string[] BandwidthProfiles={"Gaming","Streaming","Balanced","Maximum speed"};
    static int ProfileLimit(Library d,string profile){
        switch(profile){
            case "Gaming":return d.QuickC;
            case "Streaming":return d.QuickB;
            case "Balanced":return d.QuickA;
            case "Maximum speed":return 0;
            default:throw new ArgumentException("Choose a bandwidth profile.");
        }
    }
    void ApplyBandwidthProfile(string profile){SetLimit(ProfileLimit(engine.Data,profile));}
    void SetLimit(int value){
        engine.Update(()=>{var d=engine.Data;if(d.LimitKB>0)d.SavedLimit=d.LimitKB;d.LimitKB=value;});
        Tick();
    }
    void QuickLimits(FrameworkElement target){
        var d=engine.Data;var menu=Flyout(target);
        Action<string,Action> add=(title,action)=>{
            var item=new MenuItem{Header=title,Padding=M(9,5,10,5)};item.Click+=(s,e)=>Guard(action);menu.Items.Add(item);
        };
        add(d.LimitKB>0?"Turn off  ·  Ctrl+L":"Resume at "+Size(d.SavedLimit*1024L)+"/s  ·  Ctrl+L",ToggleLimit);
        menu.Items.Add(new Separator());
        foreach(int cap in new[]{d.QuickA,d.QuickB,d.QuickC}.Distinct()){
            int v=cap;add(Size(v*1024L)+"/s",()=>SetLimit(v));
        }
        menu.Items.Add(new Separator());
        foreach(var profile in BandwidthProfiles){
            var selected=profile;int cap=ProfileLimit(d,selected);
            add(selected+"  ·  "+(cap==0?"No global cap":Size(cap*1024L)+"/s"),()=>ApplyBandwidthProfile(selected));
        }
        menu.Items.Add(new Separator());add("Speed & queues…",()=>SettingsHome(3));menu.IsOpen=true;
    }
    static FrameworkElement Keys(string chord){
        var p=Stack(true);
        foreach(string part in chord.Split(' ')){
            var box=Box(T(part,12,muted,true),MutedFill(),5,Edge());box.Padding=M(7,3,7,4);box.Margin=M(5);p.Children.Add(box);
        }
        return p;
    }
    static void Chime(int type,int volume){
        if(volume<=0)return;
        System.Threading.Tasks.Task.Run(()=>{
            try{
                var notes=new[]{new[]{659,988},new[]{523,392},new[]{523,659,784}}[type];
                using(var memory=new MemoryStream())using(var data=new BinaryWriter(memory)){
                    int count=3600,len=count*notes.Length*2;
                    data.Write(0x46464952);data.Write(36+len);data.Write(0x45564157);data.Write(0x20746D66);data.Write(16);
                    data.Write((short)1);data.Write((short)1);data.Write(24000);data.Write(48000);data.Write((short)2);data.Write((short)16);
                    data.Write(0x61746164);data.Write(len);
                    foreach(var hz in notes)for(int i=0;i<count;i++)
                        data.Write((short)(volume*110*Math.Sin(2*Math.PI*i*hz/24000)*Math.Sin(Math.PI*i/count)));
                    memory.Position=0;
                    using(var player=new System.Media.SoundPlayer(memory))player.PlaySync();
                }
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        });
    }
    static string CountLabel(int count){return count+(count==1?" file":" files");}
    static long Amount(IEnumerable<Job> jobs){return jobs.Sum(j=>Math.Max(0,j.Total));}
    static FrameworkElement Ranking(Job[] jobs,Func<Job,string> key,string title){
        var panel=Stack();var text=T(title,14,muted,true);text.Margin=M(2,0,0,9);panel.Children.Add(text);
        var groups=jobs.GroupBy(key).OrderByDescending(g=>Amount(g)).ToArray();
        var entries=Stack();entries.Margin=M(15,12,15,6);
        if(groups.Length==0)entries.Children.Add(T("No completed transfers yet",13,muted));
        foreach(var g in groups.Take(8)){
            var row=GridOf(25,0,125);Put(row,Icon(title=="Top sites"?"globe":g.Key,muted,16));
            var name=T(g.Key,13,ink);name.ToolTip=g.Key;Put(row,name,1);
            var summary=T(Size(Amount(g))+" · "+CountLabel(g.Count()),12,muted);
            summary.HorizontalAlignment=HorizontalAlignment.Right;Put(row,summary,2);entries.Children.Add(row);
            var bar=Box(null,blue,3);bar.Height=4;bar.HorizontalAlignment=HorizontalAlignment.Left;
            var track=Box(bar,Tint(),3);track.Margin=M(0,6,0,12);
            double fraction=(double)Amount(g)/Math.Max(1,Amount(groups[0]));
            track.SizeChanged+=(s,e)=>bar.Width=e.NewSize.Width*fraction;
            entries.Children.Add(track);
        }
        panel.Children.Add(Box(entries,white,13,line));return panel;
    }
    void ActivityPage(StackPanel page,Job[] jobs){
        page.Children.Clear();
        var today=DateTime.Today;
        var dated=jobs.Where(j=>j.CompletedUtc!=DateTime.MinValue).ToLookup(j=>j.CompletedUtc.ToLocalTime().Date);
        var summary=GridOf(0,11,0,11,0,11,0);summary.Margin=M(0,0,0,18);
        for(int i=0;i<4;i++){
            int days=new[]{1,7,30,0}[i];
            var set=days==0?jobs:dated.Where(g=>g.Key>today.AddDays(-days)&&g.Key<=today).SelectMany(g=>g).ToArray();
            var p=Stack();p.Margin=M(14,11,8,12);
            p.Children.Add(T(new[]{"Today","Last 7 days","Last 30 days","All time"}[i],13,muted));
            var value=T(Size(Amount(set)),21,ink,true);value.Margin=M(0,3,0,3);p.Children.Add(value);
            p.Children.Add(T(CountLabel(set.Length),13,muted));Put(summary,Box(p,i==0?Tint():white,13,line),2*i);
        }
        page.Children.Add(summary);
        var title=GridOf(0,250);title.Margin=M(2,0,2,9);
        Put(title,T("Last 30 days",14,muted,true));
        var hover=T("",13,blue,true);hover.HorizontalAlignment=HorizontalAlignment.Right;Put(title,hover,1);page.Children.Add(title);
        var labels=GridOf(74,0);labels.Margin=M(8,14,15,10);
        var chart=new Grid{Height=142,Margin=M(0,8,0,28)};
        var axis=new Grid{Height=160,Margin=M(0,0,8,18)};Put(labels,axis);
        var dates=Enumerable.Range(0,30).Select(i=>today.AddDays(i-29)).ToArray();
        long high=dates.Max(date=>Amount(dated[date]));
        for(int i=0;i<4;i++){
            var lineItem=Box(null,line,0);lineItem.Height=1;lineItem.VerticalAlignment=VerticalAlignment.Top;lineItem.Margin=M(0,47*i);
            chart.Children.Add(lineItem);
            var label=T(Size(high*(3-i)/3),11,muted);label.VerticalAlignment=VerticalAlignment.Top;label.HorizontalAlignment=HorizontalAlignment.Right;
            label.Margin=M(0,47*i);if(high>0||i==3)axis.Children.Add(label);
        }
        var bars=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=30};
        foreach(var date in dates){
            var day=dated[date];long amount=Amount(day);
            var fill=Box(null,blue,4);fill.Margin=M(2,0,2);fill.CornerRadius=new CornerRadius(5,5,0,0);
            fill.Height=amount>0?Math.Max(3,139.0*amount/high):0;fill.VerticalAlignment=VerticalAlignment.Bottom;
            var hit=Box(fill,"Transparent",5);
            string details=date.ToString("MMM d")+"   ·   "+Size(amount)+"   ·   "+CountLabel(day.Count());
            hit.ToolTip=details;AutomationProperties.SetName(hit,details);
            hit.MouseEnter+=(s,e)=>{hover.Text=details;hit.Background=B(Tint());};
            hit.MouseLeave+=(s,e)=>{hover.Text="";hit.Background=Brushes.Transparent;};
            bars.Children.Add(hit);
        }
        chart.Children.Add(bars);Put(labels,chart,1);
        if(high==0)chart.Children.Add(new TextBlock{Text="No activity recorded in the last 30 days",Foreground=B(muted),IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center});
        var x=GridOf(0,0,0);x.VerticalAlignment=VerticalAlignment.Bottom;
        Put(x,T(dates[0].ToString("MMM d"),12,muted));var middle=T(dates[15].ToString("MMM d"),12,muted);middle.TextAlignment=TextAlignment.Center;Put(x,middle,1);
        var end=T("Today",12,muted);end.TextAlignment=TextAlignment.Right;Put(x,end,2);Put(labels,x,1);
        page.Children.Add(Box(labels,white,13,line));
        var ranks=GridOf(-1.22,15,0);ranks.Margin=M(0,17);Put(ranks,Ranking(jobs,j=>new Uri(j.Url).Host,"Top sites"));Put(ranks,Ranking(jobs,Kind,"By category"),2);page.Children.Add(ranks);
        if(jobs.Any(j=>j.CompletedUtc==DateTime.MinValue))Info(page,"Transfers without completion dates appear only in all-time totals and rankings.");
    }
    static string PublicModel(string repo,string file,string revision="main"){
        repo=repo.Trim();
        if(System.Text.RegularExpressions.Regex.IsMatch(repo,@"\A[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\z"))
            repo="https://huggingface.co/"+repo;
        revision=String.IsNullOrWhiteSpace(revision)?"main":revision.Trim();
        if(revision=="." || revision==".." || !System.Text.RegularExpressions.Regex.IsMatch(revision,@"\A[A-Za-z0-9_.-]{1,128}\z"))
            throw new ArgumentException("Enter a branch, tag or commit without slashes.");
        var address=Engine.Parse(repo);
        if(address.Scheme!="https"||address.Query!="")throw new ArgumentException("Enter an HTTPS repository address without a query.");
        var parts=address.AbsolutePath.Trim('/').Split('/');
        var path=file.Trim().Split('/');
        if(parts.Length!=2 || parts.Concat(path).Any(p=>p=="."||p==".."||!System.Text.RegularExpressions.Regex.IsMatch(p,@"^[a-zA-Z0-9_.-]+$")))
            throw new ArgumentException("Enter a repository address ending in owner/model and a relative file path.");
        return address.GetLeftPart(UriPartial.Authority)+"/"+String.Join("/",parts)+"/resolve/"+revision+"/"+String.Join("/",path);
    }
    static string[] PublicModelBatch(string repo,string files,string revision){
        if(String.IsNullOrEmpty(files) || files.Length>65536)throw new ArgumentException("Enter a list of up to 500 relative model files.");
        var paths=files.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
            .Select(p=>p.Trim()).Where(p=>p.Length>0).Distinct(StringComparer.Ordinal).Take(501).ToArray();
        if(paths.Length==0 || paths.Length>500)throw new ArgumentException("Enter 1–500 distinct relative model files.");
        return paths.Select(p=>PublicModel(repo,p,revision)).ToArray();
    }
    static string SaveAs(Window owner,string filename,string filter){
        var save=new Microsoft.Win32.SaveFileDialog{FileName=filename,Filter=filter};
        return save.ShowDialog(owner)==true?save.FileName:null;
    }
    static Dictionary<string,int> ReadProfile(string path){
        if(new FileInfo(path).Length>8192)throw new InvalidDataException("Choose a small Relay settings file.");
        var values=new JavaScriptSerializer().Deserialize<Dictionary<string,int>>(File.ReadAllText(path));
        var ranges=new Dictionary<string,int[]>{
            {"Version",new[]{1,1}},{"Theme",new[]{0,2}},{"Accent",new[]{0,7}},{"Color",new[]{0,16777215}},
            {"Cards",new[]{0,1}},{"Compact",new[]{0,1}},{"Lightweight",new[]{0,1}},{"ShowHost",new[]{0,1}},
            {"Connections",new[]{1,32}},{"Simultaneous",new[]{1,6}},{"PerSite",new[]{1,6}},
            {"Requests",new[]{1,64}},{"Response",new[]{5,300}},{"Read",new[]{5,300}},{"Retries",new[]{0,30}},
            {"QuickA",new[]{1,1000000}},{"QuickB",new[]{1,1000000}},{"QuickC",new[]{1,1000000}}
        };
        if(values==null || values.Count!=ranges.Count || ranges.Any(r=>!values.ContainsKey(r.Key)||values[r.Key]<r.Value[0]||values[r.Key]>r.Value[1]))
            throw new InvalidDataException("Choose a valid Relay display and connection settings file.");
        return values;
    }
    static string Profile(Library d){
        return new JavaScriptSerializer().Serialize(new {
            Version=1,Theme=d.FollowSystem?2:d.Dark?1:0,Accent=d.AccentIndex,Color=Convert.ToInt32(d.CustomColor.Substring(1),16),
            Cards=d.Cards?1:0,Compact=d.Compact?1:0,Lightweight=d.Lightweight?1:0,ShowHost=d.ShowHost?1:0,
            d.Connections,Simultaneous=d.Parallel,PerSite=d.PerHost,Requests=d.MaxNetwork,Response=d.TimeoutSeconds,
            Read=d.ReadSeconds,d.Retries,d.QuickA,d.QuickB,d.QuickC
        });
    }
    const int LinkBackupBytes=2000000;
    string TransferJson(IEnumerable<Job> jobs=null){
        var links=(jobs??engine.Data.Items).GroupBy(j=>j.Url,StringComparer.Ordinal).Take(501)
            .Select(g=>g.First()).Select(j=>new{url=j.Url,state=j.State,size=j.Total,received=j.Done}).ToArray();
        if(links.Length==0||links.Length>500)throw new InvalidDataException("Choose 1–500 distinct links for an importable backup.");
        var json=new JavaScriptSerializer{MaxJsonLength=LinkBackupBytes}.Serialize(links);
        if(System.Text.Encoding.UTF8.GetByteCount(json)>LinkBackupBytes)throw new InvalidDataException("Use a smaller selection of links.");
        return json;
    }
    void ExportTransfers(Window owner,IEnumerable<Job> jobs=null,string filename="Relay-links.json"){
        var json=TransferJson(jobs);
        var save=new Microsoft.Win32.SaveFileDialog{FileName=filename,Filter="JSON files|*.json",Title="Export links • includes private query strings"};
        if(save.ShowDialog(owner)==true)File.WriteAllText(save.FileName,json);
    }
    static Uri[] ReadTransferLinks(string path){
        if(new FileInfo(path).Length>LinkBackupBytes)throw new InvalidDataException("Use a JSON file up to 2 MB.");
        var list=new JavaScriptSerializer{MaxJsonLength=LinkBackupBytes}.Deserialize<Dictionary<string,string>[]>(File.ReadAllText(path));
        if(list==null||list.Length==0||list.Length>500||list.Any(x=>x==null||!x.ContainsKey("url")||String.IsNullOrWhiteSpace(x["url"])))
            throw new InvalidDataException("Choose a Relay export with 1–500 links.");
        return list.Select(x=>Engine.Parse(x["url"])).ToArray();
    }
    void ImportTransfers(Window owner){
        var dialog=new Microsoft.Win32.OpenFileDialog{Filter="JSON files|*.json"};
        if(dialog.ShowDialog(owner)!=true)return;
        var links=ReadTransferLinks(dialog.FileName);
        if(MessageBox.Show(owner,"Add up to "+links.Length+" new links paused in the default queue? Duplicate links will be skipped.",
            "Restore links",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        var added=engine.AddList(links,engine.Data.Folder,null,null,engine.Data.DefaultQueue,true,true);
        MessageBox.Show(owner,added.Count+" paused downloads added.","Relay");
        Refresh();
    }
    void DiagnosticReport(string path){
        var d=engine.Data;
        string worker="Unavailable";
#if HYPERION
        worker=File.Exists(Engine.WorkerPath)?"Present":"Missing";
#endif
        var summary=new{Version=Release.Label,Architecture=Release.Architecture,OS=Environment.OSVersion.VersionString,
            DesktopHelper=BrowserBridge.Enabled,HyperionWorker=worker,
            HyperionTransfers=d.Items.Count(j=>j.Hyperion),
            d.Connections,d.MaxNetwork,d.Parallel,d.Retries,d.TimeoutSeconds,d.ReadSeconds,d.Scan,
            Queues=d.Queues.Count,Categories=d.Categories.Count,Transfers=d.Items.GroupBy(j=>j.State).ToDictionary(g=>g.Key,g=>g.Count())};
        using(var stream=File.Create(path))using(var zip=new ZipArchive(stream,ZipArchiveMode.Create))
        using(var report=new StreamWriter(zip.CreateEntry("summary.json").Open()))report.Write(new JavaScriptSerializer().Serialize(summary));
    }
}
}
