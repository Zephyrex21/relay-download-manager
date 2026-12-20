using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Relay {
public partial class Desktop {
    static ContextMenu Flyout(FrameworkElement target){
        var menu=new ContextMenu{PlacementTarget=target,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
        if(SystemParameters.HighContrast)return menu;
        menu.FontFamily=new FontFamily("Segoe UI");menu.FontSize=13.5;
        menu.Background=B(white);menu.BorderBrush=B(Edge());menu.Foreground=B(ink);
        const string ns="xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
        menu.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(
            "<ControlTemplate "+ns+@" TargetType='ContextMenu'>
                <Border Padding='5' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='13'>
                  <ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' MaxHeight='520'><ItemsPresenter/></ScrollViewer>
                </Border></ControlTemplate>");
        var skin=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(
            "<ControlTemplate "+ns+@" TargetType='MenuItem'>
              <Border x:Name='outer' Background='Transparent' CornerRadius='8' Padding='8,7,15,7'>
                <Grid><Grid.ColumnDefinitions><ColumnDefinition Width='27'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
                <ContentPresenter ContentSource='Icon' HorizontalAlignment='Left' VerticalAlignment='Center'/>
                <Path x:Name='mark' Stroke='"+Accent()+@"' StrokeThickness='2' Data='M1 6 L5 10 L13 2' HorizontalAlignment='Left' VerticalAlignment='Center' Visibility='Collapsed'/>
                <ContentPresenter Grid.Column='1' ContentSource='Header' VerticalAlignment='Center' RecognizesAccessKey='False'/></Grid>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='outer' Property='Background' Value='"+Tint()+@"'/></Trigger>
                <Trigger Property='IsChecked' Value='True'><Setter TargetName='mark' Property='Visibility' Value='Visible'/></Trigger>
                <Trigger Property='IsEnabled' Value='False'><Setter TargetName='outer' Property='Opacity' Value='0.5'/></Trigger>
              </ControlTemplate.Triggers></ControlTemplate>");
        var style=new Style(typeof(MenuItem));style.Setters.Add(new Setter(Control.TemplateProperty,skin));
        style.Setters.Add(new Setter(Control.ForegroundProperty,B(ink)));menu.Resources[typeof(MenuItem)]=style;
        return menu;
    }
    static FrameworkElement Captioned(string title,FrameworkElement field){
        var stack=Stack();var label=T(title,13,ink,true);label.Margin=M(0,0,0,7);
        System.Windows.Automation.AutomationProperties.SetName(field,title);
        stack.Children.Add(label);stack.Children.Add(field);return stack;
    }
    static void Fields(StackPanel p,params FrameworkElement[] fields){
        var grid=GridOf(Enumerable.Repeat(0d,fields.Length).ToArray());grid.Margin=M(0,14,-12);
        for(int i=0;i<fields.Length;i++){fields[i].Margin=M(0,0,12);Put(grid,fields[i],i);}
        p.Children.Add(grid);
    }
    static FrameworkElement SectionLabel(string title){
        var row=GridOf(0,0);row.ColumnDefinitions[0].Width=GridLength.Auto;
        var text=T(title.ToUpperInvariant(),11.5,blue,true);
        Put(row,text);var lineBar=Box(null,line,0);lineBar.Height=1;lineBar.Margin=M(12);Put(row,lineBar,1);
        row.Margin=M(2,5,0,9);return row;
    }
    static Border Inset(UIElement child){
        var box=Box(child,PanelFill(),12,line);box.Padding=M(14,12,14,12);box.Margin=M(0,14);return box;
    }
    static void Float(Window w){
        w.WindowStyle=WindowStyle.None;w.AllowsTransparency=true;w.Background=Brushes.Transparent;
        w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape && !(Keyboard.FocusedElement is ComboBox && ((ComboBox)Keyboard.FocusedElement).IsDropDownOpen)){e.Handled=true;w.Close();}};
    }
    static void DragHandle(Window w,FrameworkElement element){
        element.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)w.DragMove();};
    }
    void Present(Window w,FrameworkElement body,UIElement actions,string icon,string description){
        Float(w);
        var outer=new DockPanel();
        var head=GridOf(54,0,36);head.Background=Brushes.Transparent;head.Margin=M(22,16,15,16);
        DragHandle(w,head);
        Put(head,Tile(icon,LightColors[accent],41));
        var label=Stack();label.VerticalAlignment=VerticalAlignment.Center;
        label.Children.Add(T(w.Title.Substring(w.Title.IndexOf("•")+1).Trim(),20,ink,true));
        var sub=T(description,13,muted);sub.TextWrapping=TextWrapping.Wrap;sub.Margin=M(0,3,6);label.Children.Add(sub);
        Put(head,label,1);Put(head,Tool("close","Close",w.Close),2);
        var top=Box(head,white,0,line);top.CornerRadius=new CornerRadius(17,17,0,0);top.BorderThickness=M(0,0,0,1);
        Dock(outer,top,System.Windows.Controls.Dock.Top);
        if(actions!=null){
            var foot=Box(actions,white,0,line);foot.Padding=M(22,13,22,13);
            foot.CornerRadius=new CornerRadius(0,0,17,17);foot.BorderThickness=M(0,1);
            Dock(outer,foot,System.Windows.Controls.Dock.Bottom);
        }
        body.Margin=M(23,4,23,21);
        outer.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=Math.Min(735,Math.Max(200,SystemParameters.WorkArea.Height-(actions==null?155:225)))});
        w.Content=Box(outer,paper,18,Edge());
        var parent=workspace;var shade=Box(null,"#540E1222",0);
        if(w.Owner==this){Grid.SetColumnSpan(shade,3);parent.Children.Add(shade);}
        try{w.ShowDialog();}finally{parent.Children.Remove(shade);}
    }
}
}
