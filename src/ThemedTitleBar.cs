using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Runtime.InteropServices;

sealed class ThemedTitleBar {
    readonly Window window;
    public ThemedTitleBar(Window window){
        this.window=window;
        window.SourceInitialized+=(s,e)=>Apply();
    }
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    const int DarkMode=20,BorderColor=34,CaptionColor=35,TextColor=36;
    int titleTheme=-1;
    static int ColorRef(Brush brush){
        var c=((SolidColorBrush)brush).Color;
        return c.R|(c.G<<8)|(c.B<<16);
    }
    public void Apply(){
        var hwnd=new WindowInteropHelper(window).Handle;
        if(hwnd==IntPtr.Zero||titleTheme==UI.Theme)return;
        titleTheme=UI.Theme;
        // Use the native frame so caption buttons, snapping and resize hit tests stay with Windows.
        int dark=((SolidColorBrush)UI.Bg).Color.G<150?1:0;
        int caption=ColorRef(UI.Panel),text=ColorRef(UI.Ink),border=ColorRef(UI.Track);
        DwmSetWindowAttribute(hwnd,DarkMode,ref dark,sizeof(int));
        // Windows versions without custom colors keep their system caption.
        if(DwmSetWindowAttribute(hwnd,CaptionColor,ref caption,sizeof(int))>=0){
            DwmSetWindowAttribute(hwnd,TextColor,ref text,sizeof(int));
            DwmSetWindowAttribute(hwnd,BorderColor,ref border,sizeof(int));
        }
    }
}
