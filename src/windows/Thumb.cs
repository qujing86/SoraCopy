using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Collections.Generic;
using System.Diagnostics;

internal static partial class Thumb {
    const string clsid="{e6e63813-e759-43b9-9e68-366d8ca4243b}";
    const string icaros="{c5aec3ec-e812-4677-a9a7-4fee1f9aa000}";
    const string shell=@".mxf\ShellEx\{e357fccd-a995-4576-b01f-234630154e96}";
    const string com=@"CLSID\"+clsid;
    const string key=@"Software\Classes\";
    const string title="FX5  ·  X-OCN 缩略图";
    static readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FX5Thumb");
    static readonly string previews=Path.Combine(root,"Previews");
    static readonly string library=Path.Combine(root,"FX5Thumb-1.dll");

    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern void SHChangeNotify(int ev,uint flags,string path,IntPtr other);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    static string Read(RegistryKey hive,string subkey,string value=null) {
        using(var k=hive.OpenSubKey(subkey))return k==null?null:k.GetValue(value) as string;
    }
    static void Set(string subkey,string value,string data) {
        using(var k=Registry.CurrentUser.CreateSubKey(key+subkey))k.SetValue(value??"",data,RegistryValueKind.String);
    }
    internal static bool IsInstalled(){
        return Read(Registry.CurrentUser,key+shell)==clsid && Read(Registry.CurrentUser,key+com+@"\InprocServer32")==library && File.Exists(library);
    }
    static void Notify() { SHChangeNotify(0x08000000,0,null,IntPtr.Zero); }
    static void DeleteEmpty(string sub){
        using(var k=Registry.CurrentUser.OpenSubKey(key+sub)){
            if(k==null||k.SubKeyCount!=0||k.ValueCount!=0)return;
        }
        Registry.CurrentUser.DeleteSubKey(key+sub,false);
    }
    internal static void Restore(){
        if(Read(Registry.CurrentUser,key+shell)==clsid) {
            string before=Read(Registry.CurrentUser,key+com,"FormerProvider");
            using(var k=Registry.CurrentUser.OpenSubKey(key+shell,true)) {
                if(!string.IsNullOrEmpty(before))k.SetValue("",before);
                else k.DeleteValue("",false);
            }
            DeleteEmpty(shell);DeleteEmpty(@".mxf\ShellEx");DeleteEmpty(".mxf");
        }
        if(Read(Registry.CurrentUser,key+com+@"\InprocServer32")==library){
            Registry.CurrentUser.DeleteSubKeyTree(key+com,false);
        }
        Notify();
        try{if(File.Exists(library))File.Delete(library);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    static byte[] Payload(){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("FX5Thumb.dll")){
            using(var data=new MemoryStream()){stream.CopyTo(data);return data.ToArray();}
        }
    }
    static void Install(){
        var prev=Read(Registry.CurrentUser,key+shell);
        string effective=Read(Registry.ClassesRoot,shell);
        if(!string.IsNullOrEmpty(effective)&&!string.Equals(effective,icaros,StringComparison.OrdinalIgnoreCase)&&effective!=clsid)
            throw new InvalidOperationException("当前 MXF 由其他缩略图扩展处理，已保留其设置。");
        var existing=Read(Registry.CurrentUser,key+com+@"\InprocServer32");
        if(existing!=null&&existing!=library)throw new InvalidOperationException("已存在同一标识的其他组件，已停止安装。");
        Directory.CreateDirectory(root);
        byte[] data=Payload();
        if(!File.Exists(library)){
            using(var f=new FileStream(library,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(data,0,data.Length);
        }
        if(!File.ReadAllBytes(library).SequenceEqual(data))throw new InvalidOperationException("本机扩展与工具版本不同，请先还原，再重新导入。");
        if(IsInstalled())return;
        try {
            Set(com+@"\InprocServer32",null,library);
            Set(com+@"\InprocServer32","ThreadingModel","Apartment");
            Set(com,null,"FX5 X-OCN Thumbnail Provider");
            if(prev!=clsid)Set(com,"FormerProvider",prev??"");
            Set(shell,null,clsid);
            Notify();
        } catch { Restore();throw; }
    }
    static void StorePreview(string jpg,string dest){
        long size=new FileInfo(jpg).Length;
        if(size<32||size>8388608)throw new InvalidDataException("预览图过小或过大。");
        var data=File.ReadAllBytes(jpg);
        using(var stream=new MemoryStream(data))
        using(var image=Image.FromStream(stream,false,true)){
            if(image.RawFormat.Guid!=System.Drawing.Imaging.ImageFormat.Jpeg.Guid||image.Width>8192||image.Height>8192||
              (long)image.Width*image.Height>24000000)throw new InvalidDataException("预览图无效。");
        }
        if(File.Exists(dest)&&File.ReadAllBytes(dest).SequenceEqual(data))return;
        string tmp=Path.Combine(previews,Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(data,0,data.Length);
            if(File.Exists(dest))File.Replace(tmp,dest,null);else File.Move(tmp,dest);
        } finally {if(File.Exists(tmp))File.Delete(tmp);}
    }

}
