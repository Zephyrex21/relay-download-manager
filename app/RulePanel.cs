using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

namespace Relay {
public partial class Desktop {
    void ManageRules(){
        var w=Popup("Download rules",650);
        var p=Stack();
        var rules=engine.Data.DownloadRules;
        var list=Stack();
        p.Children.Add(list);
        Action render=null;
        render=()=>{
            list.Children.Clear();
            if(rules.Count==0)Info(list,"No rules yet. Try sending ZIP files from one site to a different queue.");
            foreach(var r in rules){
                var row=GridOf(0,104,84,50);
                var body=Stack();
                var label=T((rules.IndexOf(r)+1)+"   "+r.Name+(r.Enabled?"":"   ·   Off"),14,ink,true);
                label.TextWrapping=TextWrapping.Wrap;body.Children.Add(label);
                var conditions=new[]{r.Domain,r.Extensions,r.MinMB>0?"≥ "+r.MinMB+" MiB":"",r.MaxMB>0?"≤ "+r.MaxMB+" MiB":""};
                var actions=new[]{r.Queue,r.Folder,r.LimitKB>0?r.LimitKB+" KB/s":""};
                Info(body,String.Join("  ·  ",conditions.Where(x=>x!=""))+"  →  "+String.Join("  ·  ",actions.Where(x=>x!="")));
                Put(row,body);
                var top=Btn("First",null,()=>{engine.Update(()=>{rules.Remove(r);rules.Insert(0,r);});render();});
                top.IsEnabled=rules.IndexOf(r)>0;top.Margin=M(6);Put(row,top,1);
                var edit=Btn("Edit",null,()=>{RuleEditor(w,r);render();});edit.Margin=M(4);Put(row,edit,2);
                Put(row,Tool("trash","Remove rule",()=>{
                    if(MessageBox.Show(w,"Remove "+r.Name+"? Existing jobs keep their settings.","Remove rule",MessageBoxButton.YesNo)==MessageBoxResult.Yes){
                        engine.Update(()=>rules.Remove(r));render();
                    }
                }),3);
                list.Children.Add(Inset(row));
            }
        };
        render();
        var bar=Stack(true);bar.HorizontalAlignment=HorizontalAlignment.Right;
        var add=Btn("New rule","plus",()=>{RuleEditor(w,null);render();});
        add.Margin=M(0,0,10);bar.Children.Add(add);
        bar.Children.Add(Btn("Done","check",w.Close,true));
        Present(w,p,bar,"tag","The first match wins in New download. Choose First to give a rule priority. Changes save immediately.");
    }

    void RuleEditor(Window owner,DownloadRule current){
        var w=Popup(current==null?"New download rule":"Edit download rule",610);w.Owner=owner;
        var p=Stack();var r=current??new DownloadRule();
        var title=Input(r.Name);var enabled=Option("Enabled",r.Enabled);
        var line1=GridOf(0,112);Put(line1,title);enabled.Margin=M(12,0);Put(line1,enabled,1);
        Field(p,"Rule name",line1);
        var host=Input(r.Domain);var ext=Input(r.Extensions);
        var min=Input(r.MinMB.ToString());var max=Input(r.MaxMB.ToString());
        var conditions=Stack();conditions.Children.Add(SectionLabel("Match all conditions"));
        Fields(conditions,Captioned("Domain and subdomains",host),Captioned("Extensions  ·  zip pdf mp4",ext));
        Fields(conditions,Captioned("Minimum size (MiB)",min),Captioned("Maximum size (MiB)",max));
        Info(conditions,"Leave a field empty or set a size to 0 for no restriction.");
        p.Children.Add(Inset(conditions));
        var actions=Stack();actions.Children.Add(SectionLabel("Apply to matching files"));
        var queue=Pick(new[]{"Use selected queue"}.Concat(Groups()),r.Queue);
        queue.SelectedIndex=r.Queue==""?0:Array.IndexOf(Groups().ToArray(),r.Queue)+1;
        var limit=Input(r.LimitKB.ToString());
        Fields(actions,Captioned("Queue",queue),Captioned("File limit (KB/s)  ·  0 for none",limit));
        var path=Input(r.Folder);var dest=GridOf(0,10,115);Put(dest,path);
        Put(dest,Btn("Browse","folder",()=>{
            using(var d=new Forms.FolderBrowserDialog{SelectedPath=path.Text})
                if(d.ShowDialog()==Forms.DialogResult.OK)path.Text=d.SelectedPath;
        }),2);
        Field(actions,"Folder override  ·  optional",dest);p.Children.Add(Inset(actions));
        var error=T("",13,"#CB425D");error.TextWrapping=TextWrapping.Wrap;p.Children.Add(error);
        var bar=Stack(true);bar.HorizontalAlignment=HorizontalAlignment.Right;
        var cancel=Btn("Cancel",null,w.Close);cancel.Margin=M(0,0,10);bar.Children.Add(cancel);
        Func<TextBox,int> number=b=>String.IsNullOrWhiteSpace(b.Text)?0:Number(b,0,int.MaxValue);
        bar.Children.Add(Btn("Save rule","check",()=>{
            try{
                var rule=new DownloadRule{Name=title.Text.Trim(),Domain=host.Text.Trim().TrimEnd('.'),Extensions=ext.Text.Trim(),
                    MinMB=number(min),MaxMB=number(max),LimitKB=number(limit),Enabled=enabled.IsChecked==true,
                    Queue=queue.SelectedIndex==0?"":(string)queue.SelectedItem,Folder=path.Text.Trim()};
                var rules=engine.Data.DownloadRules;
                rule.Validate(engine.Data);
                if(rules.Any(x=>x!=current && x.Name.Equals(rule.Name,StringComparison.OrdinalIgnoreCase)))throw new ArgumentException("Choose a unique rule name.");
                engine.Update(()=>{if(current==null)rules.Add(rule);else rules[rules.IndexOf(current)]=rule;});
                w.Close();
            }catch(Exception ex){error.Text=ex.Message;}
        },true));
        Present(w,p,bar,"tag","Review the destination before adding files. Existing transfers stay unchanged.");
    }

