using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

internal static class Folder {
    [ComImport,Guid("42f85136-db7e-439c-85f1-e4075d135fc8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Dialog {
        [PreserveSig] int Show(IntPtr parent);
        void SetFileTypes(uint count,IntPtr specs); void SetFileTypeIndex(uint n);void GetFileTypeIndex(out uint n);
        void Advise(IntPtr listener,out uint token);void Unadvise(uint token);
        void SetOptions(uint flags);void GetOptions(out uint flags);
        void SetDefaultFolder(Item s);void SetFolder(Item s);void GetFolder(out Item s);void GetCurrentSelection(out Item s);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)]string s);void GetFileName(out IntPtr s);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)]string s);void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)]string s);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)]string s);
        void GetResult(out Item item);
    }
    [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Item {
        void BindToHandler(IntPtr ctx,ref Guid id,ref Guid kind,out IntPtr ppv);void GetParent(out Item parent);
        void GetDisplayName(uint flags,out IntPtr path);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string path,IntPtr bind,ref Guid id,out Item folder);
    public static string Pick(Window owner,string title,string current) {
        var picker=(Dialog)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")));
        Item initial=null,result=null;
        try{
            uint flags;picker.GetOptions(out flags);
            picker.SetOptions((flags|0x20|0x40|0x800|0x02000000|8)&~0x1000u);
            picker.SetTitle(title);picker.SetOkButtonLabel("选择文件夹");
            var id=typeof(Item).GUID;
            if(Directory.Exists(current)&&SHCreateItemFromParsingName(current,IntPtr.Zero,ref id,out initial)==0)picker.SetFolder(initial);
            int hr=picker.Show(new WindowInteropHelper(owner).Handle);
            if(hr==unchecked((int)0x800704C7))return null;
            Marshal.ThrowExceptionForHR(hr);
            picker.GetResult(out result);IntPtr p;
            result.GetDisplayName(0x80058000,out p);
            try{return Marshal.PtrToStringUni(p);}finally{Marshal.FreeCoTaskMem(p);}
        }finally{
            if(initial!=null)Marshal.ReleaseComObject(initial);
            if(result!=null)Marshal.ReleaseComObject(result);
            Marshal.ReleaseComObject(picker);
        }
    }
}
internal static class Glass {
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    [DllImport("dwmapi.dll")]static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd,ref Frame value);
    [StructLayout(LayoutKind.Sequential)]struct Frame {public int left,right,top,bottom;}
    static void Put(IntPtr h,int a,int v){DwmSetWindowAttribute(h,a,ref v,4);}
    public static void Set(Window window) {
        IntPtr hwnd=new WindowInteropHelper(window).Handle;
        var src=HwndSource.FromHwnd(hwnd);
        src.CompositionTarget.BackgroundColor=Colors.Transparent;
        Put(hwnd,20,1);Put(hwnd,33,2);Put(hwnd,34,unchecked((int)0xFFFFFFFE));
        Frame f=new Frame{left=-1,right=-1,top=-1,bottom=-1};
        DwmExtendFrameIntoClientArea(hwnd,ref f);
        int acrylic=3;
        if(DwmSetWindowAttribute(hwnd,38,ref acrylic,4)!=0)window.Background=new SolidColorBrush(Color.FromRgb(26,32,47));
        src.AddHook(Sizing);
    }
    [StructLayout(LayoutKind.Sequential)]struct R {public int l,t,r,b;}
    static IntPtr Sizing(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(msg==0x0214){
            var r=(R)Marshal.PtrToStructure(lp,typeof(R));
            int side=wp.ToInt32();
            if(side==3||side==6)r.r=r.l+(int)Math.Round((r.b-r.t)*960.0/684);
            else if(side==4||side==5)r.t=r.b-(int)Math.Round((r.r-r.l)*684.0/960);
            else r.b=r.t+(int)Math.Round((r.r-r.l)*684.0/960);
            Marshal.StructureToPtr(r,lp,false);handled=true;return new IntPtr(1);
        }
        return IntPtr.Zero;
    }
}
