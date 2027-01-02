using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Globalization;
using Forms=System.Windows.Forms;
using Microsoft.Win32;
namespace Relay {
public partial class Desktop {
    static bool dark;
    static string ColorFor(string value){
        if(value==blue)return Accent();
        if(value=="#5052E3")return LightColors[accent];
        if(!dark)return value;
        switch(value){
            case white:return "#1C202A";
            case ink:return "#F2F5FC";
            case muted:return "#B0BED6";
            case paper:return "#11141C";
            case navy:return "#131421";
            case line:case "#D3DBEA":return "#313846";
            case "#F8FAFD":case "#F3F3FF":case "#E9EDF5":return "#202333";
            case "#087A62":return "#58E3B2";
            case "#C04150":return "#FF8B91";
            case blue:return "#9898FF";
            default:return value;
        }
    }
    string groupFilter="All queues",sort="Newest";
    Forms.NotifyIcon tray;
    System.Windows.Interop.HwndSource clipboardSource;
    bool clipboardRegistered;
    int clipboardLinks;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool AddClipboardFormatListener(IntPtr window);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool RemoveClipboardFormatListener(IntPtr window);
    void SetupClipboardMonitor(){
        if(testing)return;
        SourceInitialized+=(s,e)=>{
            clipboardSource=System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle);
            clipboardSource.AddHook(ClipboardChanged);
            UpdateClipboardMonitor();
        };
        Deactivated+=(s,e)=>clipboardLinks=0;
        Closed+=(s,e)=>{
            if(clipboardRegistered)RemoveClipboardFormatListener(clipboardSource.Handle);
            clipboardRegistered=false;
        };
    }
    void UpdateClipboardMonitor(){
        if(clipboardSource==null || clipboardRegistered==engine.Data.WatchClipboard)return;
        if(engine.Data.WatchClipboard)clipboardRegistered=AddClipboardFormatListener(clipboardSource.Handle);
        else if(RemoveClipboardFormatListener(clipboardSource.Handle))clipboardRegistered=false;
        clipboardLinks=0;
    }
    IntPtr ClipboardChanged(IntPtr window,int message,IntPtr wParam,IntPtr lParam,ref bool handled){
        if(message!=0x031D || !IsActive || !engine.Data.WatchClipboard)return IntPtr.Zero;
        clipboardLinks=0;
        try{
            var text=Clipboard.GetText();
            if(text.Length<=65536)clipboardLinks=Tools.ClipboardLinks(text).Length;
        }catch(System.Runtime.InteropServices.ExternalException){}
        return IntPtr.Zero;
    }
    string ClipboardLabel(){return clipboardLinks==0?"Review clipboard":"Review clipboard ("+(clipboardLinks>500?"500+":clipboardLinks.ToString())+")";}
    void ReviewClipboard(){
        var links=Tools.ClipboardLinks(Clipboard.GetText());
        if(links.Length==0 || links.Length>500)throw new ArgumentException("Copy 1–500 distinct direct URLs for review.");
        Dialog(false,String.Join(Environment.NewLine,links));
    }
    HashSet<Job> doneBefore=new HashSet<Job>();
    HashSet<Job> failedBefore=new HashSet<Job>();
    void SetupTray(){
        if(testing)return;
        tray=new Forms.NotifyIcon{Text="Relay Download Manager",Icon=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location)};
        var context=new Forms.ContextMenuStrip();
        Action show=()=>{Show();WindowState=WindowState.Normal;Activate();};
        context.Items.Add("Show Relay",null,(s,e)=>Dispatcher.BeginInvoke(show));
        context.Items.Add("Pause all",null,(s,e)=>Dispatcher.BeginInvoke(new Action(()=>engine.SetState(engine.Data.Items.Where(j=>j.Busy||j.State=="Queued"),"Paused"))));
        context.Items.Add("Resume paused",null,(s,e)=>Dispatcher.BeginInvoke(new Action(()=>Guard(()=>{
            engine.SetState(engine.Data.Items.Where(j=>j.State=="Paused"&&!j.Busy),"Queued");Tick();
        }))));
        context.Items.Add("Review clipboard",null,(s,e)=>Dispatcher.BeginInvoke(new Action(()=>{show();Guard(ReviewClipboard);})));
        var modes=context.Items.Add("Bandwidth profile") as Forms.ToolStripMenuItem;
        foreach(var profile in BandwidthProfiles){
            var selected=profile;
            modes.DropDownItems.Add(selected,null,(s,e)=>Dispatcher.BeginInvoke(new Action(()=>Guard(()=>ApplyBandwidthProfile(selected)))));
        }
        context.Items.Add("Exit",null,(s,e)=>Dispatcher.BeginInvoke(new Action(ExitApp)));
        tray.ContextMenuStrip=context;
        tray.DoubleClick+=(s,e)=>Dispatcher.BeginInvoke(show);
        tray.Visible=engine.Data.Tray || engine.Data.Notify || engine.Data.CloseToTray || engine.Data.AlertFailure;
        failedBefore=new HashSet<Job>(engine.Data.Items.Where(j=>j.State=="Failed"));
        StateChanged+=(s,e)=>{if(WindowState==WindowState.Minimized && engine.Data.Tray)Hide();};
        Closed+=(s,e)=>{tray.Visible=false;tray.Dispose();};
        doneBefore=new HashSet<Job>(engine.Data.Items.Where(j=>j.State=="Completed"));
    }
    void NotifyDone(){
        if(tray==null)return;
        foreach(var j in engine.Data.Items.Where(x=>x.State=="Completed"))
            if(doneBefore.Add(j)){
                if(engine.Data.Notify)tray.ShowBalloonTip(3500,"Download complete",j.Name,Forms.ToolTipIcon.Info);
                if(engine.Data.PlaySound)Chime(engine.Data.SuccessTone,engine.Data.Volume);
                if(engine.Data.QueueSound && !engine.Data.Items.Any(x=>x.Group==j.Group && x!=j && (x.Busy||x.State=="Queued"||x.State=="Scheduled")))
                    Chime(engine.Data.QueueTone,engine.Data.Volume);
            }
        failedBefore.RemoveWhere(j=>j.State!="Failed"||!engine.Data.Items.Contains(j));
        foreach(var j in engine.Data.Items.Where(x=>x.State=="Failed"))
            if(failedBefore.Add(j)){
                if(engine.Data.AlertFailure)tray.ShowBalloonTip(3500,"Download failed",j.Name,Forms.ToolTipIcon.Warning);
                if(engine.Data.FailureSound)Chime(engine.Data.ErrorTone,engine.Data.Volume);
            }
    }
    static ComboBox Pick(IEnumerable<string> items,string selected){
        var b=new ComboBox{ItemsSource=items.ToArray(),SelectedItem=selected,Height=34,FontSize=13,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(8,4,8,4)};
        b.Template=selectSkin;b.Background=B(PanelFill());b.BorderBrush=B("#D3DBEA");b.Foreground=B(ink);
        var style=new Style(typeof(ComboBoxItem));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(10,6,10,6)));
        style.Setters.Add(new Setter(Control.ForegroundProperty,B(ink)));
        var over=new Trigger{Property=ComboBoxItem.IsHighlightedProperty,Value=true};
        over.Setters.Add(new Setter(Control.ForegroundProperty,B("#12223B")));style.Triggers.Add(over);b.ItemContainerStyle=style;
        if(b.SelectedIndex<0)b.SelectedIndex=0;return b;
    }
    static CheckBox Option(string label,bool val){
        var check=SelectionBox();check.IsChecked=val;check.Margin=M(0,13);
        var text=T(label,13,ink,true);text.Margin=M(7);check.Content=text;
        System.Windows.Automation.AutomationProperties.SetName(check,label);return check;
    }
    static int Number(TextBox t,int min,int max){
        int n;if(!int.TryParse(t.Text,out n)||n<min||n>max)throw new ArgumentException("Enter a number between "+min+" and "+max+".");return n;
    }
    static int TimeField(TextBox t){
        TimeSpan value;
        if(!TimeSpan.TryParseExact(t.Text.Trim(),@"hh\:mm",CultureInfo.InvariantCulture,out value))throw new ArgumentException("Use 24-hour time, for example 18:30.");
        return (int)value.TotalMinutes;
    }
    static string Clock(int n){return TimeSpan.FromMinutes(n).ToString(@"hh\:mm");}
    StackPanel Sheet(out Window w,string label){
        w=Popup(label,label=="Archived transfers"?720:590);
        return Stack();
    }
    void FinishSheet(Window w,StackPanel p,string label,Action save){
        var bar=Stack(true);bar.HorizontalAlignment=HorizontalAlignment.Right;
        if(label!="Done"){
            var cancel=Btn("Cancel",null,w.Close);cancel.IsCancel=true;cancel.Margin=M(0,0,9);bar.Children.Add(cancel);
        }
        var commit=Btn(label,label=="Copy hash"?"copy":label=="Review links"?"arrow-right":"check",()=>{save();w.Close();shown=null;Refresh();},true);
        commit.Name="CommitSheet";bar.Children.Add(commit);
        string icon,description;
        switch(label){
            case "Done":icon="history";description="Restore completed transfers or clear their history.";break;
            case "Save category":icon="tag";description="Route new files by extension.";break;
            case "Save queue":icon="batch";description="Set capacity, bandwidth and a weekly schedule.";break;
            case "Save changes":icon="options";description="Update the source, priority and verification rules.";break;
            case "Copy hash":icon="shield";description="Compare this value with the original checksum.";break;
            default:icon="link";description="Generate a sequence of up to 500 links.";break;
        }
        Present(w,p,bar,icon,description);
    }
    void Info(StackPanel p,string text){
        var t=T(text,13,muted);t.TextWrapping=TextWrapping.Wrap;t.Margin=M(0,10);p.Children.Add(t);
    }
    void Categories(){EditCategory("Documents");}
    void EditCategory(string initial){
        Window w;var p=Sheet(out w,"Category folders");
        Info(p,"Choose a type to edit. The first matching extension wins. Leave the folder blank for a subfolder of the default location.");
        var d=engine.Data;var choice=Pick(d.Categories.Select(c=>c.Name).Concat(new[]{"+ New category"}),initial);
        var custom=Input("");Fields(p,Captioned("File type",choice),Captioned("Category name",custom));
        var ext=Input("");var folder=Input("");
        Field(p,"Extensions separated by spaces",ext);
        var browse=Btn("Browse…","folder",()=>{
            using(var f=new Forms.FolderBrowserDialog())if(f.ShowDialog()==Forms.DialogResult.OK)folder.Text=f.SelectedPath;
        });var dest=GridOf(0,10,118);Put(dest,folder);Put(dest,browse,2);Field(p,"Destination",dest);
        var auto=Option("Route new downloads from the default folder",d.AutoFolders);p.Children.Add(auto);
        Action load=()=>{
            bool create=choice.SelectedIndex==d.Categories.Count;
            var r=create?new CategoryRule():d.Categories[choice.SelectedIndex];
            custom.IsEnabled=create;custom.Text=r.Name;ext.Text=r.Extensions;folder.Text=r.Folder;ext.IsEnabled=r.Name!="Other";
        };
        choice.SelectionChanged+=(s,e)=>load();load();
        FinishSheet(w,p,"Save category",()=>{
            string path=folder.Text.Trim();
            if(path!=""&&!Path.IsPathRooted(path))throw new ArgumentException("Choose an absolute folder.");
            bool create=custom.IsEnabled;
            var key=custom.Text.Trim();
            if(create && (key.Length==0 || key.Length>24 || key!=Engine.Clean(key) || key.Contains(":") ||
                d.Categories.Select(c=>c.Name).Concat(new[]{"Music","Programs","Compressed","All downloads","Unfinished","Finished","+ New category"}).Contains(key,StringComparer.OrdinalIgnoreCase)))
                throw new ArgumentException("Choose a unique folder name up to 24 characters.");
            var r=create?new CategoryRule{Name=key}:d.Categories[choice.SelectedIndex];
            engine.Update(()=>{
                r.Folder=path;r.Extensions=ext.Text;d.AutoFolders=auto.IsChecked==true;
                if(create)d.Categories.Insert(0,r);
            });
            Compose();
        });
    }
    IEnumerable<string> Groups(){return engine.Data.Queues.Select(x=>x.Name);}
    void Queues(){EditQueue(null);}
    void EditQueue(string initial){
        Window w;var p=Sheet(out w,"Queue manager");
        var select=Pick(Groups().Concat(new[]{"+ New queue"}),initial??(groupFilter=="All queues"?"Main":groupFilter));
        var name=Input("");var slots=Input("2");var cap=Input("0");
        Fields(p,Captioned("Select queue",select),Captioned("Queue name",name));
        Fields(p,Captioned("Simultaneous files  ·  1–6",slots),Captioned("Limit in KB/s  ·  0 for unlimited",cap));
        var held=Option("Hold this queue",false);var timed=Option("Only run during this weekly window",false);
        var opts=GridOf(180,0);Put(opts,held);Put(opts,timed,1);p.Children.Add(opts);
        var schedule=Stack();p.Children.Add(Inset(schedule));
        var shortcuts=GridOf(0,102,110,110);Put(shortcuts,T("Repeat",14,ink,true));schedule.Children.Add(shortcuts);
        var days=Stack(true);var set=new List<CheckBox>();
        foreach(string day in new[]{"Mon","Tue","Wed","Thu","Fri","Sat","Sun"}){
            var check=Option(day,true);check.Margin=M(0,13,11);set.Add(check);days.Children.Add(check);
        }schedule.Children.Add(days);
        int column=1;
        foreach(string preset in new[]{"Every day","Weekdays","Weekends"}){
            var b=Btn(preset,null,()=>{
                timed.IsChecked=true;
                for(int i=0;i<7;i++)set[i].IsChecked=preset=="Every day"||(preset=="Weekdays"?i<5:i>=5);
            });b.Margin=M(6);b.Height=31;b.Padding=M(5,0,5);Put(shortcuts,b,column++);
        }
        var from=Input("");var until=Input("");Fields(schedule,Captioned("Start  ·  local time",from),Captioned("End  ·  local time",until));
        Info(p,"Global limits still apply. Keep Relay open to run schedules. Equal times cover the full day. Overnight windows continue into the next day. Holding a queue pauses active files.");
        Action load=()=>{
            bool create=select.SelectedIndex==engine.Data.Queues.Count;
            var q=create?new QueueRule():engine.Data.Queues[select.SelectedIndex];
            name.IsEnabled=create;name.Text=create?"":q.Name;slots.Text=q.Slots.ToString();cap.Text=q.LimitKB.ToString();
            held.IsChecked=q.Held;timed.IsChecked=q.Timed;from.Text=Clock(q.From);until.Text=Clock(q.Until);
            for(int i=0;i<7;i++)set[i].IsChecked=q.Days.Contains((i+1).ToString());
        };select.SelectionChanged+=(s,e)=>load();load();
        FinishSheet(w,p,"Save queue",()=>{
            string label=name.Text.Trim();bool create=name.IsEnabled;int count=Number(slots,1,6),limit=Number(cap,0,1000000);
            if(label==""||label.Length>30||create && Groups().Concat(new[]{"All queues","+ New queue"}).Contains(label,StringComparer.OrdinalIgnoreCase))throw new ArgumentException("Choose a unique queue name of up to 30 characters.");
            string which=String.Concat(Enumerable.Range(1,7).Where(i=>set[i-1].IsChecked==true).Select(i=>i.ToString()));
            if(which=="")throw new ArgumentException("Choose at least one day.");
            int a=TimeField(from),b=TimeField(until);
            var rule=create?new QueueRule():engine.Data.Queues[select.SelectedIndex];
            engine.Update(()=>{rule.Name=label;rule.Slots=count;rule.LimitKB=limit;rule.Days=which;rule.Held=held.IsChecked==true;rule.Timed=timed.IsChecked==true;rule.From=a;rule.Until=b;if(create)engine.Data.Queues.Add(rule);});
            groupFilter=label;filter="All downloads";statusTab="All";Compose();
        });
    }
    void RecoveryPanel(Job j){
        if(j.Busy || j.State=="Completed")return;
        if(j.SegmentedMedia){
            var mediaWindow=Popup("Recover media",550);
            var body=Stack();
            Info(body,j.Error??"This media download is paused.");
            Info(body,"Retry the original VOD link. Relay checks saved segments and the manifest before reusing them.");
            FinishSheet(mediaWindow,body,"Retry original",()=>engine.Resume(j));
            return;
        }
        var w=Popup("Recover download",635);
        var p=Stack();
        var card=Stack();
        var title=GridOf(48,0,95);
        Put(title,Tile(Kind(j),Hue(Kind(j)),38));
        var file=Stack();
        var filename=T(j.Name,16,ink,true);filename.ToolTip=j.Name;
        file.Children.Add(filename);file.Children.Add(T(new Uri(j.Url).Host+"   ·   "+j.Group+" queue",13,muted));
        Put(title,file,1);
        double fraction=j.Total>0?Math.Min(1,(double)j.Done/j.Total):0;
        var pct=T(j.Total>0?fraction.ToString("0.#%"):"—",19,blue,true);
        pct.TextAlignment=TextAlignment.Right;Put(title,pct,2);card.Children.Add(title);
        var rail=GridOf(0);var fill=Box(null,blue,4);fill.HorizontalAlignment=HorizontalAlignment.Left;
        rail.Children.Add(fill);rail.SizeChanged+=(s,e)=>fill.Width=rail.ActualWidth*fraction;
        var track=Box(rail,MutedFill(),4);track.Height=7;track.Margin=M(0,15,0,12);card.Children.Add(track);
        var meters=GridOf(0,0,0);
        var peak=T("",15,ink,true);
        int index=0;
        foreach(var caption in new[]{"Saved progress","Remaining","Extra disk space"}){
            var pair=Stack();pair.Children.Add(T(caption,12,muted));
            pair.Children.Add(index==2?peak:T(index==0?Size(j.Done):j.Total<0?"Unknown":Size(j.Total-j.Done),15,ink,true));
            Put(meters,pair,index++);
        }
        card.Children.Add(meters);p.Children.Add(Inset(card));
        var reason=T(j.Error??"This download is paused.",14,j.Error==null?ink:"#C04150",true);
        reason.TextWrapping=TextWrapping.Wrap;reason.Margin=M(0,15);p.Children.Add(reason);
        if(j.RetryMessage!="")Info(p,j.RetryMessage+". Relay respects the server’s waiting period.");
        var link=Input(j.PendingUrl??"");link.Name="ReplacementUrl";
        System.Windows.Automation.AutomationProperties.SetName(link,"Replacement link");
        Field(p,"Replacement link  ·  leave empty to retry the original",link);
        var help=T("",13,muted);help.TextWrapping=TextWrapping.Wrap;help.Margin=M(0,8);p.Children.Add(help);
        if(!String.IsNullOrEmpty(j.Events)){
            var events=T(j.Events,12.5,muted);events.LineHeight=21;events.TextWrapping=TextWrapping.Wrap;
            Field(p,"Recent activity",events);
        }
        var actions=GridOf(0,100,10,175);
        var copy=Btn("Start separate copy","copy",()=>{
            var created=engine.SeparateCopy(j,String.IsNullOrWhiteSpace(link.Text)?j.Url:link.Text);
            w.Close();search.Clear();SelectFilter("All downloads");focus=created;Tick();
        });
        copy.HorizontalAlignment=HorizontalAlignment.Left;
        copy.ToolTip="Start from zero with a new filename. Keep the original paused and preserve its parts.";
        Put(actions,copy);
        var cancel=Btn("Cancel",null,w.Close);cancel.IsCancel=true;Put(actions,cancel,1);
        var submit=Btn("",null,()=>{
            string value=String.IsNullOrWhiteSpace(link.Text)?j.Url:link.Text;
            if(j.Hyperion){
                if(Engine.Parse(value).AbsoluteUri!=j.Url)
                    throw new ArgumentException("Use a separate copy for a different link.");
            }else engine.Edit(j,value,j.Name,j.Group,j.Priority,j.LimitKB,j.Note,j.Expected??"");
            engine.Resume(j);w.Close();shown=null;Tab("All");Tick();
        },true);
        submit.Name="RecoverTransfer";Put(actions,submit,3);
        Action update=()=>{
            bool replacement=!String.IsNullOrWhiteSpace(link.Text) && link.Text.Trim()!=j.Url;
            bool verified=!String.IsNullOrEmpty(j.Expected);
            string action=replacement?(j.Hyperion?"Use separate copy":"Check & resume"):"Retry original";
            submit.Content=T(action,13,"#FEFFFF",true);Accessible(submit,action);
            peak.Text=Size(Engine.PeakAdditional(j.Total,j.Done,j.Parts,replacement&&verified));
            peak.ToolTip="Estimated peak for recovery, including file assembly. A separate copy needs additional space.";
            help.Text=j.Hyperion?
                (replacement?"Start a separate copy to use a different link. The original checkpoint stays on disk.":
                "Hyperion checks saved blocks when you retry the original link."):
                j.Done==0?"Relay will try the link from the beginning.":
                j.Validator==null?"The original ranges cannot be verified. Start a separate copy to keep your saved parts.":
                replacement && verified?"Relay will check the recovered file against your saved SHA-256 before saving it.":
                replacement?"Without a saved checksum, only a link to the same verified source can resume. A separate copy starts from zero.":
                "Relay checks the source before resuming. A separate copy keeps the original paused.";
            submit.IsEnabled=j.Hyperion?!replacement:j.Done==0 || j.Validator!=null;
        };
        link.TextChanged+=(s,e)=>update();update();
        Present(w,p,actions,"retry","Your original parts stay on disk until recovery succeeds or you remove the download.");
    }
    void EditTransfer(Job j){
        Window w;var p=Sheet(out w,"Transfer properties");
        var link=Input(j.RequestUrl);link.IsReadOnly=j.SegmentedMedia;var name=Input(j.Name);var group=Pick(Groups(),j.Group);
        var level=Pick(new[]{"Low","Normal","High"},"Normal");level.SelectedIndex=j.Priority;
        var limit=Input(j.LimitKB.ToString());var digest=Input(j.Expected);var note=Input(j.Note);
        Field(p,"Source URL  ·  new links are checked before reusing saved parts",link);Field(p,"Filename",name);
        Fields(p,Captioned("Queue",group),Captioned("Priority",level),Captioned("Limit in KB/s  ·  0 off",limit));
        Field(p,"Expected SHA-256 • optional",digest);Field(p,"Description",note);
        FinishSheet(w,p,"Save changes",()=>engine.Edit(j,link.Text,name.Text,(string)group.SelectedItem,level.SelectedIndex,Number(limit,0,1000000),note.Text,digest.Text.Trim()));
    }
    async void HashFile(Job j){
        try {
            string hash=await System.Threading.Tasks.Task.Run(()=>Tools.Digest(j.Output));
            Window w;var p=Sheet(out w,"SHA-256");Info(p,j.Name);
            var t=Input(hash);t.IsReadOnly=true;Field(p,"Checksum",t);
            var results=Stack();var count=T("",13,muted);count.TextWrapping=TextWrapping.Wrap;
            Button find=null;
            var stop=new System.Threading.CancellationTokenSource();
            w.Closed+=(s,e)=>stop.Cancel();
            find=Btn("Find matching files","search",async()=>{
                find.IsEnabled=false;results.Children.Clear();count.Text="Checking local library files…";
                try{
                    var candidates=engine.Data.Items.Concat(engine.Data.History)
                        .Where(x=>x!=j && x.State=="Completed" && x.Total==j.Total)
                        .Select(x=>x.Output).Distinct(StringComparer.OrdinalIgnoreCase).Take(250).ToArray();
                    var matches=await System.Threading.Tasks.Task.Run(()=>Tools.SameContent(j.Output,candidates,stop.Token));
                    if(stop.IsCancellationRequested)return;
                    count.Text=matches.Length==0?"No matching content in the files checked.":matches.Length+" matching file(s)";
                    foreach(var path in matches){var label=T(path,12,ink);label.TextWrapping=TextWrapping.Wrap;results.Children.Add(label);}
                }catch(Exception ex){if(!stop.IsCancellationRequested)count.Text=ex.Message;}
                finally{if(!stop.IsCancellationRequested)find.IsEnabled=true;}
            });
            find.HorizontalAlignment=HorizontalAlignment.Left;
            p.Children.Add(find);p.Children.Add(count);p.Children.Add(results);
            Info(p,"Checks up to 250 same-size library entries and reads up to 1 GiB of candidate data.");
            FinishSheet(w,p,"Copy hash",()=>Clipboard.SetText(hash));
        }catch(Exception ex){MessageBox.Show(ex.Message);}
    }
    void Batch(){
        Window w;var p=Sheet(out w,"Numbered batch");
        Info(p,"Use * where the number goes, for example https://example.org/part-*.zip. Review all links before starting.");
        var link=Input("");Field(p,"URL pattern",link);
        var first=Input("1");var lastNum=Input("10");var width=Input("2");
        Fields(p,Captioned("First number",first),Captioned("Last number",lastNum),Captioned("Minimum digits",width));
        var preview=Stack();p.Children.Add(Inset(preview));var count=T("",14,blue,true);count.Name="BatchCount";preview.Children.Add(count);
        var sample=T("",13,muted);sample.TextWrapping=TextWrapping.Wrap;sample.Margin=M(0,6);preview.Children.Add(sample);
        link.Name="Pattern";lastNum.Name="LastNumber";
        Action update=()=>{
            try{
                var links=Tools.Expand(link.Text,Number(first,0,99999999),Number(lastNum,0,99999999),Number(width,1,9));
                count.Text=links.Length+(links.Length==1?" link":" links");
                sample.Text=links.First()+(links.Length>1?Environment.NewLine+links.Last():"");
            }catch(ArgumentException ex){count.Text="Preview";sample.Text=link.Text.Length==0?"Enter a pattern to preview the first and last links.":ex.Message;}
        };
        foreach(var field in new[]{link,first,lastNum,width})field.TextChanged+=(s,e)=>update();
        update();
        FinishSheet(w,p,"Review links",()=>{
            var links=Tools.Expand(link.Text,Number(first,0,99999999),Number(lastNum,0,99999999),Number(width,1,9));
            w.Hide();Dialog(false,String.Join(Environment.NewLine,links));
        });
    }
    void ImportText(string text){
        var links=Tools.Links(text);
        if(links.Length==0 || links.Length>500)throw new ArgumentException("Choose a list containing 1–500 distinct direct URLs.");
        Dialog(false,String.Join(Environment.NewLine,links));
    }
    void ImportPath(string path){
        if(new FileInfo(path).Length>2097152)throw new ArgumentException("Select a text list smaller than 2 MB.");
        ImportText(File.ReadAllText(path));
    }
    void ImportList(){
        var picker=new OpenFileDialog{Filter="Link lists|*.txt;*.url;*.csv;*.html;*.htm"};
        if(picker.ShowDialog(this)==true)ImportPath(picker.FileName);
    }
    void ExportList(){
        if(shown.Length==0)return;
        var picker=new SaveFileDialog{FileName="Relay-links.txt",Filter="Text file|*.txt",Title="Export visible URLs • includes private query strings"};
        if(picker.ShowDialog(this)==true)File.WriteAllLines(picker.FileName,shown.Select(j=>j.Url));
    }

    void Pop(Button source,IEnumerable<string> labels,Action<string> choose){
        var menu=Flyout(source);
        foreach(var key in labels){
            var item=new MenuItem{Header=key,Padding=new Thickness(8,5,12,5)};
            string symbol=key=="Statistics"?"stats":key=="Archived transfers"?"history":key=="Archive completed"?"restore":key=="Import links"?"import":key=="Export visible links"?"export":key.StartsWith("Review clipboard",StringComparison.Ordinal)?"clipboard":key=="Pause visible"?"pause":key=="Resume visible"?"resume":key=="Retry visible errors"?"retry":key=="Remove completed history"?"trash":key=="Category folders"?"folder":key=="Browser integration"?"browser":key=="Preferences"?"settings":null;
            if(symbol!=null)item.Icon=Icon(symbol,blue,17);
            item.Click+=(s,e)=>Guard(()=>choose(key));menu.Items.Add(item);
        }menu.IsOpen=true;
    }
    void RefreshGroup(string label){groupFilter=label;filter="All downloads";statusTab="All";Refresh();}
    Job[] Order(IEnumerable<Job> list){
        if(sort=="Name")list=list.OrderBy(j=>j.Name);
        if(sort=="Size")list=list.OrderByDescending(j=>j.Total);
        if(sort=="Priority")list=list.OrderByDescending(j=>j.Priority);
        if(sort=="Newest")list=list.OrderByDescending(j=>j.AddedUtc);
        if(sort=="Oldest")list=list.OrderBy(j=>j.AddedUtc);
        if(sort=="Status")list=list.OrderBy(j=>j.State);
        if(sort=="Progress")list=list.OrderByDescending(j=>j.State=="Completed"?1:j.Total<=0?0:(double)j.Done/j.Total);
        if(sort=="Speed")list=list.OrderByDescending(j=>j.Speed);
        if(sort=="Time left")list=list.OrderBy(EtaSeconds);
        return list.ToArray();
    }
    void More(string key){
        if(key.StartsWith("Review clipboard",StringComparison.Ordinal)){ReviewClipboard();return;}
        switch(key){
            case "Statistics":Stats();break;
            case "Archived transfers":ArchiveWindow();break;
            case "Archive completed":engine.Archive(shown);break;
            case "Import links":ImportList();break;
            case "Export visible links":ExportList();break;
            case "Pause visible":engine.SetState(shown.Where(j=>j.Busy||j.State=="Queued"),"Paused");break;
            case "Resume visible":engine.SetState(shown.Where(j=>j.State=="Paused"),"Queued");break;
            case "Retry visible errors":engine.SetState(shown.Where(j=>j.State=="Failed"),"Queued");break;
            case "Remove completed history":
                var done=shown.Where(j=>j.State=="Completed"&&!j.Busy).ToArray();
                if(done.Length>0 && MessageBox.Show(this,"Remove "+done.Length+" completed entries from this view? Files stay on disk.","Relay",MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                    engine.Update(()=>{foreach(var j in done){engine.Data.Items.Remove(j);previous.Remove(j);doneBefore.Remove(j);}});
                break;
            case "Category folders":Categories();break;
            case "Browser integration":BrowserOptions();break;
            case "Preferences":Options();break;
        } Refresh();
    }
    void SwitchTheme(){
        engine.Update(()=>{engine.Data.FollowSystem=false;engine.Data.Dark=!dark;});
        Compose();
    }
}
}
