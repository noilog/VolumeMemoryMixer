using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Threading;
using System.Runtime.InteropServices;
using D=System.Drawing;
using System.Reflection;
[assembly:AssemblyTitle("Volume Memory Mixer")]
[assembly:AssemblyProduct("Volume Memory Mixer")]
[assembly:AssemblyVersion("1.1.1.0")]
[assembly:AssemblyCopyright("© 2026 ノイログ")]
[assembly:AssemblyCompany("ノイログ")]

partial class Program:Application {
    public const string NameText="Volume Memory Mixer";
    internal static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VolumeMemoryMixer");
    internal static string Exe=Assembly.GetExecutingAssembly().Location;
    static EventWaitHandle signal;
    Engine engine;
    Thread worker;
    Mixer popup,mixer;
    Options options;
    Welcome guide;
    long guideTicket;
    TrayHint hint;
    bool hintPending;
    HwndSource source;
    DispatcherTimer timer;
    Tray tray;
    bool hot;
    System.Windows.Controls.Primitives.Popup context;
    TrayMenu trayPanel;
    Window anchor;
    [STAThread] static void Main(string[] args){
        Program app=null;
        if(args.Contains("/updated")){
            for(int i=0;i<200;i++){
                if(!EventWaitHandle.TryOpenExisting(@"Local\StellaGuardMix.Show",out var old))break;
                old.Dispose();Thread.Sleep(75);
            }
        }
        using(signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\StellaGuardMix.Show",out bool first)){
            if(!first){signal.Set();return;}
            try{
                app=new Program{ShutdownMode=ShutdownMode.OnExplicitShutdown,handoff=Updates.Handoff(args)};
                app.Init();
                if(args.Contains("/rollback")){
                    app.updateTimer.Interval=TimeSpan.FromHours(24);
                    app.Dispatcher.BeginInvoke(new Action(()=>MessageBox.Show(Lang.TheUpdateDidNotFinish,NameText)));
                }
                if(args.Contains("/guide"))app.Dispatcher.BeginInvoke(new Action(app.ShowGuide));
                else if(!args.Contains("/tray"))app.Dispatcher.BeginInvoke(new Action(app.Launch));
                app.Run();
            }catch(Exception) when(app!=null&&app.handoff!=Guid.Empty){return;}
            catch(InvalidDataException e){MessageBox.Show(e.Message,NameText,MessageBoxButton.OK,MessageBoxImage.Warning);}
            catch(Exception e) when(e is IOException||e is UnauthorizedAccessException){
                MessageBox.Show(Lang.CannotStartProtectionCheckFile+e.Message,NameText,MessageBoxButton.OK,MessageBoxImage.Warning);
            }catch(Exception e){MessageBox.Show(e.ToString(),NameText);}
        }
        app?.FinishInstall();
    }
#if TEST
    internal void Smoke(string folder){
        Folder=folder;
        ShutdownMode=ShutdownMode.OnExplicitShutdown;
        using(signal=new EventWaitHandle(false,EventResetMode.AutoReset)){
            Init();
            int step=0;
            var check=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(550)};
            check.Tick+=(s,e)=>{
                try{
                    switch(step++){
                        case 0:
                            if(!tray.Added)throw new Exception("tray");
                            check.Stop();
                            Dispatcher.BeginInvoke(new Action(()=>{
                                if(guide==null)throw new Exception("first launch guide missing");
                                guide.NextButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                                guide.StartButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            }));
                            Launch();check.Start();break;
                        case 1:
                            if(!popup.IsVisible||!engine.View.Settings.GuideSeen)throw new Exception("guide to popup");
                            popup.Hide();
                            if(hint==null||!hint.IsVisible)throw new Exception("first tray hint");
                            hint.Close();Toggle(true);popup.Hide();
                            if(hint!=null)throw new Exception("duplicate tray hint");
                            Menu();break;
                        case 2:
                            if(!context.IsOpen)throw new Exception("context");
                            context.IsOpen=false;Float();break;
                        case 3:
                            if(!mixer.IsVisible)throw new Exception("mixer");
                            Settings();break;
                        case 4:
                            if(!options.IsVisible)throw new Exception("options");
                            Console.WriteLine("Tray, popup, menu, mixer and settings OK");check.Stop();Quit();break;
                    }
                }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;check.Stop();Quit();}
            };
            check.Start();Run();
        }
    }
