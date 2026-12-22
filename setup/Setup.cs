using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Threading;

#if !HOSTED
[assembly:AssemblyVersion("2.0.0.2")]
[assembly:AssemblyInformationalVersion("2.0.0-beta.2")]
[assembly:AssemblyProduct("Verge Wi-Fi Guard Setup")]
#endif
namespace Installer {
 public sealed class Setup:Form {
  const string TitleName="Verge Wi-Fi Guard";
  const string ARP=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\VergeWiFiGuard2";
  const string Auto=@"Software\Microsoft\Windows\CurrentVersion\Run";
  const string App="VergeWiFiGuard.exe",Maintenance="GuardSetup.exe";
  static readonly string Self=Assembly.GetExecutingAssembly().Location;
  static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  static readonly string Link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),TitleName+".lnk");
  static string Saved(string name){return Registry.GetValue(@"HKEY_CURRENT_USER\"+ARP,name,null) as string;}
  static string RunValue(){return Registry.GetValue(@"HKEY_CURRENT_USER\"+Auto,"VergeWiFiGuard2",null) as string;}
  static bool English=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh";
  static string T(string zh,string en){return English?en:zh;}
  readonly TextBox folder=new TextBox{Width=375};
  readonly CheckBox link=new CheckBox{Checked=true,AutoSize=true},startup=new CheckBox{AutoSize=true};
  readonly string old=Saved("InstallLocation");
  static byte[] Payload(){
   using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("App.bin"))
   using(var b=new MemoryStream()){stream.CopyTo(b);return b.ToArray();}
  }
  static string Hash(byte[] b){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b));}
  static bool Owned(string p,string hash){return File.Exists(p)&&Hash(File.ReadAllBytes(p))==hash;}
  static void CheckDir(string path){
   if(String.IsNullOrWhiteSpace(path)||path.Length>195||!Path.IsPathRooted(path)||path.StartsWith("\\")||
    Path.GetFullPath(path)!=path||new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed||
    path.Length<=3||path.StartsWith(Environment.SystemDirectory,StringComparison.OrdinalIgnoreCase))throw new IOException(T("请选择本地专用目录。","Select a dedicated local folder."));
   for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Redirected folder");
  }
  static void CheckIdle(){
   Mutex m;if(Mutex.TryOpenExisting(@"Local\VergeWiFiGuard.Desktop.2",out m)){m.Dispose();throw new IOException(T("请先从托盘退出本助手。","Exit Guard from the tray first."));}
  }
  static void SetStartup(string value){
   using(var k=Registry.CurrentUser.CreateSubKey(Auto)){
    if(value!=null)k.SetValue("VergeWiFiGuard2",value);else k.DeleteValue("VergeWiFiGuard2",false);
   }
  }
  static string RunLine(string path){return "\""+Path.Combine(path,App)+"\" --login";}
  static string LnkTarget(){
   return ShortcutFile.Read(Link);
  }
  static void Shortcut(string path){
   if(path==null){if(File.Exists(Link))File.Delete(Link);return;}
   ShortcutFile.Save(Link,Path.Combine(path,App));
  }
  static Dictionary<string,object> Snapshot(){
   using(var k=Registry.CurrentUser.OpenSubKey(ARP))return k==null?null:k.GetValueNames().ToDictionary(x=>x,x=>k.GetValue(x));
  }
  public static void Install(string dir,bool desktop,bool login,bool failForTest){
   CheckIdle();CheckDir(dir);
   string prev=Saved("InstallLocation");
   if(Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"VergeWiFiGuard")))
    throw new IOException(T("检测到旧版。请先备份并用旧版卸载方式清理。","Back up and uninstall v1 before upgrading."));
   string destination=Path.Combine(dir,App),helper=Path.Combine(dir,Maintenance);
   if(prev!=null&&(prev!=dir||!Owned(destination,Saved("AppHash"))||!Owned(helper,Saved("SetupHash"))))
    throw new IOException("Installation conflict. Check the previous files.");
   bool newDir=!Directory.Exists(dir);
   if(prev==null&&!newDir&&Directory.EnumerateFileSystemEntries(dir).Any())throw new IOException(T("请选择空文件夹。","Choose an empty folder."));
   var before=Snapshot();
   string run=RunValue(),lnk=LnkTarget();
   if(run!=null&&run!=RunLine(dir)||lnk!=null&&!String.Equals(lnk,destination,StringComparison.OrdinalIgnoreCase))
    throw new IOException(T("同名快捷方式或启动项冲突。","Shortcut or startup name conflict."));
   byte[] previousLink=lnk==null?null:File.ReadAllBytes(Link);
   byte[] previousApp=prev==null?null:File.ReadAllBytes(destination);
   byte[] previousInstaller=prev==null?null:File.ReadAllBytes(helper);
   byte[] app=Payload(),setup=File.ReadAllBytes(Self);
   if(app.Length==0)throw new InvalidDataException();
   Directory.CreateDirectory(dir);
   bool changedLink=false,changedRun=false,changedKey=false;
   try{
    File.WriteAllBytes(destination,app);File.WriteAllBytes(helper,setup);
    if(!Owned(destination,Hash(app))||!Owned(helper,Hash(setup)))throw new IOException("Copy verification failed");
    changedKey=true;
    using(var k=Registry.CurrentUser.CreateSubKey(ARP)){
     k.SetValue("DisplayName",TitleName);k.SetValue("Publisher","VergeWiFiGuard contributors");k.SetValue("DisplayVersion","2.0.0-beta.2");
     k.SetValue("InstallLocation",dir);k.SetValue("DisplayIcon",destination);
     k.SetValue("UninstallString","\""+helper+"\" --remove");
     k.SetValue("AppHash",Hash(app));k.SetValue("SetupHash",Hash(setup));k.SetValue("NoModify",1);k.SetValue("NoRepair",1);
    }
    if(login||run!=null){changedRun=true;SetStartup(login?RunLine(dir):null);}
    if(desktop||lnk!=null){changedLink=true;Shortcut(desktop?dir:null);}
    if(failForTest)throw new IOException("Injected setup failure");
   }catch{
    if(previousApp!=null){File.WriteAllBytes(destination,previousApp);File.WriteAllBytes(helper,previousInstaller);}
    else{File.Delete(destination);File.Delete(helper);}
    if(changedKey){
     Registry.CurrentUser.DeleteSubKey(ARP,false);
     if(before!=null)using(var k=Registry.CurrentUser.CreateSubKey(ARP))foreach(var val in before)k.SetValue(val.Key,val.Value);
    }
    if(changedRun)SetStartup(run);
    if(changedLink){if(previousLink==null)Shortcut(null);else File.WriteAllBytes(Link,previousLink);}
    if(newDir&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
    throw;
   }
  }
  static bool HasRules(){
   using(var k=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Verge Wi-Fi Guard\2\"+WindowsIdentity.GetCurrent().User.Value))
    return k!=null&&k.GetValueNames().Any(x=>x.StartsWith("Rule-"));
  }
  static void ValidateInstalled(string dir){
   CheckDir(dir);CheckIdle();
   if(!Owned(Path.Combine(dir,App),Saved("AppHash"))||!Owned(Path.Combine(dir,Maintenance),Saved("SetupHash"))||!Owned(Self,Saved("SetupHash")))throw new IOException("Installation identity mismatch");
  }
  public static void Remove(bool keep){
   string dir=Saved("InstallLocation");ValidateInstalled(dir);
   if(HasRules())throw new IOException("Review recovery before uninstalling.");
   string exe=Path.Combine(dir,App);
   if(String.Equals(LnkTarget(),exe,StringComparison.OrdinalIgnoreCase))Shortcut(null);
   if(RunValue()==RunLine(dir))SetStartup(null);
   if(!keep){
    string profile=Path.Combine(Local,"VergeWiFiGuard","Profile");
    if(Directory.Exists(profile)){
     CheckDir(profile);
     foreach(var f in new[]{"settings.json","settings.json.bak","events.log"})File.Delete(Path.Combine(profile,f));
     if(!Directory.EnumerateFileSystemEntries(profile).Any())Directory.Delete(profile);
    }
   }
   File.Delete(exe);File.Delete(Path.Combine(dir,Maintenance));
   Registry.CurrentUser.DeleteSubKey(ARP,false);
   if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
  }
  static int AskRemove(){
   string dir=Saved("InstallLocation");ValidateInstalled(dir);
   var answer=MessageBox.Show(T("卸载程序并保留个人配置？\n选择“否”将同时删除本机配置和记录。","Uninstall and keep settings?\nNo also deletes local settings and activity."),TitleName,MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
   if(answer==DialogResult.Cancel)return 2;
   if(HasRules()){
    using(var p=Process.Start(new ProcessStartInfo(Path.Combine(dir,App),"--repair"){UseShellExecute=true})){p.WaitForExit();if(p.ExitCode!=0||HasRules())return 2;}
   }
   string copy=Path.Combine(Path.GetTempPath(),"Verge-Remove-"+Guid.NewGuid().ToString("N")+".exe");
   File.Copy(Self,copy);
   Process.Start(copy,"--finish "+Process.GetCurrentProcess().Id+" "+(answer==DialogResult.Yes?"keep":"clear"));return 0;
  }
  Setup(){
   Text=TitleName+"  ·  "+T("安装","Setup");Icon=Icon.ExtractAssociatedIcon(Self);
   Font=new Font("Microsoft YaHei UI",10);BackColor=Color.White;AutoScaleMode=AutoScaleMode.Dpi;
   AutoScaleDimensions=new SizeF(96,96);ClientSize=new Size(556,422);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
   var icon=new PictureBox{Image=Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("Guard.png")),SizeMode=PictureBoxSizeMode.Zoom};
   icon.SetBounds(30,28,56,56);Controls.Add(icon);
   Label heading=new Label{Text=TitleName,AutoSize=true,Font=new Font(Font.FontFamily,17,FontStyle.Bold)};heading.Location=new Point(100,35);Controls.Add(heading);
   Label note=new Label{Text=T("2.0.0 测试版 2 · 未签名，仅为当前用户安装。安装不会启用防火墙规则。请选择空文件夹。","2.0.0 beta 2 · Unsigned. Per-user install. No firewall changes at setup. Choose an empty folder.")};
   note.SetBounds(32,100,490,55);Controls.Add(note);
   folder.Text=old??Path.Combine(Local,"Programs","VergeWiFiGuard2");folder.ReadOnly=old!=null;folder.Location=new Point(32,161);Controls.Add(folder);
   Button browse=new Button{Text=T("浏览…","Browse…"),Enabled=old==null};browse.SetBounds(416,157,100,34);Controls.Add(browse);
   browse.Click+=delegate{using(var d=new FolderBrowserDialog())if(d.ShowDialog()==DialogResult.OK)folder.Text=Path.Combine(d.SelectedPath,"VergeWiFiGuard2");};
   link.Text=T("创建桌面快捷方式","Desktop shortcut");link.Location=new Point(32,218);Controls.Add(link);
   startup.Text=T("登录时启动界面","Open at sign-in");startup.Location=new Point(32,255);Controls.Add(startup);
   if(old!=null){link.Checked=LnkTarget()!=null;startup.Checked=RunValue()==RunLine(old);}
   var install=new Button{Text=old==null?T("安装","Install"):T("升级","Upgrade"),FlatStyle=FlatStyle.Flat,ForeColor=Color.White,BackColor=Color.FromArgb(24,99,204)};
   install.SetBounds(365,338,150,44);Controls.Add(install);
   install.Click+=delegate{
    try{Install(folder.Text,link.Checked,startup.Checked,false);
     if(MessageBox.Show(T("安装完成。打开助手？","Setup complete. Open Guard?"),TitleName,MessageBoxButtons.YesNo)==DialogResult.Yes)Process.Start(Path.Combine(folder.Text,App));
     Close();
    }catch(Exception e){MessageBox.Show(T("未能完成安装或启动。请核对路径和桌面权限，保留系统安全设置。","Setup or launch failed. Check the folder and desktop permissions. Keep security enabled.")+"\n"+e.Message+" (0x"+e.HResult.ToString("X8")+")",TitleName);}
   };
  }
  [STAThread] static int Main(string[] a){
   Application.EnableVisualStyles();
   try{
    if(a.Length==1&&a[0]=="--remove")return AskRemove();
    if(a.Length==3&&a[0]=="--finish"){
     try{using(var p=Process.GetProcessById(Int32.Parse(a[1])))if(!p.WaitForExit(7000))throw new IOException("Setup busy");}catch(ArgumentException){}
     Remove(a[2]=="keep");MessageBox.Show(T("已卸载。","Uninstalled."),TitleName);return 0;
    }
    Application.Run(new Setup());return 0;
   }catch(Exception e){MessageBox.Show(e.Message,TitleName);return 1;}
  }
 }
}
