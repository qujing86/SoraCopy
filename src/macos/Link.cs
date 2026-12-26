using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
internal static partial class Thumb {
#if SORA_MAC
    public const string Target="Finder / Thmbnl";
#else
    public const string Target="Windows 资源管理器";
#endif
    static string Id(string mxf) {
        byte[] b=new byte[16384];
        int n=0;
        using(var f=new FileStream(mxf,FileMode.Open,FileAccess.Read,FileShare.Read)) {
            while(n<b.Length){
                int r=f.Read(b,n,b.Length-n);
                if(r==0)break;n+=r;
            }
        }
        if(n<36||b[0]!=6||b[1]!=14||b[2]!=43||b[3]!=52)return null;
        for(int i=0;i<=n-36;i++){
            if(b[i]!=68||b[i+1]!=1||b[i+2]!=0||b[i+3]!=32)continue;
            string id=BitConverter.ToString(b,i+4,32).Replace("-","");
            if(id.StartsWith("060A2B340101010501010D4313000000",StringComparison.Ordinal))return id;
        }
        return null;
    }
    static string ReadId(string path) {
        var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8388608};
        using(var rd=XmlReader.Create(path,settings)){
            while(rd.Read())if(rd.NodeType==XmlNodeType.Element&&rd.LocalName=="TargetMaterial")return rd.GetAttribute("umidRef");
        }
        return null;
    }
    static Entry FindPreview(Entry m,Dictionary<string,Entry> files,string id) {
        string dir=Path.GetDirectoryName(m.Src);
        Entry found,meta;
        if(files.TryGetValue(Path.Combine(dir,"XML",m.Stem+"M01.xml"),out meta)||
           files.TryGetValue(Path.Combine(dir,m.Stem+"M01.xml"),out meta)){
            if(!Plan.Eq(ReadId(meta.Dest),id))throw new IOException("XML 中的素材编号不匹配");
        }
        for(DirectoryInfo d=new DirectoryInfo(dir);d!=null;d=d.Parent) {
            string candidate=Path.Combine(d.FullName,"Thmbnl",m.Stem+"T01.jpg");
            if(files.TryGetValue(candidate,out found)){
                if(meta==null){
                    Entry index;
                    if(!files.TryGetValue(Path.Combine(d.FullName,"MEDIAPRO.xml"),out index)&&
                       !files.TryGetValue(Path.Combine(d.FullName,"XML","MEDIAPRO.xml"),out index))return null;
                    var cfg=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=33554432};
                    bool linked=false;
                    using(var rd=XmlReader.Create(index.Dest,cfg)){
                        while(rd.Read()){
                            if(rd.NodeType==XmlNodeType.Element&&rd.LocalName=="Material")linked=Plan.Eq(rd.GetAttribute("umid"),id);
                            if(linked&&rd.NodeType==XmlNodeType.Element&&rd.LocalName=="RelevantInfo"&&Plan.Eq(rd.GetAttribute("uri"),"./Thmbnl/"+found.Name))return found;
                            if(rd.NodeType==XmlNodeType.EndElement&&rd.LocalName=="Material")linked=false;
                        }
                    }
                    return null;
                }
                return found;
            }
        }
        return null;
    }
    internal static int Link(IEnumerable<Entry> list,List<string> notes,CancellationToken ct){
        var files=list.ToDictionary(x=>x.Src,x=>x,Plan.CI);
        var matched=new List<string>();
        foreach(var m in list.Where(x=>x.Type==Kind.Mxf)){
            ct.ThrowIfCancellationRequested();
            try{
                string id=Id(m.Dest);
                if(id==null){notes.Add("没有支持的索尼素材编号    "+m.Name);continue;}
                Entry jpg=FindPreview(m,files,id);
                if(jpg==null){notes.Add("缺少可核对的预览图或 XML    "+m.Name);continue;}
#if !SORA_MAC
                Directory.CreateDirectory(previews);
                StorePreview(jpg.Dest,Path.Combine(previews,id+".jpg"));
#else
                if(!ApplyIcon(m.Dest,jpg.Dest))notes.Add("Finder 图标未设置，已保留 JPG    "+m.Name);
#endif
                matched.Add(m.Dest);
            }catch(Exception ex){notes.Add("预览未导入    "+m.Name+"    "+ex.Message);}
        }
#if !SORA_MAC
        if(matched.Count>0){
            Install();
            foreach(string dest in matched)SHChangeNotify(0x00002000,5u|0x2000u,dest,IntPtr.Zero);
        }
#endif
        return matched.Count;
    }
    internal static int Relink(string path,List<string> notes,CancellationToken ct){
        string root=Plan.Clean(path);
        Plan.CheckDir(root);
        var all=new List<Entry>();
        // Support the current card root, video, video/RAW, and the legacy MXF folder.
        foreach(string rel in new[]{"","RAW","video",Path.Combine("video","RAW"),"MXF"}){
            string dir=Path.Combine(root,rel);
            if(!Directory.Exists(dir))continue;
            Plan.CheckDir(dir);
            var clips=new List<Entry>();
            foreach(string f in Directory.EnumerateFiles(dir)){
                ct.ThrowIfCancellationRequested();
                if(!Plan.Eq(Path.GetExtension(f),".mxf")||(File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)continue;
                clips.Add(new Entry(f,Kind.Mxf){Dest=f});
            }
            if(clips.Count==0)continue;
            all.AddRange(clips);
            foreach(string sub in new[]{"","XML","Thmbnl"}){
                string folder=Path.Combine(dir,sub);
                if(!Directory.Exists(folder))continue;
                Plan.CheckDir(folder);
                foreach(string f in Directory.EnumerateFiles(folder)){
                    ct.ThrowIfCancellationRequested();
                    if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)continue;
                    if(!Plan.Eq(Path.GetExtension(f),sub=="Thmbnl"?".jpg":".xml"))continue;
                    all.Add(new Entry(f,sub=="Thmbnl"?Kind.Thumb:Kind.Meta){Dest=f});
                }
            }
        }
        if(all.Count==0)throw new IOException("请选择归档目录、video、video/RAW 或旧版 MXF 文件夹。");
        return Link(all,notes,ct);
    }
}
