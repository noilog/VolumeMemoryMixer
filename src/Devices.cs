using System;
using System.Runtime.InteropServices;
using System.Text;

[StructLayout(LayoutKind.Sequential)]
struct PropertyKey {public Guid Format; public uint Index;}
[StructLayout(LayoutKind.Explicit,Size=24)]
struct Variant {
    [FieldOffset(0)] public ushort Type;
    [FieldOffset(8)] public IntPtr Value;
}
[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Props {void Count();void At(); void Get(ref PropertyKey key,out Variant value);}
[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Master {
    void Register(); void Unregister(); void Channels(); void SetDb();
    void Set(float value,IntPtr ctx); void GetDb(); void Get(out float value);
    void SetCh();void SetChScalar();void GetCh();void GetChScalar();
    void SetMute(int mute,IntPtr ctx); void GetMute(out int mute);
}
[ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Policy {
    void A();void B();void C();void D();void E();void F();void G();void H();void I();void J();
    void Select([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
}

public static partial class Native {
    [DllImport("ole32")] static extern int PropVariantClear(ref Variant v);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("kernel32",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int GetApplicationUserModelId(IntPtr process,ref int size,[Out]StringBuilder buffer);
    public static int Focus(){GetWindowThreadProcessId(GetForegroundWindow(),out var pid);return pid;}
    public static string Identity(int pid,string file){
        var handle=OpenProcess(0x1000,false,pid);
        if(handle!=IntPtr.Zero)try{
            int n=512;var buf=new StringBuilder(n);
            if(GetApplicationUserModelId(handle,ref n,buf)==0 && buf.Length>0)return "app:"+buf;
        }finally{CloseHandle(handle);}
        return file.ToUpperInvariant();
    }
    public static void Release(object obj){if(obj!=null)Marshal.ReleaseComObject(obj);}
    internal static string Label(Endpoint ep){
        ep.OpenPropertyStore(0,out var store);
        try{
            var key=new PropertyKey{Format=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),Index=14};
            store.Get(ref key,out var v);
            try{return v.Type==31?Marshal.PtrToStringUni(v.Value):Lang.PlaybackDevice;}
            finally{PropVariantClear(ref v);}
        }finally{Release(store);}
    }
    internal static T Activate<T>(Endpoint ep){
        var id=typeof(T).GUID;ep.Activate(ref id,23,IntPtr.Zero,out var o);return (T)o;
    }
    public static void Default(string id){
        var policy=(Policy)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")));
        try{policy.Select(id,0);policy.Select(id,1);}finally{Release(policy);}
    }
    // Windows internal per-process playback preference API. Only call known IIDs.
    [DllImport("combase",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int WindowsCreateString(string text,int length,out IntPtr value);
    [DllImport("combase")] static extern int WindowsDeleteString(IntPtr s);
    [DllImport("combase")] static extern int RoGetActivationFactory(IntPtr name,ref Guid iid,out IntPtr obj);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int SetRoute(IntPtr self,int pid,int flow,int role,IntPtr value);
    static IntPtr H(string s){
        if(s==null)return IntPtr.Zero;
        Marshal.ThrowExceptionForHR(WindowsCreateString(s,s.Length,out var h));return h;
    }
    internal static void Route(int pid,string id,bool probe=false){
        var name=H("Windows.Media.Internal.AudioPolicyConfig");
        IntPtr factory=IntPtr.Zero,endpoint=IntPtr.Zero;
        try{
            var iid=new Guid("ab3d4648-e242-459f-b02f-541c70306324");
            if(RoGetActivationFactory(name,ref iid,out factory)<0){
                iid=new Guid("2a59116d-6c4f-45e0-a74f-707e3fef9258");
                Marshal.ThrowExceptionForHR(RoGetActivationFactory(name,ref iid,out factory));
            }
            // IInspectable (6 slots) followed by 19 audio methods.
            var fn=Marshal.GetDelegateForFunctionPointer<SetRoute>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(factory),25*IntPtr.Size));
            if(probe)return;
            endpoint=H(id==null?null:@"\\?\SWD#MMDEVAPI#"+id+"#{e6327cad-dcec-4949-ae8a-991e976a79d2}");
            Marshal.ThrowExceptionForHR(fn(factory,pid,0,1,endpoint));
            Marshal.ThrowExceptionForHR(fn(factory,pid,0,0,endpoint));
        }finally{
            if(factory!=IntPtr.Zero)Marshal.Release(factory);
            WindowsDeleteString(endpoint);WindowsDeleteString(name);
        }
    }
}

