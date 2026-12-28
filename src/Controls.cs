using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Automation;

sealed class MixerMetrics {
    public readonly int Width,Header,Title,Master,App,Icon,MasterText,AppText,Side;
    MixerMetrics(int width,int header,int title,int master,int app,int icon,int masterText,int appText,int side){
        Width=width;Header=header;Title=title;Master=master;App=app;Icon=icon;MasterText=masterText;AppText=appText;Side=side;
    }
    public static readonly MixerMetrics[] Sizes={
        new MixerMetrics(336,32,13,42,38,20,18,15,48),
        new MixerMetrics(380,44,15,54,44,25,24,18,60),
        new MixerMetrics(464,52,18,66,56,31,29,22,74)
    };
}
static class PointerFeedback {
    static readonly Duration Fade=new Duration(TimeSpan.FromMilliseconds(90));
    static bool Light=>((SolidColorBrush)UI.Bg).Color.G>150;
    static readonly DependencyProperty Progress=DependencyProperty.RegisterAttached(
        "HoverProgress",typeof(double),typeof(PointerFeedback),
        new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    public static double Amount(UIElement element)=>(double)element.GetValue(Progress);
    static void Animate(UIElement element,bool active){
        double from=Amount(element),to=active?1:0;
        element.SetValue(Progress,to);
        element.BeginAnimation(Progress,SystemParameters.ClientAreaAnimation&&from!=to
            ?new DoubleAnimation(from,to,Fade){FillBehavior=FillBehavior.Stop}:null);
    }
    public static void Slider(FrameworkElement element){
        element.MouseEnter+=(s,e)=>Animate(element,true);
        element.MouseLeave+=(s,e)=>Animate(element,element.IsMouseCaptured);
        element.LostMouseCapture+=(s,e)=>Animate(element,element.IsMouseOver);
    }
    // Draw above the content so local backgrounds (selected rows, theme tiles)
    // cannot hide feedback or overwrite the persistent selection.
    public static FrameworkElementFactory Overlay(Button button){
        var shade=new FrameworkElementFactory(typeof(Border),"HoverLayer");
        shade.SetValue(UIElement.IsHitTestVisibleProperty,false);
        shade.SetValue(Border.CornerRadiusProperty,new CornerRadius(5));
        shade.SetValue(Border.BackgroundProperty,Light?UI.Color("18000000"):UI.Color("20FFFFFF"));
        shade.SetValue(UIElement.OpacityProperty,new TemplateBindingExtension(Progress));
        button.MouseEnter+=(s,e)=>Animate(button,button.IsEnabled);
        button.MouseLeave+=(s,e)=>Animate(button,false);
        return shade;
    }
    public static SolidColorBrush Surface(FrameworkElement target,Brush background){
        var normal=((SolidColorBrush)background).Color;
        double blend=Light ? .08 : .12;
        byte tint=(byte)(Light?0:255);
        Func<byte,byte> mix=v=>(byte)Math.Round(v+(tint-v)*blend);
        var hot=Color.FromRgb(mix(normal.R),mix(normal.G),mix(normal.B));
        var brush=new SolidColorBrush(normal);
        Action<Color> paint=color=>{
            var from=brush.Color;
            brush.Color=color;
            brush.BeginAnimation(SolidColorBrush.ColorProperty,SystemParameters.ClientAreaAnimation&&from!=color
                ?new ColorAnimation(from,color,Fade){FillBehavior=FillBehavior.Stop}:null);
        };
        target.MouseEnter+=(s,e)=>{if(target.IsEnabled)paint(hot);};
        target.MouseLeave+=(s,e)=>paint(normal);
        return brush;
    }
}
static class UI {
    public static Brush Color(string hex){
        var b=(SolidColorBrush)new BrushConverter().ConvertFromString("#"+hex);b.Freeze();return b;
    }
    public static Brush Bg,Panel,Ink,Sub,Accent,Gold,Track,Hover;
    public static int Theme=-1;
    static readonly string[] palettes={
            "181B21 23394F F4F7FC A4B4C8 65C4FF FFCA69 526579 314961",
            "FBFCFE E5EFFA 142436 49607B 0766B3 AC5800 B6C8DB D9E9F7",
            "F4FBFF D2EEFF 123452 446A85 0078AF AE5400 A7C9E0 C1E8FC",
            "1A1931 302E54 F6F2FF C1BBEA B3A3FF FFCC80 595680 413D67",
            "FFF7FA FBE2EE 50293E 81546B B83271 A54C00 DDBACB F8D8E9"};
    public static Brush PaletteColor(int theme,int index)=>Color(palettes[theme].Split(' ')[index]);
    public static void Palette(int theme){
        Theme=theme;
        var colors=palettes[theme].Split(' ').Select(Color).ToArray();
        Bg=colors[0];Panel=colors[1];Ink=colors[2];Sub=colors[3];Accent=colors[4];Gold=colors[5];Track=colors[6];Hover=colors[7];
    }
    public static TextBlock Text(string text,double size=13,Brush ink=null)=>new TextBlock{
        Text=text,FontSize=size,Foreground=ink??Ink,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    public static Button Button(object content,string tip,Action act,double width=double.NaN,bool stretch=false){
        var b=new Button{Content=content,ToolTip=tip,Width=width,Foreground=Ink,Background=Brushes.Transparent,
            BorderThickness=new Thickness(0),FontSize=13,Padding=new Thickness(3),MinHeight=27};
        var t=new ControlTemplate(typeof(Button));
        var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(4));
        border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
        var c=new FrameworkElementFactory(typeof(ContentPresenter));
        c.SetValue(FrameworkElement.HorizontalAlignmentProperty,stretch?HorizontalAlignment.Stretch:HorizontalAlignment.Center);
        c.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        var layers=new FrameworkElementFactory(typeof(Grid));
        layers.AppendChild(c);layers.AppendChild(PointerFeedback.Overlay(b));
        border.AppendChild(layers);t.VisualTree=border;
        b.Template=t;AutomationProperties.SetName(b,tip);b.Click+=(s,e)=>act();return b;
    }
    public static TextBlock Glyph(string text,Brush ink=null,int size=17){
        var t=Text(text,size,ink);t.FontFamily=new FontFamily("Segoe MDL2 Assets");return t;
    }
    static Dictionary<string,ImageSource> icons=new Dictionary<string,ImageSource>();
    static readonly DrawingImage desktop=DesktopImage();
    static DrawingImage DesktopImage(){
        var art=new DrawingGroup();
        var edge=new Pen(Color("344963"),.85);
        var silver=new LinearGradientBrush(Colors.White,Colors.LightSteelBlue,65);
        var screen=new LinearGradientBrush(Colors.Aqua,Colors.RoyalBlue,50);
        using(var g=art.Open()){
            g.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,32,32));
            // Tower, drive bay and power indicator.
            g.DrawRoundedRectangle(silver,edge,new Rect(21,3,10,24),1.6,1.6);
            g.DrawRoundedRectangle(Color("344963"),null,new Rect(22.5,4.5,7,21),.8,.8);
            g.DrawRectangle(Color("A8BDD2"),null,new Rect(24,7,4,1));
            g.DrawEllipse(Color("65FFDB"),null,new Point(26.8,21.5),1.25,1.25);
            // Monitor foot, bezel and blue glass.
            g.DrawRectangle(silver,edge,new Rect(9,23,6,5));
            g.DrawRoundedRectangle(silver,edge,new Rect(5,27,14,2.5),1,1);
            g.DrawRoundedRectangle(silver,edge,new Rect(.6,7,23,17.5),1.6,1.6);
            g.DrawRectangle(screen,new Pen(Color("19376B"),1),new Rect(2.5,9,19.2,12.5));
            g.DrawGeometry(Color("557EFFFF"),null,Geometry.Parse("M3,9.5 H17 L6,21 H3 Z"));
            g.DrawGeometry(Color("602333A8"),null,Geometry.Parse("M7,21 Q15,14 21.2,15 V21 Z"));
        }
        var image=new DrawingImage(art);image.Freeze();return image;
    }
    public static FrameworkElement Icon(Row r,int size=25){
        if(r.Master)return Glyph(r.Level==0?"\uE992":r.Level<34?"\uE993":r.Level<67?"\uE994":"\uE995",Ink,size);
        if(r.SystemSound)return new Image{Source=desktop,Width=size+2,Height=size+2};
        if(!icons.TryGetValue(r.File,out var image)){
            try{
                using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(r.File)){
                    image=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                    image.Freeze();
                }
            }catch{}
            if(icons.Count>256)icons.Clear();
            icons[r.File]=image;
        }
        return image==null?(FrameworkElement)Glyph("\uECAA",Ink,size):new Image{Source=image,Width=size,Height=size};
    }
    public static Grid MixerIcon(Row r,int size){
        var panel=new Grid{Width=size+4,Height=size+4,IsHitTestVisible=false};
        var image=Icon(r,size);
        image.HorizontalAlignment=HorizontalAlignment.Center;
        image.Opacity=r.Muted?(r.Master?0:.4):1;
        panel.Children.Add(image);
        if(r.Muted){
            var mute=Glyph("\uE74F",Ink,r.Master?size:(int)Math.Round(size*.85));
            mute.HorizontalAlignment=HorizontalAlignment.Center;
            mute.Opacity=r.Master?.78:.95;
            if(!r.Master)mute.Effect=new System.Windows.Media.Effects.DropShadowEffect{
                Color=((SolidColorBrush)Bg).Color,BlurRadius=2,ShadowDepth=0,Opacity=1};
            panel.Children.Add(mute);
        }
        return panel;
    }
    public static MenuItem Item(ItemsControl menu,string label,Action click=null,bool tick=false){
        var item=new MenuItem{Header=label,IsChecked=tick,MinHeight=27};
        if(click!=null)item.Click+=(s,e)=>click();menu.Items.Add(item);return item;
    }
    public static void Toggle(List<string> items,string id){if(!items.Remove(id))items.Add(id);}
}

