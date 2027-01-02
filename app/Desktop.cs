using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Globalization;
using Shapes=System.Windows.Shapes;
using Forms=System.Windows.Forms;

[assembly: System.Reflection.AssemblyProduct("Relay Download Manager")]
namespace Relay {
public partial class Desktop:Window {
    const string ink="#20212B", muted="#5B6174", line="#E6E7EB", blue="#5354EB", paper="#FAFAFC", navy="#141E36", white="#FFFFFF", mint="#26CBA6";
    Engine engine;
    string filter="All downloads";
    TextBox search;
    StackPanel rows;
    Border empty;
    TextBlock title, rate, active, remaining, folderText, footer, toggleText;
    Button bulk;
    Canvas chart;
    readonly List<double> history=Enumerable.Repeat(0d,64).ToList();
    Dictionary<Job,long> previous=new Dictionary<Job,long>();
    Dictionary<Job,long> nextSample=new Dictionary<Job,long>();
    readonly Stopwatch clock=Stopwatch.StartNew();
    long last;
    bool testing,closing;
    static readonly Dictionary<string,Brush> palette=new Dictionary<string,Brush>();
    static Brush B(string s){
        string key=ColorFor(s);Brush value;
        if(!palette.TryGetValue(key,out value)){value=(Brush)new BrushConverter().ConvertFromString(key);value.Freeze();palette[key]=value;}
        return value;
    }
    static Thickness M(double l=0,double t=0,double r=0,double b=0){return new Thickness(l,t,r,b);}
    static TextBlock T(string text,double size=14,string color=ink,bool bold=false) {
        return new TextBlock{Text=text,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static StackPanel Stack(bool across=false){return new StackPanel{Orientation=across?Orientation.Horizontal:Orientation.Vertical};}
    static Border Box(UIElement x,string color=white,double radius=12,string edge=null){
        return new Border{Child=x,Background=B(color),CornerRadius=new CornerRadius(radius),BorderBrush=edge==null?null:B(edge),BorderThickness=new Thickness(edge==null?0:1)};
    }
    static Grid GridOf(params double[] widths){
        var g=new Grid();
        foreach(double w in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w<=0?new GridLength(w==0?1:-w,GridUnitType.Star):new GridLength(w)});
        return g;
    }
    static void Put(Grid g,UIElement child,int col=0,int row=0){ Grid.SetColumn(child,col);Grid.SetRow(child,row);g.Children.Add(child); }
    static void Dock(DockPanel g,UIElement child,Dock place){DockPanel.SetDock(child,place);g.Children.Add(child);}
    static readonly ControlTemplate template=(ControlTemplate)XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
        <Border x:Name='surface' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='10' Padding='{TemplateBinding Padding}'>
        <Grid><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/><Border Name='hover' IsHitTestVisible='False' CornerRadius='7'/></Grid></Border>
        <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='surface' Property='Opacity' Value='0.78'/><Setter TargetName='surface' Property='BorderBrush' Value='#9096E6'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='surface' Property='BorderBrush' Value='#7488FF'/><Setter TargetName='surface' Property='BorderThickness' Value='2'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter TargetName='surface' Property='Opacity' Value='0.6'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='surface' Property='Opacity' Value='0.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    Button Btn(string text,string icon,Action action,bool primary=false,bool bare=false){
        var s=Stack(true); string color=primary?"#FEFFFF":ink;
        if(icon!=null)s.Children.Add(Icon(icon,color));
        if(text!=""){var t=T(text,13,color,true); if(icon!=null)t.Margin=M(8); s.Children.Add(t);}
        Button b=new Button{Template=template,Cursor=Cursors.Hand,Content=s,Height=39,Padding=M(text==""?7:14,0,text==""?7:14),BorderThickness=new Thickness(1),BorderBrush=B(primary?"#5052E3":bare?"Transparent":line),Background=B(primary?"#5052E3":bare?"Transparent":white)};
        if(primary){b.Background=Wash(LightColors[accent],LightColors[accent],68);b.BorderBrush=B("#22FFFFFF");}
        AutomationProperties.SetName(b,text!=""?text:icon??"");
        if(action!=null)b.Click+=(sender,e)=>Guard(action);return b;
    }
    void Guard(Action action) {
        try { action(); } catch(Exception ex){ if(testing)throw; MessageBox.Show(this,ex.Message,"Relay",MessageBoxButton.OK,MessageBoxImage.Warning); }
    }
    string Kind(Job j){return engine.Category(j.Name).Name;}
    bool Matches(Job j,string key){return engine.Data.Categories.Any(c=>c.Name==key)?key==Kind(j):IsStatus(j,key);}
    static TextBox Input(string value) {
        return new TextBox{Template=roundedText,CaretBrush=B(ink),Text=value,FontSize=14,VerticalContentAlignment=VerticalAlignment.Center,Height=38,Padding=M(9,0,9),BorderThickness=new Thickness(1),BorderBrush=B("#D3DBEA"),Foreground=B(ink),Background=B(white)};
    }
    void DrawChart(){Plot(chart,history,true);}
    static void Plot(Canvas chart,IList<double> history,bool live=false){
        chart.Children.Clear();
        double w=Math.Max(chart.ActualWidth,1),h=chart.Height;
        for(int i=0;i<3;i++)chart.Children.Add(new Shapes.Line{X2=w,Y1=i*h/2,Y2=i*h/2,Stroke=B(live?"#36E0F0FF":line),StrokeDashArray=new DoubleCollection{3,4}});
        double max=Math.Max(1,history.Max()*1.1);
        var area=new Shapes.Polygon{Fill=live?Wash("#884EEAED","#024EEAED",90):Wash("#42"+Accent().Substring(1),"#04"+Accent().Substring(1),90)};
        var curve=new Shapes.Polyline{Stroke=B(live?"#62F6E7":blue),StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round};
        area.Points.Add(new Point(0,h));
        for(int i=0;i<history.Count;i++){
            var pt=new Point(w*i/(history.Count-1),h-2-(h-3)*history[i]/max);
            area.Points.Add(pt);curve.Points.Add(pt);
        }
        area.Points.Add(new Point(w,h));chart.Children.Add(area);chart.Children.Add(curve);
    }
    static string Size(long bytes){
        if(bytes<0)return "Unknown";
        double n=bytes; int i=0;
        while(n>=1024 && i<4){n/=1024;i++;}
        return n.ToString(i==0?"0":"0.##",CultureInfo.InvariantCulture)+" "+new[]{"B","KB","MB","GB","TB"}[i];
    }
    static FrameworkElement Art(){
        var c=new Canvas{Width=260,Height=134};
        Action<FrameworkElement,double,double> place=(x,left,top)=>{Canvas.SetLeft(x,left);Canvas.SetTop(x,top);c.Children.Add(x);};
        place(new Shapes.Ellipse{Width=200,Height=109,Fill=B("#F3F3FF")},30,14);
        place(new Shapes.Ellipse{Width=230,Height=92,Stroke=B("#C5C6F9"),StrokeDashArray=new DoubleCollection{4,5},RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(-12)},14,26);
        for(int i=0;i<2;i++){
            var tile=Box(Icon(i==0?"Documents":"Images",i==0?blue:"#10977E",28),white,11,"#D8DDFB");
            tile.Width=51;tile.Height=56;tile.RenderTransformOrigin=new Point(.5,.5);tile.RenderTransform=new RotateTransform(i==0?-17:17);
            place(tile,i==0?49:160,i==0?32:40);
        }
        var front=Box(Icon("download","#FEFFFF",45),blue,21);front.Width=77;front.Height=77;
        front.Background=new LinearGradientBrush(Color.FromRgb(96,212,255),Color.FromRgb(49,69,243),60);
        place(front,91,25);
        place(Icon("plus","#8D85FC",16),65,6);place(Icon("plus","#42C9B3",19),205,79);
        place(new Shapes.Ellipse{Width=8,Height=8,Fill=B(mint)},32,90);
        place(new Shapes.Ellipse{Width=7,Height=7,Fill=B("#ADA4FF")},188,11);
        return c;
    }
    UIElement Blank(bool first){
        var p=Stack();p.VerticalAlignment=VerticalAlignment.Center;p.HorizontalAlignment=HorizontalAlignment.Center;
        if(first) p.Children.Add(Art());
        var a=T(first?"Ready for your first download":"No matching downloads",21,ink,true);a.HorizontalAlignment=HorizontalAlignment.Center;p.Children.Add(a);
        var sub=T(first?"Drop a link, paste with Ctrl + V, or add a batch.":"Try a different search or view all downloads.",14,muted);
        sub.Margin=M(0,7,0,20);p.Children.Add(sub);
        var button=Btn(first?"Add a link":"Show all",first?"plus":null,()=>{if(first)Dialog(false);else {search.Clear();RefreshGroup("All queues");SelectFilter("All downloads");}},true);
        button.HorizontalAlignment=HorizontalAlignment.Center;p.Children.Add(button);
        return new Viewbox{Child=p,StretchDirection=StretchDirection.DownOnly,Margin=new Thickness(10)};
    }