    RoutePreview[] ReviewRules(Window owner,Uri[] links,string folder,string name,string group,bool skip,string action){
        var w=Popup("Review download rules",690);w.Owner=owner;
        var p=Stack();var list=Stack();
        var counts=T("",14,blue,true);counts.Margin=M(0,12);counts.TextWrapping=TextWrapping.Wrap;p.Children.Add(counts);
        var hint=T("",13,muted);hint.TextWrapping=TextWrapping.Wrap;hint.Margin=M(0,7);p.Children.Add(hint);
        var sizes=new Dictionary<string,long>();
        RoutePreview[] plans=null,result=null;
        var bar=Stack(true);bar.HorizontalAlignment=HorizontalAlignment.Right;
        var back=Btn("Back",null,w.Close);back.Margin=M(0,0,10);
        var apply=Btn(action,"check",()=>{result=plans;w.Close();},true);
        bool closed=false;w.Closed+=(s,e)=>closed=true;
        Button check=null;
        Action render=()=>{
            plans=engine.PreviewRules(links,folder,name,group,skip,sizes);
            list.Children.Clear();
            int skipped=plans.Count(x=>x.Duplicate),unknown=plans.Count(x=>x.NeedsSize);
            counts.Text=(plans.Length-skipped)+" to add    ·    "+plans.Count(x=>x.Winner!=null)+" matched    ·    "+
                plans.Count(x=>x.Conflict)+" conflicts    ·    "+skipped+" duplicates skipped";
            hint.Text=unknown>0?unknown+" unknown sizes. Size rules are skipped for those files. Check sizes to contact their servers.":
                "The first matching rule wins. Use Undo download rule on a pending file to restore its original settings.";
            check.Visibility=unknown>0?Visibility.Visible:Visibility.Collapsed;
            apply.IsEnabled=skipped<plans.Length;
            foreach(var plan in plans){
                var item=Stack();
                var title=T(plan.Name+"   ·   "+Engine.Parse(plan.Url).Host+(plan.Size>=0?"   ·   "+Size(plan.Size):""),14,ink,true);
                title.TextWrapping=TextWrapping.Wrap;item.Children.Add(title);
                if(plan.Duplicate)Info(item,"Already listed  ·  skipped");
                else{
                    var match=T((plan.Winner==null?"Default settings":plan.Conflict?"First wins  ·  "+plan.Matches:plan.Matches)+
                        (plan.NeedsSize?"  ·  Size unknown":""),13,blue,true);
                    match.Margin=M(0,5);match.TextWrapping=TextWrapping.Wrap;item.Children.Add(match);
                    Info(item,plan.Folder+"    ·    "+plan.Group+"    ·    "+(plan.LimitKB==0?"No file limit":plan.LimitKB+" KB/s"));
                }
                list.Children.Add(Inset(item));
            }
        };
        check=Btn("Check sizes","link",async()=>{
            check.IsEnabled=apply.IsEnabled=false;
            try{
                var urls=plans.Where(x=>x.NeedsSize).Select(x=>x.Url).Distinct().ToArray();
                int checkedCount=0;
                foreach(var url in urls){
                    if(closed)return;
                    hint.Text="Checking file "+(++checkedCount)+" of "+urls.Length+"…";
                    try{sizes[url]=(await Task.Run(()=>engine.Inspect(url))).Item1;}
                    catch(Exception){sizes[url]=-1;}
                }
                if(!closed){
                    render();
                    if(plans.Any(x=>x.NeedsSize))hint.Text="Some servers did not report a size. Size rules will be skipped for files marked Size unknown. You can retry or go back.";
                }
            }catch(Exception ex){hint.Text=ex.Message;}
            finally{check.IsEnabled=true;}
        });
        check.Margin=M(0,0,10);bar.Children.Add(check);bar.Children.Add(back);bar.Children.Add(apply);
        p.Children.Add(list);render();
        Present(w,p,bar,"batch","Review the folder, queue and speed for each link before adding the batch.");
        return result;
    }
}
}
