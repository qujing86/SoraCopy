using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Avalonia.Threading;
internal static partial class Thumb {
    public static bool SetIcons=true;
    const string Obj="/usr/lib/libobjc.A.dylib";
    [DllImport(Obj)]static extern IntPtr objc_getClass(string cls);
    [DllImport(Obj)]static extern IntPtr sel_registerName(string name);
    [DllImport(Obj,EntryPoint="objc_msgSend")]static extern IntPtr Call(IntPtr receiver,IntPtr sel);
    [DllImport(Obj,EntryPoint="objc_msgSend")]static extern IntPtr Arg(IntPtr receiver,IntPtr sel,IntPtr arg);
    [DllImport(Obj,EntryPoint="objc_msgSend")]static extern IntPtr Str(IntPtr receiver,IntPtr sel,[MarshalAs(UnmanagedType.LPUTF8Str)]string arg);
    [DllImport(Obj,EntryPoint="objc_msgSend")]static extern byte SetIcon(IntPtr receiver,IntPtr selector,IntPtr image,IntPtr file,UIntPtr flags);
    static IntPtr NS(string value)=>Str(objc_getClass("NSString"),sel_registerName("stringWithUTF8String:"),value);
    static bool ApplyIcon(string file,string jpg) {
        if(!OperatingSystem.IsMacOS()||!SetIcons)return true;
        if(!Dispatcher.UIThread.CheckAccess())return Dispatcher.UIThread.Invoke(()=>ApplyIcon(file,jpg));
        var pool=Call(objc_getClass("NSAutoreleasePool"),sel_registerName("new"));
        IntPtr img=IntPtr.Zero;
        try {
            var ws=Call(objc_getClass("NSWorkspace"),sel_registerName("sharedWorkspace"));
            img=Arg(Call(objc_getClass("NSImage"),sel_registerName("alloc")),sel_registerName("initWithContentsOfFile:"),NS(jpg));
            if(ws==IntPtr.Zero||img==IntPtr.Zero)return false;
            return SetIcon(ws,sel_registerName("setIcon:forFile:options:"),img,NS(file),UIntPtr.Zero)!=0;
        }finally{
            if(img!=IntPtr.Zero)Call(img,sel_registerName("release"));
            Call(pool,sel_registerName("drain"));
        }
    }
}
