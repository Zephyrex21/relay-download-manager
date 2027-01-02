using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Linq;
using System.IO;
using Forms=System.Windows.Forms;

namespace Relay {
public partial class Desktop {
#if HYPERION
    internal static void RunHyperion(IProgress<int> progress){
        string sample=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Relay.Hyperion.exe");
        using(var file=File.OpenRead(sample))
        using(var sha=System.Security.Cryptography.SHA256.Create()){
            if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=SampleBuild.Hash)throw new IOException();
            var info=new System.Diagnostics.ProcessStartInfo(sample,"--sample"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true
            };
            using(var proc=System.Diagnostics.Process.Start(info)){
                string line;
                bool passed=false;
                while((line=proc.StandardOutput.ReadLine())!=null){
                    int percent;
                    if(int.TryParse(line,out percent))progress.Report(percent);
                    if(line=="verified")passed=true;
                }
                proc.WaitForExit();
                if(!passed||proc.ExitCode!=0)throw new IOException();
            }
        }
    }
#endif
    static Border GroupCard(params UIElement[] children){
        var stack=Stack();
        foreach(var child in children){
            if(stack.Children.Count!=0){
                var split=Box(null,line,0);split.Height=1;split.Margin=M(16,0,16);stack.Children.Add(split);
            }
            stack.Children.Add(child);
        }
        var card=Box(stack,white,15,line);card.Margin=M(0,0,0,14);return card;
    }
    static Grid SettingRow(string label,string description,FrameworkElement control,double width=60){
        var row=GridOf(0,width);row.Margin=M(17,9,16,9);var p=Stack();p.VerticalAlignment=VerticalAlignment.Center;p.Margin=M(0,0,15);
        var head=T(label,14,ink,true);head.TextWrapping=TextWrapping.Wrap;p.Children.Add(head);
        if(description!=""){
            var sub=T(description,13,muted);sub.TextWrapping=TextWrapping.Wrap;sub.Margin=M(0,3);p.Children.Add(sub);
        }
        Put(row,p);control.HorizontalAlignment=HorizontalAlignment.Right;control.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetName(control,label);Put(row,control,1);return row;
    }
    static FrameworkElement FullField(string label,UIElement input){
        var p=Stack();p.Margin=M(16,11,16,11);var text=T(label,14,ink,true);text.Margin=M(0,0,0,8);p.Children.Add(text);p.Children.Add(input);
        AutomationProperties.SetName(input,label);return p;
    }
    static TextBox Numeric(int current){
        var n=Input(current.ToString());n.Width=92;n.TextAlignment=TextAlignment.Right;n.Height=33;n.MaxLength=8;return n;
    }
    // The search index includes the actual labels and guidance as well as synonyms.
    static IEnumerable<string> SettingText(DependencyObject node){
        var text=node as TextBlock;
        if(text!=null){yield return text.Text;yield break;}
        if(node is TextBox || node is ComboBox)yield break;
        foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            foreach(string label in SettingText(child))yield return label;
    }
    void Options(){SettingsHome(1);}
    void SettingsHome(int initial=0){
        var d=engine.Data;
        var win=Popup("Settings",Math.Min(1280,Math.Min(ActualWidth-56,SystemParameters.WorkArea.Width-36)));
        win.SizeToContent=SizeToContent.Manual;win.Height=Math.Min(900,Math.Min(ActualHeight-46,SystemParameters.WorkArea.Height-48));
        Float(win);
        var header=GridOf(40,0,120,38);header.Height=60;header.Margin=M(19,0,12);header.Background=Brushes.Transparent;
        Put(header,Tile("settings",LightColors[accent],30));Put(header,T("Settings",19,ink,true),1);Put(header,Tool("close","Close settings",win.Close),3);
        header.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)win.DragMove();};
        var layout=GridOf(252,0);var left=Stack();left.Margin=M(11,0,11,9);
        var rail=new DockPanel();
        var sidebar=Box(rail,paper,0);
        sidebar.Background=dark?Wash("#212430","#1D202A"):Wash("#F9F9FC","#F1F2F7");sidebar.CornerRadius=new CornerRadius(0,0,0,15);sidebar.BorderThickness=M(0,0,1);sidebar.BorderBrush=B(line);
        Put(layout,sidebar);
        var workspace=new DockPanel{Margin=M(27,18,25,16)};Put(layout,workspace,1);
        var heading=Stack();var caption=T("",23,ink,true);caption.Name="PageTitle";var description=T("",13.5,muted);description.TextWrapping=TextWrapping.Wrap;description.Margin=M(0,3,0,0);
        heading.Children.Add(caption);heading.Children.Add(description);var pageHead=GridOf(57,0);pageHead.Margin=M(0,0,0,16);Put(pageHead,heading,1);
        var pageIcon=Box(null,Tint(),14);pageIcon.Width=pageIcon.Height=44;pageIcon.HorizontalAlignment=HorizontalAlignment.Left;Put(pageHead,pageIcon);
        Dock(workspace,pageHead,System.Windows.Controls.Dock.Top);
        var footerPanel=Stack();Dock(workspace,footerPanel,System.Windows.Controls.Dock.Bottom);
        var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};workspace.Children.Add(scroll);
        var searchBox=Input("");searchBox.Height=35;searchBox.ToolTip="Search settings";searchBox.Name="SearchSettings";AutomationProperties.SetName(searchBox,"Search settings");
        var searchGrid=GridOf(0);searchGrid.Margin=M(11,12,11,8);searchBox.Padding=M(36,0,7);
        var hint=T("Search settings",13,muted);hint.Margin=M(37);hint.IsHitTestVisible=false;Put(searchGrid,searchBox);Put(searchGrid,hint);var glass=Icon("search",muted,17);glass.Margin=M(12);glass.HorizontalAlignment=HorizontalAlignment.Left;glass.IsHitTestVisible=false;Put(searchGrid,glass);Dock(rail,searchGrid,System.Windows.Controls.Dock.Top);
        rail.Children.Add(new ScrollViewer{Content=left,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var traySetting=Switch(d.Tray);var notify=Switch(d.Notify);var restart=Switch(d.ResumeOnOpen);
        var clipboardWatch=Switch(d.WatchClipboard);
        var skip=Switch(d.SkipDuplicates);var scan=Switch(d.Scan);var auto=Switch(d.AutoFolders);
        var compact=Switch(d.Compact);var low=Switch(d.Lightweight);var showMap=Switch(!d.HideMap);var showChart=Switch(!d.HideChart);
        var extensions=Switch(d.ShowExtensions);var hostnames=Switch(d.ShowHost);
        var paused=Switch(d.DefaultPaused);var confirm=Switch(d.ConfirmExit);
        var adaptive=Switch(d.Adaptive);var window=Switch(d.LimitWindow);
        var slots=Numeric(d.Parallel);var conns=Numeric(d.Connections);var perSite=Numeric(d.PerHost);var kb=Numeric(d.LimitKB>0?d.LimitKB:d.SavedLimit);
        var limiter=Switch(d.LimitKB>0);var quickA=Numeric(d.QuickA);var quickB=Numeric(d.QuickB);var quickC=Numeric(d.QuickC);
        var read=Numeric(d.ReadSeconds);var network=Numeric(d.MaxNetwork);var stamp=Switch(d.ServerDate);
        var agent=Input(d.Agent);var types=Input(d.ScanTypes);var holdWeb=Switch(d.HoldBrowser);
        var mode=d.FollowSystem?2:d.Dark?1:0;var custom=d.CustomColor;
        var models=Input(String.IsNullOrWhiteSpace(d.ModelFolder)?Path.Combine(d.Folder,"Models"):d.ModelFolder);
        var timeout=Numeric(d.TimeoutSeconds);var retries=Numeric(d.Retries);var reserve=Numeric(d.ReserveMB);
        var rateAt=Numeric(d.WindowLimit);var start=Input(Clock(d.WindowStart));var end=Input(Clock(d.WindowEnd));start.Width=end.Width=85;
        var proxy=Input(d.Proxy);var path=Input(d.Folder);var group=Pick(Groups(),engine.Rule(d.DefaultQueue).Name);group.Width=151;
        var choose=GridOf(0,10,106);Put(choose,path);Put(choose,Btn("Browse","folder",()=>{
            using(var folder=new Forms.FolderBrowserDialog{SelectedPath=path.Text})if(folder.ShowDialog()==Forms.DialogResult.OK)path.Text=folder.SelectedPath;
        }),2);
        var times=GridOf(0,18,0);Put(times,start);Put(times,T("–",13,muted),1);Put(times,end,2);
        int chosen=accent;
        var pages=new List<StackPanel>();
        var entries=new List<Button>();int current=-1;
        var miniStart=Switch(d.StartMinimized);var closeTray=Switch(d.CloseToTray);
        var alert=Switch(d.AlertFailure);var sound=Switch(d.PlaySound);
        var openOn=Pick(new[]{"All downloads","Unfinished","Finished"},d.OpenView);openOn.Width=181;
        var cards=Switch(d.Cards);
        var added=Switch(!d.HideAdded);var speed=Switch(!d.HideSpeed);var eta=Switch(!d.HideEta);var size=Switch(!d.HideSize);
        string[] titles={"General","Appearance","Downloads","Speed & queues","Files & storage","Connection","Browser integration","About Relay","Proxy","Categories","Repository files","Scheduler","Notifications & sounds","Security & antivirus","Keyboard shortcuts","Statistics","Layout & columns","File types & capture","Advanced"};
        string[] symbols={"settings","sun","download","speed-limiter","folder","globe","browser","info","proxy","tag","file-code","clock","bell","shield","terminal","stats","columns","filter","options"};
        string[] terms={"startup close tray setup guide","theme color dark light accents","connection parallel adaptive concurrency site","scheduled window bandwidth kb rate overnight","space destination reserve","timeout retries http","extension browser","version author profile Zephyrex21","proxy","file types download rules domain size folder","ai models public repositories","calendar weekly","alerts sounds","antivirus scan checksum","hotkeys shortcut search","total volume history top sites by category last 30 days today","cards extension hostname date","browser capture extension filter","export import backup diagnostics"};
        string[] subtitle={"How Relay starts and behaves in the background.","Preview your theme and accent. Save changes to apply them across Relay.","Choose how Relay queues links and downloads files.","Control bandwidth throughout the day.","Choose where files are saved and how much space to keep free.","Set retry and response time limits for web downloads.","Send direct links to Relay from a compatible browser.","Version and creator profile.","Choose the connection used for web downloads.","Organize files by type, domain or size.","Create a download link for a public repository that supports resolve/main paths.","Organize transfers into queues with weekly schedules.","Choose which events should get your attention.","Check files before they reach the destination folder.","Use these shortcuts from the download window.","Your Relay library, including archived entries.","Customize the list and dashboard.","Choose how Relay handles links from your browser.","Back up links and create local troubleshooting reports."};
        int[] order={0,1,16,2,4,5,8,3,17,9,6,10,11,12,13,18,14,15,7};
        for(int i=0;i<titles.Length;i++){pages.Add(Stack());entries.Add(null);}
        Action<int,string> sectionTitle=(id,txt)=>pages[id].Children.Add(SectionLabel(txt));
        var guide=GridOf(55,0,151);guide.Margin=M(17,18,17,18);
        var star=Box(Icon("star",blue,21),Tint(),13);star.Width=star.Height=43;star.HorizontalAlignment=HorizontalAlignment.Left;Put(guide,star);
        var copy=Stack();copy.Children.Add(T("Setup guide",16,ink,true));
        var intro=T("Choose your look, layout, download limits and save folder. Changes apply when you save.",13.5,muted);
        intro.TextWrapping=TextWrapping.Wrap;intro.Margin=M(0,5,15);copy.Children.Add(intro);Put(guide,copy,1);
        var begin=Btn("Start the guide",null,null,true);begin.Name="StartGuide";begin.Width=135;begin.HorizontalAlignment=HorizontalAlignment.Right;Put(guide,begin,2);
        var banner=Box(guide,Tint(),14,"#50"+Accent().Substring(1));banner.Background=Wash(Tint(),Highlight(),16);banner.Margin=M(0,0,0,16);pages[0].Children.Add(banner);
        sectionTitle(0,"Startup");
        pages[0].Children.Add(GroupCard(
            SettingRow("Start minimized","Minimize Relay when you open the app.",miniStart),
            SettingRow("Continue downloads when Relay starts","Resume transfers that were running or waiting when Relay closed.",restart),
            SettingRow("Open on","Choose a starting view for the library.",openOn,185)));
        sectionTitle(0,"Background behavior");
        pages[0].Children.Add(GroupCard(
            SettingRow("Close button hides to the tray","Downloads keep running. Use Quit in the toolbar or Exit in the tray menu.",closeTray),
            SettingRow("Minimize to tray","Double-click the tray icon to restore Relay.",traySetting),
            SettingRow("Confirm before closing","Ask before stopping active transfers.",confirm)));
        pages[1].Children.Add(AppearancePanel(d,n=>mode=n,(n,hex)=>{chosen=n;custom=hex;},low));
        pages[1].Children.Add(GroupCard(
            SettingRow("Compact rows","Fit more downloads on screen. Hides the file map.",compact),
            SettingRow("Overview cards","Show speed, transfer counts and storage above the library.",showChart),
            SettingRow("File map","Show written bytes for each range of the active or pinned file.",showMap)));
        sectionTitle(16,"Library view");
        pages[16].Children.Add(GroupCard(SettingRow("Card view","Use a grid of cards instead of the table.",cards),
            SettingRow("Show file extensions","Only changes how names appear in the list.",extensions),
            SettingRow("Show source website","Include the host below each filename.",hostnames)));
        sectionTitle(16,"List columns");
        pages[16].Children.Add(GroupCard(SettingRow("Size","",size),SettingRow("Speed","",speed),SettingRow("Time left","",eta),SettingRow("Added","Older jobs without a creation time show a dash.",added)));
        Info(pages[16],"Narrow windows automatically hide secondary columns to leave room for filenames.");
        sectionTitle(2,"Transfer capacity");
        pages[2].Children.Add(GroupCard(
            SettingRow("Simultaneous files","Run 1–6 downloads at a time.",slots,96),
            SettingRow("Files per site","Limit simultaneous files from one hostname to 1–6.",perSite,96),
            SettingRow("Connections per file","Use up to 32 for range-capable servers.",conns,96),
            SettingRow("Maximum HTTP requests","Share 1–64 active requests across all downloads.",network,96),
            SettingRow("Adaptive ranges","Let faster connections pick up more work.",adaptive)));
        sectionTitle(2,"New downloads");
        pages[2].Children.Add(GroupCard(
            SettingRow("Default queue","For newly added links.",group,155),
            SettingRow("Add new links paused","Applies to the New download window.",paused),
            SettingRow("Detect copied links","Show a count in More tools while Relay is active. Review links before adding them.",clipboardWatch),
            SettingRow("Skip duplicate links","Ignore exact URL matches in the current library.",skip),
            SettingRow("Use server timestamp","Apply the Last-Modified date to finished web downloads when available.",stamp)));
        var presets=GridOf(92,7,92,7,92);Put(presets,quickA);Put(presets,quickB,2);Put(presets,quickC,4);
        sectionTitle(3,"Global speed limiter");
        pages[3].Children.Add(GroupCard(SettingRow("Limit total download speed","Toggle from the toolbar or press Ctrl+L.",limiter),
            SettingRow("Global limit • KB/s","Relay remembers your limit when you turn it off.",kb,96),
            SettingRow("Quick limits • KB/s","Balanced, Streaming and Gaming use these limits in order.",presets,290)));
        sectionTitle(3,"Daily schedule");
        pages[3].Children.Add(GroupCard(
            SettingRow("Scheduled speed limit","Override the global limit during this daily window.",window),
            SettingRow("Local time","Start and end in 24-hour time. Overnight is supported.",times,192),
            SettingRow("Window limit • KB/s","Use 0 to lift the global limit in this window.",rateAt,96)));
        Info(pages[3],"Queue and file limits still apply. Set a shared queue limit in Scheduler or a file limit in its properties.");
        sectionTitle(4,"Destination");
        pages[4].Children.Add(GroupCard(FullField("Default download folder",choose),
            SettingRow("Free space reserve • MB","Check before downloading and joining parts. Use 0 to disable.",reserve,96)));
        sectionTitle(5,"Web requests");
        pages[5].Children.Add(GroupCard(
            SettingRow("HTTP version","Protocol for direct web downloads.",T("HTTP/1.1",14,muted),110),
            SettingRow("Response timeout • seconds","Wait 5–300 seconds for the server to respond.",timeout,96),
            SettingRow("Read timeout • seconds","Allow 5–300 seconds between web reads.",read,96),
            SettingRow("Retries before failing","Up to 30 retries with delays doubling to 30 seconds.",retries,96),
            FullField("User agent  ·  Leave empty for Relay/"+Release.Version,agent)));
        var proxyType=Pick(new[]{"System default","HTTP proxy"},String.IsNullOrWhiteSpace(d.Proxy)?"System default":"HTTP proxy");proxyType.Width=166;
        proxy.IsEnabled=proxyType.SelectedIndex==1;proxyType.SelectionChanged+=(s,e)=>proxy.IsEnabled=proxyType.SelectedIndex==1;
        sectionTitle(8,"Network route");
        pages[8].Children.Add(GroupCard(SettingRow("Proxy","Applies to web downloads.",proxyType,170),FullField("HTTP proxy address",proxy)));
        Info(pages[8],"Use an address such as http://proxy.example:8080 without credentials. Anonymous FTP uses a direct connection.");
        var browserStatus=T("",14,ink,true);browserStatus.TextWrapping=TextWrapping.Wrap;
        Action connection=()=>{
            browserStatus.Text=BrowserBridge.Enabled?"Desktop helper enabled   ·   "+(lastBrowser==DateTime.MinValue?"No links received this session":"Last link received at "+lastBrowser.ToString("t")):"Desktop helper is off";
        };connection();
        win.Activated+=(sender,eventArgs)=>connection();
        var notice=Box(browserStatus,Tint(),13,line);notice.Padding=new Thickness(16);notice.Margin=M(0,0,0,14);pages[6].Children.Add(notice);
        sectionTitle(6,"Connect your browser");
        pages[6].Children.Add(GroupCard(
            SettingRow("1   Enable the desktop helper","Relay opens the extension folder and copies its location.",Btn("Set up","browser",()=>{BrowserOptions();connection();}),130),
            SettingRow("2   Open your browser’s Extensions page","Turn on Developer mode and choose Load unpacked.",Btn("Copy folder","copy",()=>Clipboard.SetText(BrowserBridge.Extension)),155),
            SettingRow("3   Choose the Relay folder","Paste the location, select the folder and pin Relay to your toolbar.",Icon("pin",blue)),
            SettingRow("4   Send a link","Right-click a file link and send it to Relay. Check the status above after the first transfer.",Icon("link",blue))));
        sectionTitle(17,"Incoming links");
        pages[17].Children.Add(GroupCard(
            SettingRow("Add browser links paused","Review incoming links in your default queue before starting.",holdWeb),
            SettingRow("Browser sign-in","Relay receives links only. Cookies and login headers stay in your browser.",Icon("lock",muted))));
        sectionTitle(17,"Capture rules in the browser extension");
        pages[17].Children.Add(GroupCard(
            SettingRow("Automatic capture","Open the Relay extension to turn this on for the current browser profile.",Icon("browser",muted)),
            SettingRow("File groups and minimum size","Choose documents, archives, media or images and set a threshold in KB.",Icon("filter",muted)),
            SettingRow("Ignored sites","Add domains under Capture rules in the extension, then save.",Icon("globe",muted))));
        sectionTitle(9,"Folder rules");
        var categories=Stack();pages[9].Children.Add(GroupCard(SettingRow("Route by file type","Use category folders in the default destination.",auto)));
        pages[9].Children.Add(GroupCard(SettingRow("Download rules","Match domain, extension and size before starting a batch.",Btn("Manage rules","tag",ManageRules))));
        pages[9].Children.Add(categories);
        Action renderCategories=null;
        renderCategories=()=>{
            categories.Children.Clear();
            var rules=new List<UIElement>();
            Action<string> edit=key=>{
                var previous=d.AutoFolders;EditCategory(key);
                if(previous!=d.AutoFolders)auto.IsChecked=d.AutoFolders;
                renderCategories();
            };
            foreach(var rule in d.Categories){
                var key=rule.Name;
                var row=GridOf(34,0);row.Margin=M(15);Put(row,Icon(key,Hue(key),18));
                var controls=Stack(true);
                if(!Tools.Kinds.Contains(key))controls.Children.Add(Tool("trash","Remove category",()=>{
                    if(MessageBox.Show(win,"Remove the "+key+" rule? Files stay where they are.","Remove category",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                    engine.Update(()=>d.Categories.Remove(rule));if(filter==key)filter="All downloads";
                    Compose();renderCategories();
                }));
                controls.Children.Add(Btn("Edit",null,()=>edit(key)));
                var item=SettingRow(key,String.IsNullOrWhiteSpace(rule.Extensions)?(key=="Other"?"Unmatched files":"No extensions"):rule.Extensions,controls,112);
                item.Margin=M(0,9,16,9);Put(row,item,1);rules.Add(row);
            }
            categories.Children.Add(GroupCard(rules.ToArray()));
            var add=Btn("New category","plus",()=>edit("+ New category"));add.HorizontalAlignment=HorizontalAlignment.Left;categories.Children.Add(add);
            Info(categories,"The first matching rule wins. Saving in the category editor applies immediately.");
        };renderCategories();
        var repo=Input("");var file=Input("");var revision=Input("main");
        file.AcceptsReturn=true;file.Height=80;file.VerticalContentAlignment=VerticalAlignment.Top;
        file.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        var modelPath=GridOf(0,8,115);Put(modelPath,models);Put(modelPath,Btn("Change","folder",()=>{
            using(var folder=new Forms.FolderBrowserDialog{SelectedPath=models.Text})if(folder.ShowDialog()==Forms.DialogResult.OK)models.Text=folder.SelectedPath;
        }),2);
        sectionTitle(10,"Public repositories");
        pages[10].Children.Add(GroupCard(FullField("Models folder",modelPath),FullField("Hugging Face model ID or HTTPS repository URL",repo),
            FullField("Revision  ·  branch, tag or commit",revision),FullField("Relative file paths  ·  one per line",file),
            SettingRow("Public files","Review the links, queue and destination before downloading.",Btn("Review links","download",()=>Dialog(false,String.Join(Environment.NewLine,PublicModelBatch(repo.Text,file.Text,revision.Text)),null,models.Text.Trim()),true),155)));
        Info(pages[10],"For other repository formats, paste the direct file URL in New download.");
        sectionTitle(3,"Queues");
        sectionTitle(11,"Weekly schedules");
        var queueCards=Stack();var queueSummary=Stack();pages[11].Children.Add(queueCards);pages[3].Children.Add(queueSummary);
        Action queueList=null;
        queueList=()=>{
            var summaries=new List<UIElement>();var schedules=new List<UIElement>();
            Action<string> edit=key=>{
                EditQueue(key);var prior=group.SelectedItem;group.ItemsSource=Groups().ToArray();group.SelectedItem=prior;queueList();
            };
            foreach(var rule in d.Queues){
                var key=rule.Name;
                string status=rule.Held?"On hold":rule.Timed?Clock(rule.From)+" – "+Clock(rule.Until):"Always available";
                string info=rule.Slots+" at a time   ·   "+(rule.LimitKB>0?Size(rule.LimitKB*1024L)+"/s   ·   ":"")+status;
                summaries.Add(SettingRow(key+" queue",info,Btn("Edit",null,()=>edit(key)),95));
                schedules.Add(SettingRow(key+" queue",info,Btn("Schedule","clock",()=>edit(key)),142));
            }
            queueCards.Children.Clear();queueSummary.Children.Clear();
            queueCards.Children.Add(GroupCard(schedules.ToArray()));queueSummary.Children.Add(GroupCard(summaries.ToArray()));
            var add=Btn("New queue","plus",()=>edit("+ New queue"),true);add.HorizontalAlignment=HorizontalAlignment.Left;queueCards.Children.Add(add);
            Info(queueCards,"Queue edits apply immediately. Leave Relay running for schedules to start.");
        };queueList();
        var failSound=Switch(d.FailureSound);var queueSound=Switch(d.QueueSound);
        string[] tones={"Ripple","Echo","Arpeggio"};
        Func<int,ComboBox> tone=n=>{var c=Pick(tones,tones[Math.Max(0,Math.Min(2,n))]);c.Width=135;return c;};
        var success=tone(d.SuccessTone);var failed=tone(d.ErrorTone);var finished=tone(d.QueueTone);
        var volume=new Slider{Minimum=0,Maximum=100,Value=d.Volume,Width=185,VerticalAlignment=VerticalAlignment.Center};
        Func<ComboBox,CheckBox,Grid> audio=(soundType,enabled)=>{
            var row=GridOf(135,8,38,15,48);Put(row,soundType);Put(row,Tool("sound","Preview sound",()=>Chime(soundType.SelectedIndex,(int)volume.Value)),2);
            Put(row,enabled,4);return row;
        };
        sectionTitle(12,"Desktop notifications");
        pages[12].Children.Add(GroupCard(SettingRow("Download complete","Notify when a file is ready.",notify),SettingRow("Download failed","Notify when a transfer needs attention.",alert)));
        sectionTitle(12,"Sounds");
        pages[12].Children.Add(GroupCard(SettingRow("Download complete","",audio(success,sound),248),SettingRow("Download failed","",audio(failed,failSound),248),
            SettingRow("Queue finished","Play when the last active file completes.",audio(finished,queueSound),248),SettingRow("Volume","Use the speaker buttons to preview.",volume,190)));
        sectionTitle(13,"File verification");
        pages[13].Children.Add(GroupCard(
            SettingRow("Mark files as downloaded from the internet","Relay applies an internet origin marker before publishing each file.",Icon("lock",blue)),
            SettingRow("Use the system antivirus scanner","Withhold files if the scan fails or changes the contents.",scan),
            FullField("Scan only these extensions  ·  Leave empty for all files",types)));
        Info(pages[13],"Set an expected SHA-256 in a paused file’s properties to verify it before publication. Use Calculate SHA-256 on a completed file to check it later.");
        sectionTitle(14,"Download window");
        pages[14].Children.Add(GroupCard(new[]{"Add URL|Ctrl N","Search downloads|Ctrl K or Ctrl F","Select visible downloads|Ctrl A","Pause or resume selection|Space","Details for one selection|F2 or Enter","Copy selected links|Ctrl C","Toggle speed limit|Ctrl L","Paste links|Ctrl V","Batch downloads|Ctrl B","Import links|Ctrl I","Mini monitor|Ctrl Shift M","Settings|Ctrl ,","Offline guide|F1"}
            .Select(x=>x.Split('|')).Select(a=>{var row=SettingRow(a[0],"",Keys(a[1]),234);row.MinHeight=31;return (UIElement)row;}).ToArray()));
        sectionTitle(18,"Backup");
        var transfers=Stack(true);var export=Btn("Export","export",()=>ExportTransfers(win));export.Margin=M(0,0,8);transfers.Children.Add(export);
        transfers.Children.Add(Btn("Import","import",()=>ImportTransfers(win)));
        pages[18].Children.Add(GroupCard(SettingRow("Download list","JSON contains full URLs, which may be private. Import adds up to 500 links paused and skips duplicates.",transfers,240)));
        var prefs=Stack(true);
        var backup=Btn("Export","export",()=>{
            var fileName=SaveAs(win,"Relay-preferences.json","JSON files|*.json");
            if(fileName!=null)File.WriteAllText(fileName,Profile(d));
        });backup.Margin=M(0,0,8);prefs.Children.Add(backup);
        var imported=T("",13,blue,true);
        prefs.Children.Add(Btn("Import","import",()=>{
            var dialog=new Microsoft.Win32.OpenFileDialog{Filter="JSON files|*.json"};
            if(dialog.ShowDialog(win)!=true)return;
            var values=ReadProfile(dialog.FileName);
            mode=values["Theme"];chosen=values["Accent"];custom="#"+values["Color"].ToString("X6");
            cards.IsChecked=values["Cards"]!=0;compact.IsChecked=values["Compact"]!=0;
            low=Switch(values["Lightweight"]!=0);hostnames.IsChecked=values["ShowHost"]!=0;
            pages[1].Children.RemoveAt(0);
            var preview=new Library{Dark=mode==1,FollowSystem=mode==2,CustomColor=custom,AccentIndex=chosen};
            pages[1].Children.Insert(0,AppearancePanel(preview,n=>mode=n,(n,hex)=>{chosen=n;custom=hex;},low));
            conns.Text=values["Connections"].ToString();slots.Text=values["Simultaneous"].ToString();
            perSite.Text=values["PerSite"].ToString();network.Text=values["Requests"].ToString();
            timeout.Text=values["Response"].ToString();read.Text=values["Read"].ToString();retries.Text=values["Retries"].ToString();
            quickA.Text=values["QuickA"].ToString();quickB.Text=values["QuickB"].ToString();quickC.Text=values["QuickC"].ToString();
            imported.Text="Preferences loaded. Review your changes before saving.";
        }));
        pages[18].Children.Add(GroupCard(SettingRow("Display and connection preferences","Export saved appearance, layout, request limits, timeouts and quick presets.",prefs,240)));
        pages[18].Children.Add(imported);
        sectionTitle(18,"Troubleshooting");
        pages[18].Children.Add(GroupCard(
            SettingRow("Data folder","Local preferences and queue history.",Btn("Open","folder",()=>System.Diagnostics.Process.Start("explorer.exe",Path.GetDirectoryName(BrowserBridge.Extension))),120),
            SettingRow("Diagnostics","Export version, connection settings and counts. Excludes filenames, URLs and paths.",Btn("Export ZIP","export",()=>{
                var output=SaveAs(win,"Relay-diagnostics.zip","ZIP files|*.zip");if(output!=null)DiagnosticReport(output);
            }),145)));
        var about=Stack();about.HorizontalAlignment=HorizontalAlignment.Center;about.Margin=M(0,32,0,32);
        var mark=Logo();mark.Width=mark.Height=78;about.Children.Add(mark);
        foreach(var info in new[]{T("Relay",32,"#FEFFFF",true),T("Download Manager   /   "+Release.Label+"   /   "+Release.Architecture,14,"#DAE6FF")}){
            info.Margin=M(0,7);info.HorizontalAlignment=HorizontalAlignment.Center;about.Children.Add(info);
        }
        var brand=Box(about,"Transparent",22);brand.Background=Ocean();brand.Margin=M(0,0,0,20);pages[7].Children.Add(brand);
        const string profileUrl="https://github.com/Zephyrex21";
        var profile=Btn("@Zephyrex21","external",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(profileUrl){UseShellExecute=true}),true);
        profile.Name="CreatorProfile";profile.ToolTip=profileUrl;
        pages[7].Children.Add(GroupCard(
            SettingRow("Created by Zephyrex21",profileUrl,profile,182),
            SettingRow("Release","Local build   ·   Unsigned",T(Release.Label,14,muted,true),140)));
#if HYPERION
        var runSample=Btn("Run sample","play",null,true);
        runSample.Name="RunHyperionSample";
        var sampleText=T("8 MiB   ·   Four connections   ·   Local only",13,muted);
        sampleText.TextWrapping=TextWrapping.Wrap;
        var sampleBox=Stack();
        sampleBox.Children.Add(SettingRow("Hyperion engine","Run a local verification sample. New single HTTPS downloads use Hyperion by default.",runSample,146));
        sampleText.Margin=M(16,0,16,12);sampleBox.Children.Add(sampleText);
        pages[7].Children.Add(GroupCard(sampleBox));
        runSample.Click+=async (sender,ev)=>{
            runSample.IsEnabled=false;
            sampleText.Text="Preparing sample…";
            try{
                var progress=new Progress<int>(n=>sampleText.Text="Local transfer   ·   "+n+"%   ·   8 MiB");
                await System.Threading.Tasks.Task.Run(()=>RunHyperion(progress));
                sampleText.Text="Verified   ·   8 MiB transferred   ·   Sample removed";
            }catch(Exception){
                sampleText.Text="Sample unavailable. Use the Relay setup and check free disk space.";
            }finally{runSample.IsEnabled=true;}
        };
#endif
        sectionTitle(7,"What’s new");
        Info(pages[7],"Try Download rules in Categories. Match a site's files by extension and size, preview the folder, queue and limit, then add the batch. Press F1 for the offline guide.");
        var route=new[]{1,16,2,4};
        int step=-1;
        Button next=null;
        var navGuide=Stack(true);navGuide.Visibility=Visibility.Collapsed;
        var stepLabel=T("",12,muted,true);stepLabel.Margin=M(0,0,10);
        Action<int> go=index=>{
            for(int k=0;k<entries.Count;k++){
                bool active=k==index;Mark(entries[k],active);
                if(active || k==current){
                    var content=(Grid)entries[k].Content;
                    content.Children.RemoveAt(0);content.Children.Insert(0,Icon(symbols[k],active?blue:muted,17));
                    ((TextBlock)content.Children[1]).FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
                }
            }
            current=index;pageIcon.Child=Icon(symbols[index],blue,24);
            if(index==6)connection();
            if(index==15)ActivityPage(pages[15],d.Items.Concat(d.History).Where(j=>j.State=="Completed").ToArray());
            entries[index].BringIntoView();caption.Text=titles[index];description.Text=subtitle[index];scroll.Content=pages[index];scroll.ScrollToTop();
        };
        Action<int> walk=n=>{
            step=n;next.IsEnabled=n<route.Length-1;navGuide.Visibility=n>=0?Visibility.Visible:Visibility.Collapsed;
            if(n>=0){stepLabel.Text="Step "+(n+1)+" / "+route.Length;go(route[n]);}
            else go(0);
        };
        begin.Click+=(s,e)=>{searchBox.Clear();walk(0);};
        pages[18].Children.Add(GroupCard(SettingRow("Setup guide","Walk through the four essential settings.",Btn("Start","star",()=>{searchBox.Clear();walk(0);}),122)));
        var back=Btn("Back",null,()=>walk(step-1));back.Margin=M(0,0,7);
        next=Btn("Next","arrow-right",()=>walk(step+1));
        navGuide.Children.Add(stepLabel);navGuide.Children.Add(back);navGuide.Children.Add(next);
        navGuide.VerticalAlignment=VerticalAlignment.Center;

        foreach(int i in order){
            int index=i;var btn=Btn("",null,()=>{step=-1;navGuide.Visibility=Visibility.Collapsed;go(index);},false,true);
            btn.Name="Page"+i;btn.Height=Math.Min(36,Math.Max(29,Math.Floor((win.Height-149)/19)));btn.Padding=M(9,0,6);
            if(i==17 || i==12){
                var divider=Box(null,line,0);divider.Height=1;divider.Margin=M(5,3,5,3);left.Children.Add(divider);
            }
            var row=GridOf(31,0);Put(row,Icon(symbols[i],muted,18));Put(row,T(titles[i],14,ink),1);
            btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;btn.Content=row;AutomationProperties.SetName(btn,titles[i]);
            entries[i]=btn;left.Children.Add(btn);
        }
        var indexText=pages.Select((p,i)=>titles[i]+" "+terms[i]+" "+String.Join(" ",SettingText(p))).ToArray();
        searchBox.TextChanged+=(s,e)=>{
            step=-1;navGuide.Visibility=Visibility.Collapsed;string q=searchBox.Text.Trim();hint.Visibility=q==""?Visibility.Visible:Visibility.Hidden;
            int first=-1;
            for(int i=0;i<entries.Count;i++){
                bool match=q.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).All(token=>indexText[i].IndexOf(token,StringComparison.OrdinalIgnoreCase)>=0);
                entries[i].Visibility=match?Visibility.Visible:Visibility.Collapsed;if(match&&first<0)first=i;
            }
            foreach(var divider in left.Children.OfType<Border>())divider.Visibility=q.Length==0?Visibility.Visible:Visibility.Collapsed;
            if(first>=0)go(first);else {pageIcon.Child=Icon("search",blue,22);caption.Text="No matching settings";description.Text="";scroll.Content=T("Try a shorter search.",14,muted);}
        };
        var help=Btn("Guide","book",()=>Guide("settings"+current),false,true);help.ToolTip="Open the offline guide for this page";Put(header,help,2);
        win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.F1){e.Handled=true;Guide("settings"+current);}};
        go(initial);
        var error=T("",13,"#D85058");error.Visibility=Visibility.Collapsed;error.TextWrapping=TextWrapping.Wrap;footerPanel.Children.Add(error);
        var buttons=Stack(true);buttons.Margin=M(0,10);buttons.HorizontalAlignment=HorizontalAlignment.Right;
        var cancel=Btn("Cancel",null,win.Close);cancel.IsCancel=true;cancel.Margin=M(0,0,10);buttons.Children.Add(cancel);
        var apply=Btn("Save changes","check",()=>{
            int section=2;
            try{
                int maxNetwork=Number(network,1,64),parallel=Number(slots,1,6),connections=Number(conns,1,32),site=Number(perSite,1,6);
                section=5;
                int tt=Number(timeout,5,300),tries=Number(retries,0,30),readSeconds=Number(read,5,300);
                if(agent.Text.Length>240 || agent.Text.Any(ch=>ch<32||ch>126))throw new ArgumentException("Use up to 240 printable ASCII characters for the user agent.");
                section=13;
                if(!System.Text.RegularExpressions.Regex.IsMatch(types.Text,@"^[.,;\sA-Za-z0-9]*$") || types.Text.Trim().Length>0&&!types.Text.Any(Char.IsLetterOrDigit))throw new ArgumentException("Separate extensions with spaces, for example exe zip msi.");
                section=10;
                if(!Path.IsPathRooted(models.Text.Trim()))throw new ArgumentException("Choose a full models folder path.");
                section=4;int disk=Number(reserve,0,1000000);
                section=3;int a=Number(quickA,1,1000000),b=Number(quickB,1,1000000),c=Number(quickC,1,1000000);
                int limit=Number(kb,1,1000000),windowKB=Number(rateAt,0,1000000);
                int from=TimeField(start),until=TimeField(end);
                section=8;string host=proxy.IsEnabled?proxy.Text.Trim():"";
                if(proxy.IsEnabled&&host=="")throw new ArgumentException("Enter an HTTP proxy or choose System default.");
                if(host!=""){
                    Uri u=Engine.Parse(host);if(u.Scheme!="http"||u.PathAndQuery!="/"||u.Fragment!="")throw new ArgumentException("Use an HTTP proxy without a path.");
                }
                section=4;
                if(!Path.IsPathRooted(path.Text.Trim()))throw new ArgumentException("Choose a full destination path.");
                string dir=Directory.CreateDirectory(path.Text.Trim()).FullName;
                section=-1;
                engine.Update(()=>{
                    d.OpenView=(string)openOn.SelectedItem;d.StartMinimized=miniStart.IsChecked==true;d.CloseToTray=closeTray.IsChecked==true;
                    d.AlertFailure=alert.IsChecked==true;d.PlaySound=sound.IsChecked==true;
                    d.Cards=cards.IsChecked==true;
                    d.HideSize=size.IsChecked!=true;d.HideSpeed=speed.IsChecked!=true;d.HideAdded=added.IsChecked!=true;d.HideEta=eta.IsChecked!=true;
                    d.Notify=notify.IsChecked==true;d.Tray=traySetting.IsChecked==true;d.ConfirmExit=confirm.IsChecked==true;
                    d.ResumeOnOpen=restart.IsChecked==true;d.DefaultPaused=paused.IsChecked==true;d.SkipDuplicates=skip.IsChecked==true;
                    d.WatchClipboard=clipboardWatch.IsChecked==true;
                    d.FollowSystem=mode==2;d.Dark=mode==1;d.CustomColor=custom;d.Lightweight=low.IsChecked==true;
                    d.HoldBrowser=holdWeb.IsChecked==true;d.ModelFolder=models.Text.Trim();
                    d.ScanTypes=types.Text.Trim();d.ServerDate=stamp.IsChecked==true;d.Agent=agent.Text.Trim();d.MaxNetwork=maxNetwork;d.ReadSeconds=readSeconds;
                    d.FailureSound=failSound.IsChecked==true;d.QueueSound=queueSound.IsChecked==true;d.Volume=(int)volume.Value;
                    d.SuccessTone=success.SelectedIndex;d.ErrorTone=failed.SelectedIndex;d.QueueTone=finished.SelectedIndex;
                    d.AccentIndex=chosen;d.Compact=compact.IsChecked==true;
                    d.HideChart=showChart.IsChecked!=true;d.HideMap=showMap.IsChecked!=true;d.ShowExtensions=extensions.IsChecked==true;d.ShowHost=hostnames.IsChecked==true;
                    d.Parallel=parallel;d.Connections=connections;d.PerHost=site;d.Adaptive=adaptive.IsChecked==true;d.DefaultQueue=(string)group.SelectedItem;
                    d.QuickA=a;d.QuickB=b;d.QuickC=c;d.SavedLimit=limit;d.LimitKB=limiter.IsChecked==true?limit:0;d.LimitWindow=window.IsChecked==true;d.WindowLimit=windowKB;d.WindowStart=from;d.WindowEnd=until;
                    d.Folder=dir;d.AutoFolders=auto.IsChecked==true;d.ReserveMB=disk;d.Scan=scan.IsChecked==true;
                    d.Proxy=host;d.Retries=tries;d.TimeoutSeconds=tt;
                });
                if(tray!=null)tray.Visible=d.Tray||d.Notify||d.AlertFailure||d.CloseToTray;
                UpdateClipboardMonitor();
                win.Close();Compose();
            }catch(Exception ex){if(section>=0){searchBox.Clear();go(section);}error.Visibility=Visibility.Visible;error.Text=ex.Message;}
        },true);
        apply.Name="ApplySettings";buttons.Children.Add(apply);var bottom=GridOf(0,230);Put(bottom,navGuide);Put(bottom,buttons,1);footerPanel.Children.Add(bottom);
        var main=new DockPanel();var head=Box(header,"Transparent",0);head.BorderBrush=B(line);head.BorderThickness=M(0,0,0,1);Dock(main,head,System.Windows.Controls.Dock.Top);main.Children.Add(layout);
        var frame=Box(main,dark?paper:"#FDFDFE",16,Edge());win.Content=frame;
        var shade=Box(null,"#540E1222",0);var parent=this.workspace;Grid.SetColumnSpan(shade,3);parent.Children.Add(shade);
        settingsWindow=win;
        try{win.ShowDialog();}finally{settingsWindow=null;parent.Children.Remove(shade);}
    }
}
}