    readonly Dictionary<Job,Action> updates=new Dictionary<Job,Action>();
    Job[] shown;
    bool firstBlank;
    static void Reveal(Job j){
        if(File.Exists(j.Output) && j.State=="Completed") Process.Start("explorer.exe","/select,\""+j.Output+"\"");
        else Process.Start("explorer.exe","\""+j.Folder+"\"");
    }
    static long EtaSeconds(Job j){
        long speed=Interlocked.Read(ref j.Speed);
        long remaining=Interlocked.Read(ref j.Total)-Interlocked.Read(ref j.Done);
        return j.State!="Downloading" || j.Stop || speed<=0 || remaining<=0
            ?long.MaxValue:Math.Max(1,remaining/speed);
    }
    static string Eta(Job j) {
        long sec=EtaSeconds(j);
        if(sec==long.MaxValue)return "";
        return (sec>=3600?sec/3600+"h "+sec/60%60+"m":sec>=60?sec/60+"m "+sec%60+"s":sec+"s")+" left";
    }
    void Menu(Button b,Job j) {
        var menu=Flyout(b);
        Action<string,Action> item=(text,action)=>{
            string glyph=text=="Undo download rule"?"retry":text=="Recover download"?"retry":text=="Details"?"info":text.StartsWith("Edit")?"options":text.StartsWith("Locate")?"search":text.StartsWith("Calculate")?"shield":
                text=="Download again"?"download":text=="Pause schedule"?"clock":text=="Archive history"?"history":text.StartsWith("Copy")?"copy":text=="Show in folder"?"folder":"trash";
            var entry=new MenuItem{Header=text,Icon=Icon(glyph,glyph=="trash"?"#C04150":muted,16)};
            entry.Click+=(s,e)=>Guard(action);menu.Items.Add(entry);
        };
        item("Details",()=>Details(j));
        if(j.CanUndoRule)item("Undo download rule",()=>{engine.UndoRule(j);shown=null;Refresh();});
        if(!j.Busy && (j.State=="Failed" || j.State=="Paused"))item("Recover download",()=>RecoveryPanel(j));
        if(!j.Busy && j.State!="Completed")item("Edit link, queue or priority",()=>EditTransfer(j));
        if(Gone(j))item("Locate moved file…",()=>Locate(j));
        if(j.State=="Completed"){if(!Gone(j))item("Calculate SHA-256",()=>HashFile(j));item("Download again",()=>Dialog(false,j.Url,j));}
        if(j.State=="Scheduled") item("Pause schedule",()=>engine.Pause(j));
        if(j.State=="Completed" && !j.Busy)item("Archive history",()=>{engine.Archive(new[]{j});Refresh();});
        item("Copy link",()=>Clipboard.SetText(j.Url));
        if(j.State=="Completed")item("Copy file path",()=>Clipboard.SetText(j.Output));
        item("Show in folder",()=>Reveal(j));
        if(!j.Busy)item(j.State=="Completed"?"Remove from list":"Cancel and remove",()=>{
            if(j.State=="Completed" || MessageBox.Show(this,"Remove "+j.Name+" and discard "+Size(j.Done)+" of saved progress?","Cancel transfer",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes){
                engine.Remove(j);previous.Remove(j);Refresh();
            }
        });
        menu.IsOpen=true;
    }
    void Tick(){
        if(closing)return;
        bool showDashboard=IsVisible && WindowState!=WindowState.Minimized;
        // Scheduling, notifications and mini-monitor samples still run in the tray.
        engine.Pump();NotifyDone();
        if(showDashboard)ScanFiles();
        long now=clock.ElapsedMilliseconds;
        if(now-last>=500){
            long sum=0;
            foreach(var j in engine.Data.Items){
                if(!j.Busy && j.Speed==0)continue;
                long old;
                j.Speed=previous.TryGetValue(j,out old) && j.State=="Downloading"?Math.Max(0,(j.Done-old)*1000/(now-last)):0;
                if(j.Busy||j.Speed>0){
                    Array.Copy(j.Samples,1,j.Samples,0,j.Samples.Length-1);j.Samples[j.Samples.Length-1]=j.Speed;
                    j.Peak=Math.Max(j.Peak,j.Speed);
                }
                if(j.Busy)nextSample[j]=j.Done;
                sum+=j.Speed;
            }
            previous.Clear();
            var recycled=previous;
            previous=nextSample;nextSample=recycled;
            last=now;
            var label=Size(sum)+"/s";
            if(rate.Text!=label)rate.Text=label;
            history.RemoveAt(0);history.Add(sum);if(showDashboard&&!engine.Data.HideChart)DrawChart();
        }
        if(showDashboard)Refresh();
    }
    Window settingsWindow;
    Window Popup(string label,double width=515){
        return new Window{Title="Relay  •  "+label,Owner=settingsWindow??this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=width,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Background=B(white),FontFamily=FontFamily,ShowInTaskbar=false};
    }
    static void Field(StackPanel p,string text,UIElement field){
        var t=T(text,13,ink,true);t.Margin=M(0,18,0,7);p.Children.Add(t);p.Children.Add(field);
    }
    void Details(Job j){
        var w=Popup("Transfer details",Math.Min(760,SystemParameters.WorkArea.Width-40));
        w.Background=B(paper);
        var p=Stack();p.Margin=new Thickness(23,18,23,20);
        var head=GridOf(52,0,128);head.Margin=M(0,14,0,17);
        Put(head,Tile(Kind(j),Hue(Kind(j)),40));
        var name=Stack();var label=T(j.Name,19,ink,true);label.ToolTip=j.Name;name.Children.Add(label);
        name.Children.Add(T(new Uri(j.Url).Host+"   ·   "+j.Group+" queue   ·   "+new[]{"Low","Normal","High"}[j.Priority]+" priority",13,muted));
        Put(head,name,1);
        var state=T("",13,blue,true);var chip=Box(state,Tint(),13);chip.HorizontalAlignment=HorizontalAlignment.Right;chip.VerticalAlignment=VerticalAlignment.Center;chip.Padding=M(12,5,12,5);
        Put(head,chip,2);p.Children.Add(head);
        var body=Stack();body.Margin=new Thickness(17,15,17,13);
        var meters=GridOf(-1.4,-1,-1,-1);var vals=new List<TextBlock>();
        foreach(string key in new[]{"Downloaded","Current speed","Peak speed","Time left"}){
            var pair=Stack();pair.Children.Add(T(key,12,muted,true));var val=T("—",16,ink,true);val.Margin=M(0,4);pair.Children.Add(val);Put(meters,pair,vals.Count);vals.Add(val);
        }
        body.Children.Add(meters);
        var plot=new Canvas{Height=87,Margin=M(0,18,0,6),ClipToBounds=true};
        plot.ToolTip="Recent transfer speed in this session";body.Children.Add(plot);
        var captions=GridOf(0,125);var progress=T("",13,muted);Put(captions,progress);var pct=T("",14,ink,true);pct.TextAlignment=TextAlignment.Right;Put(captions,pct,1);
        body.Children.Add(captions);
        var rail=GridOf(0);var fill=Box(null,blue,4);fill.HorizontalAlignment=HorizontalAlignment.Left;rail.Children.Add(fill);
        var background=Box(rail,MutedFill(),4);background.Height=7;background.Margin=M(0,7,0,1);body.Children.Add(background);
        p.Children.Add(Box(body,white,15,line));
        var pieces=Stack();pieces.Margin=new Thickness(17,13,17,14);
        var connections=GridOf(0,230);Put(connections,T(j.SegmentedMedia?"Segment map":"File map",14,ink,true));
        var jobs=T("",12.5,muted);jobs.TextAlignment=TextAlignment.Right;Put(connections,jobs,1);pieces.Children.Add(connections);
        var bars=new UniformGrid{Margin=M(0,9,0,4)};pieces.Children.Add(bars);
        var tip=T("",13,muted);tip.TextWrapping=TextWrapping.Wrap;tip.Margin=M(0,4);pieces.Children.Add(tip);
        var piecesCard=Box(pieces,white,15,line);piecesCard.Margin=M(0,12,0,0);p.Children.Add(piecesCard);
        var location=T(j.Output,13);location.TextWrapping=TextWrapping.Wrap;Field(p,"Destination",location);
        var source=Input(j.Url);source.IsReadOnly=true;source.ToolTip="Full source URL, including any private query parameters";Field(p,"Source URL",source);
        if(!String.IsNullOrWhiteSpace(j.Note))Info(p,j.Note);
        var caps=Stack(true);caps.Margin=M(0,12,0,0);
        var capInfo=T("",12.5,muted);caps.Children.Add(Icon("speed-limiter",muted,17));capInfo.Margin=M(6);caps.Children.Add(capInfo);p.Children.Add(caps);
        var actions=GridOf(0,136,9,95);actions.Margin=M(0,17,0,0);
        var left=Stack(true);var copy=Btn("Copy link","copy",()=>Clipboard.SetText(j.Url));copy.Margin=M(0,0,8);left.Children.Add(copy);
        var hash=Btn("SHA-256","checksum",()=>{w.Close();HashFile(j);});left.Children.Add(hash);Put(actions,left);
        var toggle=Btn("",null,()=>{
            if(Gone(j)){w.Close();Locate(j);return;}
            if(j.State=="Completed"){Reveal(j);return;}
            if(!j.Busy && j.State=="Failed"){w.Close();RecoveryPanel(j);return;}
            if(j.Busy||j.State=="Queued")engine.Pause(j);else engine.Resume(j);
            Tick();
        },true);toggle.Name="TransferAction";Put(actions,toggle,1);
        var close=Btn("Close",null,w.Close);close.IsCancel=true;Put(actions,close,3);actions.Margin=M();
        Action refresh=()=>{
            bool done=j.State=="Completed";bool gone=Gone(j);
            state.Text=gone?"File missing":j.Busy&&j.Stop?"Pausing":j.State;
            location.Text=j.Output;label.Text=j.Name;
            double fraction=done?1:j.Total>0?Math.Min(1,(double)j.Done/j.Total):0;
            vals[0].Text=Size(j.Done);vals[1].Text=j.State=="Downloading" && j.Speed>0?Size(j.Speed)+"/s":"—";
            vals[2].Text=j.Peak>0?Size(j.Peak)+"/s":"—";vals[3].Text=Eta(j).Replace(" left","");if(vals[3].Text=="")vals[3].Text="—";
            progress.Text=j.SegmentedMedia && state.Text=="Processing"?"Processing local media":
                Size(j.Done)+(j.Total<0?" downloaded":" of "+Size(j.Total));
            pct.Text=j.Total<0&&!done?"—":fraction.ToString("0.0%");
            fill.Width=fraction*rail.ActualWidth;fill.Background=B(done?"#3BA881":blue);
            int first=Array.FindIndex(j.Samples,v=>v>0);
            Plot(plot,first<=0?j.Samples:j.Samples.Skip(Math.Min(first-1,54)).ToArray());
            int n=Math.Max(1,j.Parts);
            jobs.Text=j.SegmentedMedia?"VOD   ·   "+j.Parts+" segments":j.Hyperion?"Hyperion   ·   "+(j.Workers>0?"Up to "+j.Workers+" connections":"Direct HTTPS"):j.Workers+" active workers   ·   "+j.Parts+(j.Parts==1?" range":" ranges");
            if(bars.Children.Count!=n){
                bars.Children.Clear();bars.Columns=Math.Min(n,32);
                for(int i=0;i<n;i++){
                    var block=Box(null,spectrum[i%spectrum.Length],3);block.HorizontalAlignment=HorizontalAlignment.Left;
                    var slot=Box(block,MutedFill(),3);slot.Height=n<=32?12:7;slot.Margin=new Thickness(1.5);bars.Children.Add(slot);
                }
            }
            for(int i=0;i<n;i++){
                var slot=(Border)bars.Children[i];var block=(Border)slot.Child;
                long length=j.Total<=0?0:j.Total/n+(j.Total%n*(i+1)/n-j.Total%n*i/n);
                long wrote=j.SegmentedMedia?j.Written[i]:done?length:j.Written[i];
                block.Width=slot.ActualWidth*(j.SegmentedMedia?(done||wrote>0?1:0):length>0?Math.Min(1,(double)wrote/length):0);
                slot.ToolTip=j.SegmentedMedia?"Segment "+(i+1)+"   ·   "+Size(wrote)+" received":
                    "Range "+(i+1)+"   ·   "+Size(wrote)+" of "+Size(length);
            }
            tip.Text=j.Busy && j.RetryMessage!=""?j.RetryMessage:j.Error??(gone?"Use Locate to reconnect this entry to the saved file.":done?"Saved to disk."+(j.Reused>0?" Reused "+Size(j.Reused)+".":"")+(String.IsNullOrEmpty(j.Expected)?"":" SHA-256 verified."):j.SegmentedMedia?"Saved VOD segments are checked on resume.":j.Parts==0?"Waiting for the server.":j.Validator==null?"Single stream. Use Recover download for restart options.":"Resume supported. Hover over a range to inspect its progress.");
            if(j.Hyperion && !gone && !done && String.IsNullOrEmpty(j.Error) && j.RetryMessage=="")
                tip.Text=j.HyperionSaved>0?Size(j.HyperionSaved)+" checkpointed. Saved blocks are checked on resume.":"Hyperion · Waiting for a verified checkpoint.";
            tip.Foreground=B(j.State=="Failed"?"#C04150":muted);
            Func<int,string> limit=k=>k==0?"Off":Size(k*1024L)+"/s";
            capInfo.Text="File  "+limit(j.LimitKB)+"     ·     Queue  "+limit(engine.Rule(j.Group).LimitKB)+"     ·     Global  "+limit(engine.LimitAt(DateTime.Now));
            string action=gone?"Locate":done?"Show in folder":j.Busy||j.State=="Queued"?"Pause":j.State=="Failed"?"Recover":j.State=="Scheduled"?"Start now":"Resume";
            if((string)toggle.Tag!=action){toggle.Tag=action;toggle.Content=T(action,13,"#FEFFFF",true);Accessible(toggle,action);}
            toggle.IsEnabled=!j.Stop||!j.Busy;hash.IsEnabled=done&&!gone;
        };
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};
        timer.Tick+=(s,e)=>refresh();refresh();w.Loaded+=(s,e)=>refresh();timer.Start();w.Closed+=(s,e)=>timer.Stop();
        Present(w,p,actions,"monitor","Live progress, connections and file location.");
    }
    void BrowserOptions(){
        var w=Popup("Browser integration",540);
        var p=Stack();p.Margin=new Thickness(26);

        var status=T("",13,blue,true);status.Margin=M(0,12);p.Children.Add(status);
        foreach(var text in new[]{
            "1. Enable the local connection below. Relay opens the extension folder and copies its path.",
            "2. Open your browser’s extensions page. Turn on Developer mode, choose Load unpacked and paste the folder path.",
            "3. Open Relay Companion. Automatic capture is optional. Select Find files on this page to send links manually.",
            "Relay receives direct URLs only. Browser cookies stay in your browser. Automatic capture leaves the browser copy paused as a fallback."}){
            if(!Char.IsDigit(text[0])){Info(p,text);continue;}
            var step=GridOf(40,0);var number=T(text.Substring(0,1),14,blue,true);number.HorizontalAlignment=HorizontalAlignment.Center;
            var badge=Box(number,Tint(),10);badge.Height=badge.Width=30;badge.HorizontalAlignment=HorizontalAlignment.Left;
            var lineText=T(text.Substring(3),13.5,ink);lineText.TextWrapping=TextWrapping.Wrap;
            Put(step,badge);Put(step,lineText,1);p.Children.Add(Inset(step));
        }
        var actions=Stack(true);actions.Margin=M(0,22);
        var disable=Btn("Disconnect",null,()=>{BrowserBridge.Disable();w.Close();});
        Action refresh=()=>{disable.IsEnabled=BrowserBridge.Enabled;status.Text=disable.IsEnabled?"Desktop connection enabled":"Desktop connection off";};
        var enable=Btn("Enable & open folder","folder",()=>{
            BrowserBridge.Enable();
            if(BrowserBridge.ListenAfterEnable!=null){BrowserBridge.ListenAfterEnable();BrowserBridge.ListenAfterEnable=null;}
            refresh();Clipboard.SetText(BrowserBridge.Extension);
            Process.Start("explorer.exe","\""+BrowserBridge.Extension+"\"");
        },true);
        enable.Margin=M(0,0,9);
        actions.Children.Add(enable);actions.Children.Add(disable);actions.Margin=M();actions.HorizontalAlignment=HorizontalAlignment.Right;
        refresh();Present(w,p,actions,"browser","Connect the Relay extension to your desktop.");
    }
    Job AcceptBrowser(string url,string requestId,bool automatic,string name,long length){
        return Dispatcher.Invoke(new Func<Job>(()=>{
            if(closing || !BrowserBridge.Enabled)throw new InvalidOperationException();
            if(url==null)return engine.PauseBrowserCapture(requestId);
            var accepted=engine.AcceptBrowserLink(url,requestId,automatic,name,length);
            if(accepted==null)return null;
            lastBrowser=DateTime.Now;
            RefreshGroup("All queues");
            search.Clear();SelectFilter("All downloads");Tick();
            return accepted;
        }));
    }
    void Dialog(bool settings,string paste=null,Job repeat=null,string destination=null){
        if(settings){SettingsHome();return;}
        var w=Popup(repeat==null?"New download":"Download again",540);
        var p=Stack();p.Margin=new Thickness(28);
        p.Name="LinkForm";
        var url=Input(paste??"");var name=Input("");var path=Input(repeat==null?(destination??engine.Data.Folder):repeat.Folder);
        var linkInfo=T("Check a single web link for its size and resume support.",12,muted);
#if HYPERION
        var useHyperion=Option("Use Hyperion for this download",true);
        useHyperion.Name="ChooseHyperion";
        useHyperion.Margin=M(0,12,0,0);
        bool manualStrategy=false;
        useHyperion.Click+=(s,e)=>manualStrategy=true;
#endif
        linkInfo.TextWrapping=TextWrapping.Wrap;
        var checkRow=GridOf(0,12,119);checkRow.Margin=M(0,7,0,0);
        Button probe=null;
        probe=Btn("Check link","link",async()=>{
            var value=url.Text.Trim();
            try {
                probe.IsEnabled=false;linkInfo.Text="Checking…";
                var details=await System.Threading.Tasks.Task.Run(()=>engine.AnalyzeLink(value));
                if(url.Text.Trim()!=value)return;
#if HYPERION
                if(!manualStrategy)useHyperion.IsChecked=details.Hyperion;
#endif
                int parts=details.Resumable?Engine.PieceCount(details.Bytes,engine.Data.Connections,engine.Data.Adaptive):1;
                linkInfo.Text=Size(details.Bytes)+"   ·   "+(details.Resumable?"Resume supported":"Single stream")+
                    (details.Bytes<0?"":"   ·   "+Size(Engine.PeakAdditional(details.Bytes,0,parts))+" peak disk")+
                    "\n"+details.Explanation+" "+details.Connections+
                    (details.Connections==1?" connection recommended.":" connections recommended.");
            }catch(Exception ex){if(url.Text.Trim()==value)linkInfo.Text=ex.Message;}finally{probe.IsEnabled=true;}
        });probe.Height=31;Put(checkRow,linkInfo);Put(checkRow,probe,2);
        var chooseGroup=Pick(Groups(),repeat!=null?repeat.Group:groupFilter=="All queues"?engine.Data.DefaultQueue:groupFilter);
        var hold=Option("Add paused",engine.Data.DefaultPaused);
        hold.Margin=M();var later=Option("Schedule start",false);later.Margin=M();
        var when=Input(DateTime.Now.AddHours(1).ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture));
        when.IsEnabled=false;later.Checked+=(s,e)=>when.IsEnabled=true;later.Unchecked+=(s,e)=>when.IsEnabled=false;
        if(!settings){
            url.Height=62;url.AcceptsReturn=true;url.VerticalContentAlignment=VerticalAlignment.Top;url.Padding=new Thickness(8);url.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            Field(p,"Direct links   ·   one per line",url);p.Children.Add(checkRow);
            Field(p,"Save as",name);
            Action suggest=()=>{
#if HYPERION
                if(!manualStrategy)useHyperion.IsChecked=true;
#endif
                string[] lines=url.Text.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
                name.IsEnabled=lines.Length<=1;name.Text="";
                checkRow.Visibility=lines.Length==1?Visibility.Visible:Visibility.Collapsed;linkInfo.Text="Check size and resume support before starting.";
                if(!name.IsEnabled) name.Text="Use original filenames";
                else try { name.Text=Engine.Suggest(Engine.Parse(url.Text)); } catch(ArgumentException){}
            };
            url.TextChanged+=(s,e)=>suggest();suggest();
            if(repeat!=null){
                name.Text=repeat.Name;
                if(!String.IsNullOrEmpty(repeat.Expected))Info(p,"The saved SHA-256 check applies to this URL.");
            }
            w.Loaded+=(s,e)=>{url.Focus();url.SelectAll();};
        }
        var folder=GridOf(0,10,95);Put(folder,path);
        Put(folder,Btn("Browse",null,()=>{
            using(var d=new Forms.FolderBrowserDialog{SelectedPath=path.Text,Description="Choose download folder"})
                if(d.ShowDialog()==Forms.DialogResult.OK)path.Text=d.SelectedPath;
        }),2);
        Field(p,settings?"Default folder":"Save to",folder);
        if(!settings){
            var row=GridOf(0,20,144);Put(row,chooseGroup);Put(row,hold,2);Field(p,"Queue",row);
            later.Checked+=(s,e)=>hold.IsChecked=false;hold.Checked+=(s,e)=>later.IsChecked=false;
            var schedule=GridOf(170,0);schedule.Margin=M(0,16);Put(schedule,later);Put(schedule,when,1);p.Children.Add(schedule);
            var info=T("Local time • Keep Relay open for scheduled starts.",12,muted);info.Margin=M(0,5);p.Children.Add(info);
        }
        var ruleBar=GridOf(0,140);ruleBar.Margin=M(0,12);
        var review=Option("Preview download rules",engine.Data.DownloadRules.Any(r=>r.Enabled));review.Name="PreviewDownloadRules";review.Margin=M();
        Put(ruleBar,review);Put(ruleBar,Btn("Manage rules","tag",()=>{ManageRules();review.IsChecked=engine.Data.DownloadRules.Any(r=>r.Enabled);}),1);
        p.Children.Add(ruleBar);
#if HYPERION
        if(!settings){
            var card=Stack();
            card.Children.Add(useHyperion);
            var hint=T("Hyperion is the default for a single HTTPS link. Redirects, batches and other protocols use the standard engine.",12,muted);
            hint.TextWrapping=TextWrapping.Wrap;hint.Margin=M(0,4,0,12);
            card.Children.Add(hint);
            var inset=Box(card,MutedFill(),12);
            inset.Padding=M(14,0);inset.Margin=M(0,10,0,0);p.Children.Add(inset);
        }
#endif
        var error=T("",13,"#B43244");error.TextWrapping=TextWrapping.Wrap;error.Margin=M(0,10);p.Children.Add(error);
        Job existing=null;
        var openExisting=Btn("Open existing download","info",()=>{
            var match=existing;
            if(match==null)return;
            w.Close();
            Guard(()=>Details(match));
        });
        openExisting.Name="OpenExistingDownload";
        openExisting.Visibility=Visibility.Collapsed;
        openExisting.HorizontalAlignment=HorizontalAlignment.Left;
        p.Children.Add(openExisting);
        Func<Uri,bool> showExisting=link=>{
            existing=engine.FindDownload(link);
            if(existing==null)return false;
            error.Text="This link is already in Downloads or the archive.";
            openExisting.Visibility=Visibility.Visible;
            return true;
        };
        url.TextChanged+=(s,e)=>{
            if(existing==null)return;
            existing=null;openExisting.Visibility=Visibility.Collapsed;error.Text="";
        };
        var actions=Stack(true);actions.HorizontalAlignment=HorizontalAlignment.Right;actions.Margin=M(0,14);
        var cancel=Btn("Cancel",null,()=>w.Close());cancel.IsCancel=true;cancel.Margin=M(0,0,10);actions.Children.Add(cancel);
        var submit=Btn("Start download","download",()=>{
            existing=null;openExisting.Visibility=Visibility.Collapsed;
            try {
                var dir=path.Text.Trim();
                if(!Path.IsPathRooted(dir))throw new ArgumentException("Choose a full folder path.");
                {
                    var links=url.Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Where(l=>l.Trim()!="").Select(Engine.Parse).ToArray();
                    if(links.Length==0)throw new ArgumentException("Paste a direct file link first.");
                    DateTime? start=null;
                    if(later.IsChecked==true){
                        DateTime local;
                        if(!DateTime.TryParseExact(when.Text.Trim(),"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.AssumeLocal,out local) || local<=DateTime.Now)
                            throw new ArgumentException("Enter a future local date and time as YYYY-MM-DD HH:mm.");
                        start=local.ToUniversalTime();
                    }
                    if(links.Length==1 && repeat==null && engine.Data.SkipDuplicates && showExisting(links[0]))return;
                    RoutePreview[] plans=null;
                    if(review.IsChecked==true){
                        plans=ReviewRules(w,links,dir,name.Text,(string)chooseGroup.SelectedItem,engine.Data.SkipDuplicates && repeat==null,
                            start.HasValue?"Schedule":hold.IsChecked==true?"Add paused":"Start download");
                        if(plans==null)return;
                        if(start.HasValue && start.Value<=DateTime.UtcNow)throw new ArgumentException("Choose a new start time.");
                    }
                    List<Job> added;
#if HYPERION
                    if(useHyperion.IsChecked==true && links.Length==1 && links[0].Scheme==Uri.UriSchemeHttps)
                        added=engine.AddHyperion(links,dir,name.Text,start,(string)chooseGroup.SelectedItem,hold.IsChecked==true,engine.Data.SkipDuplicates,repeat,plans,true);
                    else
#endif
                        added=engine.AddList(links,dir,name.Text,start,(string)chooseGroup.SelectedItem,hold.IsChecked==true,engine.Data.SkipDuplicates,repeat,plans);
                    if(added.Count==0){
                        if(links.Length==1 && showExisting(links[0]))return;
                        throw new ArgumentException("Those URLs are already in the library.");
                    }
                    RefreshGroup("All queues");
                    search.Clear();SelectFilter("All downloads");
                }
                w.Close();Tick();
            } catch(Exception ex){error.Text=ex.Message;}
        },true);
        Action buttonText=()=>((TextBlock)((StackPanel)submit.Content).Children[1]).Text=later.IsChecked==true?"Schedule":hold.IsChecked==true?"Add paused":"Start download";
        later.Checked+=(s,e)=>buttonText();later.Unchecked+=(s,e)=>buttonText();hold.Checked+=(s,e)=>buttonText();hold.Unchecked+=(s,e)=>buttonText();buttonText();
        submit.Name="StartTransfer";submit.IsDefault=true;actions.Children.Add(submit);actions.Margin=M();
        Present(w,p,actions,"download","Choose a destination, queue and start time.");
    }

    public Desktop(Engine e,bool test){
        engine=e;testing=test;
        Title="Relay "+Release.Label+"  •  Download Manager";Width=Math.Min(1480,SystemParameters.WorkArea.Width-20);Height=Math.Min(956,SystemParameters.WorkArea.Height-18);MinWidth=975;MinHeight=630;
        filter=engine.Data.OpenView;InstallChrome();
        WindowStartupLocation=WindowStartupLocation.CenterScreen;FontFamily=new FontFamily("Segoe UI");Background=B(paper);
        if(testing){Width=1480;Height=944;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.Manual;Left=-5000;Top=-5000;}
        Compose();SetupClipboardMonitor();SetupTray();AllowDrop=true;
        DragOver+=(s,args)=>{args.Effects=args.Data.GetDataPresent(DataFormats.Text)||args.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;args.Handled=true;};
        Drop+=(s,args)=>Guard(()=>{if(args.Data.GetDataPresent(DataFormats.FileDrop))ImportPath(((string[])args.Data.GetData(DataFormats.FileDrop))[0]);else ImportText((string)args.Data.GetData(DataFormats.Text));});
        PreviewKeyDown+=(s,args)=>{
            if(args.IsRepeat)return;
            if(args.Key==Key.F1){args.Handled=true;Guard(()=>Guide());return;}
            if(Keyboard.Modifiers==ModifierKeys.Control && args.Key==Key.L){
                Guard(ToggleLimit);args.Handled=true;return;
            }
            if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift) && args.Key==Key.M){
                Guard(Mini);args.Handled=true;return;
            }
            if(selected.Count==0 || search.IsKeyboardFocusWithin)return;
            if(Keyboard.Modifiers==ModifierKeys.None && args.Key==Key.Escape){
                ToggleSelection(false);
            }else if(Keyboard.Modifiers==ModifierKeys.Control && args.Key==Key.C){
                Guard(()=>Clipboard.SetText(String.Join(Environment.NewLine,shown.Where(selected.Contains).Select(x=>x.Url))));
            }else if(Keyboard.Modifiers==ModifierKeys.None && args.Key==Key.Space && !(Keyboard.FocusedElement is CheckBox)){
                Guard(()=>Multi(pauseSet.IsEnabled?"Paused":"Queued"));
            }else if(Keyboard.Modifiers==ModifierKeys.None && selected.Count==1 && (args.Key==Key.F2 || args.Key==Key.Return && !(Keyboard.FocusedElement is Button))){
                Guard(()=>Details(selected.First()));
            }else return;
            args.Handled=true;
        };
        KeyDown+=(s,args)=>{
            if(Keyboard.Modifiers!=ModifierKeys.Control)return;
            if(args.Key==Key.OemComma)SettingsHome();
            if(args.Key==Key.M)Mini();
            if(args.Key==Key.B)Batch();
            if(args.Key==Key.I)ImportList();
            if(args.Key==Key.N)Dialog(false);
            if(args.Key==Key.F||args.Key==Key.K){search.Focus();search.SelectAll();args.Handled=true;}
            if(args.Key==Key.A&&!search.IsKeyboardFocusWithin){ToggleSelection(true);args.Handled=true;}
            if(args.Key==Key.V && !search.IsKeyboardFocusWithin)Guard(()=>Dialog(false,Clipboard.GetText()));
        };
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
        timer.Tick+=(s,args)=>{timer.Interval=TimeSpan.FromMilliseconds(engine.Data.Lightweight?900:300);Guard(Tick);};
        Loaded+=(s,args)=>{
            timer.Start();
            if(testing)return;
            BrowserBridge.Start(AcceptBrowser,()=>Dispatcher.Invoke(new Action(()=>{
                Show();
                if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
                Activate();
            })),engine.BrowserCaptureCompleted,engine.BrowserQueue);
            if(engine.Data.StartMinimized)WindowState=WindowState.Minimized;
        };
        Closing+=(s,args)=>{
            if(!testing && engine.Data.CloseToTray && !quitting){args.Cancel=true;Hide();return;}
            if(!testing && engine.Data.ConfirmExit && engine.Data.Items.Any(x=>x.Busy) && MessageBox.Show(this,"Stop active transfers and close Relay?","Close Relay",MessageBoxButton.YesNo)!=MessageBoxResult.Yes){args.Cancel=true;return;}
            if(mini!=null)mini.Close();closing=true;timer.Stop();engine.Shutdown();
        };
    }
#if TEST_UI
    string capturePath;
    double captureScale;
    void Capture(FrameworkElement root,string key){
        if(capturePath==null)return;
        root.UpdateLayout();
        var restore=new List<Action>();
        try{
            Func<string,string> mask=value=>{
                if(value==null)return "";
                if(value.Contains(@":\") || value.Contains(Environment.UserName+@"\")){
                    return @"C:\Downloads"+(value.EndsWith("Models")?@"\Models":"");
                }
                return System.Text.RegularExpressions.Regex.Replace(value,@"127\.0\.0\.1(:\d+)?","files.example");
            };
            foreach(var t in Descend(root).OfType<TextBlock>().ToArray()){
                var prior=t.Text;if(prior==mask(prior))continue;
                restore.Add(()=>t.Text=prior);t.Text=mask(prior);
            }
            foreach(var t in Descend(root).OfType<TextBox>().ToArray()){
                var prior=t.Text;if(prior==mask(prior))continue;
                restore.Add(()=>t.Text=prior);t.Text=mask(prior);
            }
            root.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth*captureScale),(int)Math.Ceiling(root.ActualHeight*captureScale),96*captureScale,96*captureScale,PixelFormats.Pbgra32);
            bmp.Render(root);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=File.Create(Path.Combine(capturePath,key+".png")))encoder.Save(stream);
        }finally{foreach(var undo in restore)undo();root.UpdateLayout();}
    }
    void Snapshot(string file){
        UpdateLayout();
        var root=(FrameworkElement)Content;
        Capture(root,Path.GetFileNameWithoutExtension(file));
        var bmp=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(root);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using(var stream=File.Create(file))encoder.Save(stream);
    }
    async System.Threading.Tasks.Task VerifyWorkspace(string path, Job file){
        if(file.AddedUtc==DateTime.MinValue)throw new Exception("Missing timestamp");
        string original=file.Output, moved=Path.Combine(path,"Relocated.pdf");
        File.Move(original,moved);
        while(scanning)await System.Threading.Tasks.Task.Delay(20);
        await ScanLocal(true);
        segments["Missing"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(shown.Length!=1||!Gone(file))throw new Exception("Missing filter");
        file.Expected=Tools.Digest(moved);
        var wrong=Path.Combine(path,"wrong-size.pdf");File.WriteAllText(wrong,"wrong");
        try{await Relink(file,wrong);throw new Exception("Wrong size allowed");}catch(IOException){}
        File.WriteAllBytes(wrong,new byte[file.Total]);
        try{await Relink(file,wrong);throw new Exception("Wrong hash allowed");}catch(IOException){}
        await Relink(file,moved);
        if(shown.Length!=0 || !String.Equals(file.Output,new FileInfo(moved).FullName,StringComparison.OrdinalIgnoreCase))
            throw new Exception("Relink: missing rows="+shown.Length+", actual="+file.Output+", expected="+moved);
        SelectFilter("Finished");ToggleSelection(true);
        master.Focus();
        var escape=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this),0,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent};
        RaiseEvent(escape);
        if(selected.Count!=0 || !escape.Handled)throw new Exception("Escape did not clear the selection");
        ToggleSelection(true);
        archiveSet.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!engine.Data.History.Contains(file)||!File.Exists(moved))throw new Exception("Selection archive");
        CheckPopup(ArchiveWindow,"archive");engine.Restore(file);SelectFilter("All downloads");
        engine.Update(()=>engine.Data.Queues.Add(new QueueRule{Name="Review",Held=true}));
        Compose();
        Tab("Waiting");
        var job=shown.First(x=>x.State=="Paused");
        ToggleSelection(true);MoveSelection("Review");
        RefreshGroup("Review");
        if(!shown.Contains(job))throw new Exception("Move to queue");
        ToggleSelection(true);startSet.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(job.State!="Queued")throw new Exception("Selection resume");
        ToggleSelection(true);pauseSet.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(job.State!="Paused")throw new Exception("Selection pause");
        SelectFilter("All downloads");
        SortBy("Name");
        if(!shown.SequenceEqual(shown.OrderBy(x=>x.Name)))throw new Exception("Sort by name");
        SortBy("Newest");
        sideButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(overview.IsVisible||!engine.Data.HideChart)throw new Exception("Overview did not collapse");
        ToggleOverview();UpdateLayout();Refresh();
        SetScope(false,Kind(job));SetScope(true,"Review");
        if(!shown.Contains(job)||shown.Any(x=>Kind(x)!=Kind(job)||x.Group!="Review"))throw new Exception("Combined scope failed");
        ToggleSelection(true);UpdateLayout();
        if(!selectionDock.IsVisible)throw new Exception("Selection commands absent");
        ResetHome();UpdateLayout();
        if(selectionDock.IsVisible||shown.Length!=engine.Data.Items.Count||totals.Sum(x=>int.Parse(x.Text))!=shown.Length)
            throw new Exception("Overview count or scope reset");
        Console.WriteLine("PASS combined category and queue filtering, selection toolbar, overview counts and reset");
        var saved=engine.ReloadForTest();
        if(!saved.Items.Any(x=>x.Output==moved && x.AddedUtc!=DateTime.MinValue))throw new Exception("Missing file history");
        engine.Data.SkipDuplicates=true;engine.Data.DefaultPaused=true;
        var submitAgain=Dispatcher.BeginInvoke(new Action(()=>{
            var dialog=Application.Current.Windows.OfType<Window>().First(a=>a!=this);
            var submit=Descend(dialog).OfType<Button>().Single(x=>x.Name=="StartTransfer");
            submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(dialog.IsVisible)throw new Exception("Repeat download blocked");
        }));
        Dialog(false,file.Url,file);await submitAgain;
        var fresh=engine.Data.Items[0];
        if(fresh==file||fresh.Url!=file.Url||fresh.Name==file.Name||fresh.Expected!=file.Expected||fresh.State!="Paused"||!File.Exists(file.Output))throw new Exception("Repeat checksum, name or original file");
        engine.Remove(fresh);
        int beforeDuplicate=engine.Data.Items.Count;
        var blockedDuplicate=Dispatcher.BeginInvoke(new Action(()=>{
            var dialog=Application.Current.Windows.OfType<Window>().First(a=>a!=this);
            var controls=Descend(dialog).ToArray();
            var submit=controls.OfType<Button>().Single(x=>x.Name=="StartTransfer");
            var existingDownload=controls.OfType<Button>().Single(x=>x.Name=="OpenExistingDownload");
            controls.OfType<CheckBox>().Single(x=>x.Name=="PreviewDownloadRules").IsChecked=true;
            submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(existingDownload.Visibility!=Visibility.Visible || engine.Data.Items.Count!=beforeDuplicate)
                throw new Exception("Missing action for an existing download");
            Dispatcher.BeginInvoke(new Action(()=>{
                var info=Application.Current.Windows.OfType<Window>().Single(a=>a!=this);
                if(!SettingText((DependencyObject)info.Content).Contains(file.Name))
                    throw new Exception("Wrong existing download opened");
                info.Close();
            }),DispatcherPriority.ApplicationIdle);
            existingDownload.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }));
        Dialog(false,file.Url);await blockedDuplicate;
        engine.Data.SkipDuplicates=false;engine.Data.DefaultPaused=false;
        Console.WriteLine("PASS duplicate opens the existing download and Escape clears selection");
        Console.WriteLine("PASS intentional duplicate and preserved SHA-256, new filename, original file");
        var hyperion=new Job{Hyperion=true,State="Paused",Url=file.Url,Name="checkpoint.bin",
            Folder=path,Group="Main",Done=1048576,HyperionSaved=1048576,Total=4194304};
        var checkpointRecovery=Dispatcher.BeginInvoke(new Action(()=>{
            var dialog=Application.Current.Windows.OfType<Window>().Single(a=>a!=this);
            var controls=Descend(dialog).ToArray();
            var submit=controls.OfType<Button>().Single(x=>x.Name=="RecoverTransfer");
            var replacement=controls.OfType<TextBox>().Single(x=>x.Name=="ReplacementUrl");
            if(!submit.IsEnabled)throw new Exception("Saved Hyperion checkpoint cannot retry original link");
            replacement.Text="https://example.invalid/replacement.bin";
            if(submit.IsEnabled)throw new Exception("Hyperion accepted an in-place replacement link");
            replacement.Clear();
            if(!submit.IsEnabled)throw new Exception("Original link did not re-enable retry");
            submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }));
        RecoveryPanel(hyperion);await checkpointRecovery;
        if(hyperion.State!="Queued" || hyperion.HyperionSaved!=1048576)
            throw new Exception("Retry did not preserve the Hyperion checkpoint");
        Console.WriteLine("PASS Hyperion recovery enables retry on the original link and preserves separate-copy policy");
        Console.WriteLine("PASS missing file scan, relink by length and SHA-256, selected archive, restore, queue move, selected resume and pause, sort, overview, timestamps");
    }
    static IEnumerable<DependencyObject> Descend(DependencyObject parent){
        yield return parent;
        foreach(var item in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
            foreach(var child in Descend(item))yield return child;
    }
    void VerifyPersonalization(string path){
        var d=engine.Data;
        var example=Stack();
        var dates=new[]{DateTime.Today,DateTime.Today.AddDays(-6),DateTime.Today.AddDays(-7),DateTime.Today.AddDays(-29),DateTime.Today.AddDays(-30),DateTime.MinValue};
        ActivityPage(example,dates.Select(date=>new Job{CompletedUtc=date==DateTime.MinValue?date:date.ToUniversalTime(),Total=100,Name="demo.txt",Url="https://example.invalid"}).ToArray());
        var totals=SettingText(example).Take(12).ToArray();
        if(totals[1]!="100 B"||totals[4]!="200 B"||totals[7]!="400 B"||totals[10]!="600 B")throw new Exception("Statistics boundaries");
        Console.WriteLine("PASS Today, last 7 and 30 days, all time and undated transfers");
        SetLimit(327);ToggleLimit();if(d.LimitKB!=0)throw new Exception("Limiter off");
        ToggleLimit();if(d.LimitKB!=327)throw new Exception("Limiter restore");
        if(ProfileLimit(d,"Gaming")!=d.QuickC||ProfileLimit(d,"Streaming")!=d.QuickB||
            ProfileLimit(d,"Balanced")!=d.QuickA||ProfileLimit(d,"Maximum speed")!=0)
            throw new Exception("Bandwidth profiles");
        const string candidate="https://example.invalid/file?token=one";
        if(!Tools.ClipboardLinks("Review "+candidate+"#fragment "+candidate+"\nhttps://user:pass@example.invalid/").SequenceEqual(new[]{candidate}) ||
            Tools.ClipboardLinks(new string(' ',65537)+candidate).Length!=0 ||
            Tools.ClipboardLinks(String.Join(" ",Enumerable.Range(0,502).Select(i=>"https://example.invalid/"+i))).Length!=501)
            throw new Exception("Clipboard URL review");
        var json=Path.Combine(path,"prefs.json");
        File.WriteAllText(json,Profile(d));
        var profile=ReadProfile(json);
        if(profile["Connections"]!=d.Connections||profile["Accent"]!=d.AccentIndex)throw new Exception("Profile round trip");
        File.WriteAllText(json,"{}");
        try{ReadProfile(json);throw new Exception("Invalid profile accepted");}catch(InvalidDataException){}
        File.WriteAllText(json,TransferJson());
        if(!ReadTransferLinks(json).Select(u=>u.AbsoluteUri).SequenceEqual(d.Items.Select(j=>j.Url).Distinct()))throw new Exception("Restore links");
        var archived=new Job{Url="https://example.invalid/older",State="Completed"};
        File.WriteAllText(json,TransferJson(new[]{archived,archived}));
        if(ReadTransferLinks(json).Single().AbsoluteUri!=archived.Url)throw new Exception("Archive export");
        try{TransferJson(Enumerable.Range(0,501).Select(i=>new Job{Url="https://example.invalid/"+i}));throw new Exception("Oversized backup accepted");}catch(InvalidDataException){}
        var report=Path.Combine(path,"report.zip");DiagnosticReport(report);
        using(var zip=System.IO.Compression.ZipFile.OpenRead(report))
        using(var input=new StreamReader(zip.GetEntry("summary.json").Open())){
            var content=input.ReadToEnd();
            if(content.Contains("127.0.0.1")||content.Contains("Zephyr")||content.Contains(d.Items[0].Name)||!content.Contains("Transfers"))throw new Exception("Diagnostic report");
            var data=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>>(content);
            if((string)data["Architecture"]!=Release.Architecture || (int)data["HyperionTransfers"]!=d.Items.Count(j=>j.Hyperion))
                throw new Exception("Missing Hyperion diagnostic fields");
#if HYPERION
            if((string)data["HyperionWorker"]!="Present")throw new Exception("Missing installed worker status");
#else
            if((string)data["HyperionWorker"]!="Unavailable")throw new Exception("Incorrect stable worker status");
#endif
        }
        if(PublicModel("https://example.invalid/owner/project","some/path.bin")!="https://example.invalid/owner/project/resolve/main/some/path.bin")throw new Exception("Model link");
        if(PublicModel("owner/model","weights/model.safetensors","rev-1")!="https://huggingface.co/owner/model/resolve/rev-1/weights/model.safetensors")
            throw new Exception("Versioned model link");
        var modelBatch=PublicModelBatch("owner/model","config.json\r\nweights/part.bin\nconfig.json","rev-1");
        if(!modelBatch.SequenceEqual(new[]{"https://huggingface.co/owner/model/resolve/rev-1/config.json",
            "https://huggingface.co/owner/model/resolve/rev-1/weights/part.bin"}))
            throw new Exception("Model batch links and revision");
        try{PublicModelBatch("owner/model","config.json\n../outside","rev-1");throw new Exception("Unsafe model batch accepted");}catch(ArgumentException){}
        var sampleA=Path.Combine(path,"duplicate-check-a");var sampleB=Path.Combine(path,"duplicate-check-b");var sampleC=Path.Combine(path,"duplicate-check-c");
        File.WriteAllText(sampleA,"same");File.WriteAllText(sampleB,"same");File.WriteAllText(sampleC,"else");
        if(!Tools.SameContent(sampleA,new[]{sampleA,sampleC,sampleB,sampleB},System.Threading.CancellationToken.None).SequenceEqual(new[]{sampleB}))
            throw new Exception("SHA-256 duplicate lookup");
        try{PublicModel("owner/model","model.bin","../main");throw new Exception("Invalid model revision accepted");}catch(ArgumentException){}
        try{PublicModel("https://example.invalid/bad/name","../secret");throw new Exception("Invalid model path accepted");}catch(ArgumentException){}
        Dispatcher.BeginInvoke(new Action(()=>{
            var w=Application.Current.Windows.OfType<Window>().First(a=>a!=this);
            var inputs=Descend(w.Content as DependencyObject).OfType<TextBox>().ToArray();
            inputs[0].Text="Study stuff";inputs[1].Text="xyz";
            Descend((DependencyObject)w.Content).OfType<Button>().Single(b=>b.Name=="CommitSheet").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }));
        EditCategory("+ New category");
        SelectFilter("Study stuff");if(engine.Category("demo.XYZ").Name!="Study stuff"||filter!="Study stuff")throw new Exception("Category routing");
        SelectFilter("All downloads");
        Console.WriteLine("PASS custom category, limiter memory, bandwidth profiles, clipboard review, preferences and link JSON, diagnostics ZIP, versioned model paths");
    }
    static IEnumerable<TElement> VisualChildren<TElement>(DependencyObject root) where TElement:DependencyObject{
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
            var child=VisualTreeHelper.GetChild(root,i);
            if(child is TElement)yield return (TElement)child;
            foreach(var nested in VisualChildren<TElement>(child))yield return nested;
        }
    }
    static void VerifyScroll(ScrollViewer viewer,bool horizontal=false){
        viewer.UpdateLayout();
        if(!SystemParameters.HighContrast){
            var bar=VisualChildren<ScrollBar>(viewer).First(x=>x.IsVisible && (x.Orientation==Orientation.Horizontal)==horizontal);
            var grip=VisualChildren<Border>(bar).First(x=>x.Name=="grip");
            if((horizontal?grip.ActualHeight:grip.ActualWidth)!=2 || grip.Opacity!=0 || (horizontal?bar.ActualHeight:bar.ActualWidth)<10)
                throw new Exception("Scrollbar style or hit area");
        }
        if(horizontal)viewer.ScrollToRightEnd();else viewer.ScrollToBottom();
        viewer.UpdateLayout();
        if((horizontal?viewer.HorizontalOffset:viewer.VerticalOffset)<=0)throw new Exception("Cannot scroll");
        viewer.ScrollToHome();viewer.UpdateLayout();
        if(viewer.VerticalOffset!=0||viewer.HorizontalOffset!=0)throw new Exception("Cannot return to top");
    }
    void VerifySettings(string path){
        Dispatcher.BeginInvoke(new Action(()=>{
            var popup=Application.Current.Windows.OfType<Window>().First(a=>a!=this);
            var frame=(Border)popup.Content;var ui=(Grid)((DockPanel)frame.Child).Children[1];
            var rail=(DockPanel)((Border)ui.Children[0]).Child;
            var sidebar=(StackPanel)((ScrollViewer)rail.Children[1]).Content;
            var body=(DockPanel)ui.Children[1];var pages=(ScrollViewer)body.Children[2];
            var heading=Descend(body.Children[0]).OfType<TextBlock>().Single(t=>t.Name=="PageTitle");
            Action<int> go=i=>{sidebar.Children.OfType<Button>().Single(b=>b.Name=="Page"+i).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));popup.UpdateLayout();};
            for(int i=0;i<19;i++){
                go(i);Capture(frame,"settings"+i);if(pages.ExtentHeight==0)throw new Exception("Settings page empty");
                if(i==7){
                    var link=Descend((DependencyObject)pages.Content).OfType<Button>().Single(b=>b.Name=="CreatorProfile");
                    if((string)link.ToolTip!="https://github.com/Zephyrex21"||!link.IsEnabled)throw new Exception("Creator profile missing");
                    Console.WriteLine("PASS creator profile target in About");
                }
                {
                    var bmp=new RenderTargetBitmap((int)frame.ActualWidth,(int)frame.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(frame);
                    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
                    using(var stream=File.Create(Path.Combine(path,"settings"+i+".png")))encoder.Save(stream);
                }
            }
            double width=popup.Width,height=popup.Height;
            popup.Width=919;popup.Height=574;
            for(int n=0;n<19;n++){
                go(n);
                if(pages.ViewportWidth<480||pages.ViewportHeight<240||pages.ExtentHeight<1)throw new Exception("Small window page "+n);
            }
            go(14);
            VerifyScroll(pages);
            VerifyScroll((ScrollViewer)rail.Children[1]);
            var testScroller=new ScrollViewer{Content=new Border{Width=2000,Height=1000},HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
            pages.Content=testScroller;testScroller.Height=175;popup.UpdateLayout();
            VerifyScroll(testScroller,true);
            Console.WriteLine("PASS hidden idle scrollbars, 2-DIP grips, wide hit targets, horizontal and vertical scroll and return");
            popup.Width=width;popup.Height=height;
            Console.WriteLine("PASS 19 settings pages in a 919 x 574 dialog");
            go(0);
            var start=(Button)((Grid)((Border)((StackPanel)pages.Content).Children[0]).Child).Children[2];
            start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var bottom=(Grid)((StackPanel)body.Children[1]).Children[1];var walk=(StackPanel)bottom.Children[0];
            foreach(var expected in new[]{"Appearance","Layout & columns","Downloads","Files & storage"}){
                if(heading.Text!=expected)throw new Exception("Guide navigation");
                var next=(Button)walk.Children[2];if(next.IsEnabled)next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            var find=(TextBox)((Grid)rail.Children[0]).Children[0];
            find.Text="proxy";
            if(heading.Text!="Proxy")throw new Exception("Settings search");
            find.Text="per simultaneous";
            if(heading.Text!="Downloads")throw new Exception("Label search");
            find.Text="";go(2);
            var controls=(StackPanel)((StackPanel)pages.Content).Children.OfType<Border>().First().Child;
            var connections=(TextBox)((Grid)controls.Children[4]).Children[1];
            var buttons=(StackPanel)bottom.Children[1];
            Action save=()=>((Button)buttons.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            connections.Text="33";go(1);save();
            if(!popup.IsVisible || heading.Text!="Downloads" || engine.Data.Connections==33)throw new Exception("Invalid settings accepted");
            connections.Text="12";
            go(1);
            var choices=Descend((DependencyObject)pages.Content).OfType<Button>().ToArray();
            foreach(string key in new[]{"Theme2","Theme1","Accent2"})choices.Single(b=>b.Name==key).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var appearance=(StackPanel)((Border)((StackPanel)pages.Content).Children[1]).Child;
            ((CheckBox)((Grid)appearance.Children[0]).Children[1]).IsChecked=true;
            ((CheckBox)((Grid)appearance.Children[2]).Children[1]).IsChecked=false;
            go(0);
            var group=(StackPanel)((Border)((StackPanel)pages.Content).Children[4]).Child;
            var toggle=(CheckBox)((Grid)group.Children[4]).Children[1];
            toggle.IsChecked=true;
            save();
        }));
        SettingsHome();
        UpdateLayout();Tick();
        if(chart.IsVisible || monitor.IsVisible || rows.Children.Count==0)throw new Exception("Compact layout failed");
        var saved=engine.ReloadForTest();
        if(!saved.Dark || saved.FollowSystem || saved.AccentIndex!=2 || !saved.ConfirmExit || saved.Connections!=12 || !saved.Compact || !saved.HideChart)throw new Exception("Settings persistence");
        VerifyPersonalization(path);
        Console.WriteLine("PASS 19 settings pages, four-step setup guide, label search, invalid input, layout toggles, save and reload");
    }
    void CheckPopup(Action open,string key=null){
        Dispatcher.BeginInvoke(new Action(()=>{
            var w=Application.Current.Windows.OfType<Window>().First(a=>a!=this);
            w.UpdateLayout();
            var parts=Descend((DependencyObject)w.Content).ToArray();
            if(key=="rules" && !SettingText((DependencyObject)w.Content).Any(t=>t.Contains("Archive routing")))throw new Exception("Missing rule preview");
            if(key=="batch"){
                var pattern=parts.OfType<TextBox>().Single(b=>b.Name=="Pattern");
                pattern.Text="https://files.example/part-*.zip";
                var label=parts.OfType<TextBlock>().Single(t=>t.Name=="BatchCount");
                var lastField=parts.OfType<TextBox>().Single(b=>b.Name=="LastNumber");
                lastField.Text="501";if(label.Text!="Preview")throw new Exception("Batch overflow");
                lastField.Text="12";if(label.Text!="12 links"||!SettingText((DependencyObject)w.Content).Any(t=>t.Contains("part-12.zip")&&t.Contains("part-01.zip")))throw new Exception("Batch preview");
            }
            if(key=="queues"){
                var checks=parts.OfType<CheckBox>().ToArray();
                foreach(string preset in new[]{"Every day","Weekends","Weekdays"}){
                    parts.OfType<Button>().Single(b=>AutomationProperties.GetName(b)==preset).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(checks.Length!=9 || checks[1].IsChecked!=true || checks.Skip(2).Count(c=>c.IsChecked==true)!=(preset=="Every day"?7:preset=="Weekdays"?5:2))throw new Exception("Schedule preset");
                }
            }
            if(key=="archive"){
                var q=parts.OfType<TextBox>().Single(t=>t.Name=="ArchiveSearch");
                q.Text="no-such-file";if(!SettingText((DependencyObject)w.Content).Any(t=>t.StartsWith("No results")))throw new Exception("Archive filter");
                q.Text="relocated";if(!SettingText((DependencyObject)w.Content).Contains("Relocated.pdf"))throw new Exception("Archive search");
                q.Clear();
            }
            if(key!=null)Capture((FrameworkElement)w.Content,key);
            if(w.ActualWidth<100 || w.ActualHeight<100)throw new Exception("Dialog did not lay out.");
            w.Close();
        }));
        open();
    }
    void VerifyGuide(string path){
        if(typeof(Desktop).Assembly.GetManifestResourceNames().Count(n=>n.StartsWith("Guide."))==0)return;
        Dispatcher.BeginInvoke(new Action(()=>{
            var w=Application.Current.Windows.OfType<Window>().First(a=>a!=this);
            var root=(FrameworkElement)w.Content;w.UpdateLayout();
            Func<string,Button> button=n=>Descend(root).OfType<Button>().Single(x=>x.Name==n);
            Action<string> click=n=>button(n).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Func<string> title=()=>Descend(root).OfType<TextBlock>().Single(x=>x.Name=="TopicTitle").Text;
            if(title()!="Downloads")throw new Exception("Help context");
            foreach(var lesson in lessons){
                click("Topic"+lesson[0]);w.UpdateLayout();
                if(title()!=lesson[2] || ((BitmapSource)((Image)button("ZoomGuide").Content).Source).PixelWidth<800)throw new Exception("Guide topic "+lesson[0]);
            }
            var input=Descend(root).OfType<TextBox>().Single(t=>t.Name=="GuideSearch");
            input.Text="qqqxyz";if(Descend(root).OfType<Button>().Any(b=>b.Name=="ZoomGuide"))throw new Exception("Empty guide result");
            input.Text="weekends weekly";if(title()!="Weekly presets")throw new Exception("Guide keyword search");
            Dispatcher.BeginInvoke(new Action(()=>{
                var zoom=Application.Current.Windows.OfType<Window>().First(a=>a.Owner==w);zoom.UpdateLayout();
                var img=Descend((DependencyObject)zoom.Content).OfType<Image>().Single();
                double old=img.ActualWidth;
                Descend((DependencyObject)zoom.Content).OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="3×").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                zoom.UpdateLayout();if(img.ActualWidth<=old)throw new Exception("Guide zoom");
                zoom.Close();
            }),DispatcherPriority.ApplicationIdle);
            click("ZoomGuide");input.Clear();click("Topicactive");w.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(root);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=File.Create(Path.Combine(path,"help.png")))encoder.Save(stream);
            click("Topicsettings2");
            Dispatcher.BeginInvoke(new Action(()=>{
                var settings=Application.Current.Windows.OfType<Window>().First(a=>a!=this);
                if(Descend((DependencyObject)settings.Content).OfType<TextBlock>().Single(b=>b.Name=="PageTitle").Text!="Downloads")throw new Exception("Guide link");
                settings.Close();
            }));
            click("VisitSettings");
        }));
        Guide("settings2");
        Console.WriteLine("PASS "+lessons.Length+" guide topics, illustrations, keyword search, empty state, zoom and settings link");
    }
    void SelfTest(string path,string url){
        if(Double.TryParse(Environment.GetEnvironmentVariable("RELAY_GUIDE_SCALE"),NumberStyles.Float,CultureInfo.InvariantCulture,out captureScale)&&captureScale>=1&&captureScale<=5){
            capturePath=Path.Combine(path,"Guide");Directory.CreateDirectory(capturePath);
        }
        int stage=0;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(220)};
        Job j=null;
        timer.Tick+=async(s,e)=>{
            if(stage==0){
                timer.Stop();
                foreach(var symbol in glyphs.Keys)Icon(symbol,ink);
                Console.WriteLine("PASS icon geometry for "+glyphs.Count+" actions and aliases");
                var fly=Flyout(bulk);
                var option=new MenuItem{IsChecked=true,Header="Example_name"};fly.Items.Add(option);
                fly.ApplyTemplate();fly.Measure(new Size(400,500));fly.Arrange(new Rect(fly.DesiredSize));fly.UpdateLayout();
                if(!SystemParameters.HighContrast && option.Template.FindName("mark",option)==null)throw new Exception("Menu template missing");
                Console.WriteLine("PASS action menu template");
                Snapshot(Path.Combine(path,"empty.png"));
                WindowState=WindowState.Minimized;
                const string dashboardMarker="Test minimized dashboard";
                active.Text=dashboardMarker;
                for(int update=0;update<8;update++)Tick();
                if(active.Text!=dashboardMarker)throw new Exception("Minimized ticks refreshed the dashboard");
                WindowState=WindowState.Normal;
                Tick();
                if(active.Text==dashboardMarker)throw new Exception("Restored window did not refresh");
                Console.WriteLine("PASS 0 of 8 minimized ticks refreshed the dashboard; restored window updates");
                engine.Data.Folder=path;
#if HYPERION
                engine.Data.DefaultPaused=true;
                var optInStep=Dispatcher.BeginInvoke(new Action(()=>{
                    var dialog=Application.Current.Windows.OfType<Window>().First(w=>w!=this);
                    var choose=Descend(dialog).OfType<CheckBox>().Single(x=>x.Name=="ChooseHyperion");
                    if(choose.IsChecked!=true || !choose.IsEnabled)throw new Exception("Unexpected engine default");
                    choose.IsChecked=true;
                    Descend(dialog).OfType<Button>().Single(x=>x.Name=="StartTransfer").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }));
                Dialog(false,"https://example.invalid/default-engine.zip");await optInStep;
                var optedIn=engine.Data.Items.Single();
                if(!optedIn.Hyperion || !optedIn.AutomaticHyperion || optedIn.State!="Paused")throw new Exception("Opt-in selection was lost");
                engine.Remove(optedIn);
                engine.Data.DefaultPaused=false;
                Console.WriteLine("PASS Hyperion defaults on for a single HTTPS download");
#endif
                var sizeRule=new DownloadRule{Name="Large documents",Domain="127.0.0.1",Extensions="pdf",MinMB=1,LimitKB=8000};
                engine.Data.DownloadRules.Add(sizeRule);
                var submitStep=Dispatcher.BeginInvoke(new Action(async()=>{
                    var dlg=Application.Current.Windows.OfType<Window>().First(w=>w!=this);
                    var p=Descend(dlg).OfType<StackPanel>().Single(x=>x.Name=="LinkForm");
                    var check=p.Children.OfType<Grid>().First(g=>g.Children.OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Check link"));
                    var probe=check.Children.OfType<Button>().Single();
                    probe.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    for(int i=0;i<200 && !probe.IsEnabled;i++)await System.Threading.Tasks.Task.Delay(25);
                    if(!((TextBlock)check.Children[0]).Text.Contains("Resume supported"))throw new Exception("Link inspection failed");
                    Capture((FrameworkElement)dlg.Content,"add");
                    Console.WriteLine("PASS Check link detected resume support in New download");
                    // Schedule interaction before StartTransfer opens its modal review.
                    var reviewStep=Dispatcher.BeginInvoke(new Action(async()=>{
                        var review=Application.Current.Windows.OfType<Window>().Single(w=>w.Title.EndsWith("Review download rules"));
                        var controls=Descend(review).OfType<Button>().ToArray();
                        var sizes=controls.Single(b=>AutomationProperties.GetName(b)=="Check sizes");
                        sizes.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        for(int i=0;i<300 && !sizes.IsEnabled;i++)await System.Threading.Tasks.Task.Delay(25);
                        if(!SettingText((DependencyObject)review.Content).Any(t=>t=="Large documents"))throw new Exception("Size rule not matched");
                        controls.Single(b=>AutomationProperties.GetName(b)=="Start download").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }));
                    var submit=Descend(dlg).OfType<Button>().Single(x=>x.Name=="StartTransfer");
                    submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await reviewStep;
                }));
                Dialog(false,url+"/slow/Field-notes.pdf");await submitStep;
                engine.Data.DownloadRules.Remove(sizeRule);
                j=engine.Data.Items.First();
                if(j.Hyperion || j.LimitKB!=8000 || j.AppliedRule!=sizeRule.Name)throw new Exception("Rule not applied");
                Console.WriteLine("PASS New download, check sizes, review and apply rule");
                stage++;timer.Start();
            } else if(stage==1 && j.Done>0 && j.Busy){
                bulk.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); stage++;
            } else if(stage==2 && !j.Busy){
                if(j.State!="Paused")throw new Exception("UI pause failed");
                SelectFilter("Paused"); if(shown.Length!=1)throw new Exception("Filter failed");
                timer.Stop();
                long saved=j.Done;
                j.State="Failed";j.Error="Link unavailable (HTTP 403). Check for a fresh link.";
                SelectFilter("All downloads");Tab("Failed");
                if(shown.Length!=1 || title.Text!="Needs attention")throw new Exception("Recovery filter failed");
                var recoveryStep=Dispatcher.BeginInvoke(new Action(()=>{
                    var dlg=Application.Current.Windows.OfType<Window>().First(w=>w!=this);
                    var ui=(FrameworkElement)dlg.Content;ui.UpdateLayout();
                    var submit=Descend(ui).OfType<Button>().Single(x=>x.Name=="RecoverTransfer");
                    var replacement=Descend(ui).OfType<TextBox>().Single(x=>x.Name=="ReplacementUrl");
                    replacement.Text=url+"/new-source";
                    if(AutomationProperties.GetName(submit)!="Check & resume")throw new Exception("Replacement action missing");
                    replacement.Clear();ui.UpdateLayout();
                    var bmp=new RenderTargetBitmap((int)ui.ActualWidth,(int)ui.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(ui);
                    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
                    using(var stream=File.Create(Path.Combine(path,"recovery.png")))encoder.Save(stream);
                    submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }),DispatcherPriority.ApplicationIdle);
                RecoveryPanel(j);await recoveryStep;
                if(j.Done<saved || j.PendingUrl!=null)throw new Exception("Recovery did not preserve bytes");
                Console.WriteLine("PASS recovery filter, replacement input and retry original");
                SelectFilter("All downloads");stage++;timer.Start();
            } else if(stage==3 && !j.Busy && j.State!="Queued"){
                if(j.State!="Completed" || !File.ReadAllBytes(j.Output).SequenceEqual(File.ReadAllBytes(Path.Combine(path,"fixture"))))throw new Exception("UI download failed "+j.State+" "+j.Error);
                search.Text="nonmatching";if(shown.Length!=0)throw new Exception("Search failed");
                engine.Update(()=>j.Group="Fixture queue");
                search.Text="Fixture queue";if(shown.Length!=1||shown[0]!=j)throw new Exception("Queue search failed");
                engine.Update(()=>j.Group="Main");
                search.Clear();
                engine.Data.HoldBrowser=true;
                var vod=engine.AcceptBrowserLink(url+"/vod.m3u8","capture:stream:source:"+Guid.NewGuid(),true,"fixture.ts");
                SelectFilter("VOD downloads");
                if(shown.Length!=1 || shown[0]!=vod)throw new Exception("VOD scope failed");
                UpdateLayout();
                if(!Descend(rows).OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Transfer details for "+vod.Name))
                    throw new Exception("Keyboard-accessible row details missing");
                try {
                    engine.Edit(vod,url+"/other.m3u8",vod.Name,vod.Group,vod.Priority,0,"","");
                    throw new Exception("VOD source editing permitted");
                }catch(ArgumentException){}
                engine.Remove(vod);engine.Data.HoldBrowser=false;
                SelectFilter("All downloads");stage++;
                Console.WriteLine("PASS queue search, VOD scope, source protection and accessible transfer details");
            } else if(stage==4){
                Snapshot(Path.Combine(path,"completed.png"));
                engine.Data.LimitKB=800;
                engine.Add(url+"/slow/City-lights.mp4",path);
                engine.Add(url+"/slow/Design-kit.zip",path);
                var paused=engine.Add(url+"/slow/Studio-session.wav",path);
                engine.Pause(paused);
                stage++;
            } else if(stage==5 && engine.Data.Items[1].Done>400000 && engine.Data.Items[2].Done>400000){
                Refresh(); Snapshot(Path.Combine(path,"active.png"));
                timer.Stop();
                var detailStep=Dispatcher.BeginInvoke(new Action(()=>{
                    var dlg=Application.Current.Windows.OfType<Window>().First(a=>a!=this);
                    dlg.UpdateLayout();
                    var ui=(FrameworkElement)dlg.Content;
                    var bmp=new RenderTargetBitmap((int)ui.ActualWidth,(int)ui.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(ui);
                    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
                    using(var stream=File.Create(Path.Combine(path,"details.png")))encoder.Save(stream);
                    Capture(ui,"details");
                    var action=Descend(ui).OfType<Button>().Single(x=>x.Name=="TransferAction");
                    if((string)action.Tag!="Pause")throw new Exception("Expected a running transfer");
                    action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    dlg.Close();
                }),DispatcherPriority.ApplicationIdle);
                var inspected=engine.Data.Items[1];
                Details(inspected);await detailStep;
                for(int i=0;i<160&&inspected.Busy;i++)await System.Threading.Tasks.Task.Delay(25);
                if(inspected.State!="Paused")throw new Exception("Transfer detail pause failed");
                engine.Resume(inspected);Tick();timer.Start();
                Console.WriteLine("PASS live transfer detail window");
                layoutButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));UpdateLayout();Refresh();
                if(!engine.Data.Cards||rows.Children.Count!=2)throw new Exception("Card view");
                Snapshot(Path.Combine(path,"cards.png"));layoutButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Width=980;Height=700;UpdateLayout();Refresh();Snapshot(Path.Combine(path,"narrow.png"));
                Width=1480;Height=944;SwitchTheme();stage++;
            } else if(stage==6){
                Snapshot(Path.Combine(path,"dark.png"));timer.Stop();
                CheckPopup(Queues,"queues");CheckPopup(Batch,"batch");CheckPopup(Options);CheckPopup(Categories,"category");CheckPopup(BrowserOptions,"browser");
                CheckPopup(ManageRules);
                CheckPopup(()=>RuleEditor(this,null));
                var testRule=new DownloadRule{Name="Archive routing",Extensions="zip",LimitKB=512};
                engine.Data.DownloadRules.Add(testRule);
                CheckPopup(()=>ReviewRules(this,new[]{Engine.Parse("https://example.invalid/demo.zip")},path,null,"Main",true,"Add paused"),"rules");
                engine.Data.DownloadRules.Remove(testRule);
                Console.WriteLine("PASS download rule manager, editor and preview");
                CheckPopup(Stats);CheckPopup(ArchiveWindow);Mini();mini.Close();
                CheckPopup(()=>EditTransfer(engine.Data.Items.First()),"properties");
                CheckPopup(()=>Dialog(true));
                SwitchTheme();await VerifyWorkspace(path,j);VerifyGuide(path);VerifySettings(path);
                Console.WriteLine("PASS archive search, queue presets, batch preview and boundary");
                Close();
            }
        };
        timer.Start();
    }
