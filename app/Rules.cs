using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Xml.Serialization;

namespace Relay {
public class DownloadRule {
    public string Name="", Domain="", Extensions="", Folder="", Queue="";
    public int MinMB, MaxMB, LimitKB;
    public bool Enabled=true;

    public void Validate(Library data) {
        if(String.IsNullOrWhiteSpace(Name) || Name.Length>50)throw new ArgumentException("Give the rule a name of up to 50 characters.");
        if(Domain!="" && Uri.CheckHostName(Domain)==UriHostNameType.Unknown)
            throw new ArgumentException("Use a domain such as example.org without a scheme, path or wildcard.");
        if(Extensions!="" && !Regex.IsMatch(Extensions,@"^\.?[a-zA-Z0-9_+-]+([\s,;]+\.?[a-zA-Z0-9_+-]+)*$"))
            throw new ArgumentException("Separate extensions with spaces, for example zip 7z rar.");
        if(MinMB<0 || MaxMB<0 || (MaxMB!=0 && MaxMB<MinMB))throw new ArgumentException("Check the minimum and maximum sizes.");
        if(Domain=="" && Extensions=="" && MinMB==0 && MaxMB==0)throw new ArgumentException("Choose at least one condition.");
        if(Folder!="" && !Regex.IsMatch(Folder,@"^[A-Za-z]:[\\/]"))throw new ArgumentException("Choose a full local folder path.");
        if(Folder!="")Path.GetFullPath(Folder);
        if(Queue!="" && !data.Queues.Any(q=>q.Name==Queue))throw new ArgumentException("Select an existing queue for "+Name+".");
        if(LimitKB<0 || LimitKB>1000000)throw new ArgumentException("Use a speed of 0 to 1000000 KB/s.");
        if(Folder=="" && Queue=="" && LimitKB==0)throw new ArgumentException("Set a destination, queue or speed limit.");
    }
    internal bool Matches(Uri url,string name,long size,out bool needsSize) {
        needsSize=false;
        if(!Enabled)return false;
        if(Domain!=""){
            var host=url.Host.TrimEnd('.');
            string domain=Domain.TrimEnd('.');
            if(!host.Equals(domain,StringComparison.OrdinalIgnoreCase) &&
               !(url.HostNameType==UriHostNameType.Dns && host.EndsWith("."+domain,StringComparison.OrdinalIgnoreCase)))return false;
        }
        if(Extensions!="" && !new CategoryRule{Extensions=Extensions}.Matches(name))return false;
        if(MinMB==0 && MaxMB==0)return true;
        needsSize=size<0;
        return !needsSize && size>=MinMB*1048576L && (MaxMB==0 || size<=MaxMB*1048576L);
    }
}

public class RoutePreview {
    public string Url, Name, Folder, Group, Matches;
    public bool NeedsSize, Duplicate, Conflict;
    public int LimitKB;
    public long Size;
    internal DownloadRule Winner;
}
public partial class Job {
    public string AppliedRule, OriginalFolder, OriginalQueue, OriginalName;
    [XmlIgnore] public bool CanUndoRule {
        get {return AppliedRule!=null && !Busy && Done==0 && Parts==0 && PendingUrl==null &&
                    (State=="Paused" || State=="Scheduled" || State=="Queued") && !Directory.Exists(Temp);}
    }
}
public partial class Engine {
    HashSet<string> KnownDownloadLinks(){
        return new HashSet<string>(Data.Items.Concat(Data.History).Where(HasDownloadCopy).Select(j=>Parse(j.Url).AbsoluteUri));
    }
    public RoutePreview[] PreviewRules(Uri[] links,string folder,string filename,string group,bool skip,IDictionary<string,long> sizes){
        if(links.Length<1 || links.Length>500)throw new ArgumentException("Review 1 to 500 links at once.");
        lock(gate){
            var seen=skip?KnownDownloadLinks():null;
            var plans=new List<RoutePreview>();
            foreach(var link in links) {
                var u=Parse(link.AbsoluteUri);
                string name=links.Length==1 && !String.IsNullOrWhiteSpace(filename)?Clean(filename):Suggest(u);
                long size;
                if(sizes==null || !sizes.TryGetValue(u.AbsoluteUri,out size))size=-1;
                var plan=new RoutePreview{Url=u.AbsoluteUri,Name=name,Folder=Path.GetFullPath(Destination(name,folder)),
                    Group=Rule(group).Name,Size=size,Duplicate=skip && !seen.Add(u.AbsoluteUri)};
                plans.Add(plan);
                if(plan.Duplicate)continue;
                var names=new List<string>();
                foreach(var rule in Data.DownloadRules){
                    bool missing;
                    if(!rule.Matches(u,name,size,out missing)){plan.NeedsSize|=missing;continue;}
                    names.Add(rule.Name);
                    if(plan.Winner!=null)continue;
                    rule.Validate(Data);
                    plan.Winner=rule;
                    if(rule.Folder!="")plan.Folder=Path.GetFullPath(rule.Folder);
                    if(rule.Queue!="")plan.Group=rule.Queue;
                    plan.LimitKB=rule.LimitKB;
                }
                plan.Conflict=names.Count>1;
                plan.Matches=String.Join(" · ",names);
            }
            return plans.ToArray();
        }
    }

    // Called under the same lock as insertion. Disk access only happens on commit.
    void ApplyRoute(Job j,string requested,string fallback,RoutePreview plan) {
        if(plan==null || plan.Winner==null)return;
        if(plan.Url!=j.Url || plan.Name!=requested || !Data.DownloadRules.Contains(plan.Winner))
            throw new InvalidOperationException("The batch changed. Review the links again.");
        var rule=plan.Winner;
        rule.Validate(Data);
        j.AppliedRule=rule.Name;
        j.OriginalFolder=fallback;j.OriginalQueue=j.Group;j.OriginalName=requested;
        if(rule.Folder!="")j.Folder=Path.GetFullPath(rule.Folder);
        if(rule.Queue!="")j.Group=rule.Queue;
        j.LimitKB=rule.LimitKB;
    }
    public void UndoRule(Job j) {
        lock(gate){
            if(!Data.Items.Contains(j) || !j.CanUndoRule)throw new InvalidOperationException("Only pending downloads without saved parts can be restored.");
            if(!Data.Queues.Any(q=>q.Name==j.OriginalQueue))throw new InvalidOperationException("Restore the original queue first.");
            if(!Path.IsPathRooted(j.OriginalFolder) || !ValidStoredName(j.OriginalName))throw new InvalidDataException("Original destination unavailable.");
            var folder=j.Folder;var group=j.Group;var name=j.Name;var limit=j.LimitKB;var rule=j.AppliedRule;
            Directory.CreateDirectory(j.OriginalFolder);
            try {
                j.Folder=j.OriginalFolder;j.Group=j.OriginalQueue;
                j.Name=Unique(j,j.OriginalName);j.LimitKB=0;j.AppliedRule=null;
                Save();
            } catch {
                j.Folder=folder;j.Group=group;j.Name=name;j.LimitKB=limit;j.AppliedRule=rule;
                throw;
            }
        }
    }
}
}
