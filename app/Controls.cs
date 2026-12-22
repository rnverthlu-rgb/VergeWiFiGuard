using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.IO;
using System.Collections.Generic;
using Microsoft.Win32;

namespace Verge {
 public partial class Client:Window {
  bool dark;
  string T(string zh,string en){return cfg.English?en:zh;}
  SolidColorBrush ColorOf(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));}
  Brush TextInk,Hint,PanelBg,Surface,Primary,Tint,Edge,Side;
  void Theme(){
   dark=cfg.Theme==2||(cfg.Theme==0&&!demo&&Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0);
   TextInk=ColorOf(dark?"F3F5FA":"162844");Hint=ColorOf(dark?"A9B9D0":"536683");
   PanelBg=ColorOf(dark?"181F2D":"F3F6FB");Surface=ColorOf(dark?"232F43":"FFFFFF");
   Primary=ColorOf(dark?"7EC2FF":"175FC3");Tint=ColorOf(dark?"263F62":"E5EFFE");
   Edge=ColorOf(dark?"334158":"DEE6F1");Side=ColorOf(dark?"1C2636":"FDFEFF");
   Background=PanelBg;
  }
  TextBlock L(string value,double size,Brush brush,bool bold){
   return new TextBlock{Text=value,FontSize=size,Foreground=brush,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
    TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,LineHeight=size*1.52};
  }
  TextBlock Caption(string s){return L(s,13,Hint,false);}
  StackPanel Row(params UIElement[] kids){var p=new StackPanel{Orientation=Orientation.Horizontal};foreach(var k in kids)p.Children.Add(k);return p;}
  StackPanel Col(params UIElement[] kids){var p=new StackPanel();foreach(var k in kids)p.Children.Add(k);return p;}
  FrameworkElement Gap(double n){return new Border{Height=n,Width=n};}
  DockPanel Line(UIElement body,UIElement right){
   var d=new DockPanel{VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(right,Dock.Right);d.Children.Add(right);d.Children.Add(body);return d;
  }
  Border Box(UIElement kid,Brush fill,int padding){
   return new Border{CornerRadius=new CornerRadius(13),Background=fill,BorderBrush=fill==Surface?Edge:fill,
    BorderThickness=new Thickness(1),Padding=new Thickness(padding),Child=kid,Margin=new Thickness(0,0,0,12)};
  }
  static readonly ControlTemplate buttonSkin=(ControlTemplate)XamlReader.Parse(
   @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
    <Border x:Name='shell' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' CornerRadius='8' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'>
     <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/>
    </Border>
    <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='shell' Property='Opacity' Value='0.74'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='shell' Property='Opacity' Value='0.54'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter TargetName='shell' Property='Opacity' Value='.46'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
  Button Btn(string text,Action command,bool strong=false){
   var b=new Button{Template=buttonSkin,Content=text,Padding=new Thickness(13,9,13,9),Cursor=System.Windows.Input.Cursors.Hand,
    FontSize=13,FontWeight=FontWeights.SemiBold,Margin=new Thickness(3,0,3,0),
    Foreground=strong?Brushes.White:Primary,Background=strong?ColorOf("1764CD"):Tint,VerticalAlignment=VerticalAlignment.Center};
   b.Click+=delegate{Safe(command);};return b;
  }
  void Safe(Action a){try{a();}catch(Exception e){Info(T("操作未完成，请检查输入、文件和权限。","Operation failed. Check input, files and permissions.")+"\n"+e.Message);}}
  TextBlock Glyph(string s,Brush brush){var x=L(s,17,brush,false);x.FontFamily=new FontFamily("Segoe MDL2 Assets");x.Width=31;return x;}
  Image Logo(double n){return new Image{Source=Icon,Width=n,Height=n,VerticalAlignment=VerticalAlignment.Center};}
  void Info(string s){MessageBox.Show(this,s,"Verge Wi-Fi Guard",MessageBoxButton.OK,MessageBoxImage.Information);}
  bool Yes(string s){return MessageBox.Show(this,s,"Verge Wi-Fi Guard",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;}
  TextBox Field(string s){
   return new TextBox{Text=s,FontSize=14,Padding=new Thickness(10,7,10,7),Background=Surface,Foreground=TextInk,
    BorderBrush=Edge,CaretBrush=TextInk,VerticalContentAlignment=VerticalAlignment.Center};
  }
  string Input(string title,string value){
   var edit=Field(value);var w=new Window{Owner=this,Title=title,SizeToContent=SizeToContent.Height,Width=456,Background=PanelBg,
    WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};
   var ok=Btn(T("保存","Save"),()=>w.DialogResult=true,true);ok.IsDefault=true;
   var cancel=Btn(T("取消","Cancel"),()=>w.DialogResult=false);cancel.IsCancel=true;
   var b=Col(L(title,18,TextInk,true),Gap(14),edit,Gap(20),Row(ok,cancel));b.Margin=new Thickness(24);
   w.Content=b;w.Loaded+=delegate{edit.Focus();edit.SelectAll();};
   return w.ShowDialog()==true?edit.Text:null;
  }
  void Navigate(int index){page=index;search="";Render();}
  readonly string[] symbols={"\uE80F","\uE701","\uECAA","\uE81C","\uE713","\uE946"};
  string[] Pages(){return cfg.English?new[]{"Overview","Wi-Fi rules","Applications","Activity","Settings","About"}:
   new[]{"概览","Wi-Fi 规则","应用管理","保护记录","设置","关于"};}
  StackPanel pageBody;
  void Render(){
   badges.Clear();statusLabel=null;Theme();
   var host=new DockPanel{Background=PanelBg};
   if(wizard==0){
    var menu=new StackPanel{Margin=new Thickness(15,26,15,0)};
    menu.Children.Add(Row(Gap(5),Logo(38),Gap(11),Col(L("Verge",17,TextInk,true),Caption("Wi-Fi Guard"))));
    menu.Children.Add(Gap(35));
    for(int i=0;i<6;i++){
     int id=i;var b=Btn("",()=>Navigate(id));
     System.Windows.Automation.AutomationProperties.SetName(b,Pages()[i]);
     b.Background=i==page?Tint:Brushes.Transparent;b.HorizontalContentAlignment=HorizontalAlignment.Left;
     b.Margin=new Thickness(0,2,0,2);b.Padding=new Thickness(13,11,10,11);
     b.Content=Row(Glyph(symbols[i],i==page?Primary:Hint),L(Pages()[i],14,i==page?Primary:TextInk,i==page));menu.Children.Add(b);
    }
    var nav=new DockPanel();
    var badge=Col(Caption("2.0.0  ·  BETA 2"),Gap(10),Btn(T("退出助手","Exit Guard"),ExitGuard));
    badge.Margin=new Thickness(28,0,8,24);DockPanel.SetDock(badge,Dock.Bottom);nav.Children.Add(badge);nav.Children.Add(menu);
    var bar=new Border{Width=195,Child=nav,Background=Side,BorderBrush=Edge,BorderThickness=new Thickness(0,0,1,0)};
    DockPanel.SetDock(bar,Dock.Left);host.Children.Add(bar);
   }
   pageBody=new StackPanel{MaxWidth=1000,Margin=new Thickness(32,26,32,30)};
   if(wizard>0)Wizard();
   else{
    Add(Line(L(Pages()[page],27,TextInk,true),L(demo?T("演示数据","Sample data"):T("本地配置","Local profile"),12,Hint,false)));
    Add(Gap(20));
    switch(page){case 0:Dashboard();break;case 1:Networks();break;case 2:Apps();break;case 3:History();break;case 4:Settings();break;case 5:About();break;}
   }
   host.Children.Add(new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=pageBody});
   Content=host;FitContent();
   if(!demo&&SystemParameters.ClientAreaAnimation)pageBody.BeginAnimation(OpacityProperty,new DoubleAnimation(.65,1,TimeSpan.FromMilliseconds(145)));
   UpdateLabels();
  }
  void FitContent(){
   var host=Content as FrameworkElement;
   if(host==null||ActualWidth<=0||ActualHeight<=0)return;
   double scale=Math.Min(1,Math.Min((ActualWidth-18)/948,(ActualHeight-42)/592));
   scale=Math.Max(.45,scale);
   host.LayoutTransform=scale<1?new ScaleTransform(scale,scale):Transform.Identity;
  }
  void Add(UIElement e){pageBody.Children.Add(e);}
  void Section(string s){var label=L(s,16,TextInk,true);label.Margin=new Thickness(0,12,0,11);Add(label);}
 }
}
