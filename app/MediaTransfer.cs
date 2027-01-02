using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace Relay {
internal sealed class MediaPlan {
    internal const long MaxSegment=32L*1024*1024, MaxTotal=1024L*1024*1024;
    internal const int MaxManifest=512*1024;
    internal readonly List<Uri> Parts=new List<Uri>();
    internal int AudioStart=-1;
    internal bool Hls;

    internal static bool IsSource(Uri url){
        return url!=null && (url.Scheme=="https" || url.Scheme=="http" && url.IsLoopback) &&
            url.UserInfo=="" && url.Query=="" && url.Fragment=="" &&
            (url.AbsolutePath.EndsWith(".m3u8",StringComparison.OrdinalIgnoreCase) ||
             url.AbsolutePath.EndsWith(".mpd",StringComparison.OrdinalIgnoreCase));
    }
    internal static string Output(string requestId){
        if(requestId==null)return null;
        var match=Regex.Match(requestId,@"\Acapture:stream:(source|mp4|mkv|m4a):[0-9a-fA-F-]{36}\z");
        return match.Success?match.Groups[1].Value:null;
    }
    internal static string Extension(Uri url,string output){
        return output=="source"?(url.AbsolutePath.EndsWith(".m3u8",StringComparison.OrdinalIgnoreCase)?".ts":".mp4"):"."+output;
    }
    void Add(Uri origin,string reference){
        if(Parts.Count>=Job.MaxPieces)throw new InvalidDataException("Too many media segments.");
        Parts.Add(Segment(origin,reference));
    }
    static Uri Segment(Uri origin,string reference){
        Uri url;
        if(String.IsNullOrWhiteSpace(reference) || reference.Length>4096 ||
           reference.Any(c=>Char.IsControl(c) || c=='\\') || !Uri.TryCreate(origin,reference,out url) ||
           !String.Equals(origin.Scheme,url.Scheme,StringComparison.OrdinalIgnoreCase) ||
           !String.Equals(origin.IdnHost,url.IdnHost,StringComparison.OrdinalIgnoreCase) || origin.Port!=url.Port ||
           url.UserInfo!="" || url.Query!="" || url.Fragment!="")
            throw new InvalidDataException("The stream must use bounded, unsigned, same-origin segment links.");
        return url;
    }
    internal static MediaPlan Read(Uri origin,byte[] data){
        if(!IsSource(origin))throw new InvalidDataException("Choose an authorized HTTPS VOD manifest without link parameters.");
        var plan=new MediaPlan{Hls=origin.AbsolutePath.EndsWith(".m3u8",StringComparison.OrdinalIgnoreCase)};
        if(plan.Hls)plan.ReadHls(origin,new UTF8Encoding(false,true).GetString(data));
        else plan.ReadDash(origin,data);
        return plan;
    }
    void ReadHls(Uri origin,string text){
        var lines=text.TrimStart('\uFEFF').Split('\n').Select(s=>s.Trim()).Where(s=>s.Length>0).ToArray();
        if(lines.Length<4 || lines[0]!="#EXTM3U" || lines[lines.Length-1]!="#EXT-X-ENDLIST")
            throw new InvalidDataException("HLS requires a complete on-demand media playlist.");
        bool expecting=false;
        double duration=0;
        foreach(var line in lines.Skip(1)){
            if(line.StartsWith("#EXTINF:",StringComparison.Ordinal)){
                double seconds;
                if(expecting || !Double.TryParse(line.Substring(8).Split(',')[0],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out seconds)
                    || seconds<=0 || (duration+=seconds)>21600)
                    throw new InvalidDataException("Invalid or oversized HLS timeline.");
                expecting=true;
            }else if(line[0]!='#'){
                if(!expecting)throw new InvalidDataException("HLS master and implicit segment playlists are unsupported.");
                var index=Parts.Count;
                Add(origin,line);
                var segmentPath=Parts[index].AbsolutePath;
                var extension=Path.GetExtension(segmentPath);
                // Some same-origin CDNs expose segments by ID. The staged
                // bytes still must pass the MPEG-TS packet validator.
                if(segmentPath.EndsWith("/",StringComparison.Ordinal) ||
                   extension!="" && !extension.Equals(".ts",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("This build supports HLS MPEG-TS segments.");
                expecting=false;
            }else if(line.StartsWith("#EXT",StringComparison.Ordinal) &&
                     !Regex.IsMatch(line,@"\A#EXT-X-(?:(?:VERSION|TARGETDURATION|MEDIA-SEQUENCE):[0-9]{1,9}|PLAYLIST-TYPE:VOD|ENDLIST|INDEPENDENT-SEGMENTS|KEY:METHOD=NONE)\z"))
                throw new InvalidDataException("Encrypted, live, master, or advanced HLS playlists are unsupported.");
        }
        if(expecting || Parts.Count==0)throw new InvalidDataException("The HLS playlist is missing segments.");
    }
    static IEnumerable<XmlElement> Children(XmlElement parent,string name){
        return parent.ChildNodes.OfType<XmlElement>().Where(node=>node.LocalName==name && node.NamespaceURI==parent.NamespaceURI);
    }
    static XmlElement Single(XmlElement parent,string name){
        var elements=Children(parent,name).Take(2).ToArray();
        if(elements.Length!=1)throw new InvalidDataException("DASH requires one "+name+" per supported stream element.");
        return elements[0];
    }
    void ReadDash(Uri origin,byte[] data){
        var xml=new XmlDocument{XmlResolver=null};
        var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=MaxManifest};
        using(var input=new MemoryStream(data,false)){
            using(var reader=XmlReader.Create(input,settings))
                while(reader.Read())if(reader.Depth>24)throw new InvalidDataException("DASH manifest is too deeply nested.");
            input.Position=0;
            using(var reader=XmlReader.Create(input,settings))xml.Load(reader);
        }
        var mpd=xml.DocumentElement;
        if(mpd==null || mpd.LocalName!="MPD" || mpd.NamespaceURI!="urn:mpeg:dash:schema:mpd:2011" ||
           mpd.GetAttribute("type")!="static" || xml.SelectSingleNode(
              "//*[local-name()='ContentProtection' or local-name()='SegmentTemplate' or local-name()='SegmentBase' or local-name()='BaseURL' or local-name()='Location' or local-name()='PatchLocation'] | //@*[local-name()='href' or local-name()='range' or local-name()='mediaRange' or local-name()='indexRange']")!=null)
            throw new InvalidDataException("DASH requires a static, unencrypted, same-origin MPD with explicit SegmentList entries.");
        var period=Single(mpd,"Period");
        var tracks=new SortedDictionary<string,XmlElement>(StringComparer.Ordinal);
        foreach(var set in Children(period,"AdaptationSet")){
            var variants=Children(set,"Representation").Take(9).ToArray();
            if(variants.Length==0 || variants.Length>8)
                throw new InvalidDataException("DASH supports up to eight variants per track.");
            string mime=Mime(set,variants[0]);
            if((mime!="audio/mp4" && mime!="video/mp4") || tracks.ContainsKey(mime))
                throw new InvalidDataException("DASH supports one fragmented MP4 video track and one AAC/MP4 audio track.");
            if(variants.Length==1){
                // Preserve the existing inheritance and checkpoint ordering.
                var listOwner=Children(variants[0],"SegmentList").Any()?variants[0]:set;
                tracks.Add(mime,Single(listOwner,"SegmentList"));
                continue;
            }
            if(Children(set,"SegmentList").Any())
                throw new InvalidDataException("DASH variants require their own explicit segment lists.");
            XmlElement selected=null;
            int highest=0;
            foreach(var variant in variants){
                int bandwidth;
                if(Mime(set,variant)!=mime || !Int32.TryParse(variant.GetAttribute("bandwidth"),NumberStyles.None,CultureInfo.InvariantCulture,out bandwidth) || bandwidth<=0)
                    throw new InvalidDataException("DASH variants require matching track types and valid bandwidths.");
                var list=Single(variant,"SegmentList");
                Segment(origin,Single(list,"Initialization").GetAttribute("sourceURL"));
                var segments=Children(list,"SegmentURL").Take(Job.MaxPieces).ToArray();
                if(segments.Length==0 || segments.Length>=Job.MaxPieces)
                    throw new InvalidDataException("DASH variant segment count is out of bounds.");
                foreach(var part in segments)Segment(origin,part.GetAttribute("media"));
                if(bandwidth>highest){highest=bandwidth;selected=list;}
            }
            tracks.Add(mime,selected);
        }
        if(tracks.Count==0)throw new InvalidDataException("DASH has no supported representation.");
        // Concatenate video first. A separate audio track is mapped explicitly by the local muxer.
        foreach(var track in tracks.Reverse()){
            if(track.Key=="audio/mp4" && Parts.Count>0)AudioStart=Parts.Count;
            Add(origin,Single(track.Value,"Initialization").GetAttribute("sourceURL"));
            var pieces=Children(track.Value,"SegmentURL").ToArray();
            if(pieces.Length==0)throw new InvalidDataException("DASH has no media segments.");
            foreach(var piece in pieces)Add(origin,piece.GetAttribute("media"));
        }
    }
    static string Mime(XmlElement set,XmlElement representation){
        var mime=representation.GetAttribute("mimeType");
        return mime==""?set.GetAttribute("mimeType"):mime;
    }
    internal bool Init(int index){return !Hls && (index==0 || index==AudioStart);}
    internal static void VerifyPart(string path,bool ts,bool init){
        using(var input=File.OpenRead(path)){
            if(ts){
                if(input.Length<188 || input.Length%188!=0)throw new InvalidDataException("Invalid MPEG-TS segment length.");
                byte[] packet=new byte[188];
                while(input.Position<input.Length){
                    int count=0,n;
                    while(count<packet.Length && (n=input.Read(packet,count,packet.Length-count))>0)count+=n;
                    if(count!=packet.Length || packet[0]!=0x47 || (packet[3]&0xc0)!=0)
                        throw new InvalidDataException("Invalid or scrambled MPEG-TS segment.");
                }
            }else{
                bool first=false,second=false;
                var head=new byte[8];
                while(input.Position<input.Length){
                    if(input.Read(head,0,8)!=8)throw new InvalidDataException("Truncated MP4 box.");
                    long size=0;
                    for(int i=0;i<4;i++)size=size*256+head[i];
                    string box=Encoding.ASCII.GetString(head,4,4);
                    if(size<8 || size-8>input.Length-input.Position)
                        throw new InvalidDataException("Unsupported or truncated MP4 box.");
                    first|=box==(init?"ftyp":"moof");second|=box==(init?"moov":"mdat");
                    if(box=="pssh")throw new InvalidDataException("Protected MP4 is unsupported.");
                    if(box=="moov" || box=="moof"){
                        if(size>MaxManifest)throw new InvalidDataException("Oversized MP4 metadata.");
                        byte[] metadata=new byte[(int)size-8];
                        if(input.Read(metadata,0,metadata.Length)!=metadata.Length ||
                           Regex.IsMatch(Encoding.ASCII.GetString(metadata),"pssh|senc|encv|enca|tenc"))
                            throw new InvalidDataException("Protected or invalid MP4 metadata.");
                    }else input.Position+=size-8;
                }
                if(!first || !second)throw new InvalidDataException("Expected a complete fragmented MP4 segment.");
            }
        }
    }
}

public partial class Engine {
    static string PartProof(Job job,int index){return job.Piece(index)+".verified";}
    static void RegularMediaFile(string path){
        if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("Unexpected link in media staging.");
    }
    string DownloadMedia(Job job){
        var origin=Parse(job.Url);
        var format=MediaPlan.Output(job.BrowserRequestId);
        if(!job.BrowserObserved || !MediaPlan.IsSource(origin) || job.PendingUrl!=null)throw new InvalidDataException("Use the original authorized media link.");
        byte[] manifest=null;
        job.Total=-1;
        Retry(job,()=>Fetch(job,-1,-1,null,response=>{
            if((int)response.StatusCode!=200 || IsPage(response))throw new InvalidDataException("Expected an authorized VOD manifest.");
            using(var source=response.GetResponseStream())
            using(var memory=new MemoryStream()){
                var buffer=new byte[8192];
                int n;
                while((n=source.Read(buffer,0,buffer.Length))>0){
                    job.Check();
                    if(memory.Length+n>MediaPlan.MaxManifest)throw new InvalidDataException("Manifest exceeds 512 KiB.");
                    memory.Write(buffer,0,n);
                }
                manifest=memory.ToArray();
            }
        }));
        var plan=MediaPlan.Read(origin,manifest);
        bool mux=format!="source" || plan.AudioStart>=0;
        string decoder=mux?OptionalFFmpeg():null;
        if(mux && !MediaProcessingAvailable)
            throw new InvalidDataException("This output requires the documented FFmpeg on x64 Windows. Choose original format for a single track.");
        string identity;
        using(var hash=System.Security.Cryptography.SHA256.Create())identity=Convert.ToBase64String(hash.ComputeHash(manifest));
        if(job.Validator!=null && job.Validator!=identity)
            throw new InvalidDataException("The VOD manifest changed. Keep the original checkpoint or start a new media download.");
        Directory.CreateDirectory(job.Temp);
        var staging=Path.Combine(job.Temp,"assembled.tmp");
        var first=Path.Combine(job.Temp,"media-main.tmp");
        var audio=Path.Combine(job.Temp,"media-audio.tmp");
        foreach(var output in new[]{staging,first,audio}){RegularMediaFile(output);File.Delete(output);}
        job.Validator=identity;job.Parts=plan.Parts.Count;job.Done=job.Reused=0;
        Save(true);
        for(int index=0;index<plan.Parts.Count;index++)
            DownloadMediaPart(job,plan,index);
        job.Check();
        job.State="Processing";
        job.Record("Verified segments · assembling media");
        long total=job.Done;
        Reserve(job,mux?total*3+1048576:total);
        JoinMedia(job,mux?first:staging,0,plan.AudioStart<0?job.Parts:plan.AudioStart);
        if(plan.AudioStart>=0)JoinMedia(job,audio,plan.AudioStart,job.Parts);
        if(mux)ProcessMedia(job,decoder,first,plan.AudioStart>=0?audio:null,staging,plan.Hls,format,total*2+1048576);
        job.Done=job.Total=new FileInfo(staging).Length;
        if(job.Total<=0)throw new InvalidDataException("Media output is empty.");
        return staging;
    }
    void DownloadMediaPart(Job job,MediaPlan plan,int index){
        string path=job.Piece(index), proof=PartProof(job,index);
        RegularMediaFile(path);RegularMediaFile(proof);RegularMediaFile(proof+".tmp");
        long before=job.Done, savedLength=0;
        string expectedTag=null, expectedDigest=null, conditionalTag=null;
        if(File.Exists(proof)){
            if(new FileInfo(proof).Length>1024)throw new InvalidDataException("Invalid segment checkpoint.");
            var saved=File.ReadAllLines(proof);
            if(saved.Length!=2 || !StrongMediaTag(saved[0]) || !Regex.IsMatch(saved[1],@"\A[0-9a-fA-F]{64}\z"))
                throw new InvalidDataException("Invalid segment checkpoint.");
            expectedTag=saved[0];expectedDigest=saved[1];
            if(File.Exists(path)){
                savedLength=new FileInfo(path).Length;
                if(TakeMediaBytes(before,savedLength) && Tools.Digest(path)==expectedDigest)
                    conditionalTag=expectedTag;
            }
        }
        bool requireBody=false;
        Action<HttpWebResponse> receive=response=>{
            var etag=response.Headers["ETag"];
            if((int)response.StatusCode==304 && conditionalTag!=null){
                if(etag!=conditionalTag){requireBody=true;return;}
                job.Written[index]=savedLength;
                job.Done=before+savedLength;job.Reused+=savedLength;
                return;
            }
            if((int)response.StatusCode!=200 || IsPage(response) || !TakeMediaBytes(before,response.ContentLength))
                throw new InvalidDataException("Expected a complete media segment within the 32 MiB segment and 1 GiB job limits.");
            if(expectedTag!=null && !String.Equals(expectedTag,etag,StringComparison.Ordinal))
                throw new InvalidDataException("A saved segment changed. Start a separate VOD job from a fresh authorized manifest.");

            // Preserve the old proof when rewriting damaged bytes. A crash here
            // must not drop the commitment to the original representation.
            Reserve(job,response.ContentLength);
            File.Delete(path);File.Delete(proof+".tmp");conditionalTag=null;
            job.Done=before;job.Written[index]=0;
            bool complete=false;
            try{
                using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){
                    Copy(job,response.GetResponseStream(),output,response.ContentLength,true,index);
                    output.Flush(true);
                }
                MediaPlan.VerifyPart(path,plan.Hls,plan.Init(index));
                if(expectedDigest!=null){
                    if(Tools.Digest(path)!=expectedDigest)
                        throw new InvalidDataException("A saved segment no longer matches its checksum.");
                }else if(StrongMediaTag(etag)){
                    byte[] bytes=Encoding.UTF8.GetBytes(etag+"\n"+Tools.Digest(path)+"\n");
                    using(var record=new FileStream(proof+".tmp",FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        record.Write(bytes,0,bytes.Length);record.Flush(true);
                    }
                    File.Move(proof+".tmp",proof);
                }
                complete=true;
            }finally{
                if(!complete){File.Delete(path);File.Delete(proof+".tmp");job.Done=before;job.Written[index]=0;}
            }
        };
        Retry(job,()=>{
            requireBody=false;
            Fetch(job,-1,-1,null,receive,plan.Parts[index],conditionalTag);
            if(requireBody){
                conditionalTag=null;
                Fetch(job,-1,-1,null,receive,plan.Parts[index]);
            }
        });
    }
    static bool StrongMediaTag(string tag){
        return tag!=null && tag.Length<=512 && tag.StartsWith("\"",StringComparison.Ordinal) &&
            tag.EndsWith("\"",StringComparison.Ordinal) && !tag.Any(Char.IsControl);
    }
    static bool TakeMediaBytes(long previous,long length){
        return length>0 && length<=MediaPlan.MaxSegment && length<=MediaPlan.MaxTotal-previous;
    }
    void JoinMedia(Job job,string output,int start,int end){
        using(var target=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            for(int index=start;index<end;index++){
                using(var part=File.OpenRead(job.Piece(index)))Copy(job,part,target,job.Written[index],false);
            }
            target.Flush(true);
        }
    }
    public static bool MediaProcessingAvailable {
        get {return Environment.Is64BitOperatingSystem && Release.Architecture!="arm64" && File.Exists(OptionalFFmpeg());}
    }
    static string OptionalFFmpeg(){
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Release.Profile,"Tools","ffmpeg-9.1","ffmpeg.exe");
    }
    static void VerifyFFmpeg(Stream file){
        const string pinned="ED8F66CB877087A96F5BBB40A2944F0E764F2AD8870D5CB647360D912E62BC07";
        using(var sha=System.Security.Cryptography.SHA256.Create())
            if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=pinned)
                throw new InvalidDataException("Optional FFmpeg checksum mismatch. Restore the documented build and retry.");
    }
    static void ProcessMedia(Job job,string decoder,string first,string audio,string output,bool hls,string format,long limit){
        string demux=hls?"-f mpegts":"-f mov -enable_drefs 0 -use_absolute_path 0";
        string mux=format=="mkv"?"matroska":"mp4";
        string second=audio==null?"":" -protocol_whitelist file -f mov -enable_drefs 0 -use_absolute_path 0 -i \""+audio+"\"";
        string maps=format=="m4a"?(audio==null?"-map 0:a:0":"-map 1:a:0")+" -c:a aac -threads 1":
            (audio==null?"-map 0:v:0? -map 0:a:0?":"-map 0:v:0 -map 1:a:0")+" -c copy";
        string args="-nostdin -n -v error -xerror -threads 1 -protocol_whitelist file "+demux+" -i \""+first+"\""+second+
            " "+maps+" -map_metadata -1 -map_chapters -1 -fs "+limit.ToString(CultureInfo.InvariantCulture)+" -f "+mux+" \""+output+"\"";
        RegularMediaFile(decoder);
        using(var locked=File.Open(decoder,FileMode.Open,FileAccess.Read,FileShare.Read)){
            VerifyFFmpeg(locked);
            job.Check();
            var start=new ProcessStartInfo(decoder,args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Environment.SystemDirectory};
            start.EnvironmentVariables.Remove("FFREPORT");
            start.EnvironmentVariables["PATH"]=Environment.SystemDirectory;
            using(var child=Process.Start(start)){
                var timer=Stopwatch.StartNew();
                try{
                    while(!child.WaitForExit(100)){
                        job.Check();
                        if(timer.Elapsed.TotalMinutes>10)throw new IOException("Media processing timed out.");
                    }
                    job.Check();
                    var info=new FileInfo(output);
                    if(child.ExitCode!=0 || !info.Exists || info.Length<32 || info.Length>=limit-4096)
                        throw new InvalidDataException("FFmpeg could not safely process these codecs or output format.");
                    using(var bytes=File.OpenRead(output)){
                        var head=new byte[8];
                        if(bytes.Read(head,0,8)!=8 || (mux=="mp4"?Encoding.ASCII.GetString(head,4,4)!="ftyp":
                           head[0]!=0x1a || head[1]!=0x45 || head[2]!=0xdf || head[3]!=0xa3))
                            throw new InvalidDataException("FFmpeg returned an unexpected media container.");
                    }
                }finally{if(!child.HasExited){child.Kill();child.WaitForExit();}}
            }
        }
    }
}
}
