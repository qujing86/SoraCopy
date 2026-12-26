using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Text.RegularExpressions;

static class Cards {
    public static string Folder(Kind type,bool split=false){
        if(type==Kind.RawPhoto)return Path.Combine("Picture","RAW");
        if(type==Kind.Jpeg)return Path.Combine("Picture","JPG");
        bool raw=type==Kind.Mxf||type==Kind.Meta||type==Kind.Thumb||
                 type==Kind.RawVideo||type==Kind.RawSubtitle||type==Kind.RawSide||type==Kind.RawPreview;
        string folder=split?Path.Combine("video",raw?"RAW":"非RAW"):"video";
        switch(type){
            case Kind.Thumb:return Path.Combine(folder,"Thmbnl");
            case Kind.Meta:case Kind.MovieMeta:case Kind.RawSide:case Kind.VideoSide:
                return Path.Combine(folder,"XML");
            case Kind.RawPreview:case Kind.VideoPreview:return Path.Combine(folder,"配套文件");
            case Kind.Mxf:case Kind.Movie:case Kind.RawVideo:case Kind.Video:
            case Kind.Subtitle:case Kind.RawSubtitle:return folder;
            default:throw new ArgumentOutOfRangeException();
        }
    }
    public static bool InSet(string value,params string[] values)=>values.Contains(value,Plan.CI);
    public static bool IsRawStill(string ext)=>InSet(ext,".arw",".arq",".sr2",".srf",".cr3",".cr2",".crw",".nef",".nrw",".dng",".rw2",".raf",".3fr");
    public static bool IsRawMovie(string ext)=>InSet(ext,".crm",".nev",".r3d",".braw");
    public static bool IsMovieExt(string ext)=>InSet(ext,".mov",".mp4",".mxf",".m4v",".mts",".m2ts",".avi",".mpg");
    public static bool IsJpeg(string ext)=>InSet(ext,".jpg",".jpeg",".jpe");
    public static bool IsSide(string ext)=>InSet(ext,".xml",".cif",".cpf",".sif",".thm",".bim",".srt",".wav",".rmd",".nksc",".xmp",".cpi",".dat");
    static long U32(byte[] h,int i)=>(long)h[i]<<24|(long)h[i+1]<<16|(long)h[i+2]<<8|h[i+3];
    static bool Read(Stream s,long offset,byte[] h,int n){
        if(offset<0||offset>s.Length-n)return false;
        s.Position=offset;
        for(int k=0;k<n;){int r=s.Read(h,k,n-k);if(r==0)return false;k+=r;}
        return true;
    }
    // Only inspect sample descriptions inside the QuickTime/ISO container.
    static bool Boxes(Stream s,long start,long end,byte[] h,int depth,ref int budget,ref bool known){
        if(depth>7)return false;
        for(long off=start;off<=end-8&&--budget>=0;){
            if(!Read(s,off,h,8))break;
            long size=U32(h,0),header=8;
            string tag=Encoding.ASCII.GetString(h,4,4);
            if(size==1){
                if(!Read(s,off+8,h,8)||U32(h,0)>int.MaxValue)break;
                size=(U32(h,0)<<32)|U32(h,4);header=16;
            }else if(size==0)size=end-off;
            if(size<header||size>end-off)break;
            long inside=off+header,limit=off+size;
            if(tag=="stsd"&&limit-inside>=16&&Read(s,inside,h,8)){
                long count=U32(h,4);inside+=8;
                for(int i=0;i<Math.Min(256,count)&&inside<=limit-8&&Read(s,inside,h,8);i++){
                    long entry=U32(h,0);if(entry<8||entry>limit-inside)break;
                    string fourcc=Encoding.ASCII.GetString(h,4,4);
                    if(InSet(fourcc,"aprn","aprh","nraw","r3d ","crx ","crmv","braw")){known=true;return true;}
                    if(InSet(fourcc,"avc1","avc3","hvc1","hev1","apch","apcn","apco","apcs","ap4h","ap4x","mp4v","mjp2","jpeg","h264","h265","xavc","dvh1","av01","vp09"))known=true;
                    inside+=entry;
                }
            }else if(InSet(tag,"moov","trak","mdia","minf","stbl")&&Boxes(s,inside,limit,h,depth+1,ref budget,ref known))return true;
            off=limit;
        }
        return false;
    }
    public static bool RawContainer(string file,out bool known){
        int budget=4096;known=false;
        using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,16384,FileOptions.RandomAccess))
            return Boxes(f,0,f.Length,new byte[16],0,ref budget,ref known);
    }
    public static bool CanonMxf(string file){
        byte[] b=new byte[65536];
        using(var f=File.OpenRead(file)){
            int n=f.Read(b,0,b.Length);
            string s=Encoding.ASCII.GetString(b,0,n).Replace("\0","");
            return s.IndexOf("CANON",StringComparison.OrdinalIgnoreCase)>=0&&s.IndexOf("X-OCN",StringComparison.OrdinalIgnoreCase)<0;
        }
    }
    public static string ModelHint(string path){
        byte[] b=new byte[32768];
        using(var f=File.OpenRead(path)){
            int n=f.Read(b,0,b.Length);
            string clean=Encoding.ASCII.GetString(b,0,n).Replace("\0","");
            var match=Regex.Match(clean,@"(?i)\b(?:Canon\s+)?EOS\s*[- ]?(?:R6\s*(?:Mark\s*(?:III|II)|M(?:3|2))|R5\s*C|C(?:50|70))\b|\bNIKON\s+Z\s*(?:6(?:_?3|III)|8|9|R)\b|\bILME-FX5\b");
            return match.Success?Regex.Replace(match.Value,@"\s+"," "):null;
        }
    }
}

