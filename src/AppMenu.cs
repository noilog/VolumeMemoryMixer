using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

abstract class MixerMenu : Border {
    protected readonly Engine engine;
    protected readonly Action close;
    protected readonly StackPanel body=new StackPanel{Margin=new Thickness(5,5,5,6)};
    protected readonly ScrollViewer scroll=new ThemedScrollViewer(UI.Bg);
    protected readonly TextBlock level;
    protected readonly int font,unit,width;
    protected Row row;
    protected long pending;
    protected MixerMenu(Engine e,Row source,Action dismiss){
        engine=e;row=source;close=dismiss;
        int size=e.View.Settings.MixerSize;
        font=new[]{13,15,17}[size];unit=new[]{34,40,46}[size];width=new[]{296,338,390}[size];
        Width=width;CornerRadius=new CornerRadius(10);Background=UI.Bg;BorderBrush=UI.Track;BorderThickness=new Thickness(1);
        UseLayoutRounding=true;Focusable=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        System.Windows.Documents.TextElement.SetFontFamily(this,new FontFamily("Yu Gothic UI"));
        KeyboardNavigation.SetTabNavigation(this,KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetDirectionalNavigation(this,KeyboardNavigationMode.Cycle);
        var root=new DockPanel();Child=root;
        header=new DockPanel{Height=unit*1.65,Margin=new Thickness(14,0,15,0)};
        level=UI.Text(row.Level+"%",font+7);
        var top=new Border{Child=header,Background=UI.Panel,CornerRadius=new CornerRadius(9,9,0,0)};
        DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        scroll.Content=body;root.Children.Add(scroll);
    }
    protected readonly DockPanel header;
    public abstract void Sync(Snapshot snap);
    protected void Divider(){
        body.Children.Add(new Border{Height=1,Background=UI.Track,Opacity=.65,Margin=new Thickness(6,4,6,4)});
    }
    protected Button Line(string glyph,string label,Action click,FrameworkElement tail=null){
        var content=new DockPanel{Width=width-46,Height=unit};
        var icon=UI.Glyph(glyph,UI.Ink,font+2);icon.Width=font+7;icon.Margin=new Thickness(0,0,11,0);
        content.Children.Add(icon);
        if(tail!=null){DockPanel.SetDock(tail,Dock.Right);content.Children.Add(tail);}
        content.Children.Add(UI.Text(label,font));
        var b=UI.Button(content,label,click);
        b.ToolTip=null;
        body.Children.Add(b);return b;
    }
    protected FrameworkElement Next(string text=""){
        var end=new StackPanel{Orientation=Orientation.Horizontal};
        if(text!=""){var note=UI.Text(text,font-1,UI.Sub);note.Margin=new Thickness(6,0,9,0);end.Children.Add(note);}
        end.Children.Add(UI.Glyph("\uE76C",UI.Sub,font-2));return end;
    }
    protected Border Toggle(bool on){
        double h=font+5;
        return new Border{Width=h*1.88,Height=h,CornerRadius=new CornerRadius(h/2),
            BorderBrush=on?UI.Accent:UI.Sub,BorderThickness=new Thickness(1),
            Background=on?UI.Accent:Brushes.Transparent,VerticalAlignment=VerticalAlignment.Center,
            Child=new Ellipse{Width=h-6,Height=h-6,Margin=new Thickness(2,0,2,0),
                Fill=on?Brushes.White:UI.Sub,HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left}};
    }
    protected void ShowSwitch(Button button,bool on){
        var panel=(DockPanel)button.Content;
        panel.Children.RemoveAt(1);
        var toggle=Toggle(on);DockPanel.SetDock(toggle,Dock.Right);panel.Children.Insert(1,toggle);
        AutomationProperties.SetItemStatus(button,on?"ON":"OFF");
    }
}

// App settings are scoped to one device/session group. Keep edits local until
// the audio thread has published the corresponding snapshot.
sealed class AppMenu : MixerMenu {
    bool memory,enabled,home;
    int cap,background;
    TextBlock value;
    Button memoryButton,capButton;
    Grid capLine;
    DiamondSlider slider;
    public AppMenu(Engine e,Row source,Action dismiss):base(e,source,dismiss){
        var icon=UI.Icon(row,font*5/2);icon.Margin=new Thickness(0,0,11,0);
        header.Children.Add(icon);
        level.Margin=new Thickness(10,0,0,0);
        DockPanel.SetDock(level,Dock.Right);header.Children.Add(level);
        var names=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var name=UI.Text(row.DisplayName,font+3);name.FontWeight=FontWeights.SemiBold;name.ToolTip=row.Name;
        names.Children.Add(name);
        var device=new DockPanel{Margin=new Thickness(0,2,0,0)};
        var pc=UI.Glyph("\uE7F4",UI.Sub,font-2);pc.Margin=new Thickness(0,0,5,0);device.Children.Add(pc);
        var sourceName=UI.Text(row.Rule.Device,font-2,UI.Sub);sourceName.ToolTip=row.Rule.Device;
        device.Children.Add(sourceName);names.Children.Add(device);header.Children.Add(names);
        memory=row.Rule.Memory;enabled=row.Rule.Cap<100;
        cap=enabled?row.Rule.Cap:Math.Min(99,row.Normal);
        background=row.Rule.Background;
        MainPage();
        PreviewKeyDown+=(s,args)=>{
            if(args.Key==Key.Escape||(args.Key==Key.Back&&!(args.OriginalSource is TextBox))){
                args.Handled=true;
                if(!home)MainPage();else close();
            }
        };
    }
#if TEST
    internal void TestActions(){
        Action<Button> hit=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        bool previous=memory;hit(memoryButton);
        if(memory==previous)throw new Exception("memory");
        hit(memoryButton);hit(capButton);
        if(capLine.Visibility!=Visibility.Collapsed)throw new Exception("collapse");
        hit(capButton);
        if(!enabled||capLine.Visibility!=Visibility.Visible)throw new Exception("expand");
        slider.TestSet(47);if(value.Text!="47%")throw new Exception("cap");
        slider.TestSet(60);
        Presets();MainPage();Routes();MainPage();Dimming();MainPage();History();MainPage();Reset();MainPage();
    }
    internal void TestOff()=>capButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
#endif
    public override void Sync(Snapshot snap){
        if(snap.Processed<pending)return;
        var live=snap.Rows.FirstOrDefault(x=>x.Key==row.Key);
        if(live==null){close();return;}
        bool muteChanged=live.Muted!=row.Muted;
        row=live;level.Text=row.Level+"%";level.Foreground=row.Muted?UI.Sub:UI.Ink;
        if(muteChanged&&home&&!IsMouseCaptureWithin)MainPage();
    }
    void NewPage(string label){
        home=false;body.Children.Clear();scroll.ScrollToTop();
        var back=Line("\uE72B",label,MainPage);
        Divider();if(IsLoaded)back.Focus();
    }
    void MainPage(){
        home=true;body.Children.Clear();scroll.ScrollToTop();
        if(!row.Locked){
            memoryButton=Line("\uE74E",Lang.RememberVolume,()=>{
                bool next=memory=!memory;
                pending=engine.Change(row,r=>r.Memory=next);
                ShowSwitch(memoryButton,next);
            },Toggle(memory));
            ShowSwitch(memoryButton,memory);
            capButton=Line("\uE9D9",Lang.VolumeLimit,()=>{
                enabled=!enabled;
                int next=enabled?cap:100;
                pending=engine.Change(row,r=>r.Cap=next);
                ShowSwitch(capButton,enabled);
                capLine.Visibility=enabled?Visibility.Visible:Visibility.Collapsed;
            },Toggle(enabled));
            ShowSwitch(capButton,enabled);
            capLine=new Grid{Height=unit,Margin=new Thickness(font+32,0,7,0),
                Visibility=enabled?Visibility.Visible:Visibility.Collapsed};
            capLine.ColumnDefinitions.Add(new ColumnDefinition());
            capLine.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(font*4)});
            slider=new DiamondSlider(cap,SetLimit);capLine.Children.Add(slider);
            value=UI.Text(cap+"%",font+3,UI.Gold);value.FontWeight=FontWeights.SemiBold;
            var presets=UI.Button(value,Lang.ChooseALimit,Presets);
            Grid.SetColumn(presets,1);capLine.Children.Add(presets);body.Children.Add(capLine);
            Divider();
            if(!row.SystemSound&&row.Pid>0){
                Line("\uE7F4",Lang.ChangeOutputDevice,Routes,Next());
                Line("\uE7F6",Lang.BackgroundVolume,Dimming,Next(background==100?Lang.Off:background+"%"));
                Line("\uE70F",Lang.RenameApp,Rename,Next());
            }
            Line("\uE81C",Lang.CorrectionHistory,History,Next());
            Divider();
        }else{
            var msg=UI.Text(Lang.UnidentifiedAppVolumeOnly,font-2,UI.Sub);
            msg.Margin=new Thickness(10);body.Children.Add(msg);
        }
        Line(row.Muted?"\uE995":"\uE74F",row.Muted?Lang.Unmute:Lang.Mute,()=>{engine.Mute(row);close();});
        if(!row.Locked)Line("\uE777",Lang.ResetSettings,Reset);
    }
    void Rename(){
        NewPage(Lang.RenameApp);
        var note=UI.Text(Lang.OriginalName+row.Name+Lang.ThisNameAppliesToAll,font-1,UI.Sub);
        note.Margin=new Thickness(12,5,12,8);note.TextWrapping=TextWrapping.Wrap;body.Children.Add(note);
        var input=new TextBox{Text=row.DisplayName,MaxLength=64,FontSize=font,Padding=new Thickness(7,4,7,4),
            Foreground=UI.Ink,CaretBrush=UI.Ink,Background=UI.Panel,BorderBrush=UI.Accent,Margin=new Thickness(12,0,12,10)};
        input.Background=PointerFeedback.Surface(input,UI.Panel);
        AutomationProperties.SetName(input,Lang.AppDisplayName);body.Children.Add(input);
        Action<string> save=text=>{
            string label=text.Trim(),key=row.Key;
            if(label.Length>64||label.Any(char.IsControl)){input.SelectAll();input.Focus();return;}
            if(label==row.Name)label="";
            engine.Edit(p=>p.Rename(key,label));close();
        };
        input.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;save(input.Text);}};
        Line("\uE74E",Lang.Save,()=>save(input.Text));
        Line("\uE777",Lang.RestoreOriginalName,()=>save(""));
        input.Focus();input.SelectAll();
    }
    void SetLimit(int n){
        cap=n;value.Text=n+"%";
        pending=engine.Change(row,r=>r.Cap=n);
    }
    void Presets(){
        NewPage(Lang.VolumeLimit);
        if(row.Normal<100)Line("\uE9D9",Lang.UseCurrentLevel,()=>{SetLimit(row.Normal);MainPage();},UI.Text(row.Normal+"%",font,UI.Gold));
        foreach(int n in new[]{5,10,20,30,50,80})
            Line(n==cap?"\uE73E":"",""+n+"%",()=>{SetLimit(n);MainPage();});
    }
    void Dimming(){
        NewPage(Lang.BackgroundVolume);
        foreach(int n in new[]{100,50,25,10,0})
            Line(n==background?"\uE73E":"",n==100?Lang.NoChange:n==0?Lang.MuteInBackground:Lang.Normal+n+"%",()=>{
                background=n;pending=engine.Change(row,r=>r.Background=n);MainPage();
            });
    }
    void Routes(){
        NewPage(Lang.ChangeOutputDevice);
        Line("\uE767",Lang.UseDefaultOutput,()=>{engine.Route(row,null);close();});
        Divider();
        foreach(var d in engine.View.Devices){
            var b=Line(d.Id==row.Id?"\uE73E":"",d.Name,()=>{engine.Route(row,d.Id);close();});b.ToolTip=d.Name;
        }
    }
    void History(){
        NewPage(Lang.CorrectionHistory);
        var entries=engine.View.History.Where(x=>x[0]==row.Key).Take(12).Select(x=>x[1]+Lang.Reason(x[2]));
        foreach(string entry in entries.DefaultIfEmpty(Lang.NoAdjustmentAtStartup)){
            var label=UI.Text(entry,font-2,UI.Ink);label.Margin=new Thickness(11,7,5,7);body.Children.Add(label);
        }
    }
    void Reset(){
        NewPage(Lang.ResetSettings);
        var note=UI.Text(Lang.ClearSavedVolumeAndCustom,font,UI.Sub);
        note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(12);body.Children.Add(note);
        Line("\uE777",Lang.Reset,()=>{
            engine.Forget(new[]{row.Key},true,ex=>Dispatcher.BeginInvoke(new Action(()=>MessageBox.Show(Lang.CouldNotChangeSettings+ex.Message))));
            close();
        });
        Line("\uE711",Lang.Cancel,MainPage);
    }
}

