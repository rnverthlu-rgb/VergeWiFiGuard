using System;
using System.Reflection;
using System.Windows;
using System.Threading;
using System.Diagnostics;
using Microsoft.Win32;
using System.IO;
[assembly:AssemblyVersion("2.0.0.2")]
[assembly:AssemblyInformationalVersion("2.0.0-beta.2")]
[assembly:AssemblyProduct("Verge Wi-Fi Guard")]
namespace Verge {
 public static class Program {
  public const string Site="https://github.com/rnverthlu-rgb/VergeWiFiGuard";
  public static string Exe {get{return Assembly.GetExecutingAssembly().Location;}}
  public const string Auto=@"Software\Microsoft\Windows\CurrentVersion\Run";
  public static bool Startup(bool? set){
   using(var k=set==true?Registry.CurrentUser.CreateSubKey(Auto):Registry.CurrentUser.OpenSubKey(Auto,set.HasValue)){
    string expected="\""+Exe+"\" --login";
    string actual=k==null?null:k.GetValue("VergeWiFiGuard2") as string;
    if(!set.HasValue)return actual==expected;
    if(actual!=null&&expected!=actual)throw new InvalidOperationException("Startup entry conflict");
    if(set.Value)k.SetValue("VergeWiFiGuard2",expected);else if(k!=null)k.DeleteValue("VergeWiFiGuard2",false);
    return set.Value;
   }
  }
  public static string Diagnostic(Exception e){
   var root=e.GetBaseException();
   return root.GetType().Name+" 0x"+root.HResult.ToString("X8");
  }
  [STAThread] public static int Main(string[] args){
   try{return Run(args);}
   catch(Exception ex){
    Files.Log(14,"startup "+Diagnostic(ex));
    MessageBox.Show("Could not start. Check Windows policy and .NET Framework 4.8.\n启动失败，请检查系统策略和 .NET Framework 4.8。\n"+Diagnostic(ex),"Verge Wi-Fi Guard");
    return 1;
   }
  }
  static int Run(string[] args){
   if(args.Length>0&&(args[0]=="--protect"||args[0]=="--recover"))return Broker.Enter(args);
   if(args.Length>0&&args[0]=="--repair"){
    if(!Broker.Leftovers()){MessageBox.Show("No owned rules / 未发现本账户的规则");return 0;}
    using(var p=Broker.Launch("--recover")){p.WaitForExit();return p.ExitCode;}
   }
   bool first;
   using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\VWG.Restore."+Broker.Sid))
   using(var single=new Mutex(true,@"Local\VergeWiFiGuard.Desktop.2",out first)){
    if(!first){show.Set();return 0;}
     var app=new Application();
     app.DispatcherUnhandledException+=delegate(object sender,System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e){
      Files.Log(14,"ui "+Diagnostic(e.Exception));
      MessageBox.Show("Operation failed / 操作失败\n"+e.Exception.Message,"Verge Wi-Fi Guard");e.Handled=true;
     };
     var client=new Client(false,args.Length!=0&&args[0]=="--login");
     var listener=ThreadPool.RegisterWaitForSingleObject(show,delegate{
      if(!app.Dispatcher.HasShutdownStarted)app.Dispatcher.BeginInvoke(new Action(client.RestoreWindow));
     },null,Timeout.Infinite,false);
     try{return app.Run(client);}finally{listener.Unregister(null);}
   }
  }
 }
}