#endif
    static RenderTargetBitmap RenderLogo(int size){
        var mark=Logo();mark.Width=mark.Height=size;
        mark.Measure(new Size(size,size));mark.Arrange(new Rect(0,0,size,size));mark.UpdateLayout();
        var bmp=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);bmp.Render(mark);
        return bmp;
    }
#if TEST_UI
    static void WriteIcons(string path){
        var sizes=new[]{16,20,24,32,40,48,64,96,128,256};
        using(var writer=new BinaryWriter(File.Create(path))){
            writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);
            var images=new List<byte[]>();
            int offset=6+16*sizes.Length;
            foreach(int size in sizes){
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(RenderLogo(size)));
                using(var buffer=new MemoryStream()){
                    png.Save(buffer);images.Add(buffer.ToArray());
                    writer.Write(new byte[]{(byte)size,(byte)size,0,0,1,0,32,0});
                    writer.Write((int)buffer.Length);writer.Write(offset);offset+=(int)buffer.Length;
                }
            }
            foreach(var image in images)writer.Write(image);
        }
    }
#endif
    static bool CopyPreviousLibrary(Engine engine,string local){
#if ARM64_PREVIEW || RELAY_DEV || RELAY_RC || RELAY_RC94 || RELAY_STABLE93 || RELAY_STABLE94
        var profiles=new[]{"RelayHyperion92","RelayCompanion92RC","RelayCompanion2Dev","RelayHyperion91",Release.PreviewProfile,Release.Stable90Profile,"RelayDownloads"};
        var labels=new[]{"Relay 9.2 Stable","Relay 9.2 RC1","the Relay 9.2 development build","Relay 9.1 Stable","the Relay 9.1 preview","Relay 9.0 Stable","Relay 8"};
        var mutexes=new[]{@"Local\Relay.Hyperion.92",@"Local\Relay.Companion92.RC",@"Local\Relay.Companion2.Dev",@"Local\Relay.Hyperion.91",Release.PreviewMutex,Release.Stable90Mutex,@"Local\Relay.Downloads.839650"};
#else
        var profiles=new[]{"RelayCompanion92RC","RelayCompanion2Dev","RelayHyperion91",Release.PreviewProfile,Release.Stable90Profile,"RelayDownloads"};
        var labels=new[]{"Relay 9.2 RC1","the Relay 9.2 development build","Relay 9.1 Stable","the Relay 9.1 preview","Relay 9.0 Stable","Relay 8"};
        var mutexes=new[]{@"Local\Relay.Companion92.RC",@"Local\Relay.Companion2.Dev",@"Local\Relay.Hyperion.91",Release.PreviewMutex,Release.Stable90Mutex,@"Local\Relay.Downloads.839650"};
#endif
#if ARM64_PREVIEW && (RELAY_DEV || RELAY_RC || RELAY_RC94 || RELAY_STABLE93 || RELAY_STABLE94)
        profiles=new[]{"RelayHyperion92ArmPreview"}.Concat(profiles).ToArray();
        labels=new[]{"Relay 9.2 ARM64 Preview"}.Concat(labels).ToArray();
        mutexes=new[]{@"Local\Relay.Hyperion.92.ArmPreview"}.Concat(mutexes).ToArray();
#endif
#if RELAY_STABLE93
#if ARM64_PREVIEW
        profiles=new[]{"RelayHyperion93RCArm64","RelayHyperion93RC"}.Concat(profiles).ToArray();
        labels=new[]{"Relay 9.3 ARM64 RC1","Relay 9.3 x64/x86 RC1"}.Concat(labels).ToArray();
        mutexes=new[]{@"Local\Relay.Hyperion.93.RC.Arm64",@"Local\Relay.Hyperion.93.RC"}.Concat(mutexes).ToArray();
#else
        profiles=new[]{"RelayHyperion93RC"}.Concat(profiles).ToArray();
        labels=new[]{"Relay 9.3 RC1"}.Concat(labels).ToArray();
        mutexes=new[]{@"Local\Relay.Hyperion.93.RC"}.Concat(mutexes).ToArray();
#endif
#endif
#if RELAY_DEV || RELAY_RC94 || RELAY_STABLE94
#if ARM64_PREVIEW
        profiles=new[]{"RelayHyperion94Dev4Arm64","RelayHyperion94Dev4","RelayHyperion94DevArm64","RelayHyperion94Dev","RelayHyperion93Arm64","RelayHyperion93"}.Concat(profiles).ToArray();
        labels=new[]{"Relay 9.4 Dev 4 for ARM64","Relay 9.4 Dev 4 for x64/x86","Relay 9.4 Dev 2 for ARM64","Relay 9.4 Dev 2 for x64/x86","Relay 9.3 Stable for ARM64","Relay 9.3 Stable for x64/x86"}.Concat(labels).ToArray();
        mutexes=new[]{@"Local\Relay.Hyperion.94.Dev4.Arm64",@"Local\Relay.Hyperion.94.Dev4",@"Local\Relay.Hyperion.94.Dev.Arm64",@"Local\Relay.Hyperion.94.Dev",@"Local\Relay.Hyperion.93.Arm64",@"Local\Relay.Hyperion.93"}.Concat(mutexes).ToArray();
#else
        profiles=new[]{"RelayHyperion94Dev4","RelayHyperion94Dev","RelayHyperion93"}.Concat(profiles).ToArray();
        labels=new[]{"Relay 9.4 Dev 4","Relay 9.4 Dev 2","Relay 9.3 Stable"}.Concat(labels).ToArray();
        mutexes=new[]{@"Local\Relay.Hyperion.94.Dev4",@"Local\Relay.Hyperion.94.Dev",@"Local\Relay.Hyperion.93"}.Concat(mutexes).ToArray();
#endif
#endif
#if RELAY_RC94
#if ARM64_PREVIEW
        profiles=new[]{"RelayHyperion94Dev6Arm64","RelayHyperion94Dev6"}.Concat(profiles).ToArray();
        labels=new[]{"Relay 9.4 Dev 6 for ARM64","Relay 9.4 Dev 6 for x64/x86"}.Concat(labels).ToArray();
        mutexes=new[]{@"Local\Relay.Hyperion.94.Dev6.Arm64",@"Local\Relay.Hyperion.94.Dev6"}.Concat(mutexes).ToArray();
#else
        profiles=new[]{"RelayHyperion94Dev6"}.Concat(profiles).ToArray();
        labels=new[]{"Relay 9.4 Dev 6"}.Concat(labels).ToArray();
        mutexes=new[]{@"Local\Relay.Hyperion.94.Dev6"}.Concat(mutexes).ToArray();
#endif
#endif
#if RELAY_STABLE94
#if ARM64_PREVIEW
        profiles=new[]{"RelayHyperion94RCArm64"}.Concat(profiles).ToArray();
        labels=new[]{"Relay 9.4 RC1 for ARM64"}.Concat(labels).ToArray();
        mutexes=new[]{@"Local\Relay.Hyperion.94.RC.Arm64"}.Concat(mutexes).ToArray();
#else
        profiles=new[]{"RelayHyperion94RC"}.Concat(profiles).ToArray();
        labels=new[]{"Relay 9.4 RC1"}.Concat(labels).ToArray();
        mutexes=new[]{@"Local\Relay.Hyperion.94.RC"}.Concat(mutexes).ToArray();
#endif
#endif
        for(int i=0;i<profiles.Length;i++){
            string source=Path.Combine(local,profiles[i]);
            if(!File.Exists(Path.Combine(source,"library.xml")))continue;
            var choice=MessageBox.Show("Copy settings, history, queues and saved parts from "+labels[i]+
                "? The original library stays in place. Choose No to see other available profiles.",
                "Copy a Relay library",MessageBoxButton.YesNoCancel);
            if(choice==MessageBoxResult.Cancel)return false;
            if(choice==MessageBoxResult.No)continue;
            using(var previous=new Mutex(false,mutexes[i])){
                bool locked;
                try{locked=previous.WaitOne(0);}catch(AbandonedMutexException){locked=true;}
                if(!locked){
                    MessageBox.Show("Quit "+labels[i]+" from its tray icon, then open this version of Relay again.",
                        "Copy a Relay library",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return false;
                }
                try {
                    engine.ImportStableLibrary(source,i<profiles.Length-1);
                }finally{previous.ReleaseMutex();}
            }
            break;
        }
        return true;
    }
    [STAThread]
    public static int Main(string[] args){
        if(args.Length>0 && args[0]==BrowserBridge.Origin)return BrowserBridge.RunHost();
        bool test=false;
#if TEST_UI
        test=args.Length==3 && args[0]=="--self-test" && args[2].StartsWith("http://127.0.0.1:");
#endif
        bool owner;
        using(var single=new Mutex(true,test?Guid.NewGuid().ToString():Release.MutexName,out owner)){
            try {
                if(!owner){if(!args.Contains("--from-browser"))MessageBox.Show("Relay is already running.");return 0;}
                string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string path=test?Path.Combine(args[1],"ui"):Path.Combine(local,Release.Profile);
                var app=new Application();
                if(!SystemParameters.HighContrast)app.Resources[typeof(ScrollBar)]=scrollSkin;
                var engine=new Engine(path);
                if(!test && !args.Contains("--from-browser") && !File.Exists(Path.Combine(path,"library.xml")) &&
                    !CopyPreviousLibrary(engine,local))return 0;
                var view=new Desktop(engine,test);
                ((Window)view).Icon=RenderLogo(64);
#if TEST_UI
                if(test)WriteIcons(Path.Combine(args[1],"Relay.ico"));
                if(test)view.Loaded+=(s,e)=>view.SelfTest(args[1],args[2]);
#endif
                return app.Run(view);
            } catch(Exception ex) {
                if(test)Console.Error.WriteLine(ex.ToString());
                else MessageBox.Show(ex.Message,"Relay",MessageBoxButton.OK,MessageBoxImage.Error);
                return 1;
            }
        }
    }
}
}