#endif
    // Opening is a direct event. A class handler also covers detached popup trees.
    internal static void RegisterTips(Engine source){
        EventManager.RegisterClassHandler(typeof(FrameworkElement),ToolTipService.ToolTipOpeningEvent,
            new ToolTipEventHandler((sender,e)=>{if(!source.View.Settings.ShowTips)e.Handled=true;}));
    }
    void Init(){
#if !TEST
        SettingsStore.Migrate(Folder);
        StartUpdateTimer();
#endif
        engine=new Engine(Path.Combine(Folder,"settings.xml"));
        Lang.Mode=engine.View.Settings.Language;
#if !TEST
        try{global::Startup.Migrate(Environment.GetFolderPath(Environment.SpecialFolder.Startup),Exe);}
        catch(Exception e){MessageBox.Show(Lang.CouldNotMigrateTheStartup+e.Message,NameText);}
#endif
        RegisterTips(engine);
        UI.Palette(engine.View.Settings.Theme);
        worker=new Thread(engine.Run){IsBackground=true};worker.SetApartmentState(ApartmentState.MTA);worker.Start();
        source=new HwndSource(new HwndSourceParameters(NameText){WindowStyle=0,Width=0,Height=0});
        tray=new Tray(source.Handle);
        source.AddHook(Hook);
        timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
        timer.Tick+=(s,e)=>{
            Update();
            if(handoff!=Guid.Empty&&!closing&&tray.Added&&worker.IsAlive&&engine.FirstScanComplete&&!engine.View.SaveFailed){
                var id=handoff;handoff=Guid.Empty;
                System.Threading.Tasks.Task.Run(()=>Updates.Confirm(Exe,id));
            }
        };
        timer.Start();
        SessionEnding+=(s,e)=>Quit();
        Update();
        if(engine.SettingsNotice!=null)
            Dispatcher.BeginInvoke(new Action(()=>MessageBox.Show(engine.SettingsNotice,NameText,MessageBoxButton.OK,MessageBoxImage.Warning)));
    }
    void ApplyAppearance(Preferences pref){
        if(pref.Theme!=UI.Theme||pref.Language!=Lang.Mode){
            Lang.Mode=pref.Language;
            hint?.Close();
            if(context!=null)context.IsOpen=false;
            UI.Palette(pref.Theme);
            bool visible=mixer!=null;
            popup?.Close();popup=null;mixer?.Close();if(visible)Float();
            options?.Build();
        }
    }
#if TEST
    internal void TestAppearance(Preferences pref,Options view){options=view;ApplyAppearance(pref);}
