#if TEST
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class Check {
    [DllImport("winmm.dll")]static extern int waveOutOpen(out IntPtr h,int id,byte[] format,IntPtr cb,IntPtr instance,int flags);
    [DllImport("winmm.dll")]static extern int waveOutClose(IntPtr h);
    static void Assert(bool ok,string text){if(!ok)throw new Exception(text);Console.WriteLine("OK "+text);}
    static void Logic(string file){
        var a=new Rule{Key="deviceA|game",Cap=20,Memory=true,Saved=7};
        var b=new Rule{Key="deviceB|game",Cap=80,Memory=true,Saved=35};
        var p=new Preferences();p.Rules.Add(a);p.Rules.Add(b);p.Save(file);p=Preferences.Read(file);
        a=p.Get(a.Key);b=p.Get(b.Key);
        var s=new StreamState();var t=new StreamState();
        Assert(s.Decide(a,100,100,false,-1,100,false,out _)==7&&t.Decide(b,100,100,false,-1,100,false,out _)==35,"per-device restore");
        Assert(s.Decide(a,100,599,false,-1,100,false,out _)==7,"repeated reset at 499 ms");
        Assert(s.Decide(a,100,600,false,-1,100,false,out _)==20&&a.Saved==7,"cap still active at 500 ms");
        var free=new Rule{Memory=true,Saved=17};
        var stream=new StreamState();
        Assert(stream.Decide(free,100,9000,false,-1,100,false,out _)==17,"late new session restores immediately");
        Assert(stream.Decide(free,99,9100,false,-1,100,false,out _)==99&&free.Saved==99,"external 99 allowed during guard");
        Assert(stream.Decide(free,100,9499,false,-1,100,false,out _)==99&&free.Saved==99,"external 100 restored at 499 ms");
        Assert(stream.Decide(free,100,9500,false,-1,100,false,out _)==100&&free.Saved==100,"external 100 remembered at 500 ms");
        Assert(t.Decide(b,100,3200,false,-1,100,false,out _)==80&&b.Saved==35,"no reset guard at 3100 ms");
        Assert(s.Decide(a,15,6200,false,-1,100,false,out _)==15&&a.Saved==15,"external adjustment");
        Assert(s.Decide(a,100,6900,false,-1,100,false,out _)==20&&a.Saved==15,"late cap");
        Assert(s.Decide(a,20,7000,false,-1,100,false,out _)==20&&a.Saved==15,"memory preserved");
        a.Background=0;
        Assert(s.Decide(a,20,7200,true,-1,100,false,out _)==0&&a.Saved==15,"background");
        Assert(s.Decide(a,0,7500,false,-1,100,false,out _)==20,"foreground");
        a.Memory=false;
        Assert(s.Decide(a,72,7600,false,-1,100,true,out _)==72,"pause");
        Assert(s.Decide(a,72,7800,false,-1,100,false,out _)==20,"memory off");
        var u=new StreamState();var c=new Rule();
        Assert(u.Decide(c,100,0,false,-1,30,false,out _)==30&&u.Decide(c,100,1,false,-1,30,false,out _)==100,"initial only");
        Assert(new StreamState().Decide(c,100,0,false,-1,100,false,out _)==100,"untouched");
        File.WriteAllText(file,"<Preferences><Rules><Rule><Key>old</Key><Cap>20</Cap><Memory>true</Memory><Saved>7</Saved></Rule></Rules></Preferences>");
        var legacy=Preferences.Read(file);
        Assert(legacy.TrayStyle==new Preferences().TrayStyle,"legacy tray default");
        for(int style=0;style<6;style++){
            legacy.TrayStyle=style;legacy.Save(file);
            Assert(Preferences.Read(file).TrayStyle==style,"save tray "+style);
        }
        Assert(TrayArt.Band(99,true)==-1&&TrayArt.Band(0,false)==0&&TrayArt.Band(33,false)==1&&
            TrayArt.Band(34,false)==2&&TrayArt.Band(66,false)==2&&TrayArt.Band(67,false)==3,"volume bands");
        Assert(legacy.DefaultMemory&&legacy.Get("old").Saved==7&&legacy.Get("old").Cap==20,"legacy upgrade");
        var fresh=legacy.NewRule("new","A","game");
        Assert(fresh.Memory&&new StreamState().Decide(fresh,100,0,false,-1,30,false,out _)==30&&fresh.Saved==30,"default memory and initial cap");
        Assert(!legacy.NewRule("pid:1","A","unknown",false).Memory,"unstable PID excluded");
    }
    static void Shot(Window w,string filename,bool close=true){
        w.Show();w.UpdateLayout();Thread.Sleep(65);w.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
        var bmp=new RenderTargetBitmap((int)w.ActualWidth,(int)w.ActualHeight,96,96,PixelFormats.Pbgra32);
        bmp.Render(w);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
        using(var fs=File.Create(filename+".png"))enc.Save(fs);
        if(close)w.Close();
    }
    static void Menus(string path){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var engine=new Engine(path);
        var device=new Row{Master=true,Key="dev",Id="dev",Name="Monitor A",Level=91,Normal=91,Default=true};
        var row=new Row{Name="Sample Browser",File=Program.Exe,Id="dev",Key="demo",Pid=31,Normal=32,Level=32,
            Rule=new Rule{App="Sample Browser",Key="demo",Device=device.Name,Memory=true,Saved=32,Cap=60,Background=50}};
        engine.View.Rows.Add(device);engine.View.Rows.Add(row);
        Action pump=()=>{Thread.Sleep(120);app.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);};
        for(int i=0;i<5;i++){
            UI.Palette(i);
            engine.View.Settings.MixerSize=new[]{1,1,0,2,1}[i];
            var window=new Mixer(engine,i%2!=0,()=>{});
            window.Open();pump();window.Details(row);pump();
            var panel=(AppMenu)window.PanelForTest;
            Assert(window.Busy&&panel!=null&&panel.IsVisible,"popup open theme "+i);
            Action<string> render=name=>{
                var target=window.PanelForTest;target.UpdateLayout();pump();
                var bmp=new RenderTargetBitmap((int)Math.Ceiling(target.ActualWidth*2),(int)Math.Ceiling(target.ActualHeight*2),192,192,PixelFormats.Pbgra32);
                bmp.Render(target);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
                using(var file=File.Create(name+".png"))enc.Save(file);
            };
            panel.TestActions();pump();
            render("AppMenu-"+i);double h=panel.ActualHeight;
            panel.TestOff();pump();
            Assert(panel.IsVisible&&panel.ActualHeight<h,"switch stays open and collapses");
            if(i==0)render("AppMenu-off");
            window.DismissTest();pump();Assert(!window.Busy,"dismiss");
            device.Name="Monitor A (Display Audio)";
            engine.View.Settings.MixerSize=new[]{1,1,0,2,1}[i];
            window.Details(device);pump();
            var output=(DeviceMenu)window.PanelForTest;
            Assert(output.IsVisible,"device menu "+i);
            render("DeviceMenu-"+i);
            var other=new Row{Master=true,Id=device.Id,Key=device.Key,Name="ヘッドホン (USB Headset Game)",Level=100,Muted=true};
            int index=engine.View.Rows.IndexOf(device);
            engine.View.Rows[index]=other;window.Refresh();
            if(i==1)render("DeviceMenu-muted");
            engine.View.Rows[index]=device;window.Refresh();
            output.TestSwitches();engine.ApplyTestEdits();window.Refresh();
            Assert(engine.View.Settings.Hidden.Contains(device.Id)&&engine.View.Settings.TrayPins.Contains(device.Id),"hide and pin");
            output.TestSwitches();engine.ApplyTestEdits();window.Refresh();
            Assert(!engine.View.Settings.Hidden.Contains(device.Id)&&!engine.View.Settings.TrayPins.Contains(device.Id),"show and unpin");
            engine.View.Rows.Remove(device);window.Refresh();pump();
            Assert(!window.Busy,"close on disconnect");engine.View.Rows.Add(device);
            window.Close();
        }
    }
    static void PopupScroll(string path){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var engine=new Engine(path);
        var snap=engine.View;
        for(int n=0;n<18;n++){
            string id=n.ToString();
            snap.Rows.Add(new Row{Master=true,Id=id,Key=id,Name="スピーカー "+id,Level=51,Normal=51});
            snap.Rows.Add(new Row{SystemSound=true,Id=id,Key=id+"sys",Name="システム サウンド",Level=100,Normal=100,Rule=new Rule()});
        }
        for(int theme=0;theme<5;theme++)for(int size=0;size<3;size++){
            UI.Palette(theme);snap.Settings.MixerSize=size;
            var w=new Mixer(engine,false,()=>{});w.Open();w.Height=390;
            Action pump=()=>{w.UpdateLayout();app.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);};
            pump();
            var scroll=Children(w).OfType<System.Windows.Controls.ScrollViewer>().First();
            var bar=Children(scroll).OfType<System.Windows.Controls.Primitives.ScrollBar>().First(x=>x.IsVisible);
            if(Math.Abs(bar.ActualWidth-14)>0.6||bar.Background!=UI.Bg)throw new Exception("Unexpected scrollbar "+bar.ActualWidth+" "+bar.Background);
            var track=(System.Windows.Controls.Primitives.Track)bar.Template.FindName("PART_Track",bar);
            if(track.Thumb.Background!=UI.Sub||track.Thumb.Foreground!=UI.Accent||track.Thumb.ActualHeight<=0)throw new Exception("thumb");
            scroll.ScrollToTop();pump();
            if(theme==0&&size==1){
                var meter=Children(w).OfType<Meter>().First();
                Action wheel=()=>meter.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice,0,-120){RoutedEvent=Mouse.MouseWheelEvent});
                snap.Settings.BarWheel=false;wheel();pump();
                Assert(scroll.VerticalOffset>0,"bar wheel off scrolls list");
                scroll.ScrollToTop();pump();snap.Settings.BarWheel=true;wheel();pump();
                Assert(scroll.VerticalOffset==0,"bar wheel on handles wheel");
                var dim=new Row{Normal=16,Level=8,Dimmed=true,Rule=new Rule{Cap=20}};
                var hint=Meter.DimInfo(dim);
                Assert(hint.Contains("16%")&&hint.Contains("8%")&&hint.Contains("20%"),"dim tooltip values");
            }
            System.Windows.Controls.Primitives.ScrollBar.PageDownCommand.Execute(null,track.IncreaseRepeatButton);pump();
            if(scroll.VerticalOffset<=0)throw new Exception("page down");
            System.Windows.Controls.Primitives.ScrollBar.PageUpCommand.Execute(null,track.DecreaseRepeatButton);pump();
            if(scroll.VerticalOffset!=0)throw new Exception("page up");
            track.Thumb.RaiseEvent(new System.Windows.Controls.Primitives.DragDeltaEventArgs(0,12){
                RoutedEvent=System.Windows.Controls.Primitives.Thumb.DragDeltaEvent});
            pump();
            if(scroll.VerticalOffset<=0)throw new Exception("thumb drag");
            scroll.ScrollToVerticalOffset(scroll.ScrollableHeight/2);pump();
            if(size==1)Shot(w,"PopupScroll-"+theme);else w.Close();
        }
        snap.Rows.RemoveRange(2,snap.Rows.Count-2);
        var small=new Mixer(engine,false,()=>{});small.Open();small.UpdateLayout();
        Assert(!Children(small).OfType<System.Windows.Controls.Primitives.ScrollBar>().Any(b=>b.IsVisible),"short list hides scrollbar");
        small.Close();Console.WriteLine("Popup scroll OK");
    }
    [DllImport("user32.dll")]
    static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
    [StructLayout(LayoutKind.Sequential)]
    struct FrameRect {public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hwnd,out FrameRect bounds);
    static void CaptureFrame(IntPtr handle,int theme,string prefix="Frame-"){
        if(!GetWindowRect(handle,out var bounds))throw new Exception("frame bounds");
        using(var bmp=new System.Drawing.Bitmap(bounds.Right-bounds.Left,bounds.Bottom-bounds.Top)){
            using(var g=System.Drawing.Graphics.FromImage(bmp)){
                var dc=g.GetHdc();
                try{if(!PrintWindow(handle,dc,2))throw new Exception("frame capture");}finally{g.ReleaseHdc(dc);}
            }
            var actual=bmp.GetPixel(bmp.Width/2,16);
            var expected=((SolidColorBrush)UI.Panel).Color;
            if(Environment.OSVersion.Version.Build>=22000&&
                Math.Abs(actual.R-expected.R)+Math.Abs(actual.G-expected.G)+Math.Abs(actual.B-expected.B)>6)
                throw new Exception("caption mismatch "+theme+" "+actual);
            bmp.Save(prefix+theme+".png",System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static void MixerFrame(string path){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var engine=new Engine(path);
        var snap=engine.View;
        foreach(string device in new[]{"Monitor A","Digital Output","スピーカー","ヘッドホン"}){
            snap.Rows.Add(new Row{Id=device,Key=device,Master=true,Name=device,Normal=65,Level=65,Default=device=="ヘッドホン"});
            for(int i=0;i<8;i++){
                int level=10+i*11;
                snap.Rows.Add(new Row{Id=device,Key=device+"|"+i,Name="アプリ "+i,File=Program.Exe,SystemSound=i==0,
                    Normal=level,Level=level,Rule=new Rule{Cap=i==1?40:100}});
            }
        }
        for(int theme=0;theme<5;theme++){
            UI.Palette(theme);
            var w=new Mixer(engine,true,()=>{}){Width=760,Height=375};
            w.Open();
            Action pump=()=>{w.UpdateLayout();app.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);};
            pump();Thread.Sleep(100);pump();
            var viewer=Children(w).OfType<ThemedScrollViewer>().Single();
            var bars=Children(viewer).OfType<System.Windows.Controls.Primitives.ScrollBar>().Where(x=>x.IsVisible).ToArray();
            if(bars.Length!=2)throw new Exception("both mixer bars required");
            CaptureFrame(new System.Windows.Interop.WindowInteropHelper(w).Handle,theme,"MixerFrame-");
            foreach(var bar in bars){
                bool v=bar.Orientation==Orientation.Vertical;
                var track=(System.Windows.Controls.Primitives.Track)bar.Template.FindName("PART_Track",bar);
                if(track.Thumb.Background!=UI.Sub||track.Thumb.Foreground!=UI.Accent||bar.Background!=UI.Bg||
                    Math.Abs((v?bar.ActualWidth:bar.ActualHeight)-14)>.6)throw new Exception("mixer scrollbar style");
                Func<double> offset=()=>v?viewer.VerticalOffset:viewer.HorizontalOffset;
                var next=track.IncreaseRepeatButton;
                var prev=track.DecreaseRepeatButton;
                ((RoutedCommand)next.Command).Execute(null,next);pump();
                if(offset()<=0)throw new Exception("page forward");
                ((RoutedCommand)prev.Command).Execute(null,prev);pump();
                if(offset()!=0)throw new Exception("page back");
                track.Thumb.RaiseEvent(new System.Windows.Controls.Primitives.DragDeltaEventArgs(v?0:16,v?16:0){
                    RoutedEvent=System.Windows.Controls.Primitives.Thumb.DragDeltaEvent});
                pump();if(offset()<=0)throw new Exception("drag "+bar.Orientation);
            }
            w.Height=640;pump();
            Assert(viewer.ScrollableHeight==0&&viewer.ScrollableWidth>0,"horizontal only theme "+theme);
            w.Close();
        }
    }
    static void SettingsFrame(string path){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var engine=new Engine(path);
        UI.Palette(0);
        var w=new Options(engine){Width=740,Height=475};
        w.Navigate(1);w.Show();
        var handle=new System.Windows.Interop.WindowInteropHelper(w).Handle;
        Action pump=()=>{w.UpdateLayout();app.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);};
        for(int t=0;t<5;t++){
            UI.Palette(t);engine.View.Settings.Theme=t;w.Build();pump();
            Thread.Sleep(100);pump();CaptureFrame(handle,t);
            var scrolls=Children(w).OfType<ThemedScrollViewer>().ToArray();
            if(scrolls.Length!=2)throw new Exception("settings scroll areas");
            foreach(var v in scrolls){
                var bar=Children(v).OfType<System.Windows.Controls.Primitives.ScrollBar>().Single(x=>x.IsVisible);
                if(bar.Background!=(v==scrolls[0]?UI.Panel:UI.Bg)||bar.Foreground!=UI.Sub||bar.BorderBrush!=UI.Accent)throw new Exception("scroll colors");
                v.ScrollToBottom();pump();
                if(v.VerticalOffset<=0)throw new Exception("scroll range");
            }
            Console.WriteLine("Settings frame and both scrollbars OK "+t);
        }
        double left=w.Left,top=w.Top;
        w.Left+=10;w.Top+=10;w.Width+=100;w.Height+=100;pump();
        Assert(w.Left>left&&w.Top>top,"move");
        Assert(w.ActualWidth>800&&w.ActualHeight>550,"resize");
        w.WindowState=WindowState.Maximized;pump();
        Assert(w.WindowState==WindowState.Maximized,"maximize");
        w.WindowState=WindowState.Normal;pump();
        Assert(w.WindowState==WindowState.Normal,"restore");
        w.Close();
    }
    static void SettingsShots(string path){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var engine=new Engine(path);
        Program.RegisterTips(engine);
        engine.Edit(p=>{p.Initial=30;p.Rules.Add(new Rule{App="Game",Device="Monitor A",Key="demo",Memory=true,Saved=7,Cap=20});});
        engine.ApplyTestEdits();
        foreach(var n in new[]{"Monitor A (Display Audio)","ヘッドセット イヤフォン (USB Headset Voice)","スピーカー (USB Audio Adapter)"})
            engine.View.Rows.Add(new Row{Name=n,Master=true,Id=n,Key=n,Default=n.StartsWith("Monitor")});
        for(int i=0;i<8;i++){
            UI.Palette(0);
            var w=new Options(engine);w.Navigate(i);Shot(w,"Options-"+i);
        }
        for(int t=0;t<5;t++){
            UI.Palette(t);
            engine.View.Settings.Theme=t;engine.View.Settings.MixerSize=t%3;
            var w=new Options(engine){Width=740,Height=500};w.Navigate(1);Shot(w,"Theme-"+t);
        }
        var win=new Options(engine);win.Navigate(3);win.Show();win.UpdateLayout();
        Action<string> hit=name=>{
            var b=Children(win).OfType<System.Windows.Controls.Button>().FirstOrDefault(x=>System.Windows.Automation.AutomationProperties.GetName(x)==name);
            if(b==null)throw new Exception("Missing settings control: "+name);
            b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            engine.ApplyTestEdits();win.Sync();win.UpdateLayout();
        };
        var input=Children(win).OfType<System.Windows.Controls.TextBox>().First();
        input.Focus();input.Text="18";Children(win).OfType<SettingBar>().First().Focus();
        engine.ApplyTestEdits();Assert(Preferences.Read(path).Initial==18,"direct input persisted");
        hit(Lang.StartupLimit);Assert(engine.View.Settings.Initial==100,"disable initial cap");
        win.Build();win.UpdateLayout();
        hit(Lang.StartupLimit);Assert(engine.View.Settings.Initial==18,"restore initial cap");
        hit(Lang.AppSettings);hit("Game"+Lang.SettingsLabel);
        engine.Edit(p=>{var r=p.Get("demo");r.Saved=15;r.Cap=50;});
        engine.ApplyTestEdits();win.Sync();win.UpdateLayout();
        Assert(Children(win).OfType<TextBlock>().Any(t=>t.Text.Contains(Lang.SavedLabel+"15%")&&t.Text.Contains(Lang.LimitSummary.TrimStart()+"50%"))&&
            Children(win).OfType<SettingBar>().First().Value==50,"live volume and cap while expanded");
        Shot(win,"LiveSync",false);
        var capInput=Children(win).OfType<TextBox>().First(x=>x.Text=="50");
        capInput.Focus();capInput.Text="42";
        engine.Edit(p=>p.Get("demo").Saved=13);engine.ApplyTestEdits();win.Sync();
        Assert(capInput.Text=="42"&&capInput.IsKeyboardFocused,"keep live numeric edit");
        Children(win).OfType<SettingBar>().First().Focus();engine.ApplyTestEdits();win.Sync();win.UpdateLayout();
        Assert(Children(win).OfType<TextBlock>().Any(t=>t.Text.Contains(Lang.SavedLabel+"13%")&&t.Text.Contains(Lang.LimitSummary.TrimStart()+"42%")),"sync after numeric edit");
        Children(win).OfType<SettingBar>().First().Set(32);engine.ApplyTestEdits();
        Assert(Preferences.Read(path).Get("demo").Cap==32,"edit offline cap");
        hit(Lang.RememberVolume);Assert(Preferences.Read(path).Get("demo").Saved==-1,"forget offline");
        hit(Lang.Outputs);var id=engine.View.Devices.First().Id;hit(id+Lang.PinLabel);hit(id+Lang.ShowLabel);
        Assert(engine.View.Settings.TrayPins.Contains(id)&&engine.View.Settings.Hidden.Contains(id),"devices");
        hit(Lang.TrayControls);hit(Lang.ScrollOverVolumeSliders);
        Assert(!Preferences.Read(path).BarWheel&&Preferences.Read(path).Wheel,"separate persisted wheel switches");
        hit(Lang.General);
        Func<bool> blocked=()=>{
            var args=(ToolTipEventArgs)Activator.CreateInstance(typeof(ToolTipEventArgs),
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,new object[]{true},null);
            new Button{ToolTip="test"}.RaiseEvent(args);
            return args.Handled;
        };
        Assert(engine.View.Settings.ShowTips,"tips default on");
        hit(Lang.ShowTooltips);Assert(!Preferences.Read(path).ShowTips,"tips disabled and persisted");
        Assert(blocked(),"suppress tooltip opening");
        hit(Lang.ShowTooltips);Assert(Preferences.Read(path).ShowTips,"tips reenabled");
        Assert(!blocked(),"allow tooltip opening again");
        hit(Lang.Appearance);hit(Lang.Large);hit(Lang.Night);
        Assert(engine.View.Settings.MixerSize==2&&engine.View.Settings.Theme==3,"preview settings");
        hit(Lang.Data);hit(Lang.OpenAppSettings);hit(Lang.SelectToDelete);
        engine.Edit(p=>p.Rules.Add(new Rule{App="Sample Chat",Device="Monitor",Key="chat"}));
        engine.ApplyTestEdits();win.Sync();win.UpdateLayout();
        var query=Children(win).OfType<TextBox>().First();
        query.Text="Game";win.UpdateLayout();
        Children(win).OfType<CheckBox>().Single().IsChecked=true;
        query.Text="Sample Chat";win.UpdateLayout();
        var filtered=Children(win).OfType<CheckBox>().ToArray();
        Assert(filtered.Length==2&&filtered[0].IsChecked==true&&filtered[1].IsChecked==false,"selection pinned above search");
        Shot(win,"SearchPinned",false);
        engine.Edit(p=>p.Get("demo").Cap=45);engine.ApplyTestEdits();win.Sync();win.UpdateLayout();
        Assert(query.Text=="Sample Chat"&&Children(win).OfType<CheckBox>().First().IsChecked==true,"retain search and selection across sync");
        query.Text="Game";win.UpdateLayout();
        Assert(Children(win).OfType<CheckBox>().Single().IsChecked==true,"no duplicate in search");
        query.Text="Sample Chat";win.UpdateLayout();
        Children(win).OfType<CheckBox>().First().IsChecked=false;win.UpdateLayout();
        Assert(Children(win).OfType<CheckBox>().Single().IsChecked==false,"uncheck restores filter");
        query.Text="";win.UpdateLayout();
        Children(win).OfType<CheckBox>().First().IsChecked=true;
        hit(Lang.DeselectAll);
        Assert(Children(win).OfType<CheckBox>().All(c=>c.IsChecked==false),"clear selection");
        engine.Edit(p=>p.Rules.RemoveAll(r=>r.Key=="chat"));engine.ApplyTestEdits();win.Sync();win.UpdateLayout();
        var box=Children(win).OfType<CheckBox>().Single();
        var mark=Children(box).OfType<System.Windows.Shapes.Path>().Single();
        Assert(!mark.IsVisible,"unchecked indicator");
        box.IsChecked=true;box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        Assert(mark.IsVisible,"checked indicator");
        win.ConfirmTest=message=>false;
        hit(Lang.ClearAllSettings);
        Assert(Preferences.Read(path).Get("demo")!=null,"cancel deletion");
        win.ConfirmTest=message=>true;
        hit(Lang.ClearAllSettings);
        Assert(Preferences.Read(path).Get("demo")==null&&win.IsEnabled,"delete selected rule");
        hit(Lang.Data);hit(Lang.ResetButKeepApps);
        Assert(Preferences.Read(path).Theme==0&&win.IsEnabled,"reset settings UI");
        string warning=null;
        win.ImportWarningTest=s=>warning=s;
        var incoming=new Preferences{Initial=15};
        using(var locked=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
            win.ImportSettings(incoming);
            Assert(!win.IsEnabled&&win.IsVisible,"wait for import");
            engine.ApplyTestEdits();win.Sync();
        }
        Assert(win.IsVisible&&win.IsEnabled&&warning!=null&&warning.Contains(Lang.ImportCanceledBecauseSettingsCould.Trim())&&engine.View.Settings.Initial==100,"failed import leaves UI open");
        win.ImportSettings(incoming);engine.ApplyTestEdits();win.Sync();
        Assert(!win.IsVisible&&Preferences.Read(path).Initial==15,"import retry closes after save");
        var preview=new StackPanel{Width=280};
        for(int i=0;i<5;i++){
            UI.Palette(i);
            var pair=new StackPanel{Orientation=Orientation.Horizontal,Background=UI.Panel};
            foreach(bool on in new[]{false,true}){
                var sample=Options.SelectionBox(UI.Text(on?"選択済み":"未選択",14),on);
                sample.Width=128;sample.Margin=new Thickness(10,0,0,0);pair.Children.Add(sample);
            }
            preview.Children.Add(pair);
        }
        Shot(new Window{Content=preview,SizeToContent=SizeToContent.WidthAndHeight,WindowStyle=WindowStyle.None,ShowInTaskbar=false},"SelectionPreview");
        Console.WriteLine("Settings pages OK");
    }
    static System.Collections.Generic.IEnumerable<DependencyObject> Children(DependencyObject element){
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(element);i++){
            var child=VisualTreeHelper.GetChild(element,i);yield return child;
            foreach(var sub in Children(child))yield return sub;
        }
    }
    static void Feedback(string path){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var engine=new Engine(path);
        Action pump=()=>{
            var elapsed=Stopwatch.StartNew();
            do{app.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);Thread.Sleep(10);}while(elapsed.ElapsedMilliseconds<160);
        };
        Action<UIElement,bool> hover=(element,on)=>element.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){
            RoutedEvent=on?Mouse.MouseEnterEvent:Mouse.MouseLeaveEvent});
        for(int theme=0;theme<5;theme++){
            UI.Palette(theme);
            var stack=new StackPanel();
            var w=new Window{Content=stack,SizeToContent=SizeToContent.WidthAndHeight,WindowStyle=WindowStyle.None,
                Background=UI.Bg,ShowInTaskbar=false,Left=0,Top=0};
            var metrics=MixerMetrics.Sizes[1];stack.Width=metrics.Width;
            var row=new Row{Master=true,Name="スピーカー",Level=51,Normal=51};
            var sys=new Row{SystemSound=true,Name="システム サウンド",Level=72,Normal=72,Rule=new Rule()};
            var strips=new[]{row,row,sys,sys,sys}.Select(r=>new Strip(engine,r,x=>{},metrics)).ToArray();
            foreach(var strip in strips)stack.Children.Add(strip);
            var button=UI.Button(UI.Text("デバイス設定",15),"test",()=>{});
            button.Background=UI.Panel;button.Height=42;stack.Children.Add(button);
            var setting=new SettingBar(0,100,35);stack.Children.Add(setting);
            var diamond=new DiamondSlider(30,n=>{}){Height=36};stack.Children.Add(diamond);
            w.Show();w.UpdateLayout();pump();
            UIElement[] targets={strips[1],strips[1].Children[0],strips[3],strips[3].Children[2],strips[4],strips[4].Children[1],button,setting,diamond};
            foreach(var item in targets)hover(item,true);
            pump();
            Func<Button,double> opacity=b=>((Border)b.Template.FindName("HoverLayer",b)).Opacity;
            if(opacity(button)<.99||opacity((Button)strips[3].Children[2])<.99)throw new Exception("overlay missing");
            if(Children(w).OfType<FrameworkElement>().Any(c=>c.Cursor==Cursors.Hand))throw new Exception("hand");
            foreach(var i in new[]{1,3}){
                var a=((SolidColorBrush)strips[i-1].Background).Color.G;
                var b=((SolidColorBrush)strips[i].Background).Color.G;
                if(a<150?b<=a:b>=a)throw new Exception("wrong contrast");
            }
            foreach(var slider in new UIElement[]{setting,diamond,strips[4].Children[1]})
                if(PointerFeedback.Amount(slider)<.99)throw new Exception("slider hover");
            var image=new RenderTargetBitmap((int)stack.ActualWidth,(int)stack.ActualHeight,96,96,PixelFormats.Pbgra32);
            image.Render(stack);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
            using(var file=File.Create("Feedback-"+theme+".png"))png.Save(file);
            foreach(var item in targets)hover(item,false);
            pump();
            Assert(opacity(button)==0&&PointerFeedback.Amount(setting)==0&&((SolidColorBrush)strips[3].Background).Color==((SolidColorBrush)UI.Bg).Color,"hover and restore theme "+theme);
            w.Close();
        }
    }
    static void DirectInput(string path){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var engine=new Engine(path);
        var view=engine.View;
        view.Rows.Add(new Row{Master=true,Id="a",Key="a",Name="スピーカー",Level=63,Normal=63,Default=true});
        view.Rows.Add(new Row{SystemSound=true,Id="a",Key="sys",Name="システム サウンド",Level=100,Normal=100,Rule=new Rule()});
        view.Rows.Add(new Row{Id="a",Key="app",Name="Game",File=Program.Exe,Level=7,Normal=7,Rule=new Rule{Cap=20}});
        for(int i=0;i<6;i++){
            UI.Palette(i%5);view.Settings.MixerSize=i%3;
            var w=new Mixer(engine,i>=3,()=>{});w.Open();w.UpdateLayout();
            foreach(var strip in Children(w).OfType<Strip>().ToList()){
                var meter=(Meter)strip.Children[1];
                var button=(Button)strip.Children[2];
                var label=(TextBlock)button.Content;
                Func<TextBox> edit=()=>{
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
                    var box=strip.Children.OfType<TextBox>().Single();
                    if(!box.IsKeyboardFocused||box.SelectionLength!=box.Text.Length)throw new Exception("initial selection");
                    return box;
                };
                var input=edit();
                Action<Key> key=k=>input.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(input),0,k){RoutedEvent=Keyboard.PreviewKeyDownEvent});
                var before=label.Text;
                input.Text="85";w.Refresh();key(Key.Escape);
                if(strip.Editing||label.Text!=before||!w.IsVisible)throw new Exception("cancel");
                edit();input.Text="101";key(Key.Enter);
                if(!strip.Editing||label.Text!=before)throw new Exception("range validation");
                input.Text="１５";key(Key.Enter);
                if(strip.Editing||label.Text!="15")throw new Exception("enter");
                edit();input.Text="100";meter.Focus();
                if(strip.Editing||label.Text!=(meter.Row.Name=="Game"?"20":"100"))throw new Exception("focus change / cap");
                edit();input.Text="0";key(Key.Enter);
                if(label.Text!="0")throw new Exception("zero");
            }
            if(i<3){
                var first=Children(w).OfType<Strip>().First();
                ((Button)first.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var field=first.Children.OfType<TextBox>().Single();
                field.Text="100";field.CaretIndex=3;
                Shot(w,"DirectEntry-"+i);
            }else w.Close();
            Console.WriteLine("Direct entry OK "+i);
        }
    }
    static void Names(string path){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var engine=new Engine(path);
        var snap=engine.View;
        snap.Rows.Add(new Row{Master=true,Name="スピーカー",Key="out",Id="out",Level=65,Normal=65,Default=true});
        var game=new Row{Name="game",Key="out|game",Id="out",File=Program.Exe,Pid=1,Level=7,Normal=7,
            Rule=new Rule{App="game",Key="out|game",Device="スピーカー",Memory=true,Saved=7,Cap=20}};
        snap.Rows.Add(game);
        snap.Rows.Add(new Row{Name="システム サウンド",Key="out|system",Id="out",SystemSound=true,Level=100,Normal=100,Rule=new Rule()});
        UI.Palette(0);
        var host=new Mixer(engine,false,()=>{});host.Open();
        Action pump=()=>{host.UpdateLayout();app.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);};
        pump();host.Details(game);pump();
        var panel=host.PanelForTest;
        Action<string> click=name=>{
            Children(panel).OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetName(b)==name)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));pump();
        };
        click("アプリ名を変更");
        var editor=Children(panel).OfType<TextBox>().Single();
        editor.Text="  サンプルゲーム  ";click("保存");engine.ApplyTestEdits();host.Close();
        var saved=Preferences.Read(path);
        Assert(saved.DisplayName("other|game","game")=="サンプルゲーム"&&saved.DisplayName("out|other","other")=="other"&&saved.Rules.Count==0,"alias independent from device and rules");
        game.Alias=saved.DisplayName(game.Key,null);
        for(int mode=0;mode<3;mode++){
            for(int size=0;size<3;size++){
                int m=mode,n=size;engine.Edit(p=>{p.NameMode=m;p.MixerSize=n;});engine.ApplyTestEdits();
                if(Preferences.Read(path).NameMode!=mode)throw new Exception("mode");
                var win=new Mixer(engine,false,()=>{});win.Open();win.UpdateLayout();
                var bar=Children(win).OfType<Strip>().Last();
                var meter=(Meter)bar.Children[1];
                var start=meter.TranslatePoint(new Point(),bar);
                if(mode==2)bar.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseEnterEvent});
                win.UpdateLayout();
                if(start!=meter.TranslatePoint(new Point(),bar))throw new Exception("slider moved");
                if(Children(bar).OfType<TextBlock>().Any(t=>t.Text==game.Alias&&t.IsVisible)!=(mode!=0))throw new Exception("caption");
                Shot(win,"Names-"+mode+"-"+size);
            }
            var options=new Options(engine);options.Navigate(1);Shot(options,"PreviewNames-"+mode);
        }
        var full=new Mixer(engine,true,()=>{});full.Open();full.UpdateLayout();
        foreach(int mode in new[]{1,2,0}){
            engine.Edit(p=>p.NameMode=mode);engine.ApplyTestEdits();full.Refresh();full.UpdateLayout();
            var strip=Children(full).OfType<Strip>().Last();
            if(Children(strip).OfType<TextBlock>().Any(t=>t.Text==game.Alias)!=(mode!=0))throw new Exception("floating mixer name mode");
        }
        full.Close();
        engine.Edit(p=>p.Rename(game.Key,""));engine.ApplyTestEdits();
        Assert(Preferences.Read(path).Aliases.Count==0,"restore app name");
    }
    static void Screens(string path){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        UI.Palette(0);var e=new Engine(path);
        var view=e.View;
        foreach(var id in new[]{"Digital Output (Digital Audio)","Monitor A (Display Audio)"}){
            view.Rows.Add(new Row{Master=true,Id=id,Name=id,Key=id,Level=63,Normal=63,Default=id.StartsWith("Monitor")});
            int i=0;
            foreach(var name in new[]{"Game","Browser","Music"}){
                int n=new[]{7,45,65}[i++];
                view.Rows.Add(new Row{Id=id,Key=id+name,Name=name,Pid=i,File=i==1?Program.Exe:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),Normal=n,Level=n,Rule=new Rule{Cap=i==1?20:100,Saved=n,Memory=i==1}});
            }
            bool muted=id.StartsWith("Monitor");
            var sys=new Row{Id=id,Key=id+"|system",Name="システム サウンド",SystemSound=true,Pid=muted?1234:0,Muted=muted,Normal=100,Level=100,Rule=new Rule()};
            view.Rows.Add(sys);
            Assert(view.ItemsFor(id).First()==sys&&view.ItemsFor(id).Skip(1).First().Name=="Game","system first PID "+sys.Pid);
            Assert(UI.Icon(sys) is System.Windows.Controls.Image pc&&pc.Source is DrawingImage&&pc.Source.IsFrozen,"desktop PC icon");
        }
        Assert(view.Settings.MixerSize==1,"standard default");
        foreach(var metrics in MixerMetrics.Sizes){
            foreach(var r in view.Rows.Take(2)){
                var bar=new Strip(e,r,x=>{},metrics);
                var slider=(Meter)bar.Children[1];
                var label=bar.Children[2] as System.Windows.Controls.TextBlock??
                    (System.Windows.Controls.TextBlock)((System.Windows.Controls.Button)bar.Children[2]).Content;
                slider.Adjust(0);
                Assert(label.Text=="0","immediate zero");
                slider.Adjust(87);
                bar.Update(r,0);
                Assert(label.Text==(r.Master?"87":"20"),"immediate capped value, stale snapshot ignored");
                bar.Update(r,long.MaxValue);
                Assert(label.Text==r.Level.ToString(),"resync after acknowledgement");
                if(!r.Master){
                    Assert(bar.Children[2] is System.Windows.Controls.Button,"app number is editable");
                    slider.Adjust(20);slider.Adjust(12);
                    Assert(label.Text=="12"&&r.Rule.Cap==20,"moving off marker adjusts volume only");
                    bar.Update(r,long.MaxValue);
                    Assert(label.Text=="7","return to volume");
                }
            }
        }
        foreach(var row in view.Rows)e.Levels[row.Key]=new Peaks{Left=.66f,Right=.41f};
        view.Rows.First(x=>x.Master).Muted=true;
        view.Rows.First(x=>x.Name=="Browser").Muted=true;
        foreach(var r in view.Rows.Where(x=>x.Muted))Assert(((System.Windows.Controls.TextBlock)UI.MixerIcon(r,25).Children[1]).Text=="\uE74F","mute speaker "+r.Name);
        foreach(int size in new[]{0,2,1}){
            view.Settings.MixerSize=size;
            view.Settings.Save(path);
            Assert(Preferences.Read(path).MixerSize==size,"saved size "+size);
            var popup=new Mixer(e,false,()=>{});popup.Open();Shot(popup,new[]{"popup-small","popup","popup-large"}[size]);
        }
        var mixer=new Mixer(e,true,()=>{});mixer.Open();Shot(mixer,"mixer");
        Shot(new Options(e),"settings");
        var options=new Options(e);
        options.Navigate(5);
        Shot(options,"TraySettings");
        Console.WriteLine("UI rendered");
    }
    // Direct Core Audio write from a separate client. Restrict to this test PID.
    static void External(int pid){
        if(pid!=Process.GetCurrentProcess().Id)throw new Exception("unexpected PID");
        var devices=(Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
        devices.Default(0,0,out var ep);var manager=Native.Activate<Manager>(ep);
        manager.Enumerate(out var list);list.Count(out int count);
        bool wrote=false;
        for(int i=0;i<count;i++){
            list.Item(i,out var s);
            var ctrl=(Control2)s;ctrl.Pid(out int other);
            if(other==pid){((Volume)s).Set(1f,IntPtr.Zero);wrote=true;}
            Native.Release(s);
        }
        Native.Release(list);Native.Release(manager);Native.Release(ep);Native.Release(devices);
        Assert(wrote,"external reset to 100%");
    }
    static void GuardTest(string file,bool coexist){
        var e=new Engine(file,Process.GetCurrentProcess().ProcessName);
        var thread=new Thread(e.Run){IsBackground=true};
        thread.SetApartmentState(ApartmentState.MTA);thread.Start();
        int pid=Process.GetCurrentProcess().Id;
        IntPtr h=IntPtr.Zero;
        Func<Row> current=()=>e.View.Rows.FirstOrDefault(x=>!x.Master&&x.Pid==pid);
        int initial=-1;
        try{
            Thread.Sleep(5800);
            int scans=e.Scans;
            Thread.Sleep(1700);
            Console.WriteLine($"idle scans={e.Scans-scans} registered={e.Registered} fast={e.FastForTest} signals={e.VolumeSignals} errors={e.View.Error}");
            int created=e.NewSignals;
            var timer=Stopwatch.StartNew();
            Assert(waveOutOpen(out h,-1,new byte[]{1,0,1,0,0x44,0xac,0,0,0x88,0x58,1,0,2,0,16,0,0,0},IntPtr.Zero,IntPtr.Zero,0)==0,"silent session");
            Assert(SpinWait.SpinUntil(()=>current()!=null,1200),"detected silent session");
            Console.WriteLine($"discovery ms={timer.ElapsedMilliseconds} notifications={e.NewSignals-created}");
            var row=current();initial=row.Level;
            if(coexist){
                // Let the resident 2.0.33 finish its five-second guard. Re-detect
                // the same silent session only in this isolated test engine.
                Thread.Sleep(5500);
                e.Pause();
                Assert(SpinWait.SpinUntil(()=>e.View.Paused,1000),"test worker paused");
                e.Pause();
                Assert(SpinWait.SpinUntil(()=>!e.View.Paused&&current()!=null,1000),"test worker re-detected session");
            }
            e.Level(row,7);
            Assert(SpinWait.SpinUntil(()=>current().Rule.Saved==7,700),"memory saved");
            Thread.Sleep(20);
            for(int i=0;i<4;i++){
                int signals=e.VolumeSignals,count=e.View.History.Count;
                timer.Restart();External(pid);
                Assert(SpinWait.SpinUntil(()=>e.View.History.Count>count&&current().Level==7,350),"restore without cap");
                Console.WriteLine($"restore ms={timer.ElapsedMilliseconds} signals={e.VolumeSignals-signals}");
                Assert(current().Rule.Saved==7&&e.FastForTest,"startup guard");
                Thread.Sleep(20);
            }
            var restores=e.Timing.Where(line=>line.Contains("input=100.00%")&&line.Contains("readback=7.00%")&&line.Contains("readbackMs=")).ToArray();
            foreach(var line in restores)Console.WriteLine(line.Split(new[]{" device="},StringSplitOptions.None)[0]);
            Assert(restores.Length>=4,"confirmed restore timing");
            foreach(var line in e.Timing.Where(x=>x.Contains("first=True")))Console.WriteLine(line.Split(new[]{" device="},StringSplitOptions.None)[0]);
            Assert(e.Timing.Any(x=>x.Contains("notification=created detectMs=")),"matched creation notification");
            Assert(restores.Any(x=>x.Contains("notification=volume detectMs=")&&x.Contains("totalMs=")),"matched volume notification");
            Thread.Sleep(600);
            External(pid);
            Assert(SpinWait.SpinUntil(()=>current().Level==100&&current().Rule.Saved==100,800),"external 100 accepted after guard");
            e.Level(current(),7);
            Assert(SpinWait.SpinUntil(()=>current().Rule.Saved==7,800),"return to 7 before cap test");
            e.Change(current(),r=>r.Cap=20);
            Assert(SpinWait.SpinUntil(()=>e.CapProbes>0,9000),"stable cap check");
            Thread.Sleep(200);
            foreach(bool ignore in new[]{false,true,true,true}){
                e.IgnoreVolumeSignals=ignore;
                int signals=e.VolumeSignals,count=e.View.History.Count;
                timer.Restart();External(pid);
                Assert(SpinWait.SpinUntil(()=>e.View.History.Count>count&&current().Level==20,300),"late cap");
                Console.WriteLine($"cap ms={timer.ElapsedMilliseconds} ignore={ignore} signals={e.VolumeSignals-signals}");
                Assert(current().Rule.Saved==7,"cap does not overwrite memory");
                if(!ignore)Assert(e.VolumeSignals>signals,"volume event delivered");
                Thread.Sleep(250);
            }
            e.IgnoreVolumeSignals=false;
            e.Watch(true);Thread.Sleep(400);
            Assert(e.Levels.Count>0&&e.FastForTest,"meter active");
            e.Watch(false);
            Assert(SpinWait.SpinUntil(()=>e.Levels.Count==0,600),"meter idle");
        }finally{
            if(initial>=0&&current()!=null){
                e.Change(current(),r=>r.Cap=100);e.Level(current(),initial);Thread.Sleep(250);
            }
            e.Stop();thread.Join(3000);
            if(h!=IntPtr.Zero)waveOutClose(h);
        }
        Assert(!thread.IsAlive,"worker shutdown");
    }
    static void Live(string file){
        var e=new Engine(file);
        var thread=new Thread(e.Run){IsBackground=true};thread.Start();
        int pid=Process.GetCurrentProcess().Id;
        IntPtr h=IntPtr.Zero;
        try{
            Thread.Sleep(700);
            Console.WriteLine("devices "+e.View.Devices.Count()+" apps "+e.View.Rows.Count(r=>!r.Master)+" error "+e.View.Error);
            Assert(e.View.Devices.Any(x=>x.Default),"default");
            Native.Route(0,null,true);Console.WriteLine("factory available");
            Assert(waveOutOpen(out h,-1,new byte[]{1,0,1,0,0x44,0xac,0,0,0x88,0x58,1,0,2,0,16,0,0,0},IntPtr.Zero,IntPtr.Zero,0)==0,"silent session");
            Thread.Sleep(750);
            Func<Row> get=()=>e.View.Rows.First(x=>!x.Master&&x.Pid==pid);
            var r=get();Assert(!string.IsNullOrEmpty(r.Key),"test session identified");
            int initial=r.Level;
            e.Level(r,7);Thread.Sleep(350);
            Assert(get().Level==7&&get().Rule.Memory&&get().Rule.Saved==7,"automatic memory");
            e.Change(get(),a=>a.Cap=20);Thread.Sleep(400);
            Assert(get().Rule.Saved==7,"live memory");
            External(pid);Thread.Sleep(320);
            Assert(get().Level==20&&get().Rule.Saved==7&&e.View.History.Count>0,"live late cap preserves memory");
            e.Stop();thread.Join(3000);
            External(pid);
            e=new Engine(file);
            thread=new Thread(e.Run){IsBackground=true};thread.Start();Thread.Sleep(750);
            Assert(get().Level==7&&get().Rule.Saved==7,"live restore after worker restart");
            e.Level(get(),85);Thread.Sleep(350);Assert(get().Level==20,"live cap");
            e.Mute(get());Thread.Sleep(350);Assert(get().Muted!=r.Muted,"live mute");
            e.Mute(get());e.Change(get(),a=>a.Memory=false);Thread.Sleep(250);
            External(pid);Thread.Sleep(300);
            Assert(get().Level==20&&!get().Rule.Memory,"cap remains when OFF");
            e.Change(get(),a=>a.Cap=100);Thread.Sleep(300);
            e.Stop();thread.Join(3000);
            External(pid);
            e=new Engine(file);thread=new Thread(e.Run){IsBackground=true};thread.Start();Thread.Sleep(750);
            Assert(!get().Rule.Memory&&get().Rule.Saved==-1&&get().Level==100,"OFF survives restart without cap");
            e.Level(get(),initial);Thread.Sleep(400);
            Assert(get().Muted==r.Muted&&get().Level==initial,"cleanup");
            try{
                Native.Route(pid,e.View.Devices.First(x=>x.Default).Id);
                Console.WriteLine("silent process explicit route accepted");
            }finally{Native.Route(pid,null);}
            Console.WriteLine("silent process route cleared");
        }finally{e.Stop();thread.Join(3000);if(h!=IntPtr.Zero)waveOutClose(h);}
    }
    static void MeterTest(string file){
        var test=new Peaks();test.Include(.5f,.25f);test.Include(.2f,.4f);
        Assert(test.Width(200,15,false,false)==15&&Math.Abs(test.Width(200,15,false,true)-12)<.01,"stereo scale at 15%");
        Assert(test.Width(200,100,true,false)==0&&test.Width(200,0,false,true)==0,"muted and zero");
        var e=new Engine(file);
        var thread=new Thread(e.Run){IsBackground=true};thread.Start();
        try{
            e.Watch(true);e.Watch(true);Thread.Sleep(600);e.Watch(false);
            int devices=0,apps=0,frames=0,masterSound=0,appSound=0;
            var last=e.Levels;
            for(int i=0;i<150;i++){
                Thread.Sleep(15);
                var frame=e.Levels;
                if(frame==last)continue;
                frames++;last=frame;
                int d=0,a=0;
                foreach(var r in e.View.Rows){
                    if(!frame.TryGetValue(r.Key,out var peak))continue;
                    bool sound=peak.Left>0||peak.Right>0;
                    if(r.Master){d++;if(sound)masterSound++;}
                    else{a++;if(sound)appSound++;}
                }
                devices=Math.Max(devices,d);apps=Math.Max(apps,a);
            }
            Console.WriteLine($"meter frames={frames}, devices={devices}, apps={apps}, nonzero master={masterSound}, nonzero app={appSound}, error={e.View.Error}");
            Assert(frames>20&&devices>0&&apps>0,"meter interfaces");
            e.Watch(false);Thread.Sleep(450);
            Assert(e.Levels.Count==0,"stop on last close");
        }finally{e.Stop();thread.Join(3000);}
    }
    static void CheckHover(TrayMenu panel,Application app){
        var cursor=System.Windows.Forms.Cursor.Position;
        Action<int> wait=ms=>{
            var clock=Stopwatch.StartNew();
            do{app.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);Thread.Sleep(10);}while(clock.ElapsedMilliseconds<ms);
        };
        bool stationary=Environment.GetEnvironmentVariable("VMM_TEST_HOVER")=="fixed";
        var area=System.Windows.Forms.Screen.FromPoint(cursor).WorkingArea;
        double scale=VisualTreeHelper.GetDpi(panel).DpiScaleX;
        var anchor=new Window{Width=1,Height=1,WindowStyle=WindowStyle.None,Opacity=0,ShowInTaskbar=false,Topmost=true,Left=area.Left/scale+5,Top=area.Top/scale+5};
        anchor.Show();anchor.Activate();
        var parent=new System.Windows.Controls.Primitives.Popup{Child=panel,StaysOpen=false,AllowsTransparency=true,
            Placement=System.Windows.Controls.Primitives.PlacementMode.Absolute,
            HorizontalOffset=area.Right/scale-panel.Width-10,VerticalOffset=area.Top/scale+50};
        Action<UIElement> move=target=>{
            var point=target.PointToScreen(new Point(30,17));
            if(!stationary){System.Windows.Forms.Cursor.Position=new System.Drawing.Point((int)point.X,(int)point.Y);return;}
            bool child=target==panel.SoundPopup.Child;
            if(child){
                panel.SoundPopup.HorizontalOffset+=(cursor.X-point.X)/scale;
                panel.SoundPopup.VerticalOffset+=(cursor.Y-point.Y)/scale;
            }else{
                parent.HorizontalOffset+=(cursor.X-point.X)/scale;
                parent.VerticalOffset+=(cursor.Y-point.Y)/scale;
                if(panel.SoundPopup.IsOpen)panel.SoundPopup.HorizontalOffset=0;
            }
            Mouse.Synchronize();
        };
        try{
            parent.PlacementTarget=anchor;parent.IsOpen=true;panel.Focus();wait(100);
            move(panel.SoundButton);wait(600);
            var sub=panel.SoundPopup;
            Assert(sub.IsOpen&&parent.IsOpen,"sound hover");
            if(!stationary)Assert(sub.Child.PointToScreen(new Point()).X<panel.PointToScreen(new Point()).X,"opens left at right edge");
            move(sub.Child);wait(420);
            Assert(sub.Child.IsMouseOver&&sub.IsOpen&&parent.IsOpen,"pointer enters submenu");
            Assert(Children(sub.Child).OfType<Button>().Any(b=>b.IsMouseOver&&PointerFeedback.Amount(b)>0),"submenu highlight");
            var other=Children(panel).OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="設定");
            move(other);wait(65);
            Assert(other.IsMouseOver&&sub.IsOpen&&parent.IsOpen,"parent hover before submenu closes");
            Assert(PointerFeedback.Amount(other)>0,"parent highlight while submenu open");
            move(sub.Child);wait(230);
            Assert(sub.IsOpen&&sub.Child.IsMouseOver,"cross back to submenu");
            move(other);wait(300);
            Assert(!sub.IsOpen&&parent.IsOpen,"leave closes submenu only");
            move(panel.SoundButton);wait(250);parent.IsOpen=false;wait(100);
            Assert(!sub.IsOpen,"no dangling popup");
        }finally{parent.IsOpen=false;parent.Child=null;anchor.Close();if(!stationary)System.Windows.Forms.Cursor.Position=cursor;}
    }
    static void TrayMenus(string path){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var names=new[]{"Monitor A (Display Audio)","Digital Output (Digital Audio)","スピーカー (USB Audio Adapter)","ヘッドホン (USB Headset Game)","ヘッドセット イヤフォン (USB Headset Voice)","スピーカー (Virtual Speakers)","スピーカー (Virtual Microphone)","Virtual Input (Virtual Audio Cable)","Virtual 16ch (Virtual Audio Cable)","Mixer AUX Input","Mixer In 1","Mixer Input","Mixer Channel 3 Input"};
        for(int theme=0;theme<5;theme++){
            UI.Palette(theme);
            for(int size=0;size<3;size++){
                var file=Path.Combine(path,"test"+theme+"-"+size+".xml");
                var e=new Engine(file);var snap=e.View;
                e.Edit(p=>p.MixerSize=size);e.ApplyTestEdits();
                foreach(var name in names)snap.Rows.Add(new Row{Id=name,Name=name,Master=true,Key=name,Default=name==names[0],Level=91});
                Action noop=()=>{};
                var panel=new TrayMenu(e,noop,noop,noop,noop,size==2?620:930);
                Action<string> shot=suffix=>{
                    panel.UpdateLayout();panel.Measure(new Size(500,1000));panel.Arrange(new Rect(panel.DesiredSize));panel.UpdateLayout();
                    if(suffix=="pinned"&&panel.ActualHeight>530)throw new Exception("oversized pinned menu");
                    var bmp=new RenderTargetBitmap((int)Math.Ceiling(panel.ActualWidth*1.25),(int)Math.Ceiling(panel.ActualHeight*1.25),120,120,PixelFormats.Pbgra32);
                    bmp.Render(panel);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
                    using(var fs=File.Create("TrayMenu-"+suffix+".png"))enc.Save(fs);
                };
                if(panel.Count!=13)throw new Exception("startup list");
                if(theme==0&&size==1)shot("all");
                panel.TestPin(2);
                if(panel.Count!=1||!panel.Current.Contains("91%"))throw new Exception("pin");
                panel.TestAll();if(panel.Count!=13)throw new Exception("all");
                panel.TestPin(3);panel.TestPin(12);panel.TestPin(8);
                panel.TestHome();
                if(panel.Count!=4||Preferences.Read(file).TrayPins.Count!=4)throw new Exception("persistence");
                if(theme==0&&size==1)shot("pinned");
                if(theme==1&&size==0)shot("light");
                snap.Rows[0].Level=42;panel.Sync(snap);
                if(!panel.Current.Contains("42%"))throw new Exception("header refresh");
                if(panel.SoundButton==null||panel.SoundPopup.IsOpen)throw new Exception("sound submenu initial state");
                if(theme==0&&size==1&&Environment.GetEnvironmentVariable("VMM_TEST_HOVER")!=null)CheckHover(panel,app);
                var disconnected=snap.Rows.Where(d=>snap.Settings.TrayPins.Contains(d.Id)).ToList();
                snap.Rows.RemoveAll(d=>disconnected.Contains(d));panel.Sync(snap);
                if(panel.Count!=9)throw new Exception("unplug");
                snap.Rows.AddRange(disconnected);panel.Sync(snap);
                if(panel.Count!=4)throw new Exception("replug");
                for(int i=0;i<4;i++)panel.TestPin(0);
                if(panel.Count!=13||Preferences.Read(file).TrayPins.Count!=0)throw new Exception("unpin");
                if(theme==3&&size==2)shot("large");
                snap.Rows.Clear();panel.Sync(snap);
                if(panel.Count!=0)throw new Exception("no audio devices");
                Console.WriteLine($"OK theme {theme} size {size}");
            }
        }
    }
    static void HintTest(){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        UI.Palette(0);
        Action<int> pump=ms=>{
            var clock=Stopwatch.StartNew();
            do{app.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);Thread.Sleep(10);}while(clock.ElapsedMilliseconds<ms);
        };
        var area=System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
        var hint=new TrayHint(2);hint.Open(area);pump(400);
        Assert(!hint.IsActive&&hint.IsVisible,"notification does not steal focus");
        var corner=hint.PointToScreen(new Point(hint.ActualWidth,hint.ActualHeight));
        Assert(area.Right-corner.X>=0&&area.Right-corner.X<40&&area.Bottom-corner.Y>=0&&area.Bottom-corner.Y<40,"bottom right above taskbar");
        hint.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseEnterEvent});
        pump(1100);
        hint.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseLeaveEvent});
        pump(5300);
        Assert(hint.IsVisible,"pause on hover");
        pump(950);Assert(!hint.IsVisible,"auto dismiss after remaining time");
        var second=new TrayHint(3);second.Open(area);
        second.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=Mouse.MouseDownEvent});
        Assert(!second.IsVisible,"click to dismiss");
    }
    static void GuideTest(string dir){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var file=Path.Combine(dir,"guide.xml");
        var e=new Engine(file);
        Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Action<Welcome,string> choose=(w,name)=>{
            w.UpdateLayout();
            click(Children(w).OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetName(b)==name));
        };
        for(int i=0;i<5;i++){
            UI.Palette(0);
            var view=new Welcome(e,dir);
            view.Show();view.UpdateLayout();
            choose(view,new[]{"ダーク","ライト","空色","夜空","桜"}[i]);
            choose(view,TrayArt.Titles[i+1]);
            view.UpdateLayout();
            Console.WriteLine($"height={view.ActualHeight} scroll={view.GuideScroll.ScrollableHeight}");
            Shot(view,"Welcome-"+i);
            var details=new Welcome(e,dir);
            details.Show();
            choose(details,new[]{"ダーク","ライト","空色","夜空","桜"}[i]);
            choose(details,TrayArt.Titles[i+1]);
            choose(details,"大");click(details.NextButton);details.UpdateLayout();
            Shot(details,"Instructions-"+i);
            UI.Palette(i);Shot(new TrayHint(i+1),"Hint-"+i);
        }
        Assert(!e.View.Settings.GuideSeen&&!File.Exists(file),"dismiss keeps first run pending");
        UI.Palette(0);
        var compact=new Welcome(e,dir){MaxHeight=520,Width=430};
        compact.Show();compact.UpdateLayout();
        click(compact.NextButton);compact.UpdateLayout();
        compact.HelpButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));compact.UpdateLayout();
        Assert(compact.GuideScroll.ScrollableHeight>0&&compact.StartButton.TranslatePoint(new Point(),compact.GuideScroll).Y>=compact.GuideScroll.ActualHeight,"short screen start initially below fold");
        Shot(compact,"Welcome-compact-top",false);
        compact.GuideScroll.ScrollToEnd();compact.UpdateLayout();
        Assert(compact.StartButton.TranslatePoint(new Point(0,compact.StartButton.ActualHeight),compact.GuideScroll).Y<=compact.GuideScroll.ActualHeight,"start visible after scroll");
        Shot(compact,"Welcome-compact");
        foreach(bool on in new[]{true,false}){
            var dialog=new Welcome(e,dir);
            dialog.Loaded+=(s,a)=>{
                dialog.UpdateLayout();
                var box=Children(dialog).OfType<CheckBox>().Single();
                Assert(box.IsChecked!=on,"read startup state");
                box.IsChecked=on;
                choose(dialog,"夜空");choose(dialog,"スター");choose(dialog,"大");
                click(dialog.NextButton);click(dialog.BackButton);dialog.UpdateLayout();
                Assert(Children(dialog).OfType<CheckBox>().Single().IsChecked==on,"back retains choices");
                click(dialog.NextButton);
                dialog.StartButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };
            Assert(dialog.ShowDialog()==true,"continue to mixer");
            e.ApplyTestEdits();
            Assert(Startup.StartupLink(dir,Program.Exe,null)==on,"shortcut in test folder "+on);
            Assert(new Engine(file).View.Settings.GuideSeen,"guide completion persists");
            var p=Preferences.Read(file);
            Assert(p.Theme==3&&p.TrayStyle==5&&p.MixerSize==2,"selected appearance saved");
        }
        e.Import(new Preferences(),ex=>{throw ex;});e.ApplyTestEdits();
        e.ResetSettings(false,ex=>{throw ex;});e.ApplyTestEdits();
        Assert(Preferences.Read(file).GuideSeen,"no repeat on reset");
    }
    static void CleanupTest(string file){
        var engine=new Engine(file);
        Action<Exception> fail=ex=>{throw ex;};
        engine.Edit(p=>{
            p.Theme=4;p.Initial=23;p.ShowTips=false;p.Pin=true;p.Hidden.Add("A");
            foreach(var key in new[]{"A|game","B|game","A|other"})
                p.Rules.Add(new Rule{Key=key,Memory=true,Saved=12,Cap=20,Background=30});
            p.Rename("A|game","Game");p.Rename("A|other","Other");
        });
        engine.Forget(new[]{"A|game","A|other"},false,fail);engine.ApplyTestEdits();
        var p1=Preferences.Read(file);
        var a=p1.Get("A|game");
        Assert(a.Saved==-1&&a.Cap==20&&a.Background==30&&a.Memory&&p1.Get("A|other").Saved==-1&&p1.Get("B|game").Saved==12,"forget only selected levels");
        Assert(Preferences.Read(file+".bak").Get("A|game").Saved==12,"pending edits backed up");
        var stream=new StreamState{Forgotten=true,Last=13,Normal=13};
        stream.Decide(a,13,6000,false,-1,100,false,out _);
        Assert(a.Saved==-1,"no immediate re-learning");
        stream.Decide(a,13,6001,false,14,100,false,out _);
        Assert(a.Saved==14,"manual adjustment resumes learning");
        engine.Forget(new[]{"A|game","A|other"},true,fail);engine.ApplyTestEdits();
        var p2=Preferences.Read(file);
        Assert(p2.Rules.Count==1&&p2.Aliases.Count==1&&p2.DisplayName("B|game","")=="Game","keep other device and shared alias");
        engine.ResetSettings(true,fail);engine.ApplyTestEdits();
        var p3=Preferences.Read(file);
        Assert(p3.Theme==0&&p3.Initial==100&&p3.ShowTips&&!p3.Pin&&p3.Hidden.Count==0&&p3.Get("B|game").Saved==12&&p3.Aliases.Count==1,"reset except apps");
        bool failed=false;
        using(var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None)){
            engine.ResetSettings(false,ex=>failed=true);engine.ApplyTestEdits();
        }
        Assert(failed&&engine.View.Settings.Rules.Count==1,"failed reset keeps live rules");
        engine.ResetSettings(false,fail);engine.ApplyTestEdits();
        var p4=new Engine(file).View.Settings;
        Assert(p4.Rules.Count==0&&p4.Aliases.Count==0&&Preferences.Read(file+".bak").Rules.Count==1,"complete reset and backup");
    }
    static void ImportTest(string file){
        var engine=new Engine(file);
        var incoming=new Preferences{Theme=3};
        incoming.Rules.Add(new Rule{Key="A|game",Saved=60,Cap=90,Memory=true});
        engine.Edit(p=>{
            p.GuideSeen=p.TrayHintSeen=true;
            p.Rules.Add(new Rule{Key="A|game",Saved=7,Cap=20,Memory=true});
        });
        engine.ApplyTestEdits();
        var original=File.ReadAllText(file);
        string backup=File.ReadAllText(file+".bak");
        Exception failure=null;
        using(var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
            engine.Import(incoming,ex=>failure=ex);engine.ApplyTestEdits();
        }
        var live=engine.View.Settings.Get("A|game");
        Assert(failure!=null&&live.Saved==7&&live.Cap==20&&engine.View.Settings.Theme==0,"write failure retains protection");
        Assert(File.ReadAllText(file)==original&&File.ReadAllText(file+".bak")==backup,"failed import preserves both files");
        engine.Edit(p=>p.Get("A|game").Saved=9);
        engine.Import(incoming,ex=>{throw ex;});engine.ApplyTestEdits();
        var restarted=new Engine(file).View.Settings;
        Assert(restarted.Get("A|game").Saved==60&&restarted.Theme==3&&restarted.GuideSeen&&restarted.TrayHintSeen,"import persists and keeps onboarding flags");
        Assert(Preferences.Read(file+".bak").Get("A|game").Saved==9,"backup includes pending edit");
        string fresh=file+".fresh";
        var empty=new Engine(fresh);
        Directory.CreateDirectory(fresh+".bak");
        failure=null;
        empty.Import(incoming,ex=>failure=ex);empty.ApplyTestEdits();
        Assert(failure!=null&&!File.Exists(fresh)&&empty.View.Settings.Theme==0,"backup failure before first save");
    }
    static void RecoveryTest(string dir){
        var legacy=Directory.CreateDirectory(Path.Combine(dir,"StellaGuardMix")).FullName;
        var home=Path.Combine(dir,"VolumeMemoryMixer");
        string source=Path.Combine(legacy,"settings.xml"),dest=Path.Combine(home,"settings.xml");
        SettingsStore.Migrate(home);
        Assert(!Directory.Exists(home),"no legacy on first run");
        SettingsStore.Save(source,new Preferences{Initial=18});
        SettingsStore.Save(source,new Preferences{Initial=25});
        File.WriteAllText(Path.Combine(legacy,"correction-test.log"),"test");
        bool interrupted=false;
        using(var locked=File.Open(source+".bak",FileMode.Open,FileAccess.Read,FileShare.None)){
            try{SettingsStore.Migrate(home);}catch(IOException){interrupted=true;}
        }
        Assert(interrupted&&!File.Exists(dest)&&Directory.GetFiles(home).Length==0,"retry interrupted migration");
        SettingsStore.Migrate(home);
        Assert(Preferences.Read(dest).Initial==25&&Preferences.Read(dest+".bak").Initial==18&&
            Directory.GetFiles(home).Length==2&&Preferences.Read(source).Initial==25,"migrate only preferences and backup");
        SettingsStore.Save(dest,new Preferences{Initial=12});
        SettingsStore.Migrate(home);
        Assert(Preferences.Read(dest).Initial==12,"never overwrite newer preferences");
        File.Move(dest,dest+".missing");
        SettingsStore.Migrate(home);
        Assert(!File.Exists(dest)&&new Engine(dest).SettingsNotice!=null,"prefer new backup over legacy");
        var area=new System.Drawing.Rectangle(-1920,120,1920,1040);
        var valid=new System.Drawing.Rectangle(-1200,220,800,460);
        Assert(Mixer.FitWindow(valid,area)==valid,"retain negative monitor coordinates");
        Assert(Mixer.FitWindow(new System.Drawing.Rectangle(100,120,800,460),area)==
            new System.Drawing.Rectangle(-1360,410,800,460),"center from monitor gap");
        Assert(Mixer.FitWindow(new System.Drawing.Rectangle(-1500,50,2200,1600),area)==area,"shrink to work area");
        Assert(area.Contains(Mixer.FitWindow(new System.Drawing.Rectangle(-100,80,800,460),area)),"title and edges visible");
        ImportTest(Path.Combine(dir,"import.xml"));
        string file=Path.Combine(dir,"settings.xml"),bak=file+".bak";
        var engine=new Engine(file);
        Assert(!File.Exists(file)&&engine.SettingsNotice==null,"clean first start");
        engine.Edit(p=>{p.ShowTips=false;p.Rules.Add(new Rule{Key="test",Memory=true,Saved=22,Cap=40});});
        engine.ApplyTestEdits();
        Assert(Preferences.Read(bak).Get("test").Saved==22,"initial backup");
        foreach(int n in new[]{16,12}){
            engine.Edit(p=>p.Get("test").Saved=n);engine.ApplyTestEdits();
        }
        Assert(Preferences.Read(file).Get("test").Saved==12&&Preferences.Read(bak).Get("test").Saved==16,"rotate previous version");
        string good=File.ReadAllText(bak);
        string partial=Path.Combine(dir,"partial.xml");
        File.WriteAllText(partial+".bak",good);
        foreach(string name in new[]{"Key","Saved","Cap","Memory","Background","Initial","DefaultMemory"}){
            var doc=new System.Xml.XmlDocument();
            doc.LoadXml(good);
            var field=doc.SelectSingleNode("//"+name);
            var parent=field.ParentNode;
            parent.RemoveChild(field);
            string missing=doc.OuterXml;
            parent.AppendChild(field);
            parent.AppendChild(field.CloneNode(true));
            string duplicate=doc.OuterXml;
            parent.RemoveChild(parent.LastChild);
            field.InnerText=" ";
            foreach(string damaged in new[]{missing,duplicate,doc.OuterXml}){
                File.WriteAllText(partial,damaged);
                bool blocked=false;
                try{Preferences.Read(partial);}catch(InvalidDataException){blocked=true;}
                Assert(blocked,"reject damaged import "+name);
                var recovered=SettingsStore.Load(partial,out string notice);
                var rule=recovered.Get("test");
                Assert(notice!=null&&rule.Memory&&rule.Saved==16&&rule.Cap==40&&
                    File.ReadAllText(partial+".bak")==good&&Preferences.Read(partial).Get("test").Saved==16,
                    "recover damaged field "+name);
            }
        }
        string keyOnly="<Preferences><Rules><Rule><Key>test</Key></Rule></Rules></Preferences>";
        File.WriteAllText(partial,keyOnly);
        File.WriteAllText(partial+".bak",keyOnly);
        bool stopped=false;
        try{SettingsStore.Load(partial,out _);}catch(InvalidDataException){stopped=true;}
        Assert(stopped&&File.ReadAllText(partial)==keyOnly&&File.ReadAllText(partial+".bak")==keyOnly,
            "key-only primary and backup preserved");
        File.WriteAllText(partial,good);
        SettingsStore.Load(partial,out _);
        Assert(Preferences.Read(partial+".bak").Get("test").Saved==16,"repair incomplete backup");
        bool rejected=false;
        try{SettingsStore.Save(file,new Preferences{Step=0});}catch(InvalidDataException){rejected=true;}
        Assert(rejected&&Preferences.Read(file).Get("test").Saved==12&&File.ReadAllText(bak)==good,"invalid save preserves both versions");
        foreach(string invalid in new[]{"<Preferences>","", "<Preferences/>",good.Replace("<Saved>16</Saved>","<Saved>101</Saved>")}){
            File.WriteAllText(file,invalid);
            engine=new Engine(file);
            Assert(engine.SettingsNotice!=null&&!engine.View.Settings.ShowTips&&Preferences.Read(file).Get("test").Saved==16&&File.ReadAllText(bak)==good,"automatic recovery");
            Assert(Directory.GetFiles(dir,"settings.xml.corrupt-*").Any(f=>File.ReadAllText(f)==invalid),"original archived");
        }
        File.Move(file,file+".missing");
        Assert(new Engine(file).SettingsNotice!=null&&Preferences.Read(file).Get("test").Cap==40,"missing primary");
        File.WriteAllText(bak,"bad");
        Assert(new Engine(file).SettingsNotice==null&&Preferences.Read(bak).Get("test").Saved==16,"repair backup");
        using(var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None)){
            bool failed=false;
            try{new Engine(file);}catch(IOException){failed=true;}
            Assert(failed,"locked file not treated as corruption");
        }
        File.WriteAllText(file,"bad primary");
        engine.Edit(p=>p.Theme=2);engine.ApplyTestEdits();
        Assert(Preferences.Read(file).Theme==2&&Preferences.Read(bak).Get("test").Saved==16,"live damage preserves backup");
        File.WriteAllText(file,"bad primary");File.WriteAllText(bak,"bad backup");
        bool refused=false;
        try{new Engine(file);}catch(InvalidDataException){refused=true;}
        Assert(refused&&File.ReadAllText(file)=="bad primary"&&File.ReadAllText(bak)=="bad backup","double corruption preserved");
        var old=Path.Combine(dir,"old.xml");
        File.WriteAllText(old,"<Preferences><Rules/></Preferences>");
        var migrated=new Engine(old);
        Assert(migrated.View.Settings.ShowTips&&File.Exists(old+".bak"),"upgrade seeds backup");
        string export=Path.Combine(dir,"export.xml");
        migrated.View.Settings.Save(export);migrated.View.Settings.Save(export);
        Assert(!File.Exists(export+".bak"),"manual export isolated");
        Assert(Directory.GetFiles(dir,"*.tmp").Length==0,"temporary files cleaned");
    }
    [STAThread]static int Main(string[] args){
        try{
            if(args.Length>0&&args[0]=="update-child"){
                if(args[1]=="exit")return 1;
                if(args[1]=="stall"){Thread.Sleep(10000);return 1;}
                if(args[1]=="crash"){
                    using(var ready=EventWaitHandle.OpenExisting(Updates.Channel(Updates.Handoff(args))))ready.Set();
                    return 1;
                }
                Updates.Confirm(Program.Exe,Updates.Handoff(args));return 0;
            }
            if(args.Length==1&&args[0]=="running-test"){Thread.Sleep(1800);return 0;}
            if(args.Length>0&&args[0]=="icons"){TrayPreview.Make();return 0;}
            var dir=Path.Combine(Path.GetTempPath(),"mixcheck-"+Guid.NewGuid());Directory.CreateDirectory(dir);
            if(args.Length>0&&args[0]=="languages"){LanguageTest(dir);return 0;}
            Lang.Mode=args.Contains("--english")?2:1;
            if(args.Length>0&&args[0]=="updates"){UpdateTest.Run(dir);return 0;}
            if(args.Length>0&&args[0]=="guide"){GuideTest(dir);return 0;}
            if(args.Length>0&&args[0]=="hint"){HintTest();return 0;}
            if(args.Length>0&&args[0]=="recovery"){Logic(Path.Combine(dir,"logic.xml"));RecoveryTest(dir);CleanupTest(Path.Combine(dir,"cleanup.xml"));return 0;}
            if(args.Length>0&&args[0]=="names"){Names(Path.Combine(dir,"prefs.xml"));return 0;}
            if(args.Length>0&&args[0]=="feedback"){Feedback(Path.Combine(dir,"prefs.xml"));return 0;}
            if(args.Length>0&&args[0]=="input"){DirectInput(Path.Combine(dir,"prefs.xml"));return 0;}
            if(args.Length>0&&args[0]=="scroll"){PopupScroll(Path.Combine(dir,"prefs.xml"));return 0;}
            if(args.Length>0&&args[0]=="mixerframe"){MixerFrame(Path.Combine(dir,"prefs.xml"));return 0;}
            if(args.Length>0&&args[0]=="frame"){SettingsFrame(Path.Combine(dir,"prefs.xml"));return 0;}
            if(args.Length>0&&args[0]=="settings"){SettingsShots(Path.Combine(dir,"prefs.xml"));return 0;}
            if(args.Length>0&&args[0]=="traymenus"){TrayMenus(dir);return 0;}
            if(args.Length>0&&args[0]=="tray"){new Program().Smoke(dir);return Environment.ExitCode;}
            if(args.Length>0&&args[0]=="shortcut"){
                var old=Path.Combine(dir,"StellaGuardMix.exe");
                var exe=Path.Combine(dir,"VolumeMemoryMixer.exe");
                File.Copy(Program.Exe,old);File.Copy(Program.Exe,exe);
                Startup.Migrate(dir,exe);
                Assert(!Startup.StartupLink(dir,exe,null),"startup OFF stays OFF");
                Startup.StartupLink(dir,old,true);
                File.Move(Path.Combine(dir,"VolumeMemoryMixer.lnk"),Path.Combine(dir,"StellaGuardMix.lnk"));
                Startup.Migrate(dir,exe);
                Assert(Startup.StartupLink(dir,exe,null)&&!File.Exists(Path.Combine(dir,"StellaGuardMix.lnk")),"startup migrated");
                string newer=Path.Combine(Directory.CreateDirectory(Path.Combine(dir,"new")).FullName,"VolumeMemoryMixer.exe");
                File.Copy(exe,newer);
                Startup.Migrate(dir,newer);
                Assert(Startup.StartupLink(dir,newer,null)&&!Startup.StartupLink(dir,exe,null),"retarget shortcut to new folder");
                Assert(!Startup.StartupLink(dir,newer,false),"disable migrated shortcut");
                Startup.Migrate(dir,exe);
                Assert(!Startup.StartupLink(dir,exe,null),"do not re-enable startup");
                File.Delete(newer);Directory.Delete(Path.GetDirectoryName(newer));
                File.Delete(old);File.Delete(exe);Directory.Delete(dir);return 0;
            }
            Logic(Path.Combine(dir,"rules.xml"));
            if(args.Length>0&&args[0]=="menus"){Menus(Path.Combine(dir,"menus.xml"));return 0;}
            if(args.Length>0&&args[0]=="guard"){GuardTest(Path.Combine(dir,"guard.xml"),args.Contains("coexist"));return 0;}
            if(args.Length>0&&args[0]=="meter"){MeterTest(Path.Combine(dir,"meter.xml"));return 0;}
            if(args.Length>0){Screens(Path.Combine(dir,"preview.xml"));if(args[0]=="live")Live(Path.Combine(dir,"live.xml"));}
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
#endif


