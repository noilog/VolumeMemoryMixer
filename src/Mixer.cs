using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using Drawing=System.Drawing;
using Forms=System.Windows.Forms;

class Mixer:Window {
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds {public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr window,out Bounds bounds);
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
    internal static Drawing.Rectangle FitWindow(Drawing.Rectangle rect,Drawing.Rectangle area){
        int width=Math.Min(rect.Width,area.Width),height=Math.Min(rect.Height,area.Height);
        int x=Math.Max(area.Left,Math.Min(rect.Left,area.Right-width));
        int y=Math.Max(area.Top,Math.Min(rect.Top,area.Bottom-height));
        if(!area.IntersectsWith(rect)){
            x=area.Left+(area.Width-width)/2;y=area.Top+(area.Height-height)/2;
        }
        return new Drawing.Rectangle(x,y,width,height);
    }
    void EnsureVisible(){
        // Use physical pixels throughout, including on displays with different DPI.
        var window=new WindowInteropHelper(this).Handle;
        for(int pass=0;pass<2;pass++){
            if(!GetWindowRect(window,out var b))return;
            var rect=Drawing.Rectangle.FromLTRB(b.Left,b.Top,b.Right,b.Bottom);
            var fit=FitWindow(rect,Forms.Screen.FromHandle(window).WorkingArea);
            if(fit==rect)return;
            if(!SetWindowPos(window,IntPtr.Zero,fit.X,fit.Y,fit.Width,fit.Height,0x14))return;
        }
    }
    readonly Engine engine;
    readonly bool full;
    readonly Action settings,deviceSettings;
    readonly ScrollViewer scroll;
    readonly StackPanel groups=new StackPanel();
    readonly Dictionary<string,Strip> strips=new Dictionary<string,Strip>();
    string layout="";
    public bool Busy;
    System.Windows.Controls.Primitives.Popup menuPopup;
    MixerMenu menuPanel;
#if TEST
    internal MixerMenu PanelForTest=>menuPanel;
    internal void DismissTest(){menuPopup.IsOpen=false;}
#endif
    double bottom,right,maxHeight;
    TextBlock status;
    MixerMetrics metrics;
    readonly System.Windows.Threading.DispatcherTimer peakTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
    void UpdateMeters(){
        var levels=engine.Levels;
        foreach(var pair in strips){
            levels.TryGetValue(pair.Key,out var peak);
            pair.Value.SetPeaks(peak);
        }
    }
    void WatchMeters(){
        bool show=IsVisible&&WindowState!=WindowState.Minimized;
        if(show==peakTimer.IsEnabled)return;
        peakTimer.IsEnabled=show;engine.Watch(show);
        if(!show)foreach(var strip in strips.Values)strip.SetPeaks(default(Peaks));
    }
    public Mixer(Engine engine,bool full,Action settings,Action deviceSettings=null){
        scroll=new ThemedScrollViewer(UI.Bg);
        this.engine=engine;this.full=full;this.settings=settings;this.deviceSettings=deviceSettings??settings;
        peakTimer.Tick+=(s,e)=>UpdateMeters();
        IsVisibleChanged+=(s,e)=>WatchMeters();
        StateChanged+=(s,e)=>WatchMeters();
        Closed+=(s,e)=>{if(menuPopup!=null)menuPopup.IsOpen=false;if(peakTimer.IsEnabled){peakTimer.Stop();engine.Watch(false);}};
        Title=Lang.VolumeMemoryMixerMixer;
        UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        FontFamily=new FontFamily("Yu Gothic UI");FontSize=13;
        var pref=engine.View.Settings;
        if(full){
            new ThemedTitleBar(this);
            Width=pref.Width;Height=pref.Height;MinWidth=380;MinHeight=220;
            Topmost=pref.Pin;WindowStartupLocation=WindowStartupLocation.CenterScreen;
            if(pref.Left!=-99999){
                WindowStartupLocation=WindowStartupLocation.Manual;Left=pref.Left;Top=pref.Top;
            }
            Loaded+=(s,e)=>EnsureVisible();
            groups.Orientation=Orientation.Horizontal;scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;
            scroll.PreviewMouseWheel+=(s,e)=>{
                if(engine.View.Settings.BarWheel||scroll.ScrollableHeight>0||scroll.ScrollableWidth<=0)return;
                if(e.Delta<0)scroll.LineRight();else scroll.LineLeft();
                e.Handled=true;
            };
            Closing+=(s,e)=>{if(WindowState==WindowState.Normal){
                double l=Left,t=Top,w=Width,h=Height;
                engine.Edit(p=>{p.Left=l;p.Top=t;p.Width=w;p.Height=h;});}};
        }else{
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;Topmost=true;
            Width=MixerMetrics.Sizes[pref.MixerSize].Width;Height=150;WindowStartupLocation=WindowStartupLocation.Manual;
            Deactivated+=(s,e)=>Dispatcher.BeginInvoke(new Action(()=>{if(!Busy&&!IsActive)Hide();}));
        }
        KeyDown+=(s,e)=>{if(e.Key==Key.Escape){if(full)Close();else Hide();}};
        scroll.Content=groups;
        var root=new DockPanel();status=UI.Text("",12,UI.Gold);
        status.Margin=new Thickness(12,4,4,4);DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);
        if(full){
            var bar=new DockPanel{Height=40,Margin=new Thickness(12,0,8,0)};
            var gear=UI.Button(UI.Glyph("\uE713"),Lang.Settings,settings,34);
            var pin=UI.Button(UI.Glyph("\uE718",Topmost?UI.Accent:UI.Sub),Lang.AlwaysOnTop,()=>{
                Topmost=!Topmost;bool value=Topmost;engine.Edit(p=>p.Pin=value);
            },34);
            pin.Click+=(s,e)=>pin.Content=UI.Glyph("\uE718",Topmost?UI.Accent:UI.Sub);
            DockPanel.SetDock(gear,Dock.Right);DockPanel.SetDock(pin,Dock.Right);
            bar.Children.Add(gear);bar.Children.Add(pin);
            bar.Children.Add(UI.Text(Lang.MixerRightClickAnApp,13,UI.Sub));
            DockPanel.SetDock(bar,Dock.Top);root.Children.Add(bar);
        }
        root.Children.Add(scroll);
        Content=new Border{Child=root,BorderThickness=new Thickness(1),BorderBrush=UI.Track,Background=UI.Bg};
        Background=UI.Bg;
    }
    public void Open(){
        if(!full){
            var screen=Forms.Screen.FromPoint(Forms.Cursor.Position);
            var area=screen.WorkingArea;
            var handle=new WindowInteropHelper(this).EnsureHandle();
            var source=HwndSource.FromHwnd(handle);
            var matrix=source.CompositionTarget.TransformFromDevice;
            right=(area.Right-8)*matrix.M11;bottom=(area.Bottom-8)*matrix.M22;maxHeight=area.Height*matrix.M22-16;
            Left=right-Width;layout="";
        }
        Refresh();
        Show();Activate();if(!full)scroll.ScrollToEnd();
    }
    public void Refresh(){
        if(menuPanel!=null){menuPanel.Sync(engine.View);return;}
        if(Busy||IsMouseCaptureWithin)return;
        var snap=engine.View;
        var p=snap.Settings;
        var devices=snap.Devices.Where(r=>full||!p.Hidden.Contains(r.Id)).ToList();
        string message=(snap.Paused?Lang.ProtectionPaused:"")+snap.Error;
        status.Text=message;status.Visibility=message==""?Visibility.Collapsed:Visibility.Visible;
        string key=p.MixerSize+";"+p.NameMode+";"+string.Join("\n",devices.Select(d=>d.Id+d.Default+p.Folded.Contains(d.Id)))+";"+
            string.Join("\n",snap.Rows.Select(r=>r.Key))+";"+message;
        // Keep a live edit focused when another application starts or stops.
        bool keepEditor=layout!=key&&strips.Any(pair=>pair.Value.Editing&&snap.Rows.Any(r=>r.Key==pair.Key));
        if(layout!=key&&!keepEditor){
            bool end=scroll.VerticalOffset>=scroll.ScrollableHeight-1;
            metrics=MixerMetrics.Sizes[p.MixerSize];
            if(!full){Width=metrics.Width;Left=right-Width;}
            layout=key;groups.Children.Clear();strips.Clear();
            foreach(var d in devices){
                var group=new StackPanel{Width=full?metrics.Width-16:double.NaN,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,0,full?1:0,0)};
                bool fold=!full&&p.Folded.Contains(d.Id);
                var title=new DockPanel{Height=metrics.Header,LastChildFill=true,ToolTip=d.Name+Lang.RightClickForDeviceSettings};
                title.Background=PointerFeedback.Surface(title,UI.Panel);
                var mark=UI.Glyph(full?"\uE767":fold?"\uE76C":"\uE70D",d.Default?UI.Accent:UI.Sub,metrics.Title-2);
                mark.Margin=new Thickness(12,2,9,0);title.Children.Add(mark);
                var label=UI.Text(d.Name,metrics.Title,d.Default?UI.Accent:UI.Ink);
                label.TextWrapping=TextWrapping.NoWrap;
                label.MaxWidth=(metrics.Width-60)*1.18;
                title.Children.Add(new Viewbox{Child=label,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
                    HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,1,10,0)});
                title.MouseLeftButtonUp+=(s,e)=>{if(full)Details(d);else engine.Edit(a=>UI.Toggle(a.Folded,d.Id));};
                title.MouseRightButtonUp+=(s,e)=>Details(d);
                group.Children.Add(title);Add(group,d);
                if(!fold)foreach(var r in snap.ItemsFor(d.Id))Add(group,r);
                groups.Children.Add(group);
            }
            if(devices.Count==0){
                var b=UI.Button(snap.Rows.Count==0?Lang.LookingForPlaybackDevices:Lang.ChooseDevices, Lang.Settings,settings);
                b.Height=70;groups.Children.Add(b);
            }
            if(!full){
                groups.Measure(new Size(Width-2,double.PositiveInfinity));
                Height=Math.Min(maxHeight>0?maxHeight:740,Math.Ceiling(groups.DesiredSize.Height)+3+(message==""?0:26));
                Top=bottom-Height;
                if(end)scroll.ScrollToEnd();
            }
        }
        foreach(var r in snap.Rows)if(strips.TryGetValue(r.Key,out var bar))bar.Update(r,snap.Processed);
    }
    void Add(StackPanel group,Row row){
        var bar=new Strip(engine,row,Details,metrics);
        strips[row.Key]=bar;group.Children.Add(bar);
    }
    internal void Details(Row r){
        if(Busy)return;
        Busy=true;
        var popup=new System.Windows.Controls.Primitives.Popup{
            PlacementTarget=this,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint,
            AllowsTransparency=true,StaysOpen=false
        };
        var matrix=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).CompositionTarget.TransformFromDevice;
        var area=Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea;
        Action dismiss=()=>popup.IsOpen=false;
        MixerMenu panel=r.Master?(MixerMenu)new DeviceMenu(engine,r,dismiss,deviceSettings):new AppMenu(engine,r,dismiss);
        panel.MaxHeight=Math.Min(620,area.Height*matrix.M22-24);
        popup.Child=panel;menuPanel=panel;menuPopup=popup;
        popup.Opened+=(s,e)=>panel.Focus();
        popup.Closed+=(s,e)=>{
            menuPanel=null;menuPopup=null;Busy=false;
            if(IsVisible&&!IsActive&&!full)Hide();
        };
        popup.IsOpen=true;
    }
}
