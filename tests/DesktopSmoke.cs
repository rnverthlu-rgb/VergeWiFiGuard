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
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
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
 static string Hash(string path){using(var h=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");}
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
   Shot("installer-failure");
   throw new Exception("Unexpected installer dialog");
  }
  Answer(current,7);
  Assert(current.WaitForExit(8000)&&current.ExitCode==0,"setup exited");
  Assert(File.Exists(app)&&Hash(app)==(Path.GetFileName(setup)=="previous.exe"?"AA06E2F1B44A740F47EBB6AD697918CF10CFD5606BEDEBF6A69EA0E946CE105A":Hash(Path.Combine(Path.GetDirectoryName(setup),"VergeWiFiGuard.exe"))),"installed bytes");
  Assert(File.Exists(link)&&Registry.GetValue(Arp,"InstallLocation",null) as string==dir,"shortcut and registration");
  Assert((string)Registry.GetValue(Run,"VergeWiFiGuard2",null)=="\""+app+"\" --login","startup command");
 }
 static void RestoreSecondLaunch(){
  PostMessage(window,16,IntPtr.Zero,IntPtr.Zero);
  Until("hidden to tray",()=>!IsWindowVisible(window)&&!current.HasExited);
  using(var second=Process.Start(current.MainModule.FileName)){
   Assert(second.WaitForExit(7000)&&second.ExitCode==0,"second launch forwarded");
  }
  Until("original window restored",()=>IsWindowVisible(window)&&!current.HasExited);
 }
 static void Edit(string button,string input){
  var owner=window;
  Invoke(button);
  Until("editor opened",()=>(window=Top(current.Id,0))!=IntPtr.Zero&&owner!=window);
  var field=Control(ControlType.Edit,null);
  ((ValuePattern)field.GetCurrentPattern(ValuePattern.Pattern)).SetValue(input);
  Invoke("Save");window=owner;
  Until("list contains "+input,()=>All().Any(x=>x.Current.Name==input));
 }
 static void PickFile(string button,string path,bool save){
  var owner=window;Invoke(button);
  Until("file dialog",()=> (window=Top(current.Id,0))!=IntPtr.Zero&&window!=owner);
  AutomationElement field=null;
  Until("filename input",delegate{
   var edits=All().Where(x=>x.Current.ControlType==ControlType.Edit).ToArray();
   field=edits.FirstOrDefault(x=>x.Current.Name.StartsWith("File name"));
   if(field==null)Console.WriteLine("Input ids: "+String.Join(", ",edits.Select(x=>x.Current.AutomationId+"="+x.Current.Name)));
   return field!=null;
  });
  var value=(ValuePattern)field.GetCurrentPattern(ValuePattern.Pattern);
  // Send the final character as real edit input so the shell receives EN_CHANGE.
  IntPtr edit=(IntPtr)field.Current.NativeWindowHandle;
  Assert(edit!=IntPtr.Zero,"native filename field");
  string prefix=path.Substring(0,path.Length-1);
  value.SetValue(prefix);
  SendMessage(edit,0xB1,(IntPtr)prefix.Length,(IntPtr)prefix.Length);
  SendMessage(edit,0x102,(IntPtr)path[path.Length-1],IntPtr.Zero);Thread.Sleep(300);
  Assert(value.Current.Value==path,"file name readback");
  var dialog=window;
  Invoke(save?"Save":"Open");
  Until("file dialog closed",()=>!IsWindowVisible(dialog));
  if(save&&!File.Exists(path)){
   Console.WriteLine("File picker diagnostic: fallback file present="+File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"wifi-rules.json")));
   Console.WriteLine("Test directory files: "+String.Join(", ",Directory.GetFiles(Path.GetDirectoryName(path)).Select(x=>Path.GetFileName(x))));
   window=Top(current.Id,0);
   if(window!=IntPtr.Zero&&window!=owner)Console.WriteLine(String.Join(" | ",All().Select(x=>x.Current.Name).Take(6)));
  }
  window=owner;
 }
 static void ExercisePages(){
  Invoke("Wi-Fi rules");Invoke("Select");
  Edit("＋ Add Wi-Fi","Fixture Hall");
  Edit("Edit","Fixture Hall 2");
  Invoke("On");Invoke("Off");Invoke("Search");Shot("networks");
  string backup=Path.Combine(Path.GetDirectoryName(dir),"fixture-networks.json");
  PickFile("Export",backup,true);
  Until("file written",()=>File.Exists(backup));
  Assert(File.ReadAllText(backup).Contains("Fixture Hall 2"),"Wi-Fi export");
  Invoke("Delete");Answer(current,6);
  Until("network removed",()=>!All().Any(x=>x.Current.Name=="Fixture Hall 2"));
  PickFile("Import",backup,false);Answer(current,6);
  Until("Wi-Fi import",()=>All().Any(x=>x.Current.Name=="Fixture Hall 2"));
  Invoke("Applications");Control(ControlType.Button,"＋ Add app");
  string main=Path.Combine(Path.GetDirectoryName(dir),"Fixture Main.exe");
  string core=Path.Combine(Path.GetDirectoryName(dir),"Fixture Core.exe");
  File.Copy(setup,main);File.Copy(setup,core);
  PickFile("＋ Add app",main,false);
  PickFile("Link core",core,false);
  Until("linked core",()=>File.ReadAllText(profile).Contains("Fixture Core.exe")&&All().Any(x=>x.Current.Name=="Fixture Core.exe"));
  Shot("applications");
  Invoke("Delete");Answer(current,6);
  Until("linked removal",()=>!File.ReadAllText(profile).Contains("Fixture Core.exe")&&!File.ReadAllText(profile).Contains("Fixture Main.exe"));
  Invoke("Activity");Invoke("Filter");Invoke("About");Control(ControlType.Button,"Check releases");
  Invoke("Settings");Invoke("System");Invoke("Light");
  Invoke("English");Control(ControlType.Button,"简体中文");
  Invoke("概览");Control(ControlType.Button,"启用保护");Shot("chinese-dark");
  Invoke("设置");Invoke("简体中文");Invoke("Dark");
  Invoke("Block traffic only");Invoke("Ask apps to close");Invoke("Force if necessary");
  Invoke("45 s");Invoke("14");Invoke("Overview");
  Assert(File.ReadAllText(profile).Contains("\"Strict\":true"),"allowlist persisted");
 }
 static void CorruptAndRecover(){
  Assert(File.Exists(profile+".bak"),"profile backup exists");
  File.WriteAllText(profile,"{");
  Launch(app,"");
  Until("damaged profile prompt",()=> (window=Top(current.Id,0))!=IntPtr.Zero&&All().Any(x=>x.Current.Name.Contains("Profile damaged")));
  Invoke("OK");window=Top(current.Id,0);
  Invoke("Settings");Invoke("Previous");Answer(current,6);
  Until("restored settings",()=>File.ReadAllText(profile).Contains("\"Schema\":2"));
  Assert(File.ReadAllText(profile+".bak").Contains("\"Schema\":2"),"recoverable backup retained");
  Invoke("Exit Guard");
  Assert(current.WaitForExit(10000)&&current.ExitCode==0,"exit via sidebar");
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
  Assert(helper.Handle!=IntPtr.Zero,"retain uninstaller process handle");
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
   string latest=setup;
   bool upgradeFromRelease=File.Exists(Path.Combine(root,"previous.exe"));
   if(upgradeFromRelease)setup=Path.Combine(root,"previous.exe");
   Install(false);
   Launch(link,"");
   Control(ControlType.Button,"Continue");Shot("welcome");
   Invoke("Continue");Control(ControlType.Button,"Select");Invoke("Continue");
   Control(ControlType.Button,"＋ Add Wi-Fi");Invoke("Continue");
   Invoke("Save without enabling");
   Control(ControlType.Button,"Enable protection");Shot("dashboard");
   if(args[0]!="beta1"&&!upgradeFromRelease){RestoreSecondLaunch();ExercisePages();}
   Invoke("Protection settings");Control(ControlType.Button,"Recovery");
   // Turn off tray-on-close via the actual settings controls.
   var toggles=All().Where(x=>x.Current.ControlType==ControlType.Button&&x.Current.Name=="On").ToArray();
   Assert(toggles.Length==3,"sign-in, tray and notifications enabled");
   ((InvokePattern)toggles[1].GetCurrentPattern(InvokePattern.Pattern)).Invoke();Thread.Sleep(400);
   Close();
   string original=Hash(profile);
   setup=latest;Install(true);
   if(upgradeFromRelease)Console.WriteLine("Beta 1 to Beta 2 in-place upgrade");
   Assert(original==Hash(profile),"upgrade preserved settings");
   Launch(app,"");Control(ControlType.Button,"Edit Wi-Fi");Invoke("Edit Wi-Fi");Control(ControlType.Button,"Search");
   Shot("after-upgrade");Close();
   if(args[0]!="beta1")CorruptAndRecover();
   Launch(Path.Combine(root,"portable","VergeWiFiGuard.exe"),"");
   Control(ControlType.Button,"Enable protection");
   if(args[0]!="beta1"){
    Assert(File.ReadAllText(profile).Contains("\"Tray\":true"),"backup restored tray preference");
    RestoreSecondLaunch();Invoke("Exit Guard");
    Assert(current.WaitForExit(10000)&&current.ExitCode==0,"portable normal exit");
   }else Close();
   Uninstall();Console.WriteLine("END-TO-END PASS "+phase);return 0;
  }catch(Exception e){
   Console.WriteLine(e);
   try{Console.WriteLine(String.Join(" | ",All().Select(x=>x.Current.Name).Take(35)));}catch{}
   return 1;
  }
 }
}
