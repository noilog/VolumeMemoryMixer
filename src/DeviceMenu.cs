using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

sealed class DeviceMenu : MixerMenu {
    readonly TextBlock icon,title,description;
    readonly Button visible,pin,current,select,mute,unmute;
    bool shown,pinned;
    public DeviceMenu(Engine e,Row source,Action dismiss,Action settings):base(e,source,dismiss){
        header.Height=unit*1.85;
        icon=UI.Glyph("",UI.Ink,font*2);icon.Margin=new Thickness(0,0,11,0);
        header.Children.Add(icon);
        level.FontSize=font+10;level.FontWeight=FontWeights.SemiBold;
        level.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(level,Dock.Right);header.Children.Add(level);
        var names=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        title=UI.Text("",font+3);title.FontWeight=FontWeights.SemiBold;
        description=UI.Text("",font-2,UI.Sub);
        names.Children.Add(title);names.Children.Add(description);header.Children.Add(names);
        NameDevice();
        shown=!e.View.Settings.Hidden.Contains(row.Id);
        pinned=e.View.Settings.TrayPins.Contains(row.Id);
        current=Line("\uE767",Lang.DefaultOutput,()=>{},UI.Glyph("\uE73E",UI.Accent,font+1));
        current.IsEnabled=false;
        select=Line("\uE767",Lang.SetAsDefault,()=>{engine.Select(row.Id);close();});
        visible=Line("\uE890",Lang.ShowInMixer,()=>{
            pending=engine.Edit(p=>UI.Toggle(p.Hidden,source.Id));
            ShowSwitch(visible,shown=!shown);
        },Toggle(shown));
        pin=Line("\uE718",Lang.PinToTrayMenu,()=>{
            pending=engine.Edit(p=>UI.Toggle(p.TrayPins,source.Id));
            ShowSwitch(pin,pinned=!pinned);
        },Toggle(pinned));
        var symbol=((DockPanel)pin.Content).Children[0];
        symbol.RenderTransformOrigin=new Point(.5,.5);
        symbol.RenderTransform=new RotateTransform(-45);
        ShowSwitch(visible,shown);ShowSwitch(pin,pinned);
        Divider();
        Action toggleMute=()=>{engine.Mute(row);close();};
        mute=Line("\uE74F",Lang.Mute,toggleMute);
        unmute=Line("\uE995",Lang.Unmute,toggleMute);
        Line("\uE713",Lang.DeviceSettings,()=>{close();settings();},Next());
        PreviewKeyDown+=(s,args)=>{
            if(args.Key==Key.Escape||args.Key==Key.Back){args.Handled=true;close();}
        };
        Sync(e.View);
    }
    void NameDevice(){
        int split=row.Name.IndexOf(" (",StringComparison.Ordinal);
        bool parts=split>0&&row.Name.EndsWith(")",StringComparison.Ordinal);
        title.Text=parts?row.Name.Substring(0,split):row.Name;
        description.Text=parts?row.Name.Substring(split+2,row.Name.Length-split-3):"";
        description.Visibility=parts?Visibility.Visible:Visibility.Collapsed;
        header.ToolTip=row.Name;
    }
    public override void Sync(Snapshot snap){
        var live=snap.Rows.FirstOrDefault(r=>r.Master&&r.Id==row.Id);
        if(live==null){close();return;}
        var old=row;row=live;
        if(old.Name!=row.Name)NameDevice();
        icon.Text=row.Muted?"\uE74F":TrayMenu.Glyph(row.Name);
        level.Text=row.Level+"%";level.Foreground=row.Muted?UI.Sub:UI.Accent;
        current.Visibility=row.Default?Visibility.Visible:Visibility.Collapsed;
        select.Visibility=row.Default?Visibility.Collapsed:Visibility.Visible;
        mute.Visibility=row.Muted?Visibility.Collapsed:Visibility.Visible;
        unmute.Visibility=row.Muted?Visibility.Visible:Visibility.Collapsed;
        if(snap.Processed<pending)return;
        bool show=!snap.Settings.Hidden.Contains(row.Id),keep=snap.Settings.TrayPins.Contains(row.Id);
        if(show!=shown)ShowSwitch(visible,shown=show);
        if(keep!=pinned)ShowSwitch(pin,pinned=keep);
    }
#if TEST
    internal void TestSwitches(){
        visible.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        pin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
#endif
}
