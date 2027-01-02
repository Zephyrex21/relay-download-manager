using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using System.Collections.Generic;

namespace Relay {
public partial class Desktop {
    // Asset key, glyph, title and the two steps used by the help search index.
    static readonly string[][] lessons=(@"active|download|Your dashboard|Click a status beside the ring to filter transfers. Combine a file type, a queue and a search term to narrow the results.|Select Downloads to clear filters and selection. Click the storage card to open the default folder.
empty|plus|First download|Choose Add download or press Ctrl+N. You can also drop text containing direct file links into the main window.|Use Settings → General to start the setup guide for appearance, layout, limits and folders.
add|link|Add or schedule links|Paste one direct URL per line. For a single web link, use Check link to inspect the file size and resume support.|Pick a folder and queue. Choose Add paused for review or Schedule start for a future local time. Keep Relay open.
batch|batch|Numbered batches|Press Ctrl+B and put * where the number belongs. For part-01 through part-12, use 1, 12 and a minimum of 2 digits.|Choose Review links, then Preview download rules. Check sizes contacts the source sites. Unknown sizes skip size conditions. Review up to 500 links.
details|monitor|Inspect a transfer|Click the filename to see speed, remaining time and the file map. Hover over a range to see how much has been written.|Pause here to free a slot. If the server cannot verify a partial file, resuming may restart the download.
properties|options|Edit a paused file|Pause the transfer and choose Edit link, queue or priority from its menu. Set priority, choose a queue or add a note you can search for later.|Enter a known SHA-256 value before resuming to verify the result. Choose Recover download to check a replacement link. If the source cannot be verified, start a separate copy to preserve your saved parts.
queues|calendar|Weekly presets|Open Queues, select a queue and choose Weekdays, Weekends or Every day. Adjust individual days as needed.|Set local start and end times and save. Equal times allow a whole day. Holding the queue pauses it even during the window.
completed|check|Find a finished file|Choose Completed, then click the folder icon beside your file. Use Missing if the file has moved.|Choose Locate from the menu to reconnect a file. Relay checks its size and any saved checksum. Download again keeps the existing copy.
archive|history|Search the archive|Select completed entries and archive them to tidy your library. Search the archive by filename, site or note.|Restore returns a record to Downloads. Forget removes the record after confirmation and leaves the file on disk.
cards|columns|Card view|Use the view switch next to the queue filter to alternate between rows and cards. Choose a file to see its progress.|To return to the table, use the same switch. Pick the columns you want to see from the adjacent menu.
narrow|sidebar|Small windows|Resize the window to give more space to other work. Secondary columns disappear automatically as space runs out.|Hide the overview with the activity button or press Ctrl+Shift+M to see the mini monitor. Drag its speed label to move it.
dark|moon|Switch themes|Use the sun or moon button in the top bar to switch between light and dark.|To follow your device or select a custom accent, open Settings → Appearance and save your choices.
category|tag|Edit a category|Select a file type or create a new one. Enter extensions separated by spaces. The first matching rule wins.|Choose a destination or leave it blank for a subfolder of the default folder. Saving the rule applies immediately to new files.
browser|browser|Connect the extension|Choose Enable & open folder. In your browser’s extensions page, turn on developer mode and load the unpacked folder.|Send a direct link from the extension. Check Browser integration for recent activity or disconnect the helper here.
settings0|settings|General|Run the setup guide or choose your starting view. Turn on automatic resume if interrupted transfers should continue on launch.|If closing hides Relay, use Quit in the toolbar or exit from the tray to stop it.
settings1|sun|Appearance|Preview a theme and accent, then save to apply them. Lightweight mode reduces effects and refresh frequency.|Compact rows fit more files and hide the map. Turn off compact rows to restore the file map.
settings16|columns|Layout & columns|Display sources and extensions to distinguish similarly named files. Switch between cards and the table.|Choose which secondary columns appear. Widen the window if a selected column is hidden.
settings2|download|Downloads|Set simultaneous files and the per-site limit. Connections per file apply when the source supports partial requests.|Choose a default queue or enable Detect copied links. More tools shows a count while Relay is active. Review the copied links before adding them.
settings4|folder|Files & storage|Browse for a default destination. Category folders can route new files elsewhere when you use the default.|Allow extra free space for joining parts and choose a reserve in MB. Existing downloads keep their destinations.
settings5|globe|Connection|Increase response timeout if servers take longer to reply. Read timeout controls how long to wait between reads.|Choose a retry count for temporary errors. Leave the user agent blank to use the built-in value.
settings8|proxy|Proxy|Use System default for normal web downloads. If your network requires a proxy, select HTTP proxy.|Enter the host and port without credentials or a path. The setting applies to web transfers. Anonymous FTP connects directly.
settings3|speed-limiter|Speed & queues|Enter a rate in KB/s and turn on the limiter. Press Ctrl+L from Downloads to toggle the remembered rate.|A daily window overrides the global rate. File and queue limits still apply. Use 0 for an unlimited daily window.
settings17|filter|File types & capture|Enable Add browser links paused to review incoming files. Choose automatic capture in the extension when needed.|In the extension, select file groups, specify a minimum size and list sites to ignore. Save the capture rules.
settings9|tag|Categories|Enable routing by file type to organize downloads automatically. Check the extensions listed under each name.|Use Manage rules to match domains, extensions and sizes. The first matching rule wins. Choose Add paused to keep the option to undo a rule from the pending file menu.
settings6|browser|Browser integration|Open Set up to enable the local helper. Load the extension folder in a compatible browser and send a file link.|The status shows when a link last reached Relay in this session. Browser cookies and sign-in headers stay in the browser.
settings10|file-code|Repository files|Enter a public Hugging Face model ID or an HTTPS repository URL and choose a models folder.|Enter one relative file path per line and a branch, tag or commit. Choose Review links to check the destination and queue. Use a commit for a fixed revision.
settings11|clock|Scheduler|Choose Schedule beside a queue or create a new queue. Set its weekly window and make sure it is off hold.|Keep Relay running. An overnight window carries into the next day. Each queue still shares global capacity.
settings12|bell|Notifications & sounds|Turn on desktop notifications for completions or failures. Choose a tone for each enabled sound.|Use the speaker button to preview the volume. Queue finished plays when the last active file completes.
settings13|shield|Security & antivirus|Enable scanning to check files before publication. Leave the extension field blank for all files or specify a list.|If a scan fails, the file is withheld. To check a completed file manually, compare its SHA-256 with a trusted value.
settings18|options|Advanced|Export your download list or display and connection preferences. In Archived transfers, filter the list and choose Export matching links.|Link backups can include private URLs. Import up to 500 links as paused jobs. Use the diagnostics ZIP to inspect version and counts.
settings14|terminal|Keyboard shortcuts|Use Ctrl+K to search and Ctrl+A outside the search field to select visible downloads. Press Space to pause or resume them.|Select one file and press F2 for details. Use Ctrl+, for Settings or F1 for help with the current page.
settings15|stats|Statistics|Check today, the last week, the last 30 days and all-time volume. Inspect the bars to compare daily totals.|The totals include archived completions. Entries without dates contribute only to all-time totals and rankings.
settings7|info|About Relay|Open About Relay to check your version and see what changed in this release.|Use the creator button to open the profile. The rest of this guide is available offline.").Split('\n').Select(line=>line.Trim().Split('|')).ToArray();
    static BitmapImage Illustration(string key,bool full){
        using(var input=typeof(Desktop).Assembly.GetManifestResourceStream("Guide."+key+".png")){
            if(input==null)throw new InvalidOperationException("This build is missing the illustration for "+key+".");
            var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;
            if(!full)b.DecodePixelWidth=1350;
            b.StreamSource=input;b.EndInit();b.Freeze();return b;
        }
    }
    void Enlarge(Window owner,string[] topic){
        var win=Popup(topic[2],Math.Min(1450,SystemParameters.WorkArea.Width-50));win.Owner=owner;Float(win);
        win.SizeToContent=SizeToContent.Manual;win.Height=Math.Min(930,SystemParameters.WorkArea.Height-52);
        var layout=new DockPanel();var heading=GridOf(0,73,73,73,73,40);heading.Margin=M(20,10,10,10);
        heading.Background=Brushes.Transparent;DragHandle(win,heading);
        Put(heading,T(topic[2],18,ink,true));Put(heading,Tool("close","Close image",win.Close),5);
        Dock(layout,heading,System.Windows.Controls.Dock.Top);
        var bitmap=Illustration(topic[0],true);var img=new Image{Source=bitmap,Stretch=Stretch.Uniform,Cursor=Cursors.Hand};
        RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);
        var view=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=img,Margin=M(12,0,12,12)};
        layout.Children.Add(view);
        var buttons=new List<Button>();
        Action<int> zoom=index=>{
            double factor=index==0?Math.Min((view.ActualWidth-16)/bitmap.PixelWidth,(view.ActualHeight-16)/bitmap.PixelHeight):index/3d;
            img.Width=Math.Max(1,bitmap.PixelWidth*factor);img.Height=Math.Max(1,bitmap.PixelHeight*factor);
            for(int i=0;i<buttons.Count;i++)Mark(buttons[i],i==index);
            view.ScrollToTop();view.ScrollToLeftEnd();
        };
        foreach(var label in new[]{"Fit","1×","2×","3×"}){
            int index=buttons.Count;var button=Btn(label,null,()=>zoom(index),false,true);
            button.Height=34;button.Margin=M(0,0,4);buttons.Add(button);Put(heading,button,index+1);
        }
        Point anchor=new Point();double x=0,y=0;
        img.MouseLeftButtonDown+=(s,e)=>{anchor=e.GetPosition(view);x=view.HorizontalOffset;y=view.VerticalOffset;img.CaptureMouse();};
        img.MouseMove+=(s,e)=>{if(img.IsMouseCaptured){var pt=e.GetPosition(view);view.ScrollToHorizontalOffset(x+anchor.X-pt.X);view.ScrollToVerticalOffset(y+anchor.Y-pt.Y);}};
        img.MouseLeftButtonUp+=(s,e)=>img.ReleaseMouseCapture();
        win.Content=Box(layout,white,16,Edge());win.Loaded+=(s,e)=>zoom(0);win.ShowDialog();
    }
    void Guide(string start="active"){
        var w=Popup("Relay guide",Math.Min(1160,SystemParameters.WorkArea.Width-44));Float(w);
        w.SizeToContent=SizeToContent.Manual;w.Height=Math.Min(850,SystemParameters.WorkArea.Height-52);
        var pane=new DockPanel();var head=GridOf(43,0,38);head.Margin=M(19,12,12,12);
        head.Background=Brushes.Transparent;DragHandle(w,head);
        Put(head,Tile("book",LightColors[accent],32));Put(head,T("Relay guide",20,ink,true),1);Put(head,Tool("close","Close guide",w.Close),2);
        Dock(pane,head,System.Windows.Controls.Dock.Top);
        var grid=GridOf(254,0);pane.Children.Add(grid);
        var rail=new DockPanel{Margin=M(12,14,12,12)};
        var side=Box(rail,paper,0,line);side.BorderThickness=M(0,1,1,0);side.CornerRadius=new CornerRadius(0,0,0,16);Put(grid,side);
        var list=Stack();var filterBox=Input("");filterBox.Name="GuideSearch";filterBox.Padding=M(33,0,10);
        AutomationProperties.SetName(filterBox,"Search the guide");
        var find=GridOf(0);find.Margin=M(0,0,0,13);Put(find,filterBox);
        var hint=T("Search all topics",13,muted);hint.IsHitTestVisible=false;hint.Margin=M(34);Put(find,hint);
        var icon=Icon("search",muted,16);icon.Margin=M(11);icon.HorizontalAlignment=HorizontalAlignment.Left;icon.IsHitTestVisible=false;Put(find,icon);
        Dock(rail,find,System.Windows.Controls.Dock.Top);var navScroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};rail.Children.Add(navScroll);
        var article=Stack();article.Margin=M(26,20,26,20);
        var scroll=new ScrollViewer{Content=article,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var space=Box(scroll,PanelFill(),0,line);space.CornerRadius=new CornerRadius(0,0,16,0);space.BorderThickness=M(0,1);Put(grid,space,1);
        var menu=new Dictionary<string,Button>();
        int jump=-1;
        Action<string[]> display=topic=>{
            article.Children.Clear();scroll.ScrollToTop();
            foreach(var item in menu)Mark(item.Value,item.Key==topic[0]);
            var line1=GridOf(0,146);line1.Margin=M(0,0,0,16);
            var title=T(topic[2],24,ink,true);title.Name="TopicTitle";title.TextWrapping=TextWrapping.Wrap;Put(line1,title);
            if(topic[0].StartsWith("settings") && settingsWindow==null){
                var visit=Btn("Open settings","settings",()=>{jump=Int32.Parse(topic[0].Substring(8));w.Close();});
                visit.Name="VisitSettings";Put(line1,visit,1);
            }
            article.Children.Add(line1);
            for(int n=1;n<=2;n++){
                var row=GridOf(40,0);row.Margin=M(0,0,0,12);
                var badge=Box(T(n.ToString(),13,blue,true),Tint(),10);badge.Width=badge.Height=29;
                ((TextBlock)badge.Child).HorizontalAlignment=HorizontalAlignment.Center;
                badge.HorizontalAlignment=HorizontalAlignment.Left;badge.VerticalAlignment=VerticalAlignment.Top;Put(row,badge);
                var instruction=T(topic[n+2],14.5,ink);instruction.TextWrapping=TextWrapping.Wrap;instruction.LineHeight=22;Put(row,instruction,1);
                article.Children.Add(row);
            }
            var photo=new Image{Source=Illustration(topic[0],false),MaxHeight=445,Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(photo,BitmapScalingMode.HighQuality);
            var open=Btn("",null,()=>Enlarge(w,topic));open.Height=Double.NaN;open.Padding=new Thickness(8);open.Margin=M(0,8,0,9);
            open.Content=photo;open.Name="ZoomGuide";open.ToolTip="Enlarge and drag to explore";Accessible(open,"Enlarge illustration");
            article.Children.Add(open);
            var sub=LabelWithIcon("search","Click to enlarge   ·   Drag to pan   ·   Esc to return",muted);
            sub.HorizontalAlignment=HorizontalAlignment.Center;article.Children.Add(sub);
        };
        var groups=new Dictionary<string,FrameworkElement>();
        foreach(var entry in lessons){
            if(entry[0]=="active"||entry[0]=="settings0"){
                var group=SectionLabel(entry[0]=="active"?"Using Relay":"Settings");list.Children.Add(group);groups.Add(entry[0],group);
            }
            var button=Btn(entry[2],entry[1],()=>display(entry),false,true);
            button.Height=36;button.HorizontalContentAlignment=HorizontalAlignment.Left;button.Padding=M(9,0,5);
            button.Name="Topic"+entry[0];menu.Add(entry[0],button);list.Children.Add(button);
        }
        filterBox.TextChanged+=(s,e)=>{
            string query=filterBox.Text.Trim();hint.Visibility=query.Length==0?Visibility.Visible:Visibility.Hidden;
            foreach(var group in groups.Values)group.Visibility=query.Length==0?Visibility.Visible:Visibility.Collapsed;
            string[] first=null;
            foreach(var entry in lessons){
                string words=String.Join(" ",entry.Skip(2));
                bool found=query.Split(' ').All(token=>words.IndexOf(token,StringComparison.OrdinalIgnoreCase)>=0);
                menu[entry[0]].Visibility=found?Visibility.Visible:Visibility.Collapsed;
                if(first==null&&found)first=entry;
            }
            navScroll.ScrollToTop();if(first!=null)display(first);else{article.Children.Clear();article.Children.Add(T("No topics found. Try a shorter search.",15,muted));}
        };
        if(!menu.ContainsKey(start))start="active";
        display(lessons.Single(t=>t[0]==start));w.Loaded+=(s,e)=>{filterBox.Focus();menu[start].BringIntoView();};
        w.Content=Box(pane,white,17,Edge());
        w.ShowDialog();
        if(jump>=0)SettingsHome(jump);
    }
}
}