class Meter:FrameworkElement {
    Peaks peaks;
    public void SetPeaks(Peaks value){
        if(peaks.Left==value.Left&&peaks.Right==value.Right)return;
        peaks=value;InvalidateVisual();
    }
    readonly Engine engine;
    public Row Row;
    int preview=-1;
    long ticket;
    public event Action<int> PreviewChanged;
    public bool Accept(long processed){
        if(IsMouseCaptured||processed<ticket)return false;
        if(preview>=0){preview=-1;InvalidateVisual();}
        return true;
    }
    readonly Brush sampleAccent,sampleTrack,sampleBg;
    public Meter(Engine e,Row r,bool sample=false){
        if(sample){sampleAccent=UI.Accent;sampleTrack=UI.Track;sampleBg=UI.Bg;}
        engine=e;Row=r;Focusable=true;MinWidth=80;Height=32;
        PointerFeedback.Slider(this);
        AutomationProperties.SetName(this,r.Name+Lang.Volume);
        UpdateTip();
    }
    internal void UpdateTip(){
        ToolTip=DimInfo(Row)+Lang.DragToAdjustVolume+(engine.View.Settings.BarWheel?Lang.ScrollToFineTune:"")+
            (Row.Master||Row.Locked?"":Lang.RightClickToSetA);
    }
    internal static string DimInfo(Row r)=>!r.Dimmed||r.Master?"":string.Format(Lang.ReducedInBackgroundNormalCurrent,r.Normal,r.Level)+(r.Rule.Cap==100?Lang.None:r.Rule.Cap+"%")+"\n";
    double X(int level)=>7+(ActualWidth-14)*level/100;
    protected override void OnRender(DrawingContext g){
        g.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        int level=StartingLevel;
        var brush=Row.Muted?UI.Sub:(sampleAccent??UI.Accent);
        g.DrawRoundedRectangle(sampleTrack??UI.Track,null,new Rect(7,15,ActualWidth-14,3),1.5,1.5);
        g.DrawRoundedRectangle(brush,null,new Rect(7,15,X(level)-7,3),1.5,1.5);
        int gain=preview>=0?preview:Row.Level;
        double left=peaks.Width(ActualWidth-14,gain,Row.Muted,false);
        double right=peaks.Width(ActualWidth-14,gain,Row.Muted,true);
        if(left>0)g.DrawRectangle(UI.Ink,null,new Rect(7,14.5,left,2));
        if(right>0)g.DrawRectangle(UI.Ink,null,new Rect(7,16.5,right,2));
        if(Row.Dimmed)g.DrawEllipse(UI.Gold,null,new Point(X(Row.Level),16.5),3,3);
        double radius=6.5+1.5*PointerFeedback.Amount(this);
        g.DrawEllipse(brush,new Pen(sampleBg??UI.Bg,1),new Point(X(level),16.5),radius,radius);
        int limit=Row.Master?100:Row.Rule.Cap;
        if(limit<100){
            double x=X(limit);
            g.PushTransform(new RotateTransform(45,x,7));
            g.DrawRectangle(UI.Gold,null,new Rect(x-3.5,3.5,7,7));g.Pop();
        }
        if(IsKeyboardFocused)g.DrawRectangle(null,new Pen(UI.Sub,1),new Rect(RenderSize));
    }
    int Position(double x)=>(int)Math.Round(Math.Max(0,Math.Min(1,(x-7)/(ActualWidth-14)))*100);
    internal void Adjust(int value){
        int n=Math.Max(0,Math.Min(100,value));
        if(!Row.Master&&!engine.View.Paused)n=Math.Min(n,Row.Rule.Cap);
        if(preview==n)return;
        preview=n;
        ticket=engine.Level(Row,n);
        PreviewChanged?.Invoke(n);
        InvalidateVisual();
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
        Focus();var p=e.GetPosition(this);
        CaptureMouse();Adjust(Position(p.X));e.Handled=true;
    }
    protected override void OnMouseMove(MouseEventArgs e){if(IsMouseCaptured)Adjust(Position(e.GetPosition(this).X));}
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){ReleaseMouseCapture();}
    int StartingLevel=>preview>=0?preview:Row.Normal;
    protected override void OnMouseWheel(MouseWheelEventArgs e){
        if(!engine.View.Settings.BarWheel)return;
        if(!IsMouseCaptured)Adjust(StartingLevel+Math.Sign(e.Delta)*engine.View.Settings.Step);e.Handled=true;
    }
    protected override void OnKeyDown(KeyEventArgs e){
        if(!IsMouseCaptured&&(e.Key==Key.Left||e.Key==Key.Right)){Adjust(StartingLevel+(e.Key==Key.Left?-1:1));e.Handled=true;}
    }
}

