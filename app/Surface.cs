using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Automation;
using Shapes=System.Windows.Shapes;

namespace Relay {
public partial class Desktop {
    static readonly Dictionary<string,Geometry> shapes=new Dictionary<string,Geometry>();
    static Geometry Shape(string path){
        Geometry geo;
        if(!shapes.TryGetValue(path,out geo)){geo=Geometry.Parse(path);geo.Freeze();shapes[path]=geo;}
        return geo;
    }
    new static FrameworkElement Icon(string name,string color,double size=18) {
        var c=new Canvas{Width=24,Height=24};
        var paths=glyphs[glyphs.ContainsKey(name)?name:"tag"];
        for(int i=0;i<paths.Length;i++) if(paths[i]!=""){
            c.Children.Add(new Shapes.Path{Data=Shape(paths[i]),Stroke=i==0?B(color):null,Fill=i==1?B(color):null,StrokeThickness=1.78,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
        }
        return new Viewbox{Child=c,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
    }
    static LinearGradientBrush Wash(string a,string b,double angle=65){
        return new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a),(Color)ColorConverter.ConvertFromString(b),angle);
    }
    static FrameworkElement Logo(){
        var canvas=new Canvas{Width=100,Height=100};
        var plate=new Shapes.Rectangle{Width=96,Height=96,RadiusX=25,RadiusY=25,Fill=B("#101827")};
        Canvas.SetLeft(plate,2);
        Canvas.SetTop(plate,2);
        canvas.Children.Add(plate);
        canvas.Children.Add(LogoPath("M74 29 A32 32 0 1 1 26 30","#364D71",5));
        canvas.Children.Add(LogoPath("M74 29 A32 32 0 0 1 79 65","#51D9F8",5));
        canvas.Children.Add(LogoPath("M50 23 V61 M34 46 L50 63 L66 46","#FFFFFF",9));
        return new Viewbox{Child=canvas,Width=37,Height=37};
    }
    static Shapes.Path LogoPath(string geometry,string color,double width){
        return new Shapes.Path{Data=Shape(geometry),Stroke=B(color),StrokeThickness=width,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
    }
    static Border Tile(string icon,string color,double size=28){
        var b=Box(Icon(icon,"#FEFFFF",size*.67),color,size*.27);
        b.Width=b.Height=size;b.HorizontalAlignment=HorizontalAlignment.Left;
        var target=(Color)ColorConverter.ConvertFromString(color);
        b.Background=new LinearGradientBrush(Color.FromRgb((byte)(target.R*.72+71),(byte)(target.G*.72+71),(byte)(target.B*.72+71)),target,83);
        b.BorderBrush=B("#22FFFFFF");b.BorderThickness=new Thickness(1);
        return b;
    }
    static string Hue(string key){
        switch(key){
            case "Video":case "Failed":return "#E74760";
            case "Images":case "Completed":return "#0BA878";
            case "Audio":case "Scheduled":return "#9354DB";
            case "Apps":case "Active":return "#029AC4";
            case "Archives":case "Paused":return "#E39116";
            case "Other":return "#72849F";
            default:return LightColors[accent];
        }
    }
    static string PanelFill(){return dark?"#212431":"#FCFDFF";}
    static string Tint(){return (dark?"#2E":"#1B")+Accent().Substring(1);}
    static string MutedFill(){return dark?"#303343":"#EFF2F7";}
    static string Highlight(){return (dark?"#20":"#10")+Accent().Substring(1);}
    static void Accessible(Button b,string label){
        AutomationProperties.SetName(b,label);
        if(!String.IsNullOrEmpty(label))b.ToolTip=label;
    }
    static readonly Style scrollSkin=(Style)XamlReader.Parse(
        @"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
        <Style.Resources>
          <ControlTemplate x:Key='page' TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate>
        </Style.Resources>
        <Setter Property='OverridesDefaultStyle' Value='True'/>
        <Setter Property='SnapsToDevicePixels' Value='True'/>
        <Setter Property='Template'><Setter.Value>
          <ControlTemplate TargetType='ScrollBar'>
            <Grid Background='Transparent'>
              <Track Name='PART_Track' Orientation='{TemplateBinding Orientation}' IsDirectionReversed='True'>
                <Track.DecreaseRepeatButton><RepeatButton Name='before' Focusable='False' Command='ScrollBar.PageUpCommand' Template='{StaticResource page}'/></Track.DecreaseRepeatButton>
                <Track.Thumb><Thumb Name='handle' OverridesDefaultStyle='True' Focusable='False'>
                  <Thumb.Template><ControlTemplate TargetType='Thumb'>
                    <Grid Background='Transparent'>
                      <Border Name='grip' Width='2' CornerRadius='2' Background='#668392A5' Margin='0,2' Opacity='0'/>
                    </Grid>
                    <ControlTemplate.Triggers>
                      <DataTrigger Binding='{Binding Orientation,RelativeSource={RelativeSource AncestorType={x:Type ScrollBar}}}' Value='Horizontal'>
                        <Setter TargetName='grip' Property='Width' Value='Auto'/>
                        <Setter TargetName='grip' Property='Height' Value='2'/>
                        <Setter TargetName='grip' Property='Margin' Value='2,0'/>
                      </DataTrigger>
                      <DataTrigger Binding='{Binding IsMouseOver,RelativeSource={RelativeSource AncestorType={x:Type ScrollViewer}}}' Value='True'>
                        <Setter TargetName='grip' Property='Opacity' Value='1'/>
                      </DataTrigger>
                      <Trigger Property='IsMouseOver' Value='True'>
                        <Setter TargetName='grip' Property='Opacity' Value='1'/>
                        <Setter TargetName='grip' Property='Background' Value='#C37A8AA1'/>
                      </Trigger>
                      <Trigger Property='IsDragging' Value='True'>
                        <Setter TargetName='grip' Property='Opacity' Value='1'/>
                        <Setter TargetName='grip' Property='Background' Value='#F27A8AA1'/>
                      </Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate></Thumb.Template>
                </Thumb></Track.Thumb>
                <Track.IncreaseRepeatButton><RepeatButton Name='after' Focusable='False' Command='ScrollBar.PageDownCommand' Template='{StaticResource page}'/></Track.IncreaseRepeatButton>
              </Track>
            </Grid>
            <ControlTemplate.Triggers>
              <Trigger Property='Orientation' Value='Horizontal'>
                <Setter TargetName='PART_Track' Property='IsDirectionReversed' Value='False'/>
                <Setter TargetName='before' Property='Command' Value='ScrollBar.PageLeftCommand'/>
                <Setter TargetName='after' Property='Command' Value='ScrollBar.PageRightCommand'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value></Setter>
        <Style.Triggers>
          <Trigger Property='Orientation' Value='Vertical'><Setter Property='Width' Value='12'/></Trigger>
          <Trigger Property='Orientation' Value='Horizontal'><Setter Property='Height' Value='12'/></Trigger>
        </Style.Triggers>
        </Style>");
    static readonly ControlTemplate roundedText=(ControlTemplate)XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'>
        <Border x:Name='surface' Background='{TemplateBinding Background}' BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}' CornerRadius='9'>
        <ScrollViewer x:Name='PART_ContentHost' Focusable='False'/></Border>
        <ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='surface' Property='BorderBrush' Value='#4894FA'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='surface' Property='Opacity' Value='0.6'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    static readonly ControlTemplate selectSkin=(ControlTemplate)XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBox'>
        <Grid>
          <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='8'>
            <DockPanel Margin='11,0'><Path DockPanel.Dock='Right' Width='11' Stretch='Uniform' VerticalAlignment='Center' Data='M1,1 L6,6 L11,1' Stroke='{TemplateBinding Foreground}' StrokeThickness='1.5' StrokeLineJoin='Round'/>
            <TextBlock Text='{TemplateBinding Text}' Foreground='{TemplateBinding Foreground}' VerticalAlignment='Center' Margin='0,0,5,0' TextTrimming='CharacterEllipsis'/></DockPanel>
          </Border>
          <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay,RelativeSource={RelativeSource TemplatedParent}}'>
            <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='Transparent'/></ControlTemplate></ToggleButton.Template>
          </ToggleButton>
          <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False'>
            <Border CornerRadius='8' Margin='0,3' Padding='4' BorderThickness='1' BorderBrush='{TemplateBinding BorderBrush}' Background='{TemplateBinding Background}' MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'>
              <ScrollViewer MaxHeight='250' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'><ItemsPresenter/></ScrollViewer>
            </Border>
          </Popup>
        </Grid></ControlTemplate>");
    static readonly ControlTemplate switchSkin=(ControlTemplate)XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>
        <Border x:Name='track' Width='42' Height='24' Background='{TemplateBinding BorderBrush}' CornerRadius='12'>
        <Ellipse x:Name='knob' Width='20' Height='20' Fill='White' Margin='2' HorizontalAlignment='Left'/></Border>
        <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'>
        <Setter TargetName='knob' Property='HorizontalAlignment' Value='Right'/><Setter TargetName='track' Property='Background' Value='{Binding Background,RelativeSource={RelativeSource TemplatedParent}}'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='track' Property='Opacity' Value='0.5'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    static CheckBox Switch(bool value){
        return new CheckBox{IsChecked=value,Template=switchSkin,Cursor=Cursors.Hand,BorderBrush=B(dark?"#565C71":"#BBC4D1"),Background=B(LightColors[accent]),VerticalAlignment=VerticalAlignment.Center};
    }
}
}
