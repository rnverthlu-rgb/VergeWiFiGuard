// This executable is exclusively for an ephemeral GitHub-hosted runner.
// No SSID access. Only the test-owned TCP probe connects to GitHub.
using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using System.Reflection;
using System.Security.Principal;
using Verge;
using Installer;

class Hosted {
 static void Need(bool ok){if(!ok)throw new InvalidOperationException("Integration assertion");}
 static void Connect(string probe,string endpoint,int expected){
  using(var p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(probe,endpoint){UseShellExecute=false})){
   Need(p.WaitForExit(12000));
   Console.WriteLine("TCP github.com:443 expected={0} actual={1}",expected,p.ExitCode);
   Need(p.ExitCode==expected);
  }
 }
 [STAThread] public static void Main(){
  Need(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")=="true"&&Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")=="github-hosted");
  string path=Path.Combine(Environment.GetEnvironmentVariable("RUNNER_TEMP"),"VWG-"+Guid.NewGuid().ToString("N"));
  string exe=Path.Combine(path,"VergeWiFiGuard.exe");
  Need(!Directory.Exists(path));
  try{Setup.Install(path,false,false,true);throw new Exception("Expected rollback");}
  catch(IOException e){Need(e.Message=="Injected setup failure");}
  Need(!Directory.Exists(path));Console.WriteLine("36 setup rollback PASS");
  Setup.Install(path,false,false,false);
  Need(Files.Digest(exe)==Files.Digest(@"dist\VergeWiFiGuard.exe"));
  Setup.Install(path,false,false,false);
  try{Setup.Install(path,false,false,true);throw new Exception("Expected rollback");}
  catch(IOException e){Need(e.Message=="Injected setup failure");}
  Need(Files.Digest(exe)==Files.Digest(@"dist\VergeWiFiGuard.exe"));
  Console.WriteLine("38 in-place replacement and rollback PASS");
  string key=@"SOFTWARE\VWG-ci-"+Guid.NewGuid().ToString("N");
  using(var ledger=Registry.CurrentUser.CreateSubKey(key)){
   var f=new WindowsFilter(ledger);
   var config=new Options();config.Apps.Add(new Item(exe){Digest=Files.Digest(exe)});
   string probe=Path.GetFullPath(@"dist\TestConnection.exe");
   string endpoint=System.Net.Dns.GetHostAddresses("github.com").First(x=>x.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork).ToString();
   config.Apps.Add(new Item(probe){Digest=Files.Digest(probe)});
   Connect(probe,endpoint,0);
   f.CheckEnvironment();
   f.Plan(config);
   try{
    f.Write(true);
    Need(ledger.GetValueNames().Length==2&&f.Read(true));
    Connect(probe,endpoint,10013);
    f.Write(false);Need(f.Read(false));Connect(probe,endpoint,0);
    f.Write(true);Need(f.Read(true));Connect(probe,endpoint,10013);
    string marker=ledger.GetValueNames().First();
    string original=(string)ledger.GetValue(marker);
    try{
     ledger.DeleteValue(marker);
     Need(!f.Read(true));
     try{f.Write(false);throw new Exception("Incomplete plan opened");}catch(InvalidOperationException){}
    }finally{ledger.SetValue(marker,original);}
    Need(f.Read(true));Console.WriteLine("partial ledger refused PASS");
    Console.WriteLine("23/24 firewall rule roundtrip PASS");
   }finally{f.Clear();}
   Need(ledger.GetValueNames().Length==0);Connect(probe,endpoint,0);
   Console.WriteLine("TCP baseline, block, allow, block, cleanup PASS");
   Console.WriteLine("26 real rule cleanup PASS");
  }
  Registry.CurrentUser.DeleteSubKey(key);
  Setup.Remove(true);Need(!Directory.Exists(path));Console.WriteLine("37 remove PASS");
 }
}