sealed class DiamondSlider : FrameworkElement {
#if TEST
    internal void TestSet(int n)=>Set(n);
#endif
    int current;
    readonly Action<int> changed;
    public DiamondSlider(int n,Action<int> update){
        current=n;changed=update;Focusable=true;PointerFeedback.Slider(this);
        AutomationProperties.SetName(this,Lang.VolumeLimit);AutomationProperties.SetItemStatus(this,n+"%");
        ToolTip=Lang.DragToAdjustUseThe;
    }
    protected override void OnRender(DrawingContext g){
        double y=ActualHeight/2,w=Math.Max(0,ActualWidth-22),x=10+w*current/99;
        g.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        g.DrawRoundedRectangle(UI.Track,null,new Rect(10,y-2,w,4),2,2);
        g.DrawRoundedRectangle(UI.Gold,null,new Rect(10,y-2,x-10,4),2,2);
        g.PushTransform(new RotateTransform(45,x,y));
        double r=6+PointerFeedback.Amount(this);
        g.DrawRoundedRectangle(UI.Gold,new Pen(IsKeyboardFocused?UI.Accent:UI.Ink,1.5),new Rect(x-r,y-r,2*r,2*r),1,1);
        g.Pop();
    }
    void Set(int n){
        n=Math.Max(0,Math.Min(99,n));if(n==current)return;
        current=n;changed(n);AutomationProperties.SetItemStatus(this,n+"%");InvalidateVisual();
    }
    void Drag(MouseEventArgs e)=>Set((int)Math.Round(99*(e.GetPosition(this).X-10)/Math.Max(1,ActualWidth-22)));
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){Focus();CaptureMouse();Drag(e);e.Handled=true;}
    protected override void OnMouseMove(MouseEventArgs e){if(IsMouseCaptured)Drag(e);}
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){if(IsMouseCaptured){ReleaseMouseCapture();e.Handled=true;}}
    protected override void OnMouseWheel(MouseWheelEventArgs e){Set(current+Math.Sign(e.Delta));e.Handled=true;}
    protected override void OnKeyDown(KeyEventArgs e){
        if(e.Key==Key.Left||e.Key==Key.Right||e.Key==Key.Home||e.Key==Key.End){
            Set(e.Key==Key.Home?0:e.Key==Key.End?99:current+(e.Key==Key.Left?-1:1));e.Handled=true;
        }
    }
}
