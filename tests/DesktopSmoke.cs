// Black-box client. The tested EXEs are unmodified release files.
// Use only in a disposable GitHub-hosted Windows job with a new profile.
using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using Microsoft.Win32;
using System.Security.Cryptography;

class DesktopSmoke {
 const string Arp=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\VergeWiFiGuard2";
 const string Run=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
 const int Click=245;
 static string dir,app,setup,profile,link;
 static IntPtr window;
 static Process current;
 static string phase;
 [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr h,int id);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rectangle rect);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 delegate bool Visitor(IntPtr h,IntPtr p);
 [DllImport("user32.dll")] static extern bool EnumWindows(Visitor v,IntPtr p);
 static IntPtr Top(int pid,int item){
  IntPtr found=IntPtr.Zero;
  EnumWindows(delegate(IntPtr h,IntPtr p){
    int id;GetWindowThreadProcessId(h,out id);
    if(id==pid&&IsWindowVisible(h)&&(item==0||GetDlgItem(h,item)!=IntPtr.Zero)){
     found=h;return false;
    }
    return true;
  },IntPtr.Zero);
  return found;
 }
 static void Until(string label,Func<bool> test){
  var sw=Stopwatch.StartNew();
  while(sw.ElapsedMilliseconds<18000){
   try{if(test()){Console.WriteLine("OK {0} {1}ms",label,sw.ElapsedMilliseconds);return;}}
   catch(ElementNotAvailableException){}
   Thread.Sleep(180);
  }
  throw new Exception("Timeout: "+label);
 }
 static void Assert(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("OK "+label);}
 static string Hash(string path){using(var h=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(h.ComputeHash(f));}
 static void Shot(string name){
  Thread.Sleep(500);
  Rectangle r;if(!GetWindowRect(window,out r))return;
  int width=r.Width-r.X,height=r.Height-r.Y;
  if(width<=0||height<=0||width>3200||height>2400)return;
  using(var img=new Bitmap(width,height)){
   using(var g=Graphics.FromImage(img)){var h=g.GetHdc();try{if(!PrintWindow(window,h,2))return;}finally{g.ReleaseHdc(h);}}
   Directory.CreateDirectory("dist/desktop");
   img.Save("dist/desktop/"+phase+"-"+name+".png",ImageFormat.Png);
  }
 }
 static AutomationElement[] All(){
  return AutomationElement.FromHandle(window).FindAll(TreeScope.Descendants,Condition.TrueCondition).Cast<AutomationElement>().ToArray();
 }
 static AutomationElement Control(ControlType type,string name){
  AutomationElement element=null;
  Until(name??type.ProgrammaticName,delegate{
   element=All().FirstOrDefault(x=>x.Current.ControlType==type&&(name==null||x.Current.Name==name));
   return element!=null;
  });return element;
 }
 static void Invoke(string name){
  var b=Control(ControlType.Button,name);((InvokePattern)b.GetCurrentPattern(InvokePattern.Pattern)).Invoke();Thread.Sleep(400);
 }
 static void Launch(string path,string arguments){
  current=Process.Start(new ProcessStartInfo(path,arguments){UseShellExecute=true});
  Until("visible "+Path.GetFileName(path),delegate{
   if(current==null)current=Process.GetProcessesByName("VergeWiFiGuard").FirstOrDefault();
   if(current==null)return false;
   if(current.HasExited)throw new Exception("Exited before displaying a window: "+current.ExitCode);
   window=Top(current.Id,0);
   return window!=IntPtr.Zero;
  });Thread.Sleep(700);
 }
 static void Answer(Process p,int id){
  IntPtr target=IntPtr.Zero;
  Until("dialog "+id,()=> (target=GetDlgItem(Top(p.Id,id),id))!=IntPtr.Zero);
  PostMessage(target,Click,IntPtr.Zero,IntPtr.Zero);Thread.Sleep(450);
 }
 static void Install(bool upgrade){
  Launch(setup,"");
  if(!upgrade){
   var field=Control(ControlType.Edit,null);
   ((ValuePattern)field.GetCurrentPattern(ValuePattern.Pattern)).SetValue(dir);
   var box=Control(ControlType.CheckBox,"Open at sign-in");
   if(((TogglePattern)box.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState==ToggleState.Off)
    ((TogglePattern)box.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
   Shot("installer");
  }
  Invoke(upgrade?"Upgrade":"Install");
  Until("setup response",()=>Top(current.Id,7)!=IntPtr.Zero||All().Any(x=>x.Current.Name=="OK"));
  if(Top(current.Id,7)==IntPtr.Zero){
   Console.WriteLine("Setup showed a failure dialog; collecting managed exception from the matching installer method.");
   try{System.Reflection.Assembly.LoadFrom(setup).GetType("Installer.Setup").GetMethod("Install").Invoke(null,new object[]{dir,true,true,false});}
   catch(Exception ex){Console.WriteLine(ex.ToString());}
   throw new Exception("Unexpected installer dialog");
  }
  Answer(current,7);
  Assert(current.WaitForExit(8000)&&current.ExitCode==0,"setup exited");
  Assert(File.Exists(app)&&Hash(app)==Hash(Path.Combine(Path.GetDirectoryName(setup),"VergeWiFiGuard.exe")),"installed bytes");
  Assert(File.Exists(link)&&Registry.GetValue(Arp,"InstallLocation",null) as string==dir,"shortcut and registration");
  Assert((string)Registry.GetValue(Run,"VergeWiFiGuard2",null)=="\""+app+"\" --login","startup command");
 }
 static void Close(){
  PostMessage(window,16,IntPtr.Zero,IntPtr.Zero);
  Assert(current.WaitForExit(10000)&&current.ExitCode==0,"normal exit");
 }
 static void Uninstall(){
  string cmd=(string)Registry.GetValue(Arp,"UninstallString",null);
  Assert(cmd=="\""+Path.Combine(dir,"GuardSetup.exe")+"\" --remove","uninstall entry");
  Launch(Path.Combine(dir,"GuardSetup.exe"),"--remove");Answer(current,7);
  Until("uninstall and profile cleanup",()=>!File.Exists(app)&&!Directory.Exists(dir)&&!File.Exists(link)&&
    !File.Exists(profile)&&Registry.GetValue(Arp,"InstallLocation",null)==null&&Registry.GetValue(Run,"VergeWiFiGuard2",null)==null);
  var helper=Process.GetProcesses().Single(x=>x.ProcessName.StartsWith("Verge-Remove-")&&!x.HasExited);
  Until("uninstall confirmation",()=> (window=Top(helper.Id,0))!=IntPtr.Zero);
  Assert(All().Any(x=>x.Current.Name=="Uninstalled."),"completion text");
  Invoke("OK");Assert(helper.WaitForExit(8000)&&helper.ExitCode==0,"uninstaller exited");
 }
 [STAThread] public static int Main(string[] args){
  if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"||Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true")return 3;
  try{
   phase=args[0]+"-"+args[2];
   string root=Path.GetFullPath(args[1]);
   setup=Path.Combine(root,"VergeWiFiGuard-Setup-x64.exe");
   dir=Path.Combine(Environment.GetEnvironmentVariable("RUNNER_TEMP"),args[2]=="ascii"?"Installer Test":"测试 安装","Guard Space");
   app=Path.Combine(dir,"VergeWiFiGuard.exe");
   profile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VergeWiFiGuard","Profile","settings.json");
   link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Verge Wi-Fi Guard.lnk");
   Assert(!Directory.Exists(dir)&&!File.Exists(profile)&&Registry.GetValue(Arp,"InstallLocation",null)==null,"clean test environment");
   if(args[2]=="portable"){
    Launch(Path.Combine(root,"portable","VergeWiFiGuard.exe"),"");
    Control(ControlType.Button,"Continue");Shot("welcome");Console.WriteLine("PORTABLE LAUNCH PASS");return 0;
   }
   Install(false);
   Launch(link,"");
   Control(ControlType.Button,"Continue");Shot("welcome");
   Invoke("Continue");Control(ControlType.Button,"Select");Invoke("Continue");
   Control(ControlType.Button,"＋ Add Wi-Fi");Invoke("Continue");
   Invoke("Save without enabling");
   Control(ControlType.Button,"Enable protection");Shot("dashboard");
   Invoke("Protection settings");Control(ControlType.Button,"Recovery");
   // Turn off tray-on-close via the actual settings controls.
   var toggles=All().Where(x=>x.Current.ControlType==ControlType.Button&&x.Current.Name=="On").ToArray();
   Assert(toggles.Length==3,"sign-in, tray and notifications enabled");
   ((InvokePattern)toggles[1].GetCurrentPattern(InvokePattern.Pattern)).Invoke();Thread.Sleep(400);
   Close();
   string original=Hash(profile);
   Install(true);
   Assert(original==Hash(profile),"upgrade preserved settings");
   Launch(app,"");Control(ControlType.Button,"Edit Wi-Fi");Invoke("Edit Wi-Fi");Control(ControlType.Button,"Search");
   Shot("networks");Close();
   Launch(Path.Combine(root,"portable","VergeWiFiGuard.exe"),"");
   Control(ControlType.Button,"Enable protection");Close();
   Uninstall();Console.WriteLine("END-TO-END PASS "+phase);return 0;
  }catch(Exception e){
   Console.WriteLine(e);
   try{Console.WriteLine(String.Join(" | ",All().Select(x=>x.Current.Name).Take(35)));}catch{}
   return 1;
  }
 }
}
