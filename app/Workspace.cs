using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Shell;
using System.Diagnostics;
using System.Threading.Tasks;
namespace Relay {
public partial class Desktop {
    readonly HashSet<Job> selected=new HashSet<Job>();
    readonly Dictionary<Job,CheckBox> ticks=new Dictionary<Job,CheckBox>();
    readonly Dictionary<string,Button> segments=new Dictionary<string,Button>();
    readonly string[] statuses={"All","Active","Waiting","Completed","Failed","Missing"};
    string statusTab="All";
    Button pauseSet,startSet,archiveSet,layoutButton,sideButton,sendSet;
    TextBlock peakText,limitText,freeText;
    CheckBox master;
    Grid workspace;
    Border overview;
    long peak;
    bool narrow,mid,quitting;
    DateTime nextScan;
    bool scanning;
    HashSet<string> missing=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    string available="";
    bool Gone(Job job){return job.State=="Completed" && missing.Contains(job.Output);}
    async void ScanFiles(bool force=false){await ScanLocal(force);}
    async Task ScanLocal(bool force){
        if(scanning || (!force && DateTime.UtcNow<nextScan))return;
        scanning=true;
        string dir=engine.Data.Folder;
        var paths=engine.Data.Items.Where(j=>j.State=="Completed").Select(j=>j.Output).ToArray();
        try {
            string space="";long free=0,capacity=0;
            var results=await Task.Run(()=>{
                try{
                    var drive=new DriveInfo(Path.GetPathRoot(dir));
                    if(drive.DriveType==DriveType.Fixed){free=drive.AvailableFreeSpace;capacity=drive.TotalSize;space=Size(free)+" free";}
                }catch(Exception){}
                var absent=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(string file in paths){
                    if(file.StartsWith(@"\\"))continue;
                    try{if(!File.Exists(file))absent.Add(file);}catch(IOException){}
                }
                return absent;
            });
            missing=results;
            if(engine.Data.Folder==dir){available=space;freeBytes=free;diskBytes=capacity;}
            if(!closing)Guard(Refresh);
        }finally{scanning=false;nextScan=DateTime.UtcNow.AddSeconds(8);}
    }
    async Task Relink(Job j,string filename){
        var file=new FileInfo(filename);
        if(!file.Exists || Engine.Clean(file.Name)!=file.Name)throw new IOException("Choose a file with a valid filename.");
        if(j.Total>=0 && file.Length!=j.Total)throw new IOException("The file size differs from the saved transfer.");
        if(!String.IsNullOrWhiteSpace(j.Expected) && !String.Equals(await Task.Run(()=>Tools.Digest(filename)),j.Expected,StringComparison.OrdinalIgnoreCase))
            throw new IOException("The file does not match the saved SHA-256.");
        if(!engine.Data.Items.Contains(j)||j.State!="Completed")return;
        engine.Update(()=>{j.Folder=file.DirectoryName;j.Name=file.Name;});
        missing.Remove(j.Output);shown=null;Refresh();
    }
    async void Locate(Job j){
        try{
            var dialog=new Microsoft.Win32.OpenFileDialog{Title="Locate "+j.Name,FileName=j.Name,CheckFileExists=true};
            if(dialog.ShowDialog(this)!=true)return;
            if(String.IsNullOrWhiteSpace(j.Expected) && MessageBox.Show(this,"Relay can check the size only. Update this history entry to point to the selected file?","Locate file",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            await Relink(j,dialog.FileName);
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"Locate file",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    void MoveSelection(string queue){
        var targets=selected.Where(j=>!j.Busy && j.State!="Completed").ToArray();
        engine.Update(()=>{foreach(var job in targets){
            if(job.Group!=queue)job.AppliedRule=null;
            job.Group=queue;
        }});
        selected.Clear();Refresh();
    }
    bool IsStatus(Job j,string state){
        switch(state){
            case "All":case "All downloads":return true;
            case "Active":return j.Busy;
            case "Waiting":return !j.Busy && (j.State=="Queued"||j.State=="Paused"||j.State=="Scheduled");
            case "From browser":return !String.IsNullOrEmpty(j.BrowserRequestId);
            case "VOD downloads":return j.SegmentedMedia;
            case "Missing":return Gone(j);
            case "Unfinished":return j.State!="Completed";
            case "Finished":return j.State=="Completed";
            default:return j.State==state;
        }
    }
    void Tab(string key){statusTab=key;Refresh();if(key=="Missing")ScanFiles(true);}
    void SelectFilter(string key){
        filter=key;groupFilter="All queues";statusTab="All";Refresh();
    }
    void ToggleSelection(bool all){
        selected.Clear();if(all)selected.UnionWith(shown);
        SyncSelection();
    }
    void SyncSelection(){
        foreach(var pair in ticks)pair.Value.IsChecked=selected.Contains(pair.Key);
        if(master!=null){
            master.IsEnabled=shown.Length>0;
            master.IsChecked=selected.Count==0?(bool?)false:selected.Count==shown.Length?(bool?)true:null;
        }
        selectionDock.Visibility=selected.Count>0?Visibility.Visible:Visibility.Collapsed;
        pauseSet.IsEnabled=selected.Any(j=>j.Busy||j.State=="Queued"||j.State=="Scheduled");
        startSet.IsEnabled=selected.Any(j=>!j.Busy&&(j.State=="Paused"||j.State=="Failed"||j.State=="Scheduled"));
        sendSet.IsEnabled=selected.Any(j=>!j.Busy&&j.State!="Completed");
        archiveSet.IsEnabled=selected.Any(j=>!j.Busy && j.State=="Completed");
        footer.Text=selected.Count>0?selected.Count+" selected  ·  "+Size(selected.Sum(j=>Math.Max(0,j.Total))):
            shown.Length+(shown.Length==1?" item":" items")+"  ·  "+Size(shown.Sum(j=>Math.Max(0,j.Total)))+" total";
    }
    void Multi(string action){
        var jobs=selected.ToArray();
        if(action=="Archive")engine.Archive(jobs);
        else engine.SetState(jobs,action);
        selected.Clear();Tick();
    }
    Button Tool(string icon,string text,Action action,int size=33){
        var b=Btn("",icon,action,false,true);b.Height=b.Width=size;b.Padding=M(0);Accessible(b,text);return b;
    }
    static Border Divider(){
        var bar=Box(null,line,0);bar.Width=1;bar.Height=21;bar.Margin=M(6,0,6);return bar;
    }
    void DragBar(FrameworkElement element){
        element.MouseLeftButtonDown+=(s,e)=>{
            if(e.ClickCount==2){Maximize();return;}
            if(e.LeftButton==MouseButtonState.Pressed && WindowState==WindowState.Normal)DragMove();
        };
    }
    void Maximize(){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
    void ExitApp(){quitting=true;Close();quitting=false;}
    static string SurfaceColor(){return dark?"#181B23":"#FBFBFD";}
    static string Edge(){return dark?"#32343F":"#DDDFE5";}
    static void Mark(Button btn,bool on){
        btn.Background=B(on?Tint():"Transparent");
        btn.BorderBrush=B(on?"#49"+Accent().Substring(1):"Transparent");
    }
    void Columns(Button owner){
        var menu=Flyout(owner);var d=engine.Data;
        Action<string,bool,Action<bool>> add=(key,on,save)=>{
            var item=new MenuItem{Header=key,IsCheckable=true,IsChecked=on,Padding=M(8,5,12,5)};
            item.Click+=(s,e)=>Guard(()=>{engine.Update(()=>save(item.IsChecked));Compose();});menu.Items.Add(item);
        };
        add("Size",!d.HideSize,v=>d.HideSize=!v);add("Speed",!d.HideSpeed,v=>d.HideSpeed=!v);
        add("Time left",!d.HideEta,v=>d.HideEta=!v);add("Added",!d.HideAdded,v=>d.HideAdded=!v);
        add("Source website",d.ShowHost,v=>d.ShowHost=v);add("Compact rows",d.Compact,v=>d.Compact=v);
        add("File map",!d.HideMap,v=>d.HideMap=!v);
        menu.IsOpen=true;
    }
    Grid ListGrid(){
        var d=engine.Data;
        var g=GridOf(30,-1.8,90,mid?120:139,-1,89,71,128,67);
        if(d.HideSize||narrow)g.ColumnDefinitions[2].Width=new GridLength(0);
        if(d.HideSpeed)g.ColumnDefinitions[5].Width=new GridLength(0);
        if(d.HideEta||narrow)g.ColumnDefinitions[6].Width=new GridLength(0);
        if(d.HideAdded||mid)g.ColumnDefinitions[7].Width=new GridLength(0);
        g.Margin=M(16,0,10);return g;
    }
    readonly Dictionary<string,TextBlock> headings=new Dictionary<string,TextBlock>();
    void UpdateSort(){
        foreach(var pair in headings){
            bool on=pair.Key==sort || (pair.Key=="Added" && (sort=="Newest"||sort=="Oldest"));
            pair.Value.Text=pair.Key+(on?(sort=="Name"||sort=="Status"||sort=="Time left"||sort=="Oldest"?"  ▴":"  ▾"):"");
        }
    }
    void SortBy(string key){sort=key;UpdateSort();Refresh();}
    static readonly ControlTemplate boxStyle=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>
          <StackPanel Orientation='Horizontal'><Border x:Name='outline' Width='17' Height='17' CornerRadius='5' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1.4'>
            <Path x:Name='path' Stroke='White' StrokeThickness='1.7' HorizontalAlignment='Center' VerticalAlignment='Center' Data='M0 5 L4 9 L11 1' Visibility='Hidden'/></Border><ContentPresenter VerticalAlignment='Center'/></StackPanel>
          <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='outline' Property='Background' Value='{Binding Foreground, RelativeSource={RelativeSource TemplatedParent}}'/><Setter TargetName='outline' Property='BorderThickness' Value='0'/><Setter TargetName='path' Property='Visibility' Value='Visible'/></Trigger>
          <Trigger Property='IsChecked' Value='{x:Null}'><Setter TargetName='outline' Property='Background' Value='#8794AE'/><Setter TargetName='path' Property='Data' Value='M0 5 L10 5'/><Setter TargetName='path' Property='Visibility' Value='Visible'/></Trigger>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='outline' Property='BorderBrush' Value='#8899B2'/></Trigger></ControlTemplate.Triggers>
        </ControlTemplate>");
    static CheckBox SelectionBox(){return new CheckBox{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Template=boxStyle,Foreground=B(LightColors[accent]),Background=B(white),BorderBrush=B(dark?"#61687B":"#C8CBD4"),Cursor=Cursors.Hand};}
    UIElement ListHeading(){
        var heading=ListGrid();heading.Height=39;master=SelectionBox();
        master.Click+=(s,e)=>ToggleSelection(master.IsChecked==true);AutomationProperties.SetName(master,"Select all visible downloads");Put(heading,master);
        var labels=new[]{"","Name","Size","Status","Progress","Speed","Time left","Added"};
        for(int i=1;i<labels.Length;i++){
            string key=labels[i];
            var b=Btn("",null,()=>SortBy(key=="Added"?(sort=="Newest"?"Oldest":"Newest"):key),false,true);
            b.Padding=M(0);b.Height=30;b.Margin=M(0,0,7);
            b.HorizontalContentAlignment=i==2||i>=5?HorizontalAlignment.Right:HorizontalAlignment.Left;
            string label=key;
            var labelText=T(label,12.5,muted,true);b.Content=labelText;headings[key]=labelText;
            Accessible(b,"Sort by "+key);Put(heading,b,i);
        }
        UpdateSort();Button options=null;options=Tool("filter","Sort downloads",()=>Pop(options,new[]{"Newest","Oldest","Priority","Name","Size","Status","Progress","Speed","Time left"},SortBy),28);
        Put(heading,options,8);
        var bar=Box(heading,dark?"#202432":"#F7F9FD",0);bar.BorderThickness=M(0,0,0,1);bar.BorderBrush=B(line);return bar;
    }
    UIElement Row(Job j){
        bool card=engine.Data.Cards,compact=engine.Data.Compact;
        var g=card?GridOf(25,0,105,65):ListGrid();
        if(card){
            g.RowDefinitions.Add(new RowDefinition{Height=new GridLength(55)});
            g.RowDefinitions.Add(new RowDefinition{Height=new GridLength(44)});
            g.Margin=M(13,5,7,6);
        }else g.Height=compact?46:68;
        string type=Kind(j);string hue=Hue(type);
        var check=SelectionBox();check.IsChecked=selected.Contains(j);
        AutomationProperties.SetName(check,"Select "+j.Name);
        check.Click+=(s,e)=>{if(check.IsChecked==true)selected.Add(j);else selected.Remove(j);SyncSelection();};
        ticks[j]=check;Put(g,check);
        var nameGrid=GridOf(49,0);nameGrid.Margin=M(0,0,7);
        var tile=Box(Icon(type,dark?muted:hue,21),"#19"+hue.Substring(1),11);
        tile.Width=tile.Height=37;tile.HorizontalAlignment=HorizontalAlignment.Left;Put(nameGrid,tile);
        var name=Stack();name.VerticalAlignment=VerticalAlignment.Center;
        var filename=T("",14.5,ink,true);
        var detailsButton=Btn("",null,()=>Details(j),false,true);
        detailsButton.Padding=M(0);detailsButton.Height=Double.NaN;detailsButton.BorderThickness=M(0);
        detailsButton.HorizontalContentAlignment=HorizontalAlignment.Left;detailsButton.Content=filename;
        var sub=T("",12.5,muted);sub.Margin=M(0,4);name.Children.Add(detailsButton);name.Children.Add(sub);Put(nameGrid,name,1);
        Put(g,nameGrid,1);if(card)Grid.SetColumnSpan(nameGrid,2);
        var total=T("",13.5,ink);total.TextAlignment=TextAlignment.Right;total.Margin=M(0,0,11);
        if(!card)Put(g,total,2);
        var statePanel=GridOf(19,0);statePanel.ColumnDefinitions[1].Width=GridLength.Auto;var symbol=Box(null,"Transparent",0);Put(statePanel,symbol);
        var status=T("",12,muted,true);Put(statePanel,status,1);
        var badge=Box(statePanel,"Transparent",11);badge.Padding=M(7,4,9,4);
        badge.VerticalAlignment=VerticalAlignment.Center;badge.HorizontalAlignment=HorizontalAlignment.Left;
        Put(g,badge,card?0:3,card?1:0);if(card)Grid.SetColumnSpan(badge,2);
        var prog=Stack();prog.VerticalAlignment=VerticalAlignment.Center;prog.Margin=M(0,0,9);
        var info=GridOf(0,0);var details=T("",12.5,muted,true);Put(info,details);
        var bytes=T("",12,muted);bytes.TextAlignment=TextAlignment.Right;Put(info,bytes,1);prog.Children.Add(info);
        var rail=GridOf(0);var fill=Box(null,blue,3);fill.HorizontalAlignment=HorizontalAlignment.Left;rail.Children.Add(fill);
        var track=Box(rail,dark?"#373C4B":"#ECEEF2",3);track.Height=5;track.Margin=M(0,6);prog.Children.Add(track);
        Put(g,prog,card?2:4,card?1:0);if(card)Grid.SetColumnSpan(prog,2);
        var actions=Stack(true);actions.HorizontalAlignment=HorizontalAlignment.Right;
        var primary=Tool("play","Resume",()=>{
            if(Gone(j))Dialog(false,j.Url,j);
            else if(j.State=="Completed")Reveal(j);
            else if(j.Busy||j.State=="Queued")engine.Pause(j);
            else if(j.State=="Failed")RecoveryPanel(j);
            else engine.Resume(j);
            Tick();
        },31);
        Button more=null;more=Tool("more","More actions for "+j.Name,()=>Menu(more,j),31);
        actions.Children.Add(primary);actions.Children.Add(more);Put(g,actions,card?3:8);
        var speed=T("",12.5,ink);var time=T("",12.5,muted);
        var date=j.AddedUtc.ToLocalTime();
        var added=T(j.AddedUtc==DateTime.MinValue?"—":date.ToString(date.Date==DateTime.Today?"'Today' h:mm tt":"MMM d, yyyy"),12.5,muted);
        if(j.AddedUtc!=DateTime.MinValue)added.ToolTip=date.ToString("f");
        if(!card){
            foreach(var t in new[]{speed,time,added}){t.TextAlignment=TextAlignment.Right;t.Margin=M(0,0,9);}
            Put(g,speed,5);Put(g,time,6);Put(g,added,7);
        }
        var wrap=Box(g,"Transparent",card?12:0,line);wrap.BorderThickness=card?new Thickness(1):M(0,0,0,1);
        if(card)wrap.Margin=new Thickness(5);
        wrap.MouseLeftButtonUp+=(s,e)=>{
            if(Keyboard.Modifiers==ModifierKeys.Control){if(!selected.Add(j))selected.Remove(j);SyncSelection();}
            else{pinned=!pinned||focus!=j;focus=j;ShowMap();}Refresh();
        };
        string old=null;
        string host=new Uri(j.Url).Host;
        bool media=j.SegmentedMedia;
        updates[j]=()=>{
            string state=j.Busy && j.Stop && j.State!="Completed"?"Pausing":j.State;
            bool done=state=="Completed",busy=j.Busy||state=="Queued",gone=Gone(j);
            double pct=done?1:j.Total>0?Math.Min(1,(double)j.Done/j.Total):0;
            filename.Text=engine.Data.ShowExtensions||Path.GetFileNameWithoutExtension(j.Name)==""?j.Name:Path.GetFileNameWithoutExtension(j.Name);
            filename.ToolTip=j.Name+"  •  "+j.Group+"  •  "+new[]{"Low","Normal","High"}[j.Priority]+" priority  "+j.Note;
            if(!Equals(detailsButton.Tag,j.Name)){
                detailsButton.Tag=j.Name;
                AutomationProperties.SetName(detailsButton,"Transfer details for "+j.Name);
            }
            total.Text=j.Total<0?"—":Size(j.Total);
            sub.Text=(gone?"File missing  ·  ":"")+(engine.Data.ShowHost?host+"  ·  ":"")+(media?"VOD":card||narrow||engine.Data.HideSize?total.Text:type)+(j.Group=="Main"?"":"  ·  "+j.Group);
            if(state=="Scheduled")sub.Text="Starts "+j.StartUtc.ToLocalTime().ToString("MMM d, HH:mm");
            if(state=="Processing" && media)sub.Text="Assembling or converting the saved media";
            if(state=="Failed")sub.Text=Size(j.Done)+" saved  ·  "+j.Error;
            if((busy || state=="Queued") && j.RetryMessage!="")sub.Text=j.RetryMessage;
            sub.ToolTip=sub.Text;
            sub.Foreground=B(gone?(dark?"#F4B861":"#AE620F"):state=="Failed"?"#C04150":muted);
            sub.Visibility=compact&&!card&&!gone&&state!="Failed"&&state!="Scheduled"&&state!="Processing"?Visibility.Collapsed:Visibility.Visible;
            details.Text=j.Total<0&&!done?"—":pct.ToString("0.#%");
            bytes.Text=card&&j.Busy?Size(j.Speed)+"/s":Size(j.Done);
            speed.Text=state=="Downloading"&&j.Speed>0?Size(j.Speed)+"/s":"—";time.Text=Eta(j).Replace(" left","");if(time.Text=="")time.Text="—";
            wrap.Background=B(selected.Contains(j)?Tint():pinned&&j==focus?Highlight():card?white:"Transparent");
            track.ToolTip=j.Error??Eta(j);fill.Width=rail.ActualWidth*pct;
            if(old==state+gone)return;old=state+gone;status.Text=state;
            string color=done?"#087A62":state=="Failed"?"#C04150":busy?blue:muted;
            symbol.Child=Icon(done?"finished":state=="Failed"?"status-error":state=="Paused"?"status-paused":busy?"activity":"clock",color,16);
            status.Foreground=B(color);
            var solid=(SolidColorBrush)status.Foreground;
            badge.Background=new SolidColorBrush(Color.FromArgb(dark?(byte)37:(byte)22,solid.Color.R,solid.Color.G,solid.Color.B));
            status.ToolTip=j.Error??state;fill.Background=B(done?"#1DB692":color);
            primary.Content=Icon(gone?"retry":done?"folder-open":busy?"pause":state=="Failed"?"retry":"play",muted,17);
            Accessible(primary,gone?"Download again":done?"Show in folder":busy?"Pause":state=="Failed"?"Recover download":state=="Scheduled"?"Start now":"Resume");
            primary.IsEnabled=state!="Pausing";
        };
        return wrap;
    }
    void Refresh(){
        if(rows==null)return;
        var all=engine.Data.Items;
        UpdateOverview(all);
        title.Text=statusTab=="Failed"?"Needs attention":"Downloads";
        categoryCaption.Text=filter=="All downloads"?"All types":filter;
        queueCaption.Text=groupFilter;
        categoryButton.ToolTip=categoryCaption.Text;queueButton.ToolTip=groupFilter;
        Mark(categoryButton,filter!="All downloads");Mark(queueButton,groupFilter!="All queues");
        if(filter=="All downloads")categoryButton.BorderBrush=B(line);
        if(groupFilter=="All queues")queueButton.BorderBrush=B(line);
        string query=search.Text.Trim();
        Func<string,bool> contains=value=>value!=null && value.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
        var scoped=all.Where(j=>(groupFilter=="All queues"||j.Group==groupFilter) && Matches(j,filter) &&
            (query.Length==0 || contains(j.Name) || contains(j.Group) || contains(j.Note) || contains(new Uri(j.Url).Host))).ToArray();
        foreach(var pair in segments){
            string key=pair.Key;
            var b=pair.Value;bool on=key==statusTab;
            string label=(key=="Failed"&&!narrow?"Needs attention":key)+"  "+scoped.Count(j=>IsStatus(j,key));
            if((string)b.Tag!=label+on){
                b.Content=T(label,13,on?blue:muted,on);b.Tag=label+on;
                b.Background=B(on?Tint():"Transparent");b.BorderBrush=Brushes.Transparent;
            }
        }
        var visible=Order(scoped.Where(j=>IsStatus(j,statusTab)));
        if(shown==null || !visible.SequenceEqual(shown) || firstBlank!=(all.Count==0)){
            firstBlank=all.Count==0;shown=visible;selected.IntersectWith(visible);
            rows.Children.Clear();updates.Clear();ticks.Clear();
            if(engine.Data.Cards){
                int cols=mid?2:3;
                for(int i=0;i<visible.Length;i+=cols){
                    var cards=GridOf(new double[cols]);cards.Margin=M(8,0,8);
                    for(int k=0;k<cols&&i+k<visible.Length;k++)Put(cards,Row(visible[i+k]),k);
                    rows.Children.Add(cards);
                }
            }else foreach(var j in visible)rows.Children.Add(Row(j));
            empty.Visibility=visible.Length==0?Visibility.Visible:Visibility.Collapsed;
            if(visible.Length==0)empty.Child=Blank(firstBlank);
        }
        SyncSelection();ShowMap();
        foreach(var f in updates.Values)f();
        int running=all.Count(j=>j.Busy),queued=all.Count(j=>j.State=="Queued");
        active.Text=running+" active  ·  "+queued+" queued";
        int cap=engine.LimitAt(DateTime.Now);
        limitText.Text="Limit  "+(cap>0?Size(cap*1024L)+"/s":"Off");
        remaining.Foreground=B(cap>0?blue:muted);
        peak=Math.Max(peak,all.Sum(j=>j.Speed));peakText.Text="Peak "+(peak>0?Size(peak)+"/s":"—");peakText.ToolTip="Peak speed this session • "+Size(peak)+"/s";
        freeText.Text=available;remaining.Text=limitText.Text;folderText.Text=engine.Data.Folder;
        bool pause=running+queued>0;
        bulk.IsEnabled=pause || all.Any(j=>j.State=="Paused");
        toggleText.Text=pause?"Pause all":"Resume all";
        if((string)bulk.Tag!=toggleText.Text){
            bulk.Tag=toggleText.Text;Accessible(bulk,toggleText.Text);
            bulk.Content=Icon(pause?"pause":"play",ink,17);
        }
    }
    UIElement LibraryView(){
        var dock=new DockPanel();Dock(dock,FilterBar(),System.Windows.Controls.Dock.Top);
        if(!engine.Data.Cards)Dock(dock,ListHeading(),System.Windows.Controls.Dock.Top);else master=null;
        Dock(dock,MonitorPanel(),System.Windows.Controls.Dock.Bottom);
        var stack=GridOf(0);rows=Stack();empty=Box(null,"Transparent");
        Put(stack,new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});Put(stack,empty);
        dock.Children.Add(stack);return dock;
    }
    UIElement StatusLine(){
        var g=GridOf(147,0,19,110,19,109,36);g.Margin=M(15,0,8);g.Height=36;
        active=T("",12,muted);Put(g,active);
        folderText=T("",12,muted);folderText.Margin=M(0,0,22);Put(g,folderText,1);
        Put(g,Icon("speed-limiter",muted,15),2);remaining=T("",12,muted);Put(g,remaining,3);
        remaining.ToolTip="Quick limits  •  Ctrl+L";remaining.Cursor=Cursors.Hand;
        remaining.MouseLeftButtonUp+=(s,e)=>QuickLimits(remaining);
        Put(g,Icon("hard-drive",muted,15),4);freeText=T("",12,muted);Put(g,freeText,5);
        Put(g,Tool("folder-open","Open download folder",OpenFolder),6);
        return g;
    }
    void InstallChrome(){
        Activated+=(s,e)=>{
            if(!engine.Data.FollowSystem || settingsWindow!=null || workspace==null)return;
            bool before=dark;SetPalette(engine.Data);
            if(before!=dark)Compose();
        };
        WindowChrome.SetWindowChrome(this,new WindowChrome{ResizeBorderThickness=new Thickness(6),CaptionHeight=0,CornerRadius=new CornerRadius(0),GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false});
        SizeChanged+=(s,e)=>{
            double w=ActualWidth;
            if((w<1060)!=narrow || (w<1170)!=mid)Compose();
            ResizeOverview();
            
        };
    }
}
}
