using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

sealed class Welcome:Window {
    readonly Engine engine;
    readonly string folder;
    CheckBox startup;
    readonly bool original;
    internal Button StartButton;
    internal Button HelpButton;
    internal ThemedScrollViewer GuideScroll;
    static TextBlock Label(string text,int size=14,Brush ink=null,bool bold=false){
        var label=UI.Text(text,size,ink);
        label.TextWrapping=TextWrapping.Wrap;
        if(bold)label.FontWeight=FontWeights.SemiBold;
        return label;
    }
    static StackPanel Section(StackPanel page,int number,string title){
        var card=new StackPanel();
        page.Children.Add(new Border{Child=card,Background=UI.Panel,CornerRadius=new CornerRadius(10),
            Padding=new Thickness(16,12,16,12),Margin=new Thickness(0,0,0,12)});
        var line=new DockPanel{Margin=new Thickness(0,0,0,10)};
        var n=Label(number.ToString(),14,UI.Bg,true);n.HorizontalAlignment=HorizontalAlignment.Center;
        line.Children.Add(new Border{Background=UI.Accent,Width=24,Height=24,Child=n,CornerRadius=new CornerRadius(12),Margin=new Thickness(0,0,10,0)});
        line.Children.Add(Label(title,17,null,true));card.Children.Add(line);
        return card;
    }
    static FrameworkElement Ring(FrameworkElement child){
        return new Border{Width=34,Height=34,BorderThickness=new Thickness(2),BorderBrush=UI.Accent,
            CornerRadius=new CornerRadius(17),Child=child,VerticalAlignment=VerticalAlignment.Center};
    }
    static FrameworkElement TrayExample(int style){
        var diagram=new StackPanel{Width=392,IsHitTestVisible=false};
        var pop=new Grid{Height=82};
        var icons=new UniformGrid{Rows=2,Columns=3,Width=132,Height=72};
        var tray=new Border{Child=icons,HorizontalAlignment=HorizontalAlignment.Left,
            Background=UI.Bg,BorderBrush=UI.Track,BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(8),Margin=new Thickness(13,0,0,0),Padding=new Thickness(3)};
        pop.Children.Add(tray);
        foreach(string glyph in new[]{"\uE702","\uE753","\uEA18","\uE8B7","vmm","arrow"}){
            FrameworkElement item;
            if(glyph=="vmm"){
                item=Ring(TrayImage(style,21));
            }else item=glyph=="arrow"?UI.Glyph("\uE72B",UI.Accent,20):UI.Glyph(glyph,UI.Sub,17);
            item.HorizontalAlignment=HorizontalAlignment.Center;icons.Children.Add(item);
        }
        var note=new StackPanel{Margin=new Thickness(165,0,0,12),VerticalAlignment=VerticalAlignment.Bottom};
        note.Children.Add(Label("Volume Memory Mixer",15,null,true));
        note.Children.Add(Label(Lang.LeftClickThisIcon,15,UI.Accent,true));pop.Children.Add(note);
        diagram.Children.Add(pop);
        var bar=new DockPanel{Height=42,LastChildFill=false};
        var up=UI.Glyph("\uE70E",UI.Accent,16);up.HorizontalAlignment=HorizontalAlignment.Center;
        var ring=Ring(up);ring.Margin=new Thickness(66,0,10,0);bar.Children.Add(ring);
        bar.Children.Add(Label(Lang.ClickToShowHiddenIcons,13));
        foreach(var el in new[]{Label("10:30",13),UI.Glyph("\uE995",UI.Ink,17),UI.Glyph("\uE701",UI.Ink,16)}){
            el.Margin=new Thickness(0,0,12,0);DockPanel.SetDock(el,Dock.Right);bar.Children.Add(el);
        }
        diagram.Children.Add(new Border{Child=bar,Background=UI.Bg,CornerRadius=new CornerRadius(6),Margin=new Thickness(0,6,0,0)});
        return new Viewbox{Child=diagram,StretchDirection=StretchDirection.DownOnly};
    }
    static FrameworkElement Preview(Engine engine,int size){
        var demo=new StackPanel{IsHitTestVisible=false,IsEnabled=false,Background=UI.Bg};
        KeyboardNavigation.SetTabNavigation(demo,KeyboardNavigationMode.None);
        var m=MixerMetrics.Sizes[size];
        var master=new Row{Master=true,Name=Lang.Speakers,Level=80,Normal=80};
        var game=new Row{Name="Game",File="",Level=22,Normal=22,Rule=new Rule{Memory=true,Saved=22}};
        var speaker=new Strip(engine,master,x=>{},m,0){Background=UI.Bg};
        demo.Children.Add(speaker);
        var strip=new Strip(engine,game,x=>{},m,1);
        var icon=(Button)strip.Children[0];
        icon.Content=UI.Glyph("\uE7FC",UI.Accent,23);
        demo.Children.Add(new Border{Child=strip,BorderBrush=UI.Accent,BorderThickness=new Thickness(2),CornerRadius=new CornerRadius(6),Padding=new Thickness(3,0,3,0)});
        return new Border{Background=UI.Bg,CornerRadius=new CornerRadius(7),Padding=new Thickness(5,0,5,5),Child=demo};
    }
    internal static Image TrayImage(int style,int size){
        bool light=((SolidColorBrush)UI.Bg).Color.G>150;
        using(var bmp=TrayArt.Draw(style,3,light,0,64)){
            return new Image{Width=size,Height=size,Source=BitmapSource.Create(64,64,96,96,PixelFormats.Bgra32,null,Options.Pixels(bmp),256)};
        }
    }
    int theme,style,size;
    bool enable;
    readonly string error;
    readonly ThemedTitleBar bar;
    int language;
    internal long Ticket;
    internal Button NextButton,BackButton;
    public Welcome(Engine engine,string folder){
        this.engine=engine;this.folder=folder;
        var p=engine.View.Settings;
        language=p.Language;theme=p.Theme;style=p.TrayStyle;size=p.MixerSize;
        try{enable=original=Startup.StartupLink(folder,Program.Exe,null);}catch(Exception ex){error=ex.Message;}
        
        Width=Math.Min(530,SystemParameters.WorkArea.Width-12);
        Height=Math.Min(798,SystemParameters.WorkArea.Height-16);
        ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=new FontFamily("Yu Gothic UI");UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        bar=new ThemedTitleBar(this);
        PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)Close();};
        Build(false);
    }
    static Button ActionButton(string title,Action run,bool primary){
        var b=UI.Button(Label(title,16,primary?UI.Bg:UI.Ink,true),title,run);
        b.Height=43;b.Background=primary?UI.Accent:UI.Panel;b.IsDefault=primary;b.ToolTip=null;
        return b;
    }
    static UniformGrid Choices(StackPanel page,string title,int columns){
        var section=new StackPanel();
        page.Children.Add(new Border{Background=UI.Panel,CornerRadius=new CornerRadius(9),Padding=new Thickness(12,10,12,11),
            Child=section,Margin=new Thickness(0,0,0,10)});
        var header=Label(title,15,null,true);header.Margin=new Thickness(3,0,0,6);section.Children.Add(header);
        var grid=new UniformGrid{Columns=columns};section.Children.Add(grid);return grid;
    }
    void Choice(Panel panel,string title,FrameworkElement sample,bool chosen,Action change){
        var tile=new StackPanel();
        if(sample!=null)tile.Children.Add(sample);
        var caption=Label(title,13,chosen?UI.Accent:UI.Ink,chosen);
        caption.HorizontalAlignment=HorizontalAlignment.Center;
        caption.Margin=new Thickness(0,sample==null?0:4,0,0);tile.Children.Add(caption);
        var frame=new Border{Child=tile,CornerRadius=new CornerRadius(6),Padding=new Thickness(3,6,3,6),
            Background=UI.Bg,BorderThickness=new Thickness(2),BorderBrush=chosen?UI.Accent:Brushes.Transparent};
        var button=UI.Button(frame,title,()=>{
            if(chosen)return;
            double offset=GuideScroll.VerticalOffset;
            change();Build(false);GuideScroll.ScrollToVerticalOffset(offset);
        },stretch:true);
        button.Margin=new Thickness(2);AutomationProperties.SetItemStatus(button,chosen?Lang.Selected:"");
        panel.Children.Add(button);
    }
    void Setup(StackPanel page,StackPanel footer){
        var intro=new DockPanel{Margin=new Thickness(2,0,0,13)};
        var logo=new Image{Width=48,Height=48,Margin=new Thickness(0,0,16,0)};
        using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(Program.Exe)){
            if(ico!=null)logo.Source=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
        }
        intro.Children.Add(logo);
        var words=new StackPanel();
        words.Children.Add(Label(Lang.WelcomeToVolumeMemoryMixer,20,null,true));
        words.Children.Add(Label(Lang.VmmRunsInYourSystem+
            (engine.View.Settings.DefaultMemory?Lang.ItSavesEachAppS:Lang.VolumeMemoryIsOffFor),13,UI.Sub));
        intro.Children.Add(words);page.Children.Add(intro);
        var languages=Choices(page,Lang.LanguageTitle,3);
        var labels=Lang.Choices;
        for(int i=0;i<labels.Length;i++){
            int n=i;
            Choice(languages,labels[n],null,n==language,()=>language=n);
        }
        var colors=Choices(page,Lang.Theme,5);
        string[] names={Lang.Dark,Lang.Light,Lang.Sky,Lang.Night,Lang.Cherry};
        for(int i=0;i<5;i++){
            int n=i;
            var sample=new StackPanel{Background=UI.PaletteColor(i,0),Height=34};
            sample.Children.Add(new Border{Background=UI.PaletteColor(i,1),Height=13});
            var rail=new Grid{Margin=new Thickness(6,6,6,0)};
            rail.Children.Add(new Border{Background=UI.PaletteColor(i,6),Height=3});
            rail.Children.Add(new Border{Background=UI.PaletteColor(i,4),Height=3,HorizontalAlignment=HorizontalAlignment.Left,Width=25});
            rail.Children.Add(new Border{Background=UI.PaletteColor(i,4),Width=9,Height=9,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(21,0,0,0),CornerRadius=new CornerRadius(5)});
            sample.Children.Add(rail);
            Choice(colors,names[i],sample,theme==i,()=>theme=n);
        }
        var icons=Choices(page,Lang.TrayIcon,3);
        for(int i=0;i<TrayArt.Titles.Length;i++){
            int n=i;Choice(icons,TrayArt.Titles[i],TrayImage(i,24),i==style,()=>style=n);
        }
        var sizes=Choices(page,Lang.MixerSize,3);
        for(int i=0;i<3;i++){
            int n=i;Choice(sizes,new[]{Lang.Small,Lang.Medium,Lang.Large}[i],null,i==size,()=>size=n);
        }
        var text=Label(Lang.StartVmmWhenISign);
        startup=Options.SelectionBox(text,enable,UI.Bg);
        startup.Checked+=(s,e)=>enable=true;startup.Unchecked+=(s,e)=>enable=false;
        AutomationProperties.SetName(startup,text.Text);
        startup.Height=36;page.Children.Add(startup);
        if(error!=null){startup.IsEnabled=false;startup.Opacity=.6;page.Children.Add(Label(error,12,UI.Gold));}
        var hint=Label(Lang.YouCanChangeTheseIn,13,UI.Sub);
        hint.Margin=new Thickness(0,4,0,8);footer.Children.Add(hint);
        NextButton=ActionButton(Lang.Next,()=>Build(true),true);footer.Children.Add(NextButton);
    }
    // Palette is shared by the other windows. Only borrow it while constructing the preview.
    void Build(bool instructions){
        int previous=UI.Theme;var previousLanguage=Lang.PreviewMode;
        try{
            Lang.PreviewMode=language;Title=Program.NameText+Lang.GettingStarted;
            UI.Palette(theme);Background=UI.Bg;bar.Apply();
            var body=new DockPanel{Margin=new Thickness(20,13,20,16)};Content=body;
            var header=new DockPanel{Margin=new Thickness(0,0,0,12)};
            DockPanel.SetDock(header,Dock.Top);body.Children.Add(header);
            var step=Label(instructions?"2 / 2":"1 / 2",14,UI.Accent,true);
            DockPanel.SetDock(step,Dock.Right);header.Children.Add(step);
            header.Children.Add(Label(instructions?Lang.UsingTheMixer:Lang.Setup,16,null,true));
            var footer=new StackPanel();
            if(!instructions){DockPanel.SetDock(footer,Dock.Bottom);body.Children.Add(footer);}
            var page=new StackPanel();
            GuideScroll=new ThemedScrollViewer(UI.Bg){Content=page};body.Children.Add(GuideScroll);
            if(instructions){Instructions(page,footer);page.Children.Add(footer);}
            else Setup(page,footer);
        }finally{Lang.PreviewMode=previousLanguage;UI.Palette(previous);}
    }
    void Instructions(StackPanel page,StackPanel footer){
        var top=Section(page,1,Lang.OpenTheMixerFromThe);
        top.Children.Add(TrayExample(style));
        var link=Label(Lang.KeepTheIconVisible,13,UI.Accent);
        link.TextDecorations=TextDecorations.Underline;
        var help=Label(Lang.ClickInTheTaskbarAnd,13);
        help.Visibility=Visibility.Collapsed;
        HelpButton=UI.Button(link,link.Text,()=>help.Visibility=help.IsVisible?Visibility.Collapsed:Visibility.Visible);
        HelpButton.HorizontalAlignment=HorizontalAlignment.Left;HelpButton.Margin=new Thickness(0,4,0,0);
        HelpButton.ToolTip=null;top.Children.Add(HelpButton);top.Children.Add(help);
        var second=Section(page,2,Lang.AdjustAnAppSVolume);
        second.Children.Add(Preview(engine,size));
        var tip=Label(Lang.RightClickTheHighlightedRow,14);
        tip.Margin=new Thickness(0,8,0,0);second.Children.Add(tip);
        var warning=new DockPanel{Margin=new Thickness(0,4,0,3)};
        var sign=UI.Glyph("\uE7BA",UI.Gold,17);sign.Margin=new Thickness(0,0,8,0);
        warning.Children.Add(sign);warning.Children.Add(Label(Lang.LowerSpeakerVolumeBeforeOpening,13,UI.Gold));
        footer.Children.Add(warning);
        var buttons=new DockPanel{Margin=new Thickness(0,8,0,0)};
        BackButton=ActionButton(Lang.Back,()=>Build(false),false);
        BackButton.Width=108;BackButton.Margin=new Thickness(0,0,10,0);
        buttons.Children.Add(BackButton);
        StartButton=ActionButton(Lang.GetStarted,Finish,true);
        buttons.Children.Add(StartButton);footer.Children.Add(buttons);
        var caption=Label(Lang.TheMixerWillOpen,12,UI.Sub);caption.Margin=new Thickness(0,6,0,0);
        caption.HorizontalAlignment=HorizontalAlignment.Center;footer.Children.Add(caption);
    }
    void Finish(){
        if(enable!=original){
            try{Startup.StartupLink(folder,Program.Exe,enable);}
            catch(Exception ex){MessageBox.Show(this,Lang.CouldNotChangeStartupSettings+ex.Message,Title);return;}
        }
        Ticket=engine.Edit(p=>{p.Language=language;p.GuideSeen=true;p.Theme=theme;p.TrayStyle=style;p.MixerSize=size;});
        DialogResult=true;
    }
}