class Strip:Grid {
    public void SetPeaks(Peaks peaks)=>meter.SetPeaks(peaks);
    Row row;
    readonly Engine engine;
    Button icon;
    readonly Button number;
    TextBox editor;
    string original;
    internal bool Editing=>editor!=null&&editor.IsVisible;
    readonly TextBlock readout;
    bool showingPreview;
    Meter meter;
    readonly Action<Row> details;
    readonly MixerMetrics metrics;
    readonly TextBlock caption;
    readonly Border hoverName;
    public Strip(Engine engine,Row r,Action<Row> details,MixerMetrics metrics,int? previewMode=null){
        this.metrics=metrics;
        this.engine=engine;this.details=details;Height=r.Master?metrics.Master:metrics.App;
        Background=PointerFeedback.Surface(this,r.Master?UI.Panel:UI.Bg);
        foreach(int w in new[]{metrics.Side,0,metrics.Side})ColumnDefinitions.Add(new ColumnDefinition{Width=w==0?new GridLength(1,GridUnitType.Star):new GridLength(w)});
        icon=UI.Button(null,r.Name+Lang.ToggleMute,()=>engine.Mute(row),metrics.Side-6);
        meter=new Meter(engine,r,previewMode.HasValue);
        meter.LayoutTransform=new ScaleTransform(metrics.Icon/25.0,metrics.Icon/25.0);
        readout=UI.Text("",r.Master?metrics.MasterText:metrics.AppText);
        readout.TextAlignment=TextAlignment.Center;
        number=UI.Button(readout,r.Name+Lang.EnterVolume,BeginEdit,metrics.Side-6);
        number.Margin=icon.Margin=new Thickness(0,2,0,2);
        meter.PreviewChanged+=n=>{
            showingPreview=true;
            readout.Text=n.ToString();
            readout.Foreground=UI.Ink;
            number.Opacity=1;
        };
        int i=0;foreach(var c in new FrameworkElement[]{icon,meter,number}){SetColumn(c,i++);Children.Add(c);}
        int mode=previewMode??engine.View.Settings.NameMode;
        if(!r.Master&&mode!=0){
            caption=UI.Text(r.DisplayName,metrics.Title-1,UI.Ink);
            caption.FontWeight=FontWeights.SemiBold;
            if(mode==1){
                int extra=metrics.Title+4;
                Height+=extra;
                meter.Margin=new Thickness(0,extra,0,0);
                caption.VerticalAlignment=VerticalAlignment.Top;
                caption.Margin=new Thickness(7,3,6,0);
                SetColumn(caption,1);Children.Add(caption);
            }else{
                // Float across the row boundary without changing the slider's hit area.
                hoverName=new Border{Child=caption,Background=UI.Panel,CornerRadius=new CornerRadius(5),
                    BorderBrush=UI.Track,BorderThickness=new Thickness(1),Padding=new Thickness(7,0,7,1),
                    IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,
                    Margin=new Thickness(5,0,5,0),RenderTransform=new TranslateTransform(0,-metrics.Title+1)};
                SetColumn(hoverName,1);Children.Add(hoverName);
                ShowHoverName(previewMode.HasValue);
            }
        }
        MouseRightButtonUp+=(s,e)=>{if(!Editing)details(row);e.Handled=true;};
        MouseEnter+=(s,e)=>ShowHoverName(true);
        MouseLeave+=(s,e)=>ShowHoverName(false);
        Update(r);
    }
    void ShowHoverName(bool visible){
        if(hoverName==null)return;
        hoverName.Visibility=visible?Visibility.Visible:Visibility.Hidden;
        SetZIndex(this,visible?1:0);
    }
    void BeginEdit(){
        if(editor==null){
            editor=new TextBox{
                TextAlignment=TextAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Center,Height=metrics.App-5,
                Margin=new Thickness(2,0,2,0),Padding=new Thickness(0),FontSize=metrics.AppText,
                Foreground=UI.Ink,Background=UI.Bg,CaretBrush=UI.Ink,BorderBrush=UI.Accent,
                BorderThickness=new Thickness(1),SelectionBrush=UI.Accent,SelectionOpacity=.45,
                ContextMenu=null,IsUndoEnabled=false,AllowDrop=false
            };
            editor.Background=PointerFeedback.Surface(editor,UI.Bg);
            InputMethod.SetIsInputMethodEnabled(editor,false);
            AutomationProperties.SetName(editor,row.DisplayName+Lang.VolumeLabel);
            SetColumn(editor,2);Children.Add(editor);
            editor.PreviewKeyDown+=(s,e)=>{
                if(e.Key!=Key.Enter&&e.Key!=Key.Escape)return;
                e.Handled=true;
                if(FinishEdit(e.Key==Key.Enter,true))number.Focus();
            };
            editor.LostKeyboardFocus+=(s,e)=>FinishEdit(IsVisible,false);
            editor.TextChanged+=(s,e)=>editor.BorderBrush=UI.Accent;
        }
        // Edit the normal level, not the temporary background attenuation.
        original=showingPreview?readout.Text:row.Normal.ToString();
        editor.Text=original;
        editor.ToolTip=Lang.EnterEnterToApplyEsc+
            (!row.Master&&row.Rule.Cap<100&&!engine.View.Paused?Lang.Limit+row.Rule.Cap+"%":"");
        number.Visibility=Visibility.Hidden;
        editor.Visibility=Visibility.Visible;
        editor.Focus();editor.SelectAll();
    }
    bool FinishEdit(bool apply,bool keepInvalid){
        if(editor.Visibility!=Visibility.Visible)return true;
        var text=editor.Text.Trim();
        if(text.Length<=3)text=new string(text.Select(c=>c>='０'&&c<='９'?(char)(c-'０'+'0'):c).ToArray());
        int n=0;
        bool valid=text.Length>=1&&text.Length<=3&&text.All(c=>c>='0'&&c<='9')&&int.TryParse(text,out n)&&n<=100;
        if(apply&&!valid&&keepInvalid){
            editor.BorderBrush=UI.Gold;editor.SelectAll();return false;
        }
        bool changed=apply&&valid&&text!=original;
        number.Visibility=Visibility.Visible;
        editor.Visibility=Visibility.Collapsed;
        if(changed)meter.Adjust(n);
        return true;
    }
    bool barWheel;
    public void Update(Row r,long processed=0){
        if(!meter.Accept(processed))return;
        var old=row;row=r;meter.Row=r;
        if(old==null||old.DisplayName!=r.DisplayName){
            if(caption!=null){caption.Text=r.DisplayName;caption.ToolTip=r.DisplayName;}
            AutomationProperties.SetName(meter,r.DisplayName+Lang.Volume);
            AutomationProperties.SetName(number,r.DisplayName+Lang.EnterVolume);
            if(editor!=null)AutomationProperties.SetName(editor,r.DisplayName+Lang.VolumeLabel);
        }
        if(!showingPreview&&barWheel==engine.View.Settings.BarWheel&&old!=null&&old.DisplayName==r.DisplayName&&r.Normal==old.Normal&&r.Level==old.Level&&r.Muted==old.Muted&&r.Dimmed==old.Dimmed&&
           (r.Master||(r.Rule.Memory==old.Rule.Memory&&r.Rule.Cap==old.Rule.Cap&&r.Rule.Saved==old.Rule.Saved)))return;
        barWheel=engine.View.Settings.BarWheel;
        meter.UpdateTip();
        icon.Content=UI.MixerIcon(r,metrics.Icon);
        string action=r.DisplayName+(r.Muted?Lang.UnmuteLabel:Lang.MuteHint);
        icon.ToolTip=Meter.DimInfo(r)+action;AutomationProperties.SetName(icon,action);
        showingPreview=false;
        readout.Text=r.Level.ToString();
        readout.Foreground=r.Muted?UI.Sub:r.Dimmed?UI.Gold:UI.Ink;
        number.Opacity=r.Muted?.78:1;
        number.ToolTip=r.Dimmed?r.DisplayName+"\n"+Meter.DimInfo(r)+Lang.ClickToEnterNormalVolume:
            r.DisplayName+"　"+r.Level+"%"+(r.Master||r.Locked?"":Lang.LimitLabel+(r.Rule.Cap==100?Lang.None:r.Rule.Cap+"%"))+
            Lang.ClickToEnterVolumeRight;
        meter.InvalidateVisual();
    }
}


