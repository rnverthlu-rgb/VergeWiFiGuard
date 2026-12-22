using System;
using System.Reflection;
using System.Windows;
using System.Threading;
using System.Diagnostics;
using Microsoft.Win32;
using System.IO;
[assembly:AssemblyVersion("2.0.0.0")]
[assembly:AssemblyInformationalVersion("2.0.0-beta.1")]
[assembly:AssemblyProduct("Verge Wi-Fi Guard")]
namespace Verge {
 public static class Program {
  public const string Site="https://github.com/rnverthlu-rgb/VergeWiFiGuard";
  public static string Exe {get{return Assembly.GetExecutingAssembly().Location;}}
  public const string Auto=@"Software\Microsoft\Windows\CurrentVersion\Run";
  public static bool Startup(bool? set){
   using(var k=Registry.CurrentUser.OpenSubKey(Auto,set.HasValue)){
    string expected="\""+Exe+"\" --login";
    string actual=k==null?null:k.GetValue("VergeWiFiGuard2") as string;
    if(!set.HasValue)return actual==expected;
    if(actual!=null&&expected!=actual)throw new InvalidOperationException("Startup entry conflict");
    if(set.Value)k.SetValue("VergeWiFiGuard2",expected);else k.DeleteValue("VergeWiFiGuard2",false);
    return set.Value;
   }
  }
  [STAThread] public static int Main(string[] args){
   if(args.Length>0&&(args[0]=="--protect"||args[0]=="--recover"))return Broker.Enter(args);
   if(args.Length>0&&args[0]=="--repair"){
    if(!Broker.Leftovers()){MessageBox.Show("No owned rules / 未发现本账户的规则");return 0;}
    using(var p=Broker.Launch("--recover")){p.WaitForExit();return p.ExitCode;}
   }
   bool first;
   using(var single=new Mutex(true,@"Local\VergeWiFiGuard.Desktop.2",out first)){
    if(!first){MessageBox.Show("Already running. Open from the notification area.\n程序已运行，请双击托盘图标。");return 0;}
    try{
     var app=new Application();
     app.DispatcherUnhandledException+=delegate(object sender,System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e){
      MessageBox.Show("Operation failed / 操作失败\n"+e.Exception.Message,"Verge Wi-Fi Guard");e.Handled=true;
     };
     return app.Run(new Client(false,args.Length!=0&&args[0]=="--login"));
    }catch(Exception ex){MessageBox.Show(ex.Message,"Verge Wi-Fi Guard");return 1;}
   }
  }
 }
}
