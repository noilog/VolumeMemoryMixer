using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

sealed class TrayHint:Window {
    readonly DispatcherTimer timer=new DispatcherTimer();
    readonly Stopwatch elapsed=new Stopwatch();
    TimeSpan remaining=TimeSpan.FromSeconds(6);
    bool fading,closed;
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr window,out Bounds bounds);
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds {public int Left,Top,Right,Bottom;}
    public TrayHint(int style){
        WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;
        ResizeMode=ResizeMode.NoResize;ShowActivated=false;ShowInTaskbar=false;Topmost=true;
        Width=372;Height=104;UseLayoutRounding=true;FontFamily=new FontFamily("Yu Gothic UI");
        var line=new DockPanel();
        var icon=Welcome.TrayImage(style,32);icon.Margin=new Thickness(0,0,15,0);
        line.Children.Add(icon);
        var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var title=UI.Text(Program.NameText,16,UI.Ink);title.FontWeight=FontWeights.SemiBold;
        title.Margin=new Thickness(0,0,0,5);stack.Children.Add(title);
        stack.Children.Add(UI.Text(Lang.VmmIsRunningInThe,14,UI.Ink));
        stack.Children.Add(UI.Text(Lang.LeftClickTheIconTo,14,UI.Ink));
        line.Children.Add(stack);
        Content=new Border{Child=line,CornerRadius=new CornerRadius(10),Background=UI.Panel,
            BorderBrush=UI.Accent,BorderThickness=new Thickness(1),Padding=new Thickness(16,8,12,8)};
        SourceInitialized+=(s,e)=>((HwndSource)PresentationSource.FromVisual(this)).AddHook(NoActivate);
        timer.Tick+=(s,e)=>{
            timer.Stop();
            if(IsMouseOver||closed)return;
            fading=true;
            if(!SystemParameters.ClientAreaAnimation){Close();return;}
            var fade=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(380));
            fade.Completed+=(a,b)=>{if(fading&&!closed)Close();};
            BeginAnimation(OpacityProperty,fade);
        };
        MouseEnter+=(s,e)=>{
            if(timer.IsEnabled)remaining-=elapsed.Elapsed;
            timer.Stop();fading=false;BeginAnimation(OpacityProperty,null);Opacity=1;
        };
        MouseLeave+=(s,e)=>Resume();
        MouseDown+=(s,e)=>{e.Handled=true;Close();};
        Closed+=(s,e)=>{closed=true;timer.Stop();};
    }
    static IntPtr NoActivate(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==0x21){handled=true;return new IntPtr(3);} // WM_MOUSEACTIVATE, MA_NOACTIVATE
        return IntPtr.Zero;
    }
    void Resume(){
        if(closed||IsMouseOver||timer.IsEnabled)return;
        timer.Interval=remaining>TimeSpan.Zero?remaining:TimeSpan.FromMilliseconds(1);
        elapsed.Restart();timer.Start();
    }
    internal void Open(System.Drawing.Rectangle area){
        Opacity=0;Show();
        var hwnd=new WindowInteropHelper(this).Handle;
        // Moving between monitors can change the native size on the first move.
        for(int i=0;i<2;i++){
            if(!GetWindowRect(hwnd,out var r))break;
            int margin=(int)Math.Round(12*VisualTreeHelper.GetDpi(this).DpiScaleX);
            SetWindowPos(hwnd,IntPtr.Zero,area.Right-margin-(r.Right-r.Left),area.Bottom-margin-(r.Bottom-r.Top),0,0,0x15);
        }
        Opacity=1;
        if(SystemParameters.ClientAreaAnimation){
            var duration=TimeSpan.FromMilliseconds(200);
            var slide=new TranslateTransform();
            ((Border)Content).RenderTransform=slide;
            slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(16,0,duration));
            BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,duration));
        }
        Resume();
    }
}
