using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

sealed class ThemedScrollViewer : ScrollViewer {
    static readonly ControlTemplate verticalTemplate=CreateTemplate(true);
    static readonly ControlTemplate horizontalTemplate=CreateTemplate(false);
    readonly Brush surface;
    public ThemedScrollViewer(Brush surface){
        this.surface=surface;
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
    }
    public override void OnApplyTemplate(){
        base.OnApplyTemplate();
        StyleBar(GetTemplateChild("PART_VerticalScrollBar") as ScrollBar,true);
        StyleBar(GetTemplateChild("PART_HorizontalScrollBar") as ScrollBar,false);
        if(GetTemplateChild("Corner") is System.Windows.Shapes.Rectangle corner)corner.Fill=surface;
    }
    void StyleBar(ScrollBar bar,bool vertical){
        if(bar==null)return;
        if(vertical){bar.MinWidth=0;bar.Width=14;}
        else{bar.MinHeight=0;bar.Height=14;}
        bar.Background=surface;bar.Foreground=UI.Sub;bar.BorderBrush=UI.Accent;
        bar.Template=vertical?verticalTemplate:horizontalTemplate;
    }
    // Keep the native Track for dragging, page clicks and ScrollViewer commands.
    // Only the visible grip changes width. The hit area stays 14 DIPs wide.
    static ControlTemplate CreateTemplate(bool vertical){
        const string template=@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
  <ControlTemplate.Resources>
    <ControlTemplate x:Key='Page' TargetType='RepeatButton'>
      <Border Background='Transparent'/>
    </ControlTemplate>
  </ControlTemplate.Resources>
  <Border Background='{TemplateBinding Background}' Padding='@padding'>
    <Track x:Name='PART_Track' Orientation='@axis' IsDirectionReversed='@reverse'>
      <Track.DecreaseRepeatButton>
        <RepeatButton Template='{StaticResource Page}' Command='ScrollBar.@decrease' Focusable='False'/>
      </Track.DecreaseRepeatButton>
      <Track.Thumb>
        <Thumb x:Name='Grip' Background='{TemplateBinding Foreground}' Foreground='{TemplateBinding BorderBrush}'>
          <Thumb.Template>
            <ControlTemplate TargetType='Thumb'>
              <Grid Background='Transparent'>
                <Border x:Name='Pill' Background='{TemplateBinding Background}' @thickness='5' CornerRadius='5' Opacity='0.68'/>
              </Grid>
              <ControlTemplate.Triggers>
                <Trigger Property='IsMouseOver' Value='True'>
                  <Setter TargetName='Pill' Property='@thickness' Value='8'/>
                  <Setter TargetName='Pill' Property='Opacity' Value='1'/>
                </Trigger>
                <Trigger Property='IsDragging' Value='True'>
                  <Setter TargetName='Pill' Property='Background' Value='{Binding Foreground, RelativeSource={RelativeSource TemplatedParent}}'/>
                  <Setter TargetName='Pill' Property='@thickness' Value='8'/>
                  <Setter TargetName='Pill' Property='Opacity' Value='1'/>
                </Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>
          </Thumb.Template>
        </Thumb>
      </Track.Thumb>
      <Track.IncreaseRepeatButton>
        <RepeatButton Template='{StaticResource Page}' Command='ScrollBar.@increase' Focusable='False'/>
      </Track.IncreaseRepeatButton>
    </Track>
  </Border>
</ControlTemplate>";
        return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(template
            .Replace("@axis",vertical?"Vertical":"Horizontal")
            .Replace("@reverse",vertical?"True":"False")
            .Replace("@padding",vertical?"0,3":"3,0")
            .Replace("@thickness",vertical?"Width":"Height")
            .Replace("@decrease",vertical?"PageUpCommand":"PageLeftCommand")
            .Replace("@increase",vertical?"PageDownCommand":"PageRightCommand"));
    }
}
