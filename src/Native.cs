using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Collections.Generic;
using System.IO;
using System.Globalization;

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices { void List(int flow,int flags,out Endpoints list); void Default(int flow,int role,out Endpoint ep); }
[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Endpoints { void Count(out int n); void Item(int index,out Endpoint device); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Endpoint {
    void Activate(ref Guid iid,int flags,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)] out object value);
    void OpenPropertyStore(int mode,out Props store);
    void Id([MarshalAs(UnmanagedType.LPWStr)] out string id);
}
[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Manager {
    void GetControl(); void GetVolume();
    void Enumerate(out Sessions list);
    void Register(Listener sink);
    void Unregister(Listener sink);
}
[ComVisible(true), Guid("641DD20B-4D41-49CC-ABA3-174B9477BB08"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface Listener { void OnSessionCreated(IntPtr session); }
// IAudioSessionEvents. The callbacks only signal the MTA worker. The borrowed
// string, array and GUID pointers are never retained or dereferenced.
[ComVisible(true), Guid("24918ACC-64B3-37C1-8CA9-74A66E9957A8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface SessionEvents {
    void OnDisplayNameChanged(IntPtr name,IntPtr context);
    void OnIconPathChanged(IntPtr path,IntPtr context);
    void OnSimpleVolumeChanged(float volume,int mute,IntPtr context);
    void OnChannelVolumeChanged(uint count,IntPtr volumes,uint channel,IntPtr context);
    void OnGroupingParamChanged(IntPtr group,IntPtr context);
    void OnStateChanged(int state);
    void OnSessionDisconnected(int reason);
}
[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Sessions {
    void Count(out int count);
    void Item(int i,[MarshalAs(UnmanagedType.IUnknown)] out object session);
}
[ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Control2 {
    void State(out int state); void Name(); void SetName(); void Icon(); void SetIcon();
    void Group(); void SetGroup(); void Register(SessionEvents listener); void Unregister(SessionEvents listener);
    void Identifier(); void Instance([MarshalAs(UnmanagedType.LPWStr)] out string id); void Pid(out int pid); [PreserveSig] int SystemSounds();
}
[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Volume {
    void Set(float value,IntPtr context); void Get(out float value);
    void SetMute(int muted,IntPtr context); void GetMute(out int muted);
}

public static partial class Native {    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int rights,bool inherit,int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr handle,int flags,System.Text.StringBuilder path,ref int count);
    internal static string ImagePath(int pid){
        var h=OpenProcess(0x1000,false,pid);
        if(h==IntPtr.Zero)return "";
        try{
            int size=1024;
            var buffer=new System.Text.StringBuilder(size);
            if(QueryFullProcessImageName(h,0,buffer,ref size))return buffer.ToString();
            size=32768;
            buffer.EnsureCapacity(size);
            return QueryFullProcessImageName(h,0,buffer,ref size)?buffer.ToString():"";
        }finally{CloseHandle(h);}
    }
}
