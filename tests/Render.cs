using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Verge {
 public partial class Client {
  public void ShowExample(int view,int theme,bool english){
   cfg=new Options{Completed=true,Theme=theme,English=english};
   cfg.Wifi.Add(new Item("Orchid Lab 08"));
   cfg.Wifi.Add(new Item("示例会议厅 3F"));
   cfg.Wifi.Add(new Item("Lunar Cafe"){On=false});
   cfg.Apps.Add(new Item(@"D:\Example\Aster.exe"));
   cfg.Apps.Add(new Item(@"D:\Example\AsterCore.exe"){Parent=cfg.Apps[0].Value});
   sample=new Sample(0,"Demo Harbor");
   state="off";page=view;
   Render();
  }
 }
 public static class Render {
  public static void Capture(){
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   var window=new Client(true,false){ShowInTaskbar=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Width=1040,Height=720};
   Directory.CreateDirectory("dist/screens");
   for(int i=0;i<3;i++){
    window.ShowExample(i,i==1?2:1,i==1);
    if(!window.IsVisible)window.Show();
    window.UpdateLayout();
    window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
    var view=(FrameworkElement)window.Content;
    var bmp=new RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
    bmp.Render(view);
    var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
    using(var f=File.Create("dist/screens/"+new[]{"overview","networks","apps"}[i]+".png"))enc.Save(f);
   }
   window.Close();app.Shutdown();
  }
 }
}
