using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Security.Cryptography;

enum Kind { Mxf, Movie, Thumb, Meta, MovieMeta, RawPhoto, Jpeg, RawVideo, Video, RawSide, VideoSide, RawPreview, VideoPreview }
sealed class Entry {
    public string Src, Sub, Dest, Hash;
    public Kind Type;
    public long Size;
    public DateTime Stamp;
    public bool Identical, Renamed;
    public Entry Lead;
    public int Number=1;
    public DateTime MatchedStamp;
    public string Name => Path.GetFileName(Src);
    public string Stem => Path.GetFileNameWithoutExtension(Src);
    public string Rel => Path.Combine(Sub,Name);
    public Entry(string file,Kind kind) {
        var f=new FileInfo(file);
        Src=f.FullName; Type=kind; Size=f.Length; Stamp=f.LastWriteTimeUtc;
        Sub=Cards.Folder(kind);
    }
    public void Stable() {
        var f=new FileInfo(Src);
        if(!f.Exists||f.Length!=Size||f.LastWriteTimeUtc!=Stamp)throw new IOException("扫描后源文件发生变化，请重新扫描。"+Src);
    }
}
sealed partial class Plan {
    public string Root, Out;
    public List<Entry> Items=new List<Entry>();
    public List<string> Notices=new List<string>();
    public long Bytes;
    public int MX, Movies, Existing, Others, RawPhotos, Jpegs, RawVideos, Videos;
    public int PhotoCount=>RawPhotos+Jpegs;
    public int VideoCount=>RawVideos+Videos;
    public int MediaCount=>MX+Movies+PhotoCount+VideoCount;
    public string Summary=>MX+" MXF   ·   "+Movies+" 片段   ·   "+PhotoCount+" 照片   ·   "+VideoCount+" 视频";
    public static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
    public static bool Eq(string a,string b)=>CI.Equals(a,b);
    public static string Clean(string path) {
        string p=(path??"").Trim().Trim('"');
        if(string.IsNullOrWhiteSpace(p)||!Path.IsPathRooted(p))throw new IOException("请输入完整的文件夹路径。");
        if(Path.DirectorySeparatorChar=='\\'&&(p.StartsWith(@"\\?\")||p.StartsWith(@"\\.\")||(!p.StartsWith(@"\\")&&(p.Length<3||p[1]!=':'||(p[2]!='\\'&&p[2]!='/')))))throw new IOException("请输入完整的文件夹路径。");
        p=Path.GetFullPath(p);
        return Eq(Path.GetPathRoot(p),p)?p:p.TrimEnd(Path.DirectorySeparatorChar);
    }
    static bool In(string dir,string file)=>Eq(dir,file)||file.StartsWith(dir.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    static bool M4(string folder) {
        for(DirectoryInfo d=new DirectoryInfo(folder);d!=null;d=d.Parent)
            if(Eq(d.Name,"CLIP")&&d.Parent!=null&&Eq(d.Parent.Name,"M4ROOT"))return true;
        return false;
    }
    public static string CorrectSource(string dir) {
        dir=Clean(dir);
        var d=new DirectoryInfo(dir);
        if(d.Parent!=null && Eq(d.Name,"Clip") && !Eq(d.Parent.Name,"M4ROOT") &&
           (Directory.Exists(Path.Combine(d.Parent.FullName,"Thmbnl"))||File.Exists(Path.Combine(d.Parent.FullName,"MEDIAPRO.XML"))))return d.Parent.FullName;
        if(d.Parent?.Parent!=null && Eq(d.Parent.Name,"Clip") && !Eq(d.Parent.Parent.Name,"M4ROOT") &&
           Directory.Exists(Path.Combine(d.Parent.Parent.FullName,"Thmbnl")))return d.Parent.Parent.FullName;
        return dir;
    }
    internal static void CheckDir(string dir) {
        for(var d=new DirectoryInfo(dir);d!=null;d=d.Parent){
            if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("请直接选择实际文件夹，路径包含链接或装入点。"+d.FullName);
            if(File.Exists(d.FullName))throw new IOException("同一路径已存在文件。"+d.FullName);
        }
    }
}
sealed class Meter {
    public long Copied,Checked,Traffic;
    public volatile int Done;
    public volatile string Stage="准备中",Current="";
    public volatile bool Verify;
    public void Add(int n,bool verify) {
        if(verify)Interlocked.Add(ref Checked,n);else Interlocked.Add(ref Copied,n);
        Interlocked.Add(ref Traffic,n);
    }
}

sealed class Transfer {
    public readonly Meter UI=new Meter();
    public readonly Plan P;
    public readonly bool Verify;
    public int Skipped, Renamed, Previews;
    public string Report;
    readonly CancellationToken stop;
    readonly int block;
    readonly byte[][] buf;
    readonly byte[] empty=new byte[0];
    StreamWriter log;
    public Transfer(Plan p,bool verify,CancellationToken ct) {
        P=p; Verify=verify; stop=ct; UI.Verify=verify;
        block=Plan.Eq(Path.GetPathRoot(p.Root),Path.GetPathRoot(p.Out))?16*1024*1024:4*1024*1024;
        buf=new[]{new byte[block],new byte[block]};
    }
    static HashAlgorithm CreateHash(){
#if SORA_MAC
        return SHA256.Create();
#else
        return new SHA256Cng();
#endif
    }
    static string Hex(byte[] h)=>BitConverter.ToString(h).Replace("-","");
    FileStream Reader(string path,long length)=>new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,
        65536,FileOptions.SequentialScan|(length>=1048576?FileOptions.Asynchronous:FileOptions.None));
    async Task<string> StreamData(FileStream input,FileStream output,long length,bool digest,bool check,bool track) {
        using(var hash=digest?CreateHash():null){
            long total=0;
            int current=0;
            if(length>=1048576) {
                Task<int> read=input.ReadAsync(buf[current],0,block,stop);
                while(true){
                    int n=await read.ConfigureAwait(false);
                    if(n==0)break;
                    stop.ThrowIfCancellationRequested();
                    byte[] data=buf[current];current=1-current;
                    Task write=null;
                    Task<int> next=null;
                    try{
                        if(total+n<length)next=input.ReadAsync(buf[current],0,block,stop);
                        if(output!=null)write=output.WriteAsync(data,0,n,stop);
                        if(hash!=null)hash.TransformBlock(data,0,n,null,0);
                        if(write!=null)await write.ConfigureAwait(false);
                    }catch{
                        if(write!=null)try{await write.ConfigureAwait(false);}catch{}
                        if(next!=null)try{await next.ConfigureAwait(false);}catch{}
                        throw;
                    }
                    total+=n;
                    if(track)UI.Add(n,check);else Interlocked.Add(ref UI.Traffic,n);
                    if(next==null)break;
                    read=next;
                }
            }else{
                int n;
                while((n=input.Read(buf[0],0,Math.Min(block,1048576)))>0){
                    stop.ThrowIfCancellationRequested();
                    if(output!=null)output.Write(buf[0],0,n);
                    if(hash!=null)hash.TransformBlock(buf[0],0,n,null,0);
                    total+=n;
                    if(track)UI.Add(n,check);else Interlocked.Add(ref UI.Traffic,n);
                }
            }
            if(total!=length||input.Length!=length)throw new IOException("读取长度与预期不一致。"+input.Name);
            if(hash==null)return null;
            hash.TransformFinalBlock(empty,0,0);
            return Hex(hash.Hash);
        }
    }
    static string WithNumber(string dir,Entry e,int i) {
        if(i==1)return Path.Combine(dir,e.Name);
        string baseName=e.Stem;
        int pos=baseName.Length;
        if(e.Lead!=null&&baseName.StartsWith(e.Lead.Stem,StringComparison.OrdinalIgnoreCase))pos=e.Lead.Stem.Length;
        return Path.Combine(dir,baseName.Insert(pos,"_"+i.ToString("D2"))+Path.GetExtension(e.Name));
    }
    async Task<bool> Existing(Entry e,FileStream src,string candidate){
        FileAttributes attr=File.GetAttributes(candidate);
        if((attr&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)return false;
        var before=new FileInfo(candidate);
        if(before.Length!=e.Size)return false;
        UI.Stage="比对同名文件";
        if(e.Hash==null){
            src.Position=0;
            e.Hash=await StreamData(src,null,e.Size,true,false,false).ConfigureAwait(false);
            src.Position=0;
        }
        using(var input=Reader(candidate,e.Size)){
            if(input.Length!=e.Size)return false;
            string old=await StreamData(input,null,e.Size,true,true,false).ConfigureAwait(false);
            if(old!=e.Hash)return false;
            e.MatchedStamp=before.LastWriteTimeUtc;
            return true;
        }
    }
#if !SORA_MAC
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool GetDiskFreeSpaceEx(string path,out ulong available,out ulong total,out ulong free);
#endif
    public static long Free(string dir){
        var d=new DirectoryInfo(dir);
        while(d!=null&&!d.Exists)d=d.Parent;
#if SORA_MAC
        if(d==null)return -1;
        try {
            // Query the actual directory to disambiguate e.g. /Volumes/Card and /Volumes/Card2.
            if(OperatingSystem.IsMacOS())return new DriveInfo(d.FullName).AvailableFreeSpace;
            return new DriveInfo(Path.GetPathRoot(d.FullName)).AvailableFreeSpace;
        }catch{return -1;}
#else
        ulong available,total,free;
        return d!=null&&GetDiskFreeSpaceEx(d.FullName.TrimEnd('\\')+@"\",out available,out total,out free)?(long)available:-1;
#endif
    }
    static void Space(string dir,long size) {
        long space=Free(dir);
        if(space>=0&&space<size)throw new IOException("输出盘可用空间不足。已完成的文件会保留。");
    }
    async Task ChooseNumber(Entry[] family){
        foreach(var entry in family){
            entry.Stable();entry.Dest=null;entry.Hash=null;entry.Identical=false;entry.Renamed=false;
        }
        for(int i=1;;i++){
            bool ok=true;
            foreach(var e in family){
                stop.ThrowIfCancellationRequested();
                e.Identical=false;
                var dest=WithNumber(Path.Combine(P.Out,e.Sub),e,i);
                if(Directory.Exists(dest)){ok=false;break;}
                if(!File.Exists(dest))continue;
                UI.Current=e.Name;
                using(var src=Reader(e.Src,e.Size)){
                    if(!await Existing(e,src,dest).ConfigureAwait(false)){ok=false;break;}
                    e.Identical=true;
                }
            }
            if(!ok)continue;
            foreach(var e in family){
                e.Number=i;
                e.Dest=WithNumber(Path.Combine(P.Out,e.Sub),e,i);
                e.Renamed=i>1;
            }
            return;
        }
    }
    async Task Copy(Entry e) {
        stop.ThrowIfCancellationRequested();
        e.Stable();UI.Current=e.Name;
        string dir=Path.Combine(P.Out,e.Sub);
        Plan.CheckDir(dir);
        Directory.CreateDirectory(dir);
        using(var src=Reader(e.Src,e.Size)){
            if(src.Length!=e.Size)throw new IOException("源文件大小已变化。"+e.Src);
            if(e.Identical) {
                var prior=new FileInfo(e.Dest);
                if(e.Hash==null||!prior.Exists||prior.Length!=e.Size||prior.LastWriteTimeUtc!=e.MatchedStamp)
                    throw new IOException("目标文件在比对期间发生了变化，请重新扫描。"+e.Dest);
                Interlocked.Add(ref UI.Copied,e.Size);
                if(Verify)Interlocked.Add(ref UI.Checked,e.Size);
                Skipped++;return;
            }
            if(e.Size>16*1024*1024)Space(dir,e.Size);
            string tmp=Path.Combine(dir,".soracopy-"+Guid.NewGuid().ToString("N")+".partial");
            bool owned=false;
            try {
                UI.Stage="正在拷贝";
                using(var dest=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,
                    FileOptions.SequentialScan|(e.Size>=1048576?FileOptions.Asynchronous:FileOptions.None))){
                    owned=true;
                    string hash=await StreamData(src,dest,e.Size,Verify,false,true).ConfigureAwait(false);
                    if(Verify)e.Hash=hash;
                    if(dest.Length!=e.Size)throw new IOException("写入长度异常。"+e.Name);
                    dest.Flush(true);
                }
                e.Stable();
                if(Verify) {
                    UI.Stage="正在回读校验";
                    using(var reread=Reader(tmp,e.Size)){
                        string got=await StreamData(reread,null,e.Size,true,true,true).ConfigureAwait(false);
                        if(got!=e.Hash)throw new IOException("SHA-256 校验失败，未提交文件。"+e.Name+"  "+e.Hash+" / "+got);
                    }
                }
                stop.ThrowIfCancellationRequested();
                File.SetLastWriteTimeUtc(tmp,e.Stamp);
                File.Move(tmp,e.Dest);
                owned=false;
                if(e.Renamed)Renamed++;
            }finally{
                if(owned&&File.Exists(tmp))File.Delete(tmp);
            }
        }
    }

    public async Task Run(bool install=true) {
        stop.ThrowIfCancellationRequested();
        if(P.Choice!=null&&(P.NeedCamera||!Plan.Eq(P.Out,Path.Combine(P.SelectedOut,P.Choice.Label))))
            throw new IOException("请先确认日期、机型和机身尾号。");
        Plan.CheckDir(P.Out);
        Directory.CreateDirectory(P.Out);
        if(P.Existing==0)Space(P.Out,P.Bytes);
        string logs=Path.Combine(P.Out,"拷卡记录");
        Plan.CheckDir(logs);Directory.CreateDirectory(logs);
        Report=Path.Combine(logs,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".tsv");
        using(log=new StreamWriter(new FileStream(Report,FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(true))){
            log.AutoFlush=true;
            log.WriteLine("状态\t字节\tSHA-256\t来源\t目标");
            try{
                if(P.MX>0)foreach(string s in new[]{"MXF",Cards.Folder(Kind.Meta),Cards.Folder(Kind.Thumb)}){
                    string folder=Path.Combine(P.Out,s);Plan.CheckDir(folder);Directory.CreateDirectory(folder);
                }
                if(P.Movies>0){string folder=Path.Combine(P.Out,Cards.Folder(Kind.MovieMeta));Plan.CheckDir(folder);Directory.CreateDirectory(folder);}
                foreach(var family in P.Items.GroupBy(e=>e.Lead??e)){
                    var batch=family.ToArray();
                    await ChooseNumber(batch).ConfigureAwait(false);
                    foreach(var e in batch){
                        await Copy(e).ConfigureAwait(false);
                        log.WriteLine((e.Identical?"内容一致":e.Renamed?"已编号":"已复制")+"\t"+e.Size+"\t"+(e.Hash??"未启用")+"\t"+e.Src+"\t"+e.Dest);
                        UI.Done++;
                    }
                }
                stop.ThrowIfCancellationRequested();
                if(install&&P.MX>0) {
                    UI.Stage="正在关联缩略图";UI.Current=Thumb.Target;
                    try{ Previews=Thumb.Link(P.Items,P.Notices,stop); }
                    catch(OperationCanceledException){throw;}
                    catch(Exception ex){P.Notices.Add("预览未全部启用    "+ex.Message);}
                }
                if(P.Choice!=null)log.WriteLine("相机归档\t\t\t"+P.Choice.Label+"\t"+(P.Choice.Manual?"已手动确认":"自动识别")+"    "+P.Choice.ReadLabel+"    "+P.Choice.Summary);
                foreach(var msg in P.Notices)log.WriteLine("提示\t\t\t"+msg.Replace('\t',' ').Replace('\n',' '));
                log.WriteLine("完成\t"+P.Bytes+"\t"+(Verify?"SHA-256 已通过":"未启用回读校验")+"\t"+P.Items.Count+" 个文件，复用 "+Skipped+"，改名 "+Renamed+"，关联预览 "+Previews);
                UI.Stage="拷卡完成";UI.Current="";
            }catch(OperationCanceledException){log.WriteLine("已取消\t\t\t"+UI.Current);throw;}
            catch(Exception ex){log.WriteLine("失败\t\t\t"+UI.Current+"    "+ex.Message);throw;}
        }
    }
}