sealed partial class Plan {
    public readonly HashSet<string> Cameras=new HashSet<string>(CI);
    public string CameraLabel=>string.Join(" / ",Cameras.OrderBy(x=>x,CI));
    public bool SplitVideo {get; private set;}
    public string LayoutLabel=>VideoCount+MX+Movies==0?"":(SplitVideo?"  ·  video 分层":"  ·  video 平铺");
    public string Breakdown=>"RAW 照片 "+RawPhotos+"  ·  JPG "+Jpegs+"  ·  RAW 视频 "+(RawVideos+MX)+"  ·  非 RAW "+(Videos+Movies)+LayoutLabel;
    static bool Has(string[] parts,params string[] tags)=>parts.Any(x=>Cards.InSet(x,tags));
    internal static bool CanonLayout(string[] parts)=>Has(parts,"CONTENTS","CLIPS001","XF","XFAVC","XF-AVC","CANONMSC","CANON","CANON_DC","CANON_RAW","EOS_DIGITAL")||
        parts.Any(x=>Regex.IsMatch(x,@"^(?:CLIPS\d{3}|\d{3}(?:CANON|EOS\w*|_CANON|CRM\w*|XF\w*))$",RegexOptions.IgnoreCase));
    public static Plan Scan(string input,string output,bool xocn,bool mp,CancellationToken ct)=>Scan(input,output,xocn,mp,true,true,ct);
    public static Plan Scan(string input,string output,bool xocn,bool mp,bool photos,bool videos,CancellationToken ct,bool byCamera=false) {
        var plan=new Plan{Root=CorrectSource(input),Out=Clean(output)};
        if(!xocn&&!mp&&!photos&&!videos)throw new IOException("请至少选择一类素材。");
        if(!Directory.Exists(plan.Root))throw new DirectoryNotFoundException("输入目录不存在或无法读取。");
        if(In(plan.Root,plan.Out)||In(plan.Out,plan.Root))throw new IOException("输入与输出目录不能相同或相互包含。");
        CheckDir(plan.Root);CheckDir(plan.Out);
        var todo=new Stack<string>();todo.Push(plan.Root);
        var files=new List<string>();
        var cards=new HashSet<string>(CI);
        var sony=new HashSet<string>(CI);
        var sampled=new HashSet<string>(CI);
        var clips=new HashSet<string>(CI);
        var skipped=new List<string>();
        while(todo.Count>0){
            ct.ThrowIfCancellationRequested();
            string dir=todo.Pop();
            foreach(string file in Directory.EnumerateFileSystemEntries(dir)){
                ct.ThrowIfCancellationRequested();
                string name=Path.GetFileName(file);
                if(name.StartsWith("._")||Cards.InSet(name,"$RECYCLE.BIN","System Volume Information",".Spotlight-V100",".Trashes",".fseventsd",".DS_Store","desktop.ini","Thumbs.db"))continue;
                FileAttributes a=File.GetAttributes(file);
                if((a&FileAttributes.ReparsePoint)!=0){plan.Notices.Add("已跳过链接    "+file);continue;}
                if((a&FileAttributes.Directory)!=0) {
                    if(Eq(name,"Thmbnl"))cards.Add(dir);
                    todo.Push(file);continue;
                }
                if(Eq(name,"MEDIAPRO.xml"))cards.Add(dir);
                string ext=Path.GetExtension(name);
                if(Cards.IsRawStill(ext)||Cards.IsJpeg(ext)||Cards.IsRawMovie(ext)||Cards.IsMovieExt(ext)||Cards.IsSide(ext)||Cards.InSet(ext,".png",".bmp")){
                    files.Add(file);
                    if(Cards.IsMovieExt(ext)||Cards.IsRawMovie(ext))clips.Add(Path.Combine(dir,Path.GetFileNameWithoutExtension(file)));
                }else if(!name.StartsWith("."))skipped.Add(file);
            }
        }
        // Decide the layout before applying video checkboxes, so separate passes agree.
        bool hasRaw=false,hasNormal=false;
        var djiDirs=new HashSet<string>(files.Where(f=>Regex.IsMatch(Path.GetFileName(f),
            @"(?i)^DJI_(?:\d{4}|\d{14}_\d{4}(?:_\w+)?)\.(?:MOV|MP4|JPG|DNG)$")).Select(f=>Path.GetDirectoryName(f)),CI);
        foreach(string side in skipped.Where(f=>Eq(Path.GetExtension(f),".lrf"))){
            var folder=Path.GetDirectoryName(side);
            if(clips.Contains(Path.Combine(folder,Path.GetFileNameWithoutExtension(side))))djiDirs.Add(folder);
        }
        bool djiCard=djiDirs.Count!=0&&files.All(f=>{
            string ext=Path.GetExtension(f);
            if(Cards.IsRawStill(ext))return Eq(ext,".dng");
            return !Cards.IsRawMovie(ext)&&(!Cards.IsMovieExt(ext)||djiDirs.Contains(Path.GetDirectoryName(f)));
        });
        if(djiDirs.Count>0)plan.Cameras.Add("DJI");
        string inputRoot=plan.Root.TrimEnd(Path.DirectorySeparatorChar);
        int scopeStart=inputRoot.LastIndexOf(Path.DirectorySeparatorChar)+1;
        var bySource=new Dictionary<string,Entry>(CI);
        var meta=new List<string>();
        foreach(string file in files){
            ct.ThrowIfCancellationRequested();
            string dir=Path.GetDirectoryName(file),ext=Path.GetExtension(file).ToLowerInvariant(),stem=Path.GetFileNameWithoutExtension(file);
            string[] parts=dir.Substring(scopeStart).Split(Path.DirectorySeparatorChar);
            bool m4=M4(dir),dcim=Has(parts,"DCIM"),canon=CanonLayout(parts);
            bool thumb=Has(parts,"Thmbnl"),cinema=Has(parts,"CONTENTS","CLIPS001","XFAVC","CANON_RAW")||parts.Any(s=>Regex.IsMatch(s,@"^CLIPS\d{3}$",RegexOptions.IgnoreCase));
            bool proxy=Has(parts,"THM","THUMBNAIL","THUMBNAILS","PREVIEW","PROXY","THMBNL","CANONMSC","SUB","M4ROOT","AVF_INFO","MISC","PRIVATE")&&!dcim;
            bool rawpic=Cards.IsRawStill(ext),jpeg=Cards.IsJpeg(ext),rawvid=Cards.IsRawMovie(ext);
            bool sonyLayout=false;
            for(var up=new DirectoryInfo(dir);up!=null&&In(plan.Root,up.FullName);up=up.Parent){
                if(cards.Contains(up.FullName)&&((!canon&&!dcim)||(Has(parts,"Clip")&&!cinema))){sonyLayout=true;break;}
            }
            Kind? k=null;
            if(ext==".mxf"&&(sonyLayout||(!canon&&(!dcim||Has(parts,"Clip"))&&!Cards.CanonMxf(file)))) {
                hasRaw=true;
                if(!xocn)continue;
                k=Kind.Mxf;plan.MX++;plan.Cameras.Add("Sony MXF");
                string owner=dir;
                for(var up=new DirectoryInfo(dir);up!=null&&In(plan.Root,up.FullName);up=up.Parent){
                    if(cards.Contains(up.FullName)){owner=up.FullName;break;}
                    if(Eq(up.Name,"Clip")&&up.Parent!=null&&In(plan.Root,up.Parent.FullName)){owner=up.Parent.FullName;break;}
                }
                sony.Add(owner);
            }else if(m4&&Cards.InSet(ext,".mp4",".mov")){
                hasNormal=true;
                if(!mp)continue;
                k=Kind.Movie;plan.Movies++;plan.Cameras.Add("Sony M4ROOT");
            }else if(rawvid||Cards.IsMovieExt(ext)){
                if(!videos&&((!xocn&&!mp)||(hasRaw&&hasNormal)))continue;
                bool raw=rawvid;
                if(Cards.InSet(ext,".mp4",".mov",".m4v")){
                    bool known;raw=Cards.RawContainer(file,out known);
                    if(videos&&!known)plan.Notices.Add("未识别视频编码，暂存入非RAW，请核对    "+file);
                }
                if(raw)hasRaw=true;else hasNormal=true;
                if(!videos)continue;
                if(raw){k=Kind.RawVideo;plan.RawVideos++;}else{k=Kind.Video;plan.Videos++;}
                if(ext==".crm"||canon||ext==".mxf")plan.Cameras.Add("Canon");
                else if(ext==".nev"||ext==".r3d"||parts.Any(s=>s.IndexOf("NIK",StringComparison.OrdinalIgnoreCase)>=0))plan.Cameras.Add("Nikon");
            }else if(rawpic||(jpeg&&!thumb&&!m4&&!cinema&&!proxy&&
                       (!clips.Contains(Path.Combine(dir,stem))||dcim)&&!sonyLayout)){
                if(!photos)continue;
                if(rawpic){k=Kind.RawPhoto;plan.RawPhotos++;}else{k=Kind.Jpeg;plan.Jpegs++;}
                if(ext==".rw2")plan.Cameras.Add("Panasonic");
                if(ext==".raf")plan.Cameras.Add("Fujifilm");
                if(ext==".3fr")plan.Cameras.Add("Hasselblad");
                if(Cards.InSet(ext,".arw",".arq",".sr2",".srf")||parts.Any(s=>s.EndsWith("MSDCF",StringComparison.OrdinalIgnoreCase)))plan.Cameras.Add("Sony");
                if(Cards.InSet(ext,".cr2",".cr3",".crw")||canon)plan.Cameras.Add("Canon");
                if(Cards.InSet(ext,".nef",".nrw")||parts.Any(s=>s.IndexOf("NIK",StringComparison.OrdinalIgnoreCase)>=0))plan.Cameras.Add("Nikon");
            }else if(jpeg&&djiCard){
                if(!photos)continue;
                k=Kind.Jpeg;plan.Jpegs++;
            }else {meta.Add(file);continue;}
            if(!byCamera&&(rawpic||jpeg||rawvid||ext==".mxf")&&sampled.Add(dir+"|"+ext)&&sampled.Count<=96){
                string hint=Cards.ModelHint(file);if(hint!=null)plan.Cameras.Add(hint);
            }
            var item=new Entry(file,k.Value);
            if(item.Size==0)throw new IOException("发现空素材，已停止。"+item.Src);
            if(bySource.ContainsKey(file))throw new IOException("发现仅大小写不同的源文件，请分开归档。"+file);
            bySource.Add(file,item);plan.Items.Add(item);
        }

        plan.SplitVideo=hasRaw&&hasNormal;
        var groups=plan.Items.GroupBy(x=>Path.Combine(Path.GetDirectoryName(x.Src),x.Stem),CI).ToDictionary(g=>g.Key,g=>g.ToList(),CI);
        foreach(var g in groups.Values){
            var r=g.FirstOrDefault(x=>x.Type==Kind.RawPhoto);
            if(r!=null)foreach(var j in g.Where(x=>x.Type==Kind.Jpeg))j.Lead=r;
        }
        var dirs=plan.Items.Where(v=>v.Type==Kind.Video||v.Type==Kind.RawVideo).GroupBy(e=>Path.GetDirectoryName(e.Src),CI).ToDictionary(g=>g.Key,g=>g.ToList(),CI);
        foreach(string path in meta){
            ct.ThrowIfCancellationRequested();
            string dir=Path.GetDirectoryName(path),ext=Path.GetExtension(path).ToLowerInvariant(),stem=Path.GetFileNameWithoutExtension(path);
            var parts=dir.Substring(scopeStart).Split(Path.DirectorySeparatorChar);
            bool isThumb=Has(parts,"Thmbnl");
            bool movie=M4(dir);
            Entry lead=null;
            foreach(string baseName in new[]{stem,Regex.Replace(stem,@"(?:M|T)\d\d$","",RegexOptions.IgnoreCase)}){
                List<Entry> group;
                if(groups.TryGetValue(Path.Combine(dir,baseName),out group)){
                    lead=group.FirstOrDefault(x=>x.Type==Kind.Movie||x.Type==Kind.Mxf||x.Type==Kind.RawVideo||x.Type==Kind.Video);
                    if(lead!=null)break;
                }
            }
            Kind? k=null;
            bool dji=djiCard||djiDirs.Contains(dir);
            if(dji&&ext==".thm")continue;
            if(dji&&!videos)continue;
            if(movie&&ext==".xml"&&mp&&plan.Movies>0)k=Kind.MovieMeta;
            else if(lead!=null&&lead.Type==Kind.Mxf&&ext==".xml")k=Kind.Meta;
            else if(isThumb&&xocn&&plan.MX>0&&Cards.InSet(ext,".jpg",".jpeg",".jpe",".png",".bmp",".thm")&&sony.Any(s=>In(s,path)))k=Kind.Thumb;
            else if(lead!=null&&(lead.Type==Kind.RawVideo||lead.Type==Kind.Video)||dirs.ContainsKey(dir)&&!isThumb){
                var refItem=lead??dirs[dir][0];
                bool raw=refItem.Type==Kind.RawVideo;
                if(ext==".xml")k=raw?Kind.RawSide:Kind.VideoSide;
                else if(Cards.IsSide(ext)||Cards.IsJpeg(ext))k=raw?Kind.RawPreview:Kind.VideoPreview;
            }else if(!movie&&ext==".xml"&&xocn&&plan.MX>0&&!Has(parts,"M4ROOT","CONTENTS")&&sony.Any(s=>In(s,path))&&(!Has(parts,"DCIM")||Has(parts,"Clip")||sony.Contains(dir)))k=Kind.Meta;
            if(!k.HasValue){if(dji||(!movie&&!isThumb))skipped.Add(path);continue;}
            if(dji&&ext==".srt")k=(lead??dirs[dir][0]).Type==Kind.RawVideo?Kind.RawSubtitle:Kind.Subtitle;
            var e=new Entry(path,k.Value){Lead=lead};
            if(bySource.ContainsKey(path))throw new IOException("发现路径重复。"+path);
            bySource[path]=e;plan.Items.Add(e);
        }
        foreach(var e in plan.Items.Where(x=>x.Type==Kind.Mxf)){
            for(var up=new DirectoryInfo(Path.GetDirectoryName(e.Src));up!=null&&In(plan.Root,up.FullName);up=up.Parent){
                Entry jpg;
                if(bySource.TryGetValue(Path.Combine(up.FullName,"Thmbnl",e.Stem+"T01.jpg"),out jpg)){if(jpg.Lead==null)jpg.Lead=e;break;}
            }
        }
        // Resolve all destinations once, before review, duplicate checks and copying.
        foreach(var e in plan.Items)e.Sub=Cards.Folder(e.Type,plan.SplitVideo);
        for(int i=skipped.Count-1;i>=0;i--){
            var path=skipped[i];var dir=Path.GetDirectoryName(path);
            if(!djiCard&&!djiDirs.Contains(dir))continue;
            if(Cards.InSet(Path.GetExtension(path),".lrf",".thm")){skipped.RemoveAt(i);continue;}
            if(!videos)continue;
            string relative=dir.Substring(plan.Root.TrimEnd(Path.DirectorySeparatorChar).Length).TrimStart(Path.DirectorySeparatorChar);
            plan.Items.Add(new Entry(path,Kind.VideoPreview){Sub=Path.Combine("其他文件",relative)});
            skipped.RemoveAt(i);
        }
        if(plan.Items.Count==0)throw new IOException("未找到所选素材，请检查输入目录与分类选项。");
        plan.Others=skipped.Count;
        if(plan.Others>0){
            plan.Notices.Add("有 "+plan.Others+" 个其他文件未列入归档，最多列举 30 项。");
            foreach(string f in skipped.Take(30))plan.Notices.Add("未归档    "+f);
        }
        plan.Items=plan.Items.OrderBy(x=>x.Type).ThenBy(x=>x.Src,CI).ToList();
        plan.Configure(byCamera,files,ct);
        return plan;
    }
}
