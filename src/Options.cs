using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Linq;
using Microsoft.Win32;
using System.Collections.Generic;

class Options:Window {
    readonly Engine engine;
    readonly ThemedTitleBar titleBar;
    Preferences prefs;
    StackPanel list;
    TextBlock status;
    int page;
    long pending;
    
    readonly string[] glyphs={"\uE713","\uE790","\uE995","\uEA18","\uE71D","\uE7F4","\uEDA2","\uE946"};
    static readonly string version=Updates.Display;
    internal Action CheckUpdates;
    readonly Action showGuide;
    readonly Action beforeReset;
    long refreshTicket;
    Action afterRefresh;
    public Options(Engine engine,Action beforeReset=null,Action showGuide=null){
        this.showGuide=showGuide;
        this.beforeReset=beforeReset;
        this.engine=engine;
        Title=Lang.VolumeMemoryMixerSettings;Width=860;Height=610;MinWidth=740;MinHeight=470;
        FontFamily=new FontFamily("Yu Gothic UI");FontSize=14;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        titleBar=new ThemedTitleBar(this);
        Build();
    }
    void Edit(Action<Preferences> change){
        change(prefs);
        pending=engine.Edit(change);
        Sync();
    }
    string deviceState;
    Action<Preferences> syncApps;
    static string DeviceState(Snapshot s)=>string.Join("\n",s.Devices.Select(d=>d.Id+"|"+d.Name+"|"+d.Default+"|"+s.Settings.Hidden.Contains(d.Id)+"|"+s.Settings.TrayPins.Contains(d.Id)));
    public void Sync(){
        var snap=engine.View;
        if(refreshTicket!=0&&snap.Processed>=refreshTicket){
            refreshTicket=0;IsEnabled=true;
            var done=afterRefresh;afterRefresh=null;
            if(done!=null)done();else Build();
            return;
        }
        status.Text=snap.SaveFailed?Lang.SaveFailedRetrying:snap.Processed<pending||snap.Saving?Lang.Saving:Lang.Saved;
        status.Foreground=snap.SaveFailed?UI.Gold:UI.Sub;
        if(snap.Processed<pending)return;
        if(page==4)syncApps?.Invoke(snap.Settings);
        else if((page==0&&prefs.Shortcut!=snap.Settings.Shortcut)||(page==2&&deviceState!=DeviceState(snap)))Build();
    }
    static TextBlock Text(string s,int size=14,Brush ink=null,bool bold=false){
        var t=UI.Text(s,size,ink);t.TextWrapping=TextWrapping.Wrap;
        if(bold)t.FontWeight=FontWeights.SemiBold;return t;
    }
    static void Place(DockPanel p,FrameworkElement child,Dock side){
        DockPanel.SetDock(child,side);p.Children.Add(child);
    }
    static ScrollViewer Scroll(UIElement content,Brush surface)=>new ThemedScrollViewer(surface){Content=content};
    public void ShowDevices()=>Navigate(2);
    internal void Navigate(int n){page=n;Build();}
    public void Build(){
        string[] titles={Lang.General,Lang.Appearance,Lang.Outputs,Lang.VolumeProtection,Lang.AppSettings,Lang.TrayControls,Lang.Data,Lang.About};
        Title=Program.NameText+"   ·   "+Lang.Settings;
        syncApps=null;
        if(prefs==null||engine.View.Processed>=pending)prefs=engine.View.Settings.Copy();
        Background=UI.Bg;titleBar.Apply();
        var root=new DockPanel();Content=root;
        var side=new DockPanel{Width=204,Background=UI.Panel};
        Place(root,side,Dock.Left);
        var head=Text(Lang.Settings,23,null,true);head.Margin=new Thickness(22,21,0,20);
        Place(side,head,Dock.Top);
        var foot=Text(version,12,UI.Sub);foot.Margin=new Thickness(23,10,0,16);
        Place(side,foot,Dock.Bottom);
        var nav=new StackPanel{Margin=new Thickness(9,0,9,0)};side.Children.Add(Scroll(nav,UI.Panel));
        for(int i=0;i<titles.Length;i++){
            int n=i;var ink=i==page?UI.Accent:UI.Ink;
            var row=new DockPanel();
            row.Children.Add(new Border{Width=3,Height=23,CornerRadius=new CornerRadius(2),Background=i==page?ink:null});
            var icon=UI.Glyph(glyphs[i],ink,17);icon.Margin=new Thickness(12,0,12,0);row.Children.Add(icon);
            row.Children.Add(UI.Text(titles[i],14,ink));
            var b=UI.Button(row,titles[i],()=>Navigate(n),stretch:true);b.ToolTip=null;
            b.Height=43;b.Margin=new Thickness(0,1,0,1);if(i==page)b.Background=UI.Bg;nav.Children.Add(b);
        }
        var main=new DockPanel();root.Children.Add(main);
        var bar=new DockPanel{Margin=new Thickness(26,21,27,19)};
        status=Text("");Place(bar,status,Dock.Right);bar.Children.Add(Text(titles[page],24,null,true));
        Place(main,bar,Dock.Top);
        list=new StackPanel{Margin=new Thickness(25,0,25,16)};main.Children.Add(Scroll(list,UI.Bg));
        new Action[]{General,Appearance,Devices,Protection,Apps,Tray,DataPage,About}[page]();
        Sync();
    }
    StackPanel Card(string title,string glyph,string note="",FrameworkElement control=null,Brush ink=null){
        var body=new StackPanel();
        list.Children.Add(new Border{Child=body,Background=UI.Panel,CornerRadius=new CornerRadius(10),
            Margin=new Thickness(0,0,0,14),Padding=new Thickness(19,19,19,19)});
        var top=new DockPanel();body.Children.Add(top);
        if(control!=null)Place(top,control,Dock.Right);
        var icon=glyph=="◇"?Text(glyph,26,UI.Gold,true):UI.Glyph(glyph,ink??UI.Accent,23);icon.Margin=new Thickness(0,0,14,0);
        top.Children.Add(icon);
        var labels=new StackPanel{Margin=new Thickness(0,0,9,0)};
        labels.Children.Add(Text(title,17,null,true));
        if(note!=""){var hint=Text(note,14,UI.Sub);hint.Margin=new Thickness(0,6,0,0);labels.Children.Add(hint);}
        top.Children.Add(labels);return body;
    }
    static void RuleLine(Panel p)=>p.Children.Add(new Border{Height=1,Background=UI.Track,Opacity=.55,Margin=new Thickness(0,14,0,12)});
    Button Button(string title,Action fn){
        var b=UI.Button(Text(title,14,UI.Accent,true),title,()=>{try{fn();}catch(Exception e){MessageBox.Show(this,e.Message,Title);}});
        b.Background=UI.Bg;b.Height=35;b.Margin=new Thickness(2);b.ToolTip=null;return b;
    }
    Button Switch(string title,bool value,Action<bool> change){
        Button b=null;
        Action draw=()=>{
            b.Content=new Border{Width=40,Height=22,CornerRadius=new CornerRadius(11),Background=value?UI.Accent:UI.Track,
                Child=new Ellipse{Width=16,Height=16,Margin=new Thickness(3,0,3,0),Fill=Brushes.White,
                    HorizontalAlignment=value?HorizontalAlignment.Right:HorizontalAlignment.Left}};
            AutomationProperties.SetItemStatus(b,value?"ON":"OFF");
        };
        b=UI.Button(null,title,()=>{
            try{change(!value);value=!value;draw();}catch(Exception ex){MessageBox.Show(this,ex.Message,Title);}
        },48);draw();b.Height=32;return b;
    }
    static TextBox Input(string title,string value){
        var input=new TextBox{Text=value,Foreground=UI.Ink,Background=UI.Bg,BorderBrush=UI.Track,
            CaretBrush=UI.Ink,Height=32,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(7,0,7,0)};
        input.Background=PointerFeedback.Surface(input,UI.Bg);
        AutomationProperties.SetName(input,title);return input;
    }
    DockPanel Number(string title,int value,int min,int max,Action<int> change){
        var row=new DockPanel{Margin=new Thickness(0,12,0,0)};
        var input=Input(title==""?Lang.StartupLimit:title,value.ToString());input.Width=55;input.TextAlignment=TextAlignment.Center;
        input.Margin=new Thickness(12,0,4,0);
        Place(row,Text("%",14,UI.Sub),Dock.Right);Place(row,input,Dock.Right);
        if(title!=""){var label=Text(title);label.Width=145;row.Children.Add(label);}
        var slider=new SettingBar(min,max,value);row.Children.Add(slider);
        AutomationProperties.SetName(slider,title==""?Lang.StartupLimit:title);
        slider.Changed=n=>{input.Text=n.ToString();change(n);};
        Action commit=()=>{
            if(int.TryParse(input.Text,out int n)&&n>=min&&n<=max)slider.Set(n);
            input.Text=slider.Value.ToString();
        };
        input.ToolTip=min+" ～ "+max+"%";input.LostKeyboardFocus+=(s,e)=>commit();
        input.KeyDown+=(s,e)=>{
            if(e.Key==Key.Enter){commit();input.SelectAll();e.Handled=true;}
            if(e.Key==Key.Escape){input.Text=slider.Value.ToString();e.Handled=true;}
            if(e.Key==Key.Up||e.Key==Key.Down){slider.Set(slider.Value+(e.Key==Key.Up?1:-1));e.Handled=true;}
        };
        return row;
    }
    void General(){
        var languages=Card(Lang.LanguageTitle,"\uE774");
        var choices=new UniformGrid{Columns=3,Margin=new Thickness(0,6,0,0)};
        languages.Children.Add(choices);
        var names=Lang.Choices;
        for(int i=0;i<names.Length;i++){
            int n=i;
            var label=Text(names[n],14,prefs.Language==n?UI.Accent:UI.Ink,true);
            label.HorizontalAlignment=HorizontalAlignment.Center;
            choices.Children.Add(Choice(label,names[n],prefs.Language==n,()=>{
                if(prefs.Language!=n)Edit(p=>p.Language=n);
            }));
        }
        Card(Lang.CheckForUpdatesAutomatically,"\uE895",Lang.CheckGithubAtStartupAnd,
            Switch(Lang.CheckForUpdatesAutomatically,prefs.AutoUpdateCheck,v=>Edit(p=>p.AutoUpdateCheck=v)));
        string folder=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        try{Card(Lang.StartAtSignIn,"\uE768",Lang.CreateAShortcutInThe,
            Switch(Lang.StartAtSignInLabel,Startup.StartupLink(folder,Program.Exe,null),v=>Startup.StartupLink(folder,Program.Exe,v)));}
        catch(Exception e){Card(Lang.StartAtSignInLabel,"\uE7BA",e.Message);}
        Card(Lang.EnableKeyboardShortcut,"\uE765",Lang.PressCtrlAltShiftF,
            Switch(Lang.KeyboardShortcut,prefs.Shortcut,v=>Edit(p=>p.Shortcut=v)));
        Card(Lang.ShowTooltips,"\uE946",Lang.HoverOverTheTrayIcon,
            Switch(Lang.ShowTooltips,prefs.ShowTips,v=>Edit(p=>p.ShowTips=v)));
        var help=Card(Lang.TrayIconControls,"\uE962");
        foreach(string line in new[]{Lang.LeftClickOpenTheMixer,Lang.RightClickSwitchOutputsOpen,Lang.MiddleClickMuteOrUnmute}){
            RuleLine(help);help.Children.Add(Text(line));
        }
    }
    void Protection(){
        var memory=Card(Lang.RememberVolume,"\uE74E",Lang.RememberVolumeForNewApps,
            Switch(Lang.RememberVolume,prefs.DefaultMemory,v=>Edit(p=>p.DefaultMemory=v)));
        RuleLine(memory);memory.Children.Add(Text(Lang.ChangeExistingAppsUnderApp,13,UI.Sub));
        int limit=prefs.Initial<100?prefs.Initial:prefs.LastInitial;
        var input=Number("",limit,0,99,n=>{limit=n;Edit(p=>p.Initial=n);});
        input.Visibility=prefs.Initial==100?Visibility.Collapsed:Visibility.Visible;
        var cap=Card(Lang.StartupLimit,"◇",Lang.ApplyOnceWhenAnApp,
            Switch(Lang.StartupLimit,prefs.Initial<100,on=>{
                int previous=limit;Edit(p=>{p.LastInitial=previous;p.Initial=on?previous:100;});input.Visibility=on?Visibility.Visible:Visibility.Collapsed;
            }),UI.Gold);
        cap.Children.Add(input);
        var next=Button(Lang.AppSettingsLabel,()=>Navigate(4));next.HorizontalAlignment=HorizontalAlignment.Left;list.Children.Add(next);
    }
    Button Choice(UIElement content,string label,bool selected,Action click){
        var frame=new Border{Child=content,Background=UI.Bg,BorderBrush=selected?UI.Accent:UI.Track,
            BorderThickness=new Thickness(selected?2:1),CornerRadius=new CornerRadius(6),Padding=new Thickness(5)};
        var b=UI.Button(frame,label,click,stretch:true);b.Margin=new Thickness(3);b.ToolTip=null;
        AutomationProperties.SetItemStatus(b,selected?Lang.Selected:"");return b;
    }
    void Appearance(){
        var colors=Card(Lang.Theme,"\uE790");
        var themes=new UniformGrid{Columns=5,Margin=new Thickness(0,6,0,0)};colors.Children.Add(themes);
        var names=new[]{Lang.Dark,Lang.Light,Lang.Sky,Lang.Night,Lang.Cherry};
        for(int i=0;i<5;i++){
            int n=i;var tile=new StackPanel();
            var swatch=new DockPanel{Height=27,Background=UI.PaletteColor(i,0)};
            Place(swatch,new Border{Background=UI.PaletteColor(i,1),Width=16},Dock.Left);
            swatch.Children.Add(new Border{Background=UI.PaletteColor(i,4),Height=4,Margin=new Thickness(6,0,6,0),CornerRadius=new CornerRadius(2)});
            tile.Children.Add(swatch);
            var label=Text(names[i],13);label.HorizontalAlignment=HorizontalAlignment.Center;label.Margin=new Thickness(0,4,0,0);
            tile.Children.Add(label);themes.Children.Add(Choice(tile,names[i],prefs.Theme==i,()=>Edit(p=>p.Theme=n)));
        }
        var sizes=new UniformGrid{Columns=3,Width=209};
        var outer=Card(Lang.DisplaySize,"\uE7F4",Lang.AppliesToTheMixerAnd,sizes);
        for(int i=0;i<3;i++){
            int n=i;var label=new[]{Lang.Small,Lang.Medium,Lang.Large}[i];var t=Text(label,13);t.HorizontalAlignment=HorizontalAlignment.Center;
            sizes.Children.Add(Choice(t,label,prefs.MixerSize==i,()=>{Edit(p=>p.MixerSize=n);Build();}));
        }
        var modeRow=new DockPanel{Margin=new Thickness(0,11,0,8)};
        var modeTitle=Text(Lang.AppNames,14,null,true);modeTitle.Width=112;
        modeRow.Children.Add(modeTitle);
        var modes=new UniformGrid{Columns=3};
        var labels=new[]{Lang.IconsOnly,Lang.Always,Lang.OnHover};
        for(int i=0;i<labels.Length;i++){
            int n=i;var label=Text(labels[i],13);label.HorizontalAlignment=HorizontalAlignment.Center;
            modes.Children.Add(Choice(label,labels[i],prefs.NameMode==i,()=>{Edit(p=>p.NameMode=n);Build();}));
        }
        modeRow.Children.Add(modes);outer.Children.Add(modeRow);
        outer.Children.Add(Text(prefs.NameMode==2?Lang.PreviewWhenHovering:Lang.Preview,13,UI.Sub));
        var m=MixerMetrics.Sizes[prefs.MixerSize];
        var demo=new StackPanel{Width=m.Width,Background=UI.Bg,IsHitTestVisible=false,IsEnabled=false};
        KeyboardNavigation.SetTabNavigation(demo,KeyboardNavigationMode.None);
        foreach(var r in new[]{new Row{Master=true,Name="DELL",Level=91,Normal=91},new Row{File=Program.Exe,Name="Volume Memory Mixer",Level=25,Normal=25,Rule=new Rule{Cap=60}}}){
            var bar=new Strip(engine,r,x=>{},m,prefs.NameMode);if(r.Master)bar.Background=UI.Hover;
            demo.Children.Add(bar);
        }
        outer.Children.Add(new Viewbox{Child=demo,StretchDirection=StretchDirection.DownOnly,Margin=new Thickness(0,8,0,0)});
    }
    void Devices(){
        deviceState=DeviceState(engine.View);var card=Card(Lang.OutputDevices,"\uE995",Lang.DragToReorderTheDefault);
        var order=engine.View.Devices.ToList();
        if(order.Count==0)card.Children.Add(Text(Lang.WaitingForAnOutputDevice));
        var tools=new DockPanel{HorizontalAlignment=HorizontalAlignment.Right};
        foreach(var label in new[]{Lang.Pin,Lang.Show,Lang.Order}){
            var t=Text(label,12,UI.Sub);t.TextAlignment=TextAlignment.Center;t.Width=label==Lang.Pin?48:61;tools.Children.Add(t);
        }
        tools.Margin=new Thickness(0,12,0,0);card.Children.Add(tools);
        var rows=new StackPanel();card.Children.Add(rows);
        Row dragging=null;Action render=null;
        Action<Row,int> move=(d,j)=>{
            if(d.Default||j<0||j>=order.Count||order[j].Default)return;
            order.Remove(d);order.Insert(j,d);var ids=order.Select(a=>a.Id).ToList();
            Edit(p=>p.Order=ids.ToList());render();
        };
        render=()=>{
            rows.Children.Clear();
            foreach(var d in order){
                var line=new DockPanel{Height=56,AllowDrop=!d.Default};
                var surface=PointerFeedback.Surface(line,UI.Panel);line.Background=surface;
                foreach(int step in new[]{1,-1}){
                    var b=Button(step==1?"↓":"↑",()=>move(d,order.IndexOf(d)+step));b.Width=27;
                    int j=order.IndexOf(d)+step;b.IsEnabled=!d.Default&&j>=0&&j<order.Count&&!order[j].Default;
                    if(!b.IsEnabled)b.Opacity=.25;
                    Place(line,b,Dock.Right);
                }
                var visible=Switch(d.Name+Lang.ShowLabel,!prefs.Hidden.Contains(d.Id),v=>Edit(p=>SetFlag(p.Hidden,d.Id,!v)));
                visible.Margin=new Thickness(4,0,8,0);Place(line,visible,Dock.Right);
                var pin=Switch(d.Name+Lang.PinLabel,prefs.TrayPins.Contains(d.Id),v=>Edit(p=>SetFlag(p.TrayPins,d.Id,v)));
                Place(line,pin,Dock.Right);
                var icon=UI.Glyph(TrayMenu.Glyph(d.Name),d.Default?UI.Accent:UI.Sub,18);icon.Margin=new Thickness(0,0,10,0);line.Children.Add(icon);
                var label=Text((d.Default?Lang.Default:"")+d.Name,14,d.Default?UI.Accent:UI.Ink);
                label.MaxHeight=45;label.Margin=new Thickness(0,0,8,0);label.ToolTip=d.Name;line.Children.Add(label);
                if(!d.Default){
                    label.Cursor=Cursors.SizeAll;Point? start=null;
                    label.MouseLeftButtonDown+=(s,e)=>start=e.GetPosition(label);
                    label.MouseMove+=(s,e)=>{
                        if(e.LeftButton!=MouseButtonState.Pressed){start=null;return;}
                        if(start.HasValue&&(e.GetPosition(label)-start.Value).Length>5){
                            start=null;dragging=d;try{DragDrop.DoDragDrop(label,new DataObject("VMM.Output",d.Id),DragDropEffects.Move);}finally{dragging=null;}
                        }
                    };
                    line.DragOver+=(s,e)=>{if(dragging!=null)line.Background=UI.Hover;else e.Effects=DragDropEffects.None;};
                    line.DragLeave+=(s,e)=>line.Background=surface;
                    line.Drop+=(s,e)=>{
                        line.Background=surface;
                        if(dragging!=null)move(dragging,order.IndexOf(d));
                    };
                }
                rows.Children.Add(line);
            }
        };render();
        list.Children.Add(Text(Lang.HiddenDevicesRemainProtectedPinned,13,UI.Sub));
    }
    static void SetFlag(List<string> ids,string id,bool value){
        if(ids.Contains(id)!=value)UI.Toggle(ids,id);
    }
    void Failed(Exception ex){
        Dispatcher.BeginInvoke(new Action(()=>MessageBox.Show(Lang.CouldNotChangeSettings+ex.Message,Title,MessageBoxButton.OK,MessageBoxImage.Warning)));
    }
    void WaitForChange(long ticket){
        pending=refreshTicket=ticket;IsEnabled=false;Sync();
    }
    bool Confirm(string message){
#if TEST
        if(ConfirmTest!=null)return ConfirmTest(message);
#endif
        return MessageBox.Show(this,message,Title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
    }
#if TEST
    internal Func<string,bool> ConfirmTest;
#endif
    void DeleteApps(IEnumerable<Rule> selected,bool remove){
        var rules=selected.ToArray();
        if(rules.Length==0)return;
        var lines=rules.Take(6).Select(r=>prefs.DisplayName(r.Key,r.AppLabel)+"  ／  "+r.Device);
        string note=remove?Lang.ClearSavedVolumeAndSettings:
            Lang.ClearSavedVolumeOnlyKeep;
        if(!Confirm(string.Join("\n",lines)+(rules.Length>6?Lang.Plus+(rules.Length-6)+Lang.More:"")+"\n\n"+note+
            Lang.IfMemoryIsOnSaving+rules.Length+Lang.SelectedEntries))return;
        WaitForChange(engine.Forget(rules.Select(r=>r.Key),remove,Failed));
    }
    internal static CheckBox SelectionBox(UIElement line,bool selected,Brush surface=null){
        // Keep native checkbox input and accessibility, but draw both states in the app palette.
        var row=new DockPanel();
        var mark=new Path{Data=Geometry.Parse("M 1,6 L 5,10 L 13,1"),Stroke=UI.Bg,StrokeThickness=2.4,
            StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
            Width=14,Height=12,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var square=new Border{Width=20,Height=20,CornerRadius=new CornerRadius(4),BorderThickness=new Thickness(1.5),
            VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,13,0),Child=mark};
        Place(row,square,Dock.Left);row.Children.Add(line);
        var box=new CheckBox{Content=row,Height=54,IsChecked=selected};
        box.Template=new ControlTemplate(typeof(CheckBox)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))};
        row.Background=PointerFeedback.Surface(box,surface??UI.Panel);
        var accent=UI.Accent;var bg=UI.Bg;var sub=UI.Sub;
        Action paint=()=>{
            bool on=box.IsChecked==true;
            square.Background=on?accent:bg;
            square.BorderBrush=on||box.IsMouseOver||box.IsKeyboardFocused?accent:sub;
            mark.Visibility=on?Visibility.Visible:Visibility.Hidden;
        };
        box.Checked+=(s,e)=>paint();box.Unchecked+=(s,e)=>paint();
        box.MouseEnter+=(s,e)=>paint();box.MouseLeave+=(s,e)=>paint();
        box.IsKeyboardFocusedChanged+=(s,e)=>paint();paint();
        return box;
    }
    void Apps(){
        var search=Input(Lang.SearchByAppOrOutput,"");
        var selected=new HashSet<string>();
        var expanded=new HashSet<string>();
        var summaries=new Dictionary<string,Action>();
        bool selecting=false;
        Action render=null;
        var actions=new WrapPanel{Margin=new Thickness(0,8,0,0),Visibility=Visibility.Collapsed};
        var count=Text("",13,UI.Sub);count.Margin=new Thickness(0,9,8,0);
        var memory=Button(Lang.ClearVolume,()=>DeleteApps(prefs.Rules.Where(r=>selected.Contains(r.Key)),false));
        var all=Button(Lang.ClearAllSettings,()=>DeleteApps(prefs.Rules.Where(r=>selected.Contains(r.Key)),true));
        memory.MinWidth=140;all.MinWidth=148;
        var clear=Button(Lang.DeselectAll,()=>{selected.Clear();render();});clear.MinWidth=90;
        actions.Children.Add(count);actions.Children.Add(clear);actions.Children.Add(memory);actions.Children.Add(all);
        Action updateCount=()=>{
            count.Text=selected.Count+Lang.SelectedLabel;
            clear.IsEnabled=selected.Count>0;clear.Opacity=clear.IsEnabled?1:.45;
            memory.IsEnabled=all.IsEnabled=selected.Count>0;
            memory.Opacity=all.Opacity=selected.Count>0?1:.45;
        };
        Button select=null;
        select=Button(Lang.SelectToDelete,()=>{
            selecting=!selecting;selected.Clear();updateCount();
            string label=selecting?Lang.Cancel:Lang.SelectToDelete;
            select.Content=Text(label,14,UI.Accent,true);AutomationProperties.SetName(select,label);
            actions.Visibility=selecting?Visibility.Visible:Visibility.Collapsed;
            render();
        });
        select.Width=112;
        var filters=Card(Lang.SearchByAppOrOutputLabel,"\uE721",Lang.EditOrDeleteSettingsFor,select);
        search.Margin=new Thickness(0,10,0,0);filters.Children.Add(search);
        filters.Children.Add(actions);
        var results=new StackPanel();list.Children.Add(results);
        render=()=>{
            results.Children.Clear();summaries.Clear();updateCount();
            string query=search.Text.Trim();
            bool pinned=selecting&&query.Length>0&&selected.Count>0;
            bool showResults=pinned;
            Action<string,Brush> heading=(label,ink)=>{
                var header=Text(label,14,ink,true);header.Margin=new Thickness(2,0,0,6);results.Children.Add(header);
            };
            if(pinned)heading(Lang.SelectedPrefix+selected.Count+Lang.EndParen,UI.Accent);
            foreach(var r in prefs.Rules.OrderByDescending(x=>pinned&&selected.Contains(x.Key)).ThenBy(x=>prefs.DisplayName(x.Key,x.App)).ThenBy(x=>x.Device)){
                var display=prefs.DisplayName(r.Key,r.AppLabel);
                if(!selected.Contains(r.Key)){
                    if((display+" "+r.AppLabel+" "+r.Device).IndexOf(query,StringComparison.CurrentCultureIgnoreCase)<0)continue;
                    if(showResults){heading(Lang.Results,UI.Sub);showResults=false;}
                }
                var panel=new StackPanel();
                results.Children.Add(new Border{Child=panel,Padding=new Thickness(12,8,12,8),CornerRadius=new CornerRadius(8),
                    Background=UI.Panel,Margin=new Thickness(0,0,0,9)});
                var line=new DockPanel();var info=UI.Text("",13,UI.Accent);
                Place(line,info,Dock.Right);
                var name=new StackPanel{Margin=new Thickness(0,0,8,0)};
                var title=UI.Text(display,15);title.FontWeight=FontWeights.SemiBold;title.ToolTip=display+"\n"+r.AppLabel;
                name.Children.Add(title);name.Children.Add(UI.Text(r.Device,12,UI.Sub));line.Children.Add(name);
                Action summary=()=>info.Text=Lang.SavedLabel+(!r.Memory?"OFF":r.Saved<0?Lang.NotSaved:r.Saved+"%")+Lang.LimitSummary+(r.Cap==100?Lang.None:r.Cap+"%");
                summaries[r.Key]=summary;
                summary();
                if(selecting){
                    var box=SelectionBox(line,selected.Contains(r.Key));
                    AutomationProperties.SetName(box,display+" ／ "+r.Device);
                    box.Checked+=(s,e)=>{selected.Add(r.Key);if(query.Length>0)render();else updateCount();};
                    box.Unchecked+=(s,e)=>{selected.Remove(r.Key);if(query.Length>0)render();else updateCount();};
                    panel.Children.Add(box);continue;
                }
                var details=new StackPanel{Visibility=Visibility.Collapsed};
                var arrow=UI.Glyph("\uE76C",UI.Accent,12);
                arrow.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(arrow,Dock.Right);line.Children.Insert(0,arrow);
                Action expand=()=>{
                    expanded.Add(r.Key);arrow.Text="\uE70D";
                    details.Visibility=Visibility.Visible;
                    if(details.Children.Count>0)return;
                    Action<Action<Rule>> update=fn=>{Edit(p=>{var rule=p.Get(r.Key);if(rule!=null)fn(rule);});summary();};
                    RuleLine(details);
                    var switches=new DockPanel();
                    Place(switches,Switch(Lang.RememberVolume,r.Memory,on=>update(x=>{x.Memory=on;if(!on)x.Saved=-1;})),Dock.Right);
                    switches.Children.Add(Text(Lang.RememberVolumeTurnOffTo));details.Children.Add(switches);
                    details.Children.Add(Number(Lang.VolumeLimit,r.Cap,0,100,n=>update(x=>x.Cap=n)));
                    details.Children.Add(Number(Lang.BackgroundVolume,r.Background,0,100,n=>update(x=>x.Background=n)));
                    details.Children.Add(Text(Lang.SetTheLimitToTo,12,UI.Sub));
                    var buttons=new WrapPanel{Margin=new Thickness(0,12,0,0)};
                    var forget=Button(Lang.ClearVolume,()=>DeleteApps(new[]{r},false));forget.MinWidth=140;
                    var remove=Button(Lang.ClearAllSettings,()=>DeleteApps(new[]{r},true));remove.MinWidth=148;
                    buttons.Children.Add(forget);buttons.Children.Add(remove);
                    details.Children.Add(buttons);
                };
                var b=UI.Button(line,display+Lang.SettingsLabel,()=>{
                    if(!expanded.Remove(r.Key)){expand();return;}
                    details.Visibility=Visibility.Collapsed;arrow.Text="\uE76C";
                },stretch:true);b.Height=54;panel.Children.Add(b);panel.Children.Add(details);
                if(expanded.Contains(r.Key))expand();
            }
            if(results.Children.Count==0)results.Children.Add(Text(Lang.NoMatchingApps,14,UI.Sub));
        };
        search.TextChanged+=(s,e)=>render();render();
        syncApps=live=>{
            if(results.IsMouseCaptureWithin||results.IsKeyboardFocusWithin&&Keyboard.FocusedElement is TextBox)return;
            bool rebuild=prefs.Rules.Count!=live.Rules.Count||
                !prefs.Aliases.Select(a=>(a.Identity,a.Label)).SequenceEqual(live.Aliases.Select(a=>(a.Identity,a.Label)));
            for(int i=0;!rebuild&&i<live.Rules.Count;i++){
                var local=prefs.Rules[i];var next=live.Rules[i];
                if(local.Key!=next.Key||local.App!=next.App||local.Device!=next.Device||
                   local.Memory!=next.Memory||local.Cap!=next.Cap||local.Background!=next.Background){
                    rebuild=true;break;
                }
                if(local.Saved==next.Saved)continue;
                local.Saved=next.Saved;
                if(summaries.TryGetValue(local.Key,out var refresh))refresh();
            }
            if(!rebuild)return;
            prefs=live.Copy();
            var keys=new HashSet<string>(prefs.Rules.Select(r=>r.Key));
            selected.IntersectWith(keys);expanded.IntersectWith(keys);
            render();
        };
    }
    void Tray(){
        Card(Lang.ScrollOverTheTrayIcon,"\uE962",Lang.AdjustTheDefaultOutputVolume,
            Switch(Lang.ScrollOverTheTrayIcon,prefs.Wheel,v=>Edit(p=>p.Wheel=v)));
        var wheel=Card(Lang.ScrollOverVolumeSliders,"\uE995",Lang.TurnOffToScrollThe,
            Switch(Lang.ScrollOverVolumeSliders,prefs.BarWheel,v=>Edit(p=>p.BarWheel=v)));
        wheel.Children.Add(Number(Lang.StepSizeForBoth,prefs.Step,1,10,n=>Edit(p=>p.Step=n)));
        var icons=Card(Lang.TrayIcon,"\uE7F4",Lang.AdaptsToTheTaskbarColor);
        var choices=new UniformGrid{Columns=2,Margin=new Thickness(0,10,0,0)};
        icons.Children.Add(choices);
        for(int i=0;i<TrayArt.Titles.Length;i++){
            int style=i;
            var line=new StackPanel{Orientation=Orientation.Horizontal};
            foreach(bool light in new[]{false,true}){
                using(var bitmap=TrayArt.Draw(i,3,light,0,40)){
                    var image=System.Windows.Media.Imaging.BitmapSource.Create(bitmap.Width,bitmap.Height,96,96,
                        PixelFormats.Bgra32,null,Pixels(bitmap),bitmap.Width*4);
                    image.Freeze();
                    line.Children.Add(new Border{Width=33,Height=32,Background=light?UI.Color("F5F7FC"):UI.Color("191C21"),
                        Child=new Image{Source=image,Width=22,Height=22}});
                }
            }
            var label=UI.Text(TrayArt.Titles[i],13);label.Margin=new Thickness(8,0,0,0);line.Children.Add(label);
            choices.Children.Add(Choice(line,TrayArt.Titles[i],i==prefs.TrayStyle,()=>{Edit(p=>p.TrayStyle=style);Build();}));
        }
        list.Children.Add(Text(Lang.OrangeMeansProtectionIsPaused,13,UI.Sub));
    }
    void About(){
        var check=Button(Lang.CheckForUpdates,()=>CheckUpdates?.Invoke());check.MinWidth=112;
        Card(Lang.SoftwareUpdates,"\uE895",Lang.IncludesSkippedVersions,check);
        var about=Card("Volume Memory Mixer   "+version,"\uE995",Lang.NoilogFreeToUseResale);
        if(showGuide!=null){
            RuleLine(about);
            about.Children.Add(Button(Lang.OpenSetupGuide,showGuide));
        }
        var folder=System.IO.Path.GetDirectoryName(Program.Exe);
        var manual=System.IO.Path.Combine(folder,"使い方.txt");
        var terms=System.IO.Path.Combine(folder,"利用規約.txt");
        if(System.IO.File.Exists(manual))list.Children.Add(Button(Lang.ReadUserGuide,()=>System.Diagnostics.Process.Start(manual)));
        if(System.IO.File.Exists(terms))list.Children.Add(Button(Lang.ReadTerms,()=>System.Diagnostics.Process.Start(terms)));
        Card(Lang.MixerControls,"\uE9E9",Lang.RightClickAnAppTo);
        Card(Lang.AboutVolumeProtection,"\uE7BA",Lang.AdjustmentsStartAfterAnAudio,null,UI.Gold);
    }
    void DataPage(){
        var backup=Card(Lang.BackUpSettings,"\uEDA2",Lang.IncludesDeviceIdsAndApp);
        backup.Children.Add(Text(Lang.ThePreviousSettingsAreBacked,13,UI.Sub));
        RuleLine(backup);

        backup.Children.Add(Button(Lang.Export,()=>{
            var dlg=new SaveFileDialog{FileName="VolumeMemoryMixer-backup.xml",Filter="XML|*.xml"};
            if(dlg.ShowDialog(this)==true)(engine.View.Processed<pending?prefs:engine.View.Settings).Save(dlg.FileName);
        }));
        backup.Children.Add(Button(Lang.Import,()=>{
            var dlg=new OpenFileDialog{Filter="XML|*.xml"};
            if(dlg.ShowDialog(this)!=true)return;
            var p=Preferences.Read(dlg.FileName);
            if(Confirm(Lang.ReplaceCurrentSettingsAndApply))ImportSettings(p);
        }));
        var cleanup=Card(Lang.ManageSavedApps,"\uE71D",Lang.SelectEntriesToRemoveBy);
        cleanup.Children.Add(Button(Lang.OpenAppSettings,()=>Navigate(4)));
        var reset=Card(Lang.ResetSettingsLabel,"\uE777",Lang.StartupShortcutsAndWindowsOutput,null,UI.Gold);
        RuleLine(reset);
        reset.Children.Add(Button(Lang.ResetButKeepApps,()=>ResetPreferences(true)));
        reset.Children.Add(Button(Lang.ResetIncludingApps,()=>ResetPreferences(false)));
    }
    internal void ImportSettings(Preferences value){
        Exception error=null;
        afterRefresh=()=>{
            if(error==null){Close();return;}
            Build();
            string message=Lang.ImportCanceledBecauseSettingsCould+error.Message;
#if TEST
            if(ImportWarningTest!=null){ImportWarningTest(message);return;}
#endif
            MessageBox.Show(this,message,Title,MessageBoxButton.OK,MessageBoxImage.Warning);
        };
        WaitForChange(engine.Import(value,ex=>error=ex));
    }
