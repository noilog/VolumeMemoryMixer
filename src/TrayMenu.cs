using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Media;

sealed class TrayMenu:Border {
    enum Page { Main, All }
    readonly DispatcherTimer hover=new DispatcherTimer();
    Button sound;
    Popup flyout;
    readonly Engine engine;
    readonly Action close,openMixer,settings,quit;
    readonly int font,unit;
    readonly DockPanel root=new DockPanel();
    readonly StackPanel rows=new StackPanel();
    ScrollViewer scroll;
    readonly TextBlock volume,device,deviceIcon;
    Page page;
    string signature;
    long pending;
    public TrayMenu(Engine engine,Action close,Action openMixer,Action settings,Action quit,double maximum){
        this.engine=engine;this.close=close;this.openMixer=openMixer;this.settings=settings;this.quit=quit;
        int size=engine.View.Settings.MixerSize;
        Width=new[]{310,362,424}[size];font=new[]{13,15,17}[size];unit=new[]{28,33,39}[size];
        MaxHeight=maximum;
        Background=UI.Bg;BorderBrush=UI.Track;BorderThickness=new Thickness(1);
        CornerRadius=new CornerRadius(10);UseLayoutRounding=true;Focusable=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        System.Windows.Documents.TextElement.SetFontFamily(this,new FontFamily("Yu Gothic UI"));
        KeyboardNavigation.SetTabNavigation(this,KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetDirectionalNavigation(this,KeyboardNavigationMode.Cycle);
        var frame=new DockPanel();Child=frame;
        var bar=new DockPanel{Margin=new Thickness(15,0,15,0),Height=unit*2};
        deviceIcon=UI.Glyph("",UI.Ink,font+10);deviceIcon.Margin=new Thickness(0,0,12,0);
        bar.Children.Add(deviceIcon);
        volume=UI.Text("",font+7,UI.Accent);volume.FontWeight=FontWeights.SemiBold;
        volume.Margin=new Thickness(9,0,0,0);DockPanel.SetDock(volume,Dock.Right);bar.Children.Add(volume);
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        text.Children.Add(UI.Text(Lang.CurrentOutput,font-3,UI.Sub));
        device=UI.Text("",font+1);device.FontWeight=FontWeights.SemiBold;text.Children.Add(device);
        bar.Children.Add(text);
        var header=new Border{Child=bar,Background=UI.Panel,CornerRadius=new CornerRadius(9,9,0,0)};
        DockPanel.SetDock(header,Dock.Top);frame.Children.Add(header);
        root.Margin=new Thickness(5,3,5,5);
        frame.Children.Add(root);
        hover.Tick+=(s,e)=>{
            hover.Stop();
            if(flyout==null)return;
            if(!flyout.IsOpen){
                if(sound.IsMouseOver)OpenSound(false);
                return;
            }
            if(!sound.IsMouseOver&&!flyout.Child.IsMouseOver)CloseSound();
        };
        Unloaded+=(s,e)=>CloseSound();
        MouseMove+=(s,e)=>{
            if(flyout?.IsOpen!=true||sound.IsMouseOver||flyout.Child.IsMouseOver)return;
            sound.Background=Brushes.Transparent;
            if(!hover.IsEnabled)DelaySound(180);
        };
        PreviewKeyDown+=(s,e)=>{
            if(flyout?.IsOpen==true&&(e.Key==Key.Left||e.Key==Key.Escape||e.Key==Key.Back)){
                CloseSound();sound.Focus();e.Handled=true;return;
            }
            if(e.Key==Key.Escape||e.Key==Key.Back){
                if(page==Page.Main)close();else Go(Page.Main);
                e.Handled=true;
            }
        };
        Sync(engine.View);
    }
    internal static string Glyph(string name){
        string s=name.ToLowerInvariant();
        if(s.Contains("ヘッド")||s.Contains("head")||s.Contains("mixamp"))return "\uE7F6";
        if(s.Contains("voicemeeter")||s.Contains("cable"))return "\uE9E9";
        if(s.Contains("hdmi")||s.Contains("nvidia")||s.Contains("dell")||s.Contains("display"))return "\uE7F4";
        return "\uE995";
    }
    static string Short(string name){
        int i=name.IndexOf(" (",StringComparison.Ordinal);
        if(i<1||!name.EndsWith(")"))return name;
        string prefix=name.Substring(0,i);
        switch(prefix.ToLowerInvariant()){
            case "スピーカー":case "ヘッドホン":case "ヘッドセット イヤフォン":case "ヘッドセット":
            case "headphones":case "speakers":case "headset":return name.Substring(i+2,name.Length-i-3);
            default:return prefix;
        }
    }
    void Go(Page target){
        page=target;signature=null;Focus();Sync(engine.View);
    }
    void Run(Action action){
        CloseSound();
        close();
        try{action();}catch(Exception ex){MessageBox.Show(ex.Message,Program.NameText);}
    }
    Button Entry(string glyph,string name,Action click,bool selected=false,string tail=null){
        var content=new DockPanel{Margin=new Thickness(11,0,10,0)};
        var ink=selected?UI.Accent:UI.Ink;
        if(tail!=null){
            var right=UI.Glyph(tail,selected?UI.Accent:UI.Sub,font-1);
            right.Margin=new Thickness(6,0,0,0);DockPanel.SetDock(right,Dock.Right);content.Children.Add(right);
        }
        var icon=UI.Glyph(glyph,ink,font+1);icon.Width=font+6;icon.Margin=new Thickness(0,0,10,0);
        content.Children.Add(icon);
        var label=UI.Text(name,font,ink);label.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;content.Children.Add(label);
        var b=UI.Button(content,name,click,stretch:true);b.Height=unit;
        if(selected)b.Background=UI.Panel;
        b.ToolTip=null;return b;
    }
    Border Divider()=>new Border{Height=1,Margin=new Thickness(8,5,8,5),Background=UI.Track,Opacity=.65};
    void DelaySound(int ms){
        hover.Stop();hover.Interval=TimeSpan.FromMilliseconds(ms);hover.Start();
    }
    void CloseSound(){
        hover.Stop();
        if(flyout==null)return;
        flyout.IsOpen=false;sound.Background=Brushes.Transparent;
    }
    void OpenSound(bool focus){
        hover.Stop();
        if(!sound.IsVisible)return;
        flyout.VerticalOffset=sound.TranslatePoint(new Point(),this).Y-6;
        flyout.IsOpen=true;sound.Background=UI.Hover;
        if(focus)flyout.Child.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    void AddSoundMenu(StackPanel bottom){
        sound=Entry("\uE8A9",Lang.WindowsSoundSettings,()=>OpenSound(!sound.IsMouseOver),false,"\uE76C");
        var items=new StackPanel();
        items.Children.Add(Entry("\uE9E9",Lang.VolumeMixer,()=>Run(()=>Process.Start("ms-settings:apps-volume"))));
        items.Children.Add(Entry("\uE995",Lang.Sound,()=>Run(()=>Process.Start("ms-settings:sound"))));
        items.Children.Add(Entry("\uE7F4",Lang.PlaybackDevice,()=>Run(()=>Process.Start("mmsys.cpl"))));
        var box=new Border{Child=items,Width=font*13,Background=UI.Bg,BorderBrush=UI.Track,
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9),Padding=new Thickness(5)};
        KeyboardNavigation.SetDirectionalNavigation(box,KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetTabNavigation(box,KeyboardNavigationMode.Cycle);
        flyout=new Popup{Child=box,PlacementTarget=this,Placement=PlacementMode.Right,
            AllowsTransparency=true,StaysOpen=true};
        // Keep both menus interactive while crossing the seam in either direction.
        sound.MouseEnter+=(s,e)=>{
            hover.Stop();
            if(flyout?.IsOpen==true)sound.Background=UI.Hover;
            else if(flyout!=null)DelaySound(150);
        };
        sound.MouseLeave+=(s,e)=>{hover.Stop();if(flyout?.IsOpen==true)DelaySound(180);};
        box.MouseEnter+=(s,e)=>{hover.Stop();sound.Background=UI.Hover;};
        box.MouseLeave+=(s,e)=>{if(flyout?.IsOpen==true)DelaySound(180);};
        sound.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Right){OpenSound(true);e.Handled=true;}};
        bottom.Children.Add(sound);bottom.Children.Add(flyout);
    }
    void Pin(string id){
        if(pending>engine.View.Processed)return;
        pending=engine.Edit(p=>UI.Toggle(p.TrayPins,id));
    }
#if TEST
    internal int Count=>rows.Children.Count;
    internal string Current=>device.Text+volume.Text;
    internal void TestAll()=>Go(Page.All);
    internal void TestHome()=>Go(Page.Main);
    internal Button SoundButton=>sound;
    internal Popup SoundPopup=>flyout;
    internal void TestPin(int index){
        ((Button)((DockPanel)rows.Children[index]).Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        engine.ApplyTestEdits();Sync(engine.View);
    }
#endif
    void DeviceRow(Row d,bool pinned,string caption){
        var line=new DockPanel();
        var symbol=UI.Glyph("\uE718",pinned?UI.Accent:UI.Sub,font);
        symbol.RenderTransformOrigin=new Point(.5,.5);
        symbol.RenderTransform=new RotateTransform(-45);
        var pin=UI.Button(symbol,
            (pinned?Lang.Unpin:Lang.PinDevice)+d.Name,()=>Pin(d.Id),unit+3);
        pin.Height=unit;pin.Opacity=pinned?1:.72;
        if(d.Default)pin.Background=UI.Panel;
        DockPanel.SetDock(pin,Dock.Right);line.Children.Add(pin);
        var choose=Entry(Glyph(d.Name),caption,()=>Run(()=>engine.Select(d.Id)),d.Default,d.Default?"\uE73E":null);
        choose.ToolTip=d.Name;line.Children.Add(choose);rows.Children.Add(line);
    }
    public void Sync(Snapshot snap){
        var current=snap.Rows.FirstOrDefault(d=>d.Default);
        device.Text=current==null?Lang.NoOutputs:Short(current.Name);
        device.ToolTip=current?.Name;
        deviceIcon.Text=current==null?"\uE74F":current.Muted?"\uE74F":Glyph(current.Name);
        volume.Text=current==null?"":current.Level+"%";
        volume.Foreground=current!=null&&current.Muted?UI.Sub:UI.Accent;
        if(snap.Processed<pending)return;
        var pins=snap.Settings.TrayPins;
        string key=snap.Paused+"|"+current?.Id+"|"+string.Join("|",pins)+"\n"+
            string.Join("\n",snap.Rows.Where(d=>d.Master).Select(d=>d.Id+d.Name));
        if(signature==key)return;
        signature=key;
        var devices=snap.Devices.OrderBy(d=>d.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
        var pinned=devices.Where(d=>pins.Contains(d.Id)).OrderBy(d=>pins.IndexOf(d.Id)).ToList();
        bool favorites=pinned.Count>0;
        if(!favorites&&page==Page.All)page=Page.Main;
        CloseSound();flyout=null;sound=null;
        root.Children.Clear();
        InvalidateMeasure();
        Child.InvalidateMeasure();
        if(scroll!=null)scroll.Content=null;
        rows.Children.Clear();
        scroll=new ThemedScrollViewer(UI.Bg){Content=rows};
        if(page==Page.All){
            var back=Entry("\uE72B",Lang.AllDevices+devices.Count+Lang.DeviceSuffix,()=>Go(Page.Main));
            DockPanel.SetDock(back,Dock.Top);root.Children.Add(back);
        }else{
            var visible=favorites?pinned:devices;
            var heading=UI.Text((favorites?Lang.Favorites:Lang.OutputDevices)+"　"+visible.Count+Lang.DeviceSuffix,font-2,UI.Sub);
            heading.Margin=new Thickness(11,4,0,4);DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
            var bottom=new StackPanel();DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
            if(favorites)bottom.Children.Add(Entry("\uE8A9",Lang.AllDevices+devices.Count+Lang.DeviceSuffix,()=>Go(Page.All),false,"\uE76C"));
            bottom.Children.Add(Divider());
            bottom.Children.Add(Entry("\uE9E9",Lang.OpenMixer,()=>Run(openMixer)));
            bottom.Children.Add(Entry("\uE713",Lang.Settings,()=>Run(settings)));
            bottom.Children.Add(Entry(snap.Paused?"\uE768":"\uE769",snap.Paused?Lang.ResumeProtection:Lang.PauseProtection,()=>Run(engine.Pause)));
            AddSoundMenu(bottom);
            bottom.Children.Add(Divider());
            bottom.Children.Add(Entry("\uE7E8",Lang.QuitVmm,()=>Run(quit)));
        }
        foreach(var d in page==Page.All||!favorites?devices:pinned){
            var label=Short(d.Name);
            if(devices.Count(other=>Short(other.Name)==label)>1)label=d.Name;
            DeviceRow(d,pins.Contains(d.Id),label);
        }
        root.Children.Add(scroll);
    }
}