#endif
    void Update(){
        var snap=engine.View;var pref=snap.Settings;
        ApplyAppearance(pref);
        if(hot!=pref.Shortcut){
            if(hot)UnregisterHotKey(source.Handle,1);
            hot=pref.Shortcut&&RegisterHotKey(source.Handle,1,0x4007,0x79);
            if(pref.Shortcut&&!hot){
                engine.Edit(p=>p.Shortcut=false);
                MessageBox.Show(Lang.CtrlAltShiftFIs,NameText);
            }
        }
        var d=snap.Rows.FirstOrDefault(r=>r.Default);
        int status=snap.Error!=""?2:snap.Paused?1:0;
        string device=d==null?"":d.Name;
        if(device.Length>52)device=device.Substring(0,51)+"…";
        string tip=!pref.ShowTips?string.Empty:NameText+(snap.Paused?Lang.PausedLabel:"")+
            (d==null?"":"\n"+device+Lang.TrayVolume+d.Level+"%"+(d.Muted?Lang.MuteHint:""))+
            Lang.TraySaved+pref.Rules.Count(x=>x.Memory&&x.Saved>=0)+Lang.Limits+pref.Rules.Count(x=>x.Cap<100)+Lang.CountSuffix+
            (snap.Error==""?"":"\n"+snap.Error);
        tray.Update(tip,status,pref.Wheel,pref.TrayStyle,d==null?0:TrayArt.Band(d.Level,d.Muted));
        trayPanel?.Sync(snap);
        options?.Sync();
        if(guideTicket!=0&&snap.Processed>=guideTicket&&!closing){
            guideTicket=0;
            hintPending=!pref.TrayHintSeen;
            Toggle(true);
        }
        if(signal.WaitOne(0))Launch();
        if(popup!=null&&popup.IsVisible)popup.Refresh();mixer?.Refresh();
    }
    void Launch(){
        if(!engine.View.Settings.GuideSeen)ShowGuide();else Toggle(true);
    }
    void ShowGuide(){
        if(guide!=null){guide.Activate();return;}
        hint?.Close();hintPending=false;
        popup?.Hide();
        var folder=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
#if TEST
        folder=Folder;
#endif
        guide=new Welcome(engine,folder);
        if(options?.IsVisible==true)guide.Owner=options;
        bool start=guide.ShowDialog()==true;
        if(start&&!closing)guideTicket=guide.Ticket;
        guide=null;
    }
    void Toggle(bool show=false){
        if(guide!=null){guide.Activate();return;}
        hint?.Close();
        if(popup==null){
            popup=new Mixer(engine,false,Settings,DeviceSettings);
            popup.IsVisibleChanged+=(s,e)=>{
                if(!hintPending||closing||(bool)e.NewValue||!tray.Added)return;
                hintPending=false;
                var screen=System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper((Mixer)s).Handle);
                hint=new TrayHint(engine.View.Settings.TrayStyle);
                hint.Closed+=(sender,args)=>{if(hint==sender)hint=null;};
                hint.Open(screen.WorkingArea);
                engine.Edit(p=>p.TrayHintSeen=true);
            };
        }
        if(!show&&popup.IsVisible)popup.Hide();else popup.Open();
    }
    void Float(){
        if(mixer==null){mixer=new Mixer(engine,true,Settings,DeviceSettings);mixer.Closed+=(s,e)=>mixer=null;}
        if(mixer.WindowState==WindowState.Minimized)mixer.WindowState=WindowState.Normal;
        mixer.Open();
    }
    void DeviceSettings(){Settings();options.ShowDevices();}
    void Settings(){
        if(options==null){options=new Options(engine,()=>{mixer?.Close();popup?.Hide();},ShowGuide){CheckUpdates=()=>CheckRelease(true)};options.Closed+=(s,e)=>options=null;}
        options.Show();options.WindowState=WindowState.Normal;options.Activate();
    }
    void Menu(){
        hint?.Close();
        if(context!=null&&context.IsOpen){context.IsOpen=false;return;}
        if(anchor==null)anchor=new Window{
            Width=1,Height=1,ShowInTaskbar=false,WindowStyle=WindowStyle.None,
            ResizeMode=ResizeMode.NoResize,Opacity=0,Topmost=true,
            Left=SystemParameters.WorkArea.Right-2,Top=SystemParameters.WorkArea.Bottom-2
        };
        anchor.Show();anchor.Activate();
        SetForegroundWindow(new WindowInteropHelper(anchor).Handle);
        var area=System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
        var scale=PresentationSource.FromVisual(anchor).CompositionTarget.TransformFromDevice.M22;
        var menu=new System.Windows.Controls.Primitives.Popup{
            PlacementTarget=anchor,AllowsTransparency=true,StaysOpen=false,
            Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
        var panel=new TrayMenu(engine,()=>menu.IsOpen=false,Float,Settings,Quit,area.Height*scale-22);
        context=menu;trayPanel=panel;menu.Child=panel;
        menu.Opened+=(s,e)=>panel.Focus();
        menu.Closed+=(s,e)=>{if(menu==context){trayPanel=null;anchor.Hide();}};
        context.IsOpen=true;
    }
    [DllImport("user32")]static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32")]static extern bool RegisterHotKey(IntPtr hwnd,int id,int modifiers,int key);
    [DllImport("user32")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32")]static extern int RegisterWindowMessage(string name);
    readonly int restart=RegisterWindowMessage("TaskbarCreated");
    IntPtr Hook(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==restart)tray.Reset();
        if(msg==0x312)Dispatcher.BeginInvoke(new Action(Float));
        if(msg==Tray.Callback){
            var d=engine.View.Rows.FirstOrDefault(r=>r.Default);
            switch(l.ToInt32()){
                case 0x202:Dispatcher.BeginInvoke(new Action(()=>Toggle()));break;
                case 0x205:Dispatcher.BeginInvoke(new Action(Menu));break;
                case 0x208:if(d!=null)engine.Mute(d);break;
                case 0x20A:if(d!=null)engine.Level(d,d.Level+w.ToInt32()*engine.View.Settings.Step);break;
            }
        }
        return IntPtr.Zero;
    }
    bool closing;
    void Quit(){
        if(closing)return;closing=true;timer.Stop();updateTimer?.Stop();
        hint?.Close();guide?.Close();
        if(context!=null)context.IsOpen=false;
        mixer?.Close();popup?.Close();options?.Close();
        if(hot)UnregisterHotKey(source.Handle,1);
        tray.Dispose();source.Dispose();engine.Stop();worker.Join(3000);Shutdown();
    }
}
class Tray:IDisposable {
    public const int Callback=0x8055;
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Data {
        public int size;public IntPtr window;public int id,flags,message;public IntPtr icon;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string tip;
        public int state,mask;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string info;
        public int timeout;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string title;
        public int extra;public Guid guid;public IntPtr balloon;
    }
    [StructLayout(LayoutKind.Sequential)]struct Key {public int size;public IntPtr window;public int id;public Guid guid;}
    [StructLayout(LayoutKind.Sequential)]struct Rect {public int x,y,right,bottom;}
    [DllImport("shell32",CharSet=CharSet.Unicode)]static extern bool Shell_NotifyIcon(int op,ref Data data);
    [DllImport("shell32")]static extern int Shell_NotifyIconGetRect(ref Key key,out Rect rect);
    [DllImport("user32")]static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32")]static extern bool GetCursorPos(out D.Point p);
    [DllImport("user32")]static extern IntPtr SetWindowsHookEx(int id,MouseProc callback,IntPtr module,int tid);
    [DllImport("user32")]static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32")]static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr w,IntPtr l);
    [DllImport("user32")]static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    [DllImport("kernel32")]static extern IntPtr GetModuleHandle(string module);
    delegate IntPtr MouseProc(int code,IntPtr w,IntPtr l);
    readonly MouseProc wheel;
    IntPtr hook;
    Data data;
    Key key;
    bool added;
    int state=-1;
    public Tray(IntPtr hwnd){
        data=new Data{size=Marshal.SizeOf<Data>(),window=hwnd,id=1,flags=7,message=Callback};
        key=new Key{size=Marshal.SizeOf<Key>(),window=hwnd,id=1};
        wheel=OnWheel;
    }
    bool Inside(D.Point p)=>Shell_NotifyIconGetRect(ref key,out var r)==0&&p.X>=r.x&&p.X<r.right&&p.Y>=r.y&&p.Y<r.bottom;
    IntPtr OnWheel(int code,IntPtr w,IntPtr l){
        if(code>=0&&w.ToInt32()==0x20A&&Inside(new D.Point(Marshal.ReadInt32(l),Marshal.ReadInt32(l,4)))){
            int delta=Marshal.ReadInt32(l,8)>>16;
            PostMessage(data.window,Callback,(IntPtr)Math.Sign(delta),(IntPtr)0x20A);
            return (IntPtr)1;
        }
        return CallNextHookEx(hook,code,w,l);
    }
    public bool Added=>added;
    public void Reset(){added=false;}
    long themeCheck;
    bool light;
    int pixels=32;
    [DllImport("user32")]static extern int GetSystemMetrics(int index);
    public void Update(string tip,int status,bool enableWheel,int style,int band){
        long now=Stopwatch.GetTimestamp();
        if(now>=themeCheck){
            themeCheck=now+Stopwatch.Frequency*3;
            pixels=Math.Max(16,Math.Min(128,GetSystemMetrics(49)));
            try{
                light=Convert.ToInt32(Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0))==1;
            }catch{light=false;}
        }
        int s=(((style*5+band+1)*3+status)*2+(light?1:0))*256+pixels;
        bool hover=enableWheel&&GetCursorPos(out var pos)&&Inside(pos);
        if(hover&&hook==IntPtr.Zero)hook=SetWindowsHookEx(14,wheel,GetModuleHandle(null),0);
        if(!hover&&hook!=IntPtr.Zero){UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}
        if(tip.Length>126)tip=tip.Substring(0,126);
        if(added&&tip==data.tip&&s==state)return;
        data.tip=tip;
        if(state!=s){
            state=s;if(data.icon!=IntPtr.Zero)DestroyIcon(data.icon);
            using(var bmp=TrayArt.Draw(style,band,light,status,pixels)){
                data.icon=bmp.GetHicon();
            }
        }
        added=Shell_NotifyIcon(added?1:0,ref data);
    }
    public void Dispose(){
        if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);
        Shell_NotifyIcon(2,ref data);if(data.icon!=IntPtr.Zero)DestroyIcon(data.icon);
    }
}