#if TEST
    internal Action<string> ImportWarningTest;
#endif
    void ResetPreferences(bool keepApps){
        string scope=keepApps?Lang.KeepSavedVolumesLimitsBackground:
            Lang.ThisAlsoDeletesSavedVolumes;
        if(!Confirm(Lang.RestoreDefaultAppearanceControlsDevice+scope+
            Lang.StartupShortcutsStayUnchangedReset))return;
        beforeReset?.Invoke();
        WaitForChange(engine.ResetSettings(keepApps,Failed));
    }
    internal static byte[] Pixels(System.Drawing.Bitmap bmp){
        var data=bmp.LockBits(new System.Drawing.Rectangle(0,0,bmp.Width,bmp.Height),
            System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try{
            var bytes=new byte[bmp.Width*bmp.Height*4];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0,bytes,0,bytes.Length);
            return bytes;
        }finally{bmp.UnlockBits(data);}
    }
}



sealed class SettingBar:FrameworkElement {
    readonly int min,max;
    public int Value{get;private set;}
    public Action<int> Changed;
    public SettingBar(int min,int max,int value){
        this.min=min;this.max=max;Value=value;Height=32;MinWidth=60;Focusable=true;PointerFeedback.Slider(this);
    }
    public void Set(int n){
        n=Math.Max(min,Math.Min(max,n));if(Value==n)return;
        Value=n;Changed(n);InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc){
        double w=Math.Max(1,ActualWidth-16),x=w*(Value-min)/(max-min);
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        dc.DrawRoundedRectangle(UI.Track,null,new Rect(8,14, w,4),2,2);
        dc.DrawRoundedRectangle(UI.Accent,null,new Rect(8,14,x,4),2,2);
        double radius=7.5+1.5*PointerFeedback.Amount(this);
        dc.DrawEllipse(UI.Accent,new Pen(UI.Panel,1),new Point(8+x,16),radius,radius);
    }
    void Drag(MouseEventArgs e)=>Set(min+(int)Math.Round((max-min)*(e.GetPosition(this).X-8)/Math.Max(1,ActualWidth-16)));
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){Focus();CaptureMouse();Drag(e);e.Handled=true;}
    protected override void OnMouseMove(MouseEventArgs e){if(IsMouseCaptured)Drag(e);}
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){ReleaseMouseCapture();}
    protected override void OnKeyDown(KeyEventArgs e){
        if(e.Key==Key.Left||e.Key==Key.Right){Set(Value+(e.Key==Key.Left?-1:1));e.Handled=true;}
    }
}

