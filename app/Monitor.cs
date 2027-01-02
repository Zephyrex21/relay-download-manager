using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Collections.Generic;
namespace Relay {
public partial class Desktop {
    static readonly string[] AccentNames={"Iris","Ocean","Mint","Rose","Amber","Orchid","Graphite","Custom"};
    static readonly string[] LightColors={"#6454E6","#0675EC","#058372","#D1335D","#AC5B0E","#963FCB","#373C4D","#4359BD"};
    static readonly string[] DarkColors={"#A29AFF","#76BDFF","#52DCB3","#FF8DAF","#F4BF62","#D29AFF","#CAD0E0","#91A1EE"};
    static int accent;
    static string Accent(){return (dark?DarkColors:LightColors)[accent];}
    static readonly string[] spectrum={"#8C7FFF","#649FFF","#2DC5D6","#38CCA1","#EFB954","#F37E9F"};
    Job focus;
    bool pinned;
    void ArchiveWindow(){
        Window w;var p=Sheet(out w,"Archived transfers");
        var query=Input("");query.Name="ArchiveSearch";query.ToolTip="Search by name, site or note";
        Field(p,"Search by file, site or note",query);
        Job[] matches=new Job[0];
        var export=Btn("Export matching links","export",()=>ExportTransfers(w,matches,"Relay-archive-links.json"));
        export.HorizontalAlignment=HorizontalAlignment.Left;export.Margin=M(0,10,0,0);p.Children.Add(export);
        var summary=T("",13,blue,true);summary.Margin=M(1,12);p.Children.Add(summary);
        var list=Stack();p.Children.Add(list);
        Info(p,"Forget removes the history entry. Your saved file stays on disk.");
        Action render=null;
        render=()=>{
            list.Children.Clear();
            var term=query.Text.Trim();
            matches=engine.Data.History.Where(x=>(x.Name+" "+new Uri(x.Url).Host+" "+x.Note).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            export.IsEnabled=matches.Length>0;
            summary.Text=matches.Length+" of "+engine.Data.History.Count+" archived    ·    "+Size(matches.Sum(x=>Math.Max(0L,x.Total)));
            if(matches.Length==0)Info(list,term.Length>0?"No results. Try a different file or site.":"Archive completed downloads to find them here.");
            foreach(var j in matches){
                var row=GridOf(47,0,106,6,86);
                Put(row,Tile(Kind(j),Hue(Kind(j)),34));
                var labels=Stack();var label=T(j.Name,14,ink,true);label.ToolTip=j.Output;
                labels.Children.Add(label);labels.Children.Add(T(Size(j.Total)+"   ·   "+(File.Exists(j.Output)?"":"File missing   ·   ")+new Uri(j.Url).Host,12,muted));
                Put(row,labels,1);Put(row,Btn("Restore","history",()=>{engine.Restore(j);doneBefore.Add(j);render();Refresh();}),2);
                Put(row,Btn("Forget",null,()=>{
                    if(MessageBox.Show(w,"Forget the history for "+j.Name+"? The file will stay on disk.","Relay",MessageBoxButton.YesNo)==MessageBoxResult.Yes){
                        engine.Update(()=>engine.Data.History.Remove(j));render();
                    }
                }),4);
                list.Children.Add(Inset(row));
            }
        };
        query.TextChanged+=(s,e)=>render();render();FinishSheet(w,p,"Done",()=>{});
    }
    void Stats(){SettingsHome(15);}
    Border monitor;
    Grid map;
    TextBlock mapName,mapStats,mapType,mapHint;
    Window mini;
    UIElement MonitorPanel(){
        var p=Stack();p.Margin=M(20,12,20,14);
        var header=GridOf(120,0,205);
        mapType=T("FILE MAP",11,blue,true);Put(header,mapType);
        mapName=T("",13,ink,true);Put(header,mapName,1);
        mapStats=T("",12,muted);mapStats.TextAlignment=TextAlignment.Right;Put(header,mapStats,2);
        p.Children.Add(header);
        map=new Grid{Height=10,Margin=M(0,11,0,4)};p.Children.Add(map);
        var bottom=GridOf(0,226);
        var legend=Stack(true);
        foreach(var label in new[]{"Written","Remaining"}){
            var dot=Box(null,label=="Written"?"#8C7FFF":line,4);dot.Width=8;dot.Height=8;legend.Children.Add(dot);
            var caption=T(label,11,muted);caption.Margin=M(6,0,16);legend.Children.Add(caption);
        }
        Put(bottom,legend);mapHint=T("",11,muted);mapHint.TextAlignment=TextAlignment.Right;Put(bottom,mapHint,1);p.Children.Add(bottom);
        monitor=Box(p,white,0);monitor.BorderThickness=M(0,1);monitor.BorderBrush=B(line);
        return monitor;
    }
    void ShowMap(){
        if(monitor==null)return;
        if(focus==null||!shown.Contains(focus))pinned=false;
        if(!pinned)focus=shown.FirstOrDefault(x=>x.Busy)??shown.FirstOrDefault();
        monitor.Visibility=focus==null||(!pinned&&(!focus.Busy||ActualHeight<780))||engine.Data.Compact||engine.Data.HideMap?Visibility.Collapsed:Visibility.Visible;
        if(monitor.Visibility!=Visibility.Visible)return;
        var j=focus;
        int count=Math.Max(1,j.Parts);
        bool media=j.SegmentedMedia;
        mapType.Text=media?"VOD SEGMENTS":"FILE MAP";
        mapHint.Text=media?"Filled segments have received data":"Select a row to inspect its ranges";
        mapName.Text=j.Name;
        mapStats.Text=j.State=="Completed"?Size(j.Total)+"   •   Complete":
            media?j.State+"   •   "+j.Parts+" segments":
            j.Hyperion?"Hyperion   •   "+Size(j.Done):j.Workers+" workers   •   "+j.Parts+" ranges";
        if(map.Children.Count!=count){
            map.Children.Clear();map.ColumnDefinitions.Clear();
            for(int i=0;i<count;i++){
                map.ColumnDefinitions.Add(new ColumnDefinition());
                var part=Box(null,spectrum[i%spectrum.Length],3);part.HorizontalAlignment=HorizontalAlignment.Left;
                var rail=Box(part,dark?"#303044":"#E6E8F2",3);rail.Margin=M(0,0,count<33?4:1);Put(map,rail,i);
            }
        }
        for(int i=0;i<count;i++){
            var rail=(Border)map.Children[i];var bar=(Border)rail.Child;
            long n=j.Hyperion?Math.Max(0,j.Total):j.Parts==0||j.Total<=0?0:j.Boundary(i+1)-j.Boundary(i);
            bool done=j.State=="Completed";
            long bytes=media?j.Written[i]:done?n:j.Written[i];
            bar.Width=rail.ActualWidth*(media?(done||bytes>0?1:0):n>0?Math.Min(1,(double)bytes/n):0);
            rail.ToolTip=media?"Segment "+(i+1)+"   •   "+Size(bytes)+" received":"Range "+(i+1)+"   •   "+Size(bytes)+" of "+Size(n);
        }
    }
    void Mini(){
        if(mini!=null){mini.Activate();return;}
        var w=new Window{Title="Relay • Mini monitor",Width=390,Height=152,Topmost=true,ResizeMode=ResizeMode.NoResize,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=B(white),FontFamily=FontFamily,Icon=((Window)this).Icon};
        if(testing){w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-5000;w.Top=-5000;w.ShowInTaskbar=false;}
        mini=w;Float(w);
        var p=Stack();p.Margin=new Thickness(16);
        var head=GridOf(0,82,68,34);head.Background=Brushes.Transparent;DragHandle(w,head);Put(head,Tool("close","Close mini monitor",w.Close),3);var speed=T("",19,blue,true);Put(head,speed);
        var pause=Btn("","Paused",()=>bulk.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),false,true);
        Put(head,pause,1);
        var back=Btn("Show",null,()=>{Show();WindowState=WindowState.Normal;Activate();w.Close();},false,true);Put(head,back,2);
        var label=T("",13,ink);label.Margin=M(0,9,0,10);var progress=Box(null,blue,4);progress.HorizontalAlignment=HorizontalAlignment.Left;var rail=Box(progress,MutedFill(),4);rail.Height=7;
        p.Children.Add(head);p.Children.Add(label);p.Children.Add(rail);p.Children.Add(T("Drag the speed to move this window",11,muted));
        w.Content=Box(p,white,16,Edge());
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
        Action tick=()=>{
            var job=engine.Data.Items.FirstOrDefault(x=>x.Busy);
            speed.Text=rate.Text;
            label.Text=job==null?"No active transfers":job.Name;
            bool canPause=job!=null || engine.Data.Items.Any(x=>x.State=="Queued");
            string command=canPause?"Pause all":"Resume all";
            if((string)pause.Tag!=command){pause.Tag=command;pause.Content=T(command,12,ink,true);Accessible(pause,command);}
            pause.IsEnabled=canPause || engine.Data.Items.Any(x=>x.State=="Paused");
            progress.Width=job==null||job.Total<=0?0:rail.ActualWidth*Math.Min(1,(double)job.Done/job.Total);
        };
        timer.Tick+=(s,e)=>tick();w.Closed+=(s,e)=>{timer.Stop();mini=null;};
        tick();timer.Start();w.Show();
    }
}
}
