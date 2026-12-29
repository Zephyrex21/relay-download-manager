using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using Shapes=System.Windows.Shapes;

namespace Relay {
public partial class Desktop {
    static LinearGradientBrush Ocean(){
        var brush=Wash("#172150","#3357CD",22);
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(35,53,141),.53));
        return brush;
    }
    TextBlock categoryCaption,queueCaption,spaceValue,spaceDetail,ringCount;
    TextBlock[] totals;
    Grid selectionDock;
    Border storageFill;
    Canvas wheel;
    long freeBytes,diskBytes;
    string wheelKey;
    Button categoryButton,queueButton;
    static readonly string[] PhaseColors={"#4080FA","#E89A32","#15AD89","#E15569"};
    static readonly string[] Phases={"Active","Waiting","Completed","Failed"};
    void ResetHome(){
        search.Clear();SelectFilter("All downloads");ToggleSelection(false);
    }
    UIElement Header(){
        var g=GridOf(0,0);g.Height=62;g.Margin=M(25,0,9);g.Background=Brushes.Transparent;
        g.ColumnDefinitions[1].Width=GridLength.Auto;
        DragBar(g);
        var left=Stack(true);left.VerticalAlignment=VerticalAlignment.Center;Put(g,left);
        var logo=Logo();logo.Height=logo.Width=33;left.Children.Add(logo);
        var word=T("Relay",21,ink,true);word.Margin=M(9,0,20);left.Children.Add(word);
        Action<string,string,Action,bool> section=(name,glyph,click,current)=>{
            var b=Btn("",null,click,false,true);b.Height=42;b.Padding=M(11,0,11);
            var content=Stack(true);content.Children.Add(Icon(glyph,current?blue:muted,18));
            var label=T(name,14,current?blue:muted,true);label.Margin=M(8);content.Children.Add(label);
            b.Content=content;if(current)b.Background=B(Tint());b.Margin=M(0,0,4);Accessible(b,name);left.Children.Add(b);
        };
        section("Downloads","download",ResetHome,true);
        section("Queues","batch",Queues,false);
        section("Statistics","stats",Stats,false);
        section("Archive","history",ArchiveWindow,false);
        section("Guide","book",()=>Guide(),false);
        var right=Stack(true);Put(g,right,1);
        right.Children.Add(Tool("browser","Browser integration",()=>SettingsHome(6),37));
        right.Children.Add(Tool("picture-in-picture","Mini monitor  ·  Ctrl+M",Mini,37));
        right.Children.Add(Tool(dark?"sun":"moon","Switch theme",SwitchTheme,37));
        right.Children.Add(Tool("settings","Settings  ·  Ctrl+,",()=>SettingsHome(),37));
        right.Children.Add(Divider());
        if(engine.Data.CloseToTray)right.Children.Add(Tool("bolt","Quit Relay",ExitApp,34));
        foreach(var cmd in new[]{"Minimize","Maximize or restore","Close"}){
            var b=Tool("close",cmd,()=>{if(cmd=="Close")Close();else if(cmd=="Minimize")WindowState=WindowState.Minimized;else Maximize();},39);
            if(cmd!="Close")b.Content=new Shapes.Path{Data=Shape(cmd=="Minimize"?"M0 6 H11":"M1 1 H11 V11 H1 Z"),Stroke=B(muted),StrokeThickness=1.25,Width=13,Height=13};
            right.Children.Add(b);
        }
        var header=Box(g,white,0,line);header.BorderThickness=M(0,0,0,1);return header;
    }
    void ToggleOverview(){
        engine.Update(()=>engine.Data.HideChart=!engine.Data.HideChart);
        overview.Visibility=engine.Data.HideChart?Visibility.Collapsed:Visibility.Visible;
        Accessible(sideButton,engine.Data.HideChart?"Show overview":"Hide overview");
        sideButton.Content=Icon("activity",engine.Data.HideChart?muted:blue,19);
    }
    UIElement Commands(){
        var bar=GridOf(0,0);bar.ColumnDefinitions[1].Width=GridLength.Auto;bar.Margin=M(2,17,0,17);
        var captions=Stack();title=T("Downloads",27,ink,true);footer=T("",13,muted);
        footer.Margin=M(0,3);captions.Children.Add(title);captions.Children.Add(footer);Put(bar,captions);
        var right=Stack(true);right.VerticalAlignment=VerticalAlignment.Center;Put(bar,right,1);
        var input=GridOf(26,0,46);input.Margin=M(12,0,7);Put(input,Icon("search",muted,18));
        search=Input("");search.Height=34;search.Padding=M(2);search.BorderThickness=M(0);
        AutomationProperties.SetName(search,"Search downloads");
        AutomationProperties.SetHelpText(search,"Search by file name, site, queue, or note.");Put(input,search,1);
        var hint=T("Files, sites and queues",13.5,muted);hint.Margin=M(3);hint.IsHitTestVisible=false;Put(input,hint,1);
        var key=Box(T("Ctrl K",11.5,muted),MutedFill(),5,line);key.Padding=M(6,2,6,3);key.VerticalAlignment=VerticalAlignment.Center;Put(input,key,2);
        search.TextChanged+=(s,e)=>{hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Hidden;Refresh();};
        var field=Box(input,white,11,Edge());field.Height=40;field.Width=mid?231:282;field.Margin=M(0,0,12);right.Children.Add(field);
        sideButton=Tool("activity",engine.Data.HideChart?"Show overview":"Hide overview",ToggleOverview,40);
        sideButton.Content=Icon("activity",engine.Data.HideChart?muted:blue,19);
        bulk=Tool("pause","Pause all",()=>{
            bool pause=engine.Data.Items.Any(j=>j.Busy||j.State=="Queued");
            engine.SetState(engine.Data.Items.Where(j=>pause?(j.Busy||j.State=="Queued"):j.State=="Paused"),pause?"Paused":"Queued");Tick();
        },40);toggleText=T("");
        Button more=null;
        more=Tool("more","More tools",()=>Pop(more,new[]{"Import links","Export visible links","Review clipboard","Pause visible","Resume visible","Retry visible errors","Archive completed","Remove completed history","Category folders","Browser integration","Preferences"},More),40);
        foreach(var b in new[]{sideButton,bulk,more}){
            b.Background=B(white);b.BorderBrush=B(Edge());b.Margin=M(0,0,7);right.Children.Add(b);
        }
        var batch=Btn("Batch","batch",Batch);batch.Height=40;batch.Margin=M(5,0,9);Accessible(batch,"Batch downloads  ·  Ctrl+B");right.Children.Add(batch);
        var add=Btn("Add download","plus",()=>Dialog(false),true);add.Height=40;add.Padding=M(18,0,18);
        Accessible(add,"New download  ·  Ctrl+N");
        if(!engine.Data.Lightweight)add.Effect=new System.Windows.Media.Effects.DropShadowEffect{ShadowDepth=3,BlurRadius=10,Opacity=.22,Color=((SolidColorBrush)B(LightColors[accent])).Color};
        right.Children.Add(add);return bar;
    }
    static StackPanel LabelWithIcon(string glyph,string text,string color){
        var label=Stack(true);label.Children.Add(Icon(glyph,color,18));
        var t=T(text,14,color,true);t.Margin=M(8);label.Children.Add(t);return label;
    }
    static Border Metric(UIElement child){
        var card=Box(child,white,18,line);card.Padding=M(20,15,20,15);card.Cursor=Cursors.Hand;return card;
    }
    UIElement Metrics(){
        var layout=GridOf(-1.34,15,-1.04,15,-1);layout.Height=145;
        var speedGrid=GridOf(-1.12,-1);
        var speed=Stack();speed.VerticalAlignment=VerticalAlignment.Center;speed.Margin=M(22,0,0);
        speed.Children.Add(LabelWithIcon("activity","Live speed","#DDDEFF"));
        rate=T(Size(engine.Data.Items.Sum(j=>j.Speed))+"/s",mid?25:29,"#FEFFFF",true);rate.Margin=M(0,8,0,9);speed.Children.Add(rate);
        peakText=T("",12.5,"#D4DFFF");speed.Children.Add(peakText);
        Put(speedGrid,speed);
        var data=Stack();data.Margin=M(0,0,20);data.VerticalAlignment=VerticalAlignment.Center;
        limitText=T("",12.5,"#E1EAFF",true);limitText.HorizontalAlignment=HorizontalAlignment.Right;
        data.Children.Add(limitText);chart=new Canvas{Height=69,ClipToBounds=true,Margin=M(0,14,0,0)};
        chart.SizeChanged+=(s,e)=>DrawChart();data.Children.Add(chart);Put(speedGrid,data,1);
        var hero=Box(speedGrid,"Transparent",18);hero.Background=Ocean();hero.Cursor=Cursors.Hand;hero.ToolTip="Choose a speed limit";
        hero.MouseLeftButtonUp+=(s,e)=>QuickLimits(hero);Put(layout,hero);
        var activity=GridOf(105,0);wheel=new Canvas{Width=90,Height=90};wheelKey=null;
        var center=Stack();center.VerticalAlignment=VerticalAlignment.Center;center.HorizontalAlignment=HorizontalAlignment.Center;
        ringCount=T("0",22,ink,true);ringCount.HorizontalAlignment=HorizontalAlignment.Center;center.Children.Add(ringCount);
        var files=T("Total",12,muted);files.HorizontalAlignment=HorizontalAlignment.Center;center.Children.Add(files);
        var ring=GridOf(0);ring.Margin=M(0,0,14);Put(ring,wheel);Put(ring,center);Put(activity,ring);
        var legend=Stack();legend.VerticalAlignment=VerticalAlignment.Center;totals=new TextBlock[4];
        for(int i=0;i<4;i++){
            string phase=Phases[i];var row=GridOf(16,0,38);row.Height=26;row.Background=Brushes.Transparent;
            var dot=Box(null,PhaseColors[i],5);dot.Height=dot.Width=8;dot.HorizontalAlignment=HorizontalAlignment.Left;Put(row,dot);
            Put(row,T(phase,13,muted),1);
            totals[i]=T("",14,ink,true);totals[i].TextAlignment=TextAlignment.Right;Put(row,totals[i],2);
            row.ToolTip="View "+phase.ToLowerInvariant()+" downloads";row.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;ResetHome();Tab(phase);};
            legend.Children.Add(row);
        }
        Put(activity,legend,1);
        var summary=Metric(activity);summary.ToolTip="View statistics";summary.MouseLeftButtonUp+=(s,e)=>Stats();Put(layout,summary,2);
        var storage=Stack();storage.VerticalAlignment=VerticalAlignment.Center;
        var top=GridOf(0,22);Put(top,LabelWithIcon("hard-drive","Storage",ink));Put(top,Icon("external",muted,16),1);storage.Children.Add(top);
        spaceValue=T("",21,ink,true);spaceValue.Margin=M(0,9,0,9);storage.Children.Add(spaceValue);
        storageFill=Box(null,blue,5);storageFill.HorizontalAlignment=HorizontalAlignment.Left;
        var meter=Box(storageFill,MutedFill(),5);meter.Height=7;
        meter.SizeChanged+=(s,e)=>UpdateSpace();storage.Children.Add(meter);
        spaceDetail=T("",12.5,muted);spaceDetail.Margin=M(0,8);storage.Children.Add(spaceDetail);
        var storageCard=Metric(storage);storageCard.ToolTip="Open download folder";storageCard.MouseLeftButtonUp+=(s,e)=>Guard(OpenFolder);
        Put(layout,storageCard,4);
        overview=Box(layout,"Transparent",0);overview.Margin=M(0,0,0,18);
        overview.Visibility=engine.Data.HideChart?Visibility.Collapsed:Visibility.Visible;
        ResizeOverview();
        return overview;
    }
    void ResizeOverview(){
        if(overview==null)return;
        var layout=(Grid)overview.Child;
        bool small=(ActualHeight>0?ActualHeight:Height)<780;
        layout.Height=small?116:145;
        overview.Margin=M(0,0,0,small?10:18);
        foreach(var card in layout.Children.OfType<Border>().Skip(1))
            card.Padding=small?M(16,4,16,4):M(20,15,20,15);
    }
    void OpenFolder(){
        Directory.CreateDirectory(engine.Data.Folder);
        Process.Start("explorer.exe","\""+engine.Data.Folder+"\"");
    }
    void UpdateSpace(){
        bool measured=diskBytes>0;
        double used=measured?Math.Min(1,Math.Max(0,1-(double)freeBytes/diskBytes)):0;
        spaceValue.Text=measured?Size(freeBytes)+" free":"Download folder";
        spaceDetail.Text=measured?Size(diskBytes-freeBytes)+" of "+Size(diskBytes)+" used":engine.Data.Folder;
        storageFill.Width=((Border)storageFill.Parent).ActualWidth*used;
        storageFill.Background=B(used>.94?"#D78327":blue);
    }
    void UpdateOverview(List<Job> all){
        UpdateSpace();
        int[] counts=new int[4];
        foreach(var job in all)counts[job.State=="Completed"?2:job.State=="Failed"?3:job.Busy?0:1]++;
        string key=String.Join("/",counts);if(key==wheelKey)return;
        wheelKey=key;wheel.Children.Clear();ringCount.Text=all.Count.ToString();
        wheel.Children.Add(new Shapes.Ellipse{Width=90,Height=90,Stroke=B(line),StrokeThickness=8});
        double start=-90;
        for(int i=0;i<4;i++){
            totals[i].Text=counts[i].ToString();if(counts[i]==0)continue;
            double degrees=360.0*counts[i]/all.Count;
            var slice=new Shapes.Ellipse{Width=90,Height=90,Stroke=B(PhaseColors[i]),StrokeThickness=8,
                RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(start)};
            if(degrees<360)slice.StrokeDashArray=new DoubleCollection{Math.Max(.12,(degrees-Math.Min(3,degrees*.2))*Math.PI/180*41/8),40};
            wheel.Children.Add(slice);start+=degrees;
        }
    }
    void SetScope(bool queue,string name){
        if(queue)groupFilter=name;else filter=name;
        statusTab="All";Refresh();
    }
    void ScopeMenu(bool queue){
        var menu=Flyout(queue?queueButton:categoryButton);
        var items=queue?new[]{"All queues"}.Concat(Groups()):new[]{"All downloads","Unfinished","Finished","From browser","VOD downloads"}.Concat(engine.Data.Categories.Select(c=>c.Name));
        foreach(string name in items){
            int count=engine.Data.Items.Count(j=>queue?(name=="All queues"||j.Group==name):Matches(j,name));
            var item=new MenuItem{Header=(name=="All downloads"?"All types":name)+"     "+count,IsChecked=name==(queue?groupFilter:filter),Padding=M(10,6,15,6)};
            item.Click+=(s,e)=>SetScope(queue,name);
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var edit=new MenuItem{Header=queue?"Manage queues…":"Edit categories…",Padding=M(10,6,15,6)};
        edit.Click+=(s,e)=>{if(queue)Queues();else SettingsHome(9);};menu.Items.Add(edit);menu.IsOpen=true;
    }
    Button ScopeButton(bool queue,out TextBlock label){
        var button=Btn("",null,()=>ScopeMenu(queue),false,true);
        var g=GridOf(22,0,17);g.Width=queue?113:109;Put(g,Icon(queue?"queue":"tag",muted,16));
        label=T("",13,ink,true);Put(g,label,1);Put(g,Icon("chevron-down",muted,15),2);
        button.Content=g;button.BorderBrush=B(line);button.Height=34;button.Margin=M(0,0,7);
        Accessible(button,queue?"Filter by queue":"Filter by category");return button;
    }
    UIElement FilterBar(){
        var outer=Stack();var g=GridOf(0,0);g.ColumnDefinitions[1].Width=GridLength.Auto;
        g.Margin=M(13,0,15);g.Height=60;
        var tabs=Stack(true);
        foreach(string key in statuses){
            var b=Btn("",null,()=>Tab(key),false,true);b.Height=34;b.Padding=M(8,0,8);b.Margin=M(0,0,3);
            Accessible(b,key=="Missing"?"Completed files unavailable on disk":key=="Waiting"?"Paused, queued or scheduled":key);
            segments[key]=b;tabs.Children.Add(b);
        }
        Put(g,tabs);var filters=Stack(true);Put(g,filters,1);
        categoryButton=ScopeButton(false,out categoryCaption);queueButton=ScopeButton(true,out queueCaption);
        filters.Children.Add(categoryButton);filters.Children.Add(queueButton);
        layoutButton=Tool(engine.Data.Cards?"list":"grid",engine.Data.Cards?"Show list":"Show cards",()=>{engine.Update(()=>engine.Data.Cards=!engine.Data.Cards);Compose();});
        Button columns=null;columns=Tool("columns","Choose columns and details",()=>Columns(columns));
        filters.Children.Add(layoutButton);filters.Children.Add(columns);
        g.SizeChanged+=(s,e)=>{
            bool small=g.ActualWidth<1010;
            foreach(var b in segments.Values)b.Padding=small?M(4,0,4):M(9,0,9);
            ((Grid)categoryButton.Content).Width=small?111:129;
            ((Grid)queueButton.Content).Width=small?112:131;
        };
        outer.Children.Add(g);
        selectionDock=GridOf(0,34);selectionDock.Margin=M(14,0,14,10);
        var actions=new WrapPanel();
        startSet=Btn("Resume or retry","play",()=>Multi("Queued"));
        pauseSet=Btn("Pause","pause",()=>Multi("Paused"));
        archiveSet=Btn("Archive","delete-completed",()=>Multi("Archive"));
        sendSet=Btn("Move to queue","move",()=>Pop(sendSet,Groups(),MoveSelection));
        var copy=Btn("Copy links","copy",()=>Clipboard.SetText(String.Join(Environment.NewLine,shown.Where(selected.Contains).Select(j=>j.Url))));
        foreach(var b in new[]{startSet,pauseSet,sendSet,archiveSet,copy}){b.Height=33;b.Margin=M(0,0,6);actions.Children.Add(b);}
        Put(selectionDock,actions);Put(selectionDock,Tool("close","Clear selection",()=>ToggleSelection(false)),1);
        outer.Children.Add(selectionDock);return outer;
    }
    void Compose(){
        string q=search==null?"":search.Text;
        SetPalette(engine.Data);Background=B(paper);
        headings.Clear();shown=null;rows=null;updates.Clear();segments.Clear();
        double width=ActualWidth>0?ActualWidth:Width;
        narrow=width<1060;mid=width<1170;
        workspace=GridOf(0);
        workspace.Background=B(dark?"#10131C":"#F3F6FC");
        var app=new DockPanel();Put(workspace,app);
        Dock(app,Header(),System.Windows.Controls.Dock.Top);
        var main=new DockPanel{Margin=M(mid?18:28,0,mid?18:28,0)};
        Dock(main,Commands(),System.Windows.Controls.Dock.Top);
        Dock(main,Metrics(),System.Windows.Controls.Dock.Top);
        Dock(main,StatusLine(),System.Windows.Controls.Dock.Bottom);
        var table=Box(LibraryView(),white,17,line);table.Padding=M(0,0,0,10);main.Children.Add(table);
        app.Children.Add(main);
        Content=workspace;search.Text=q;Refresh();
    }
}
}
