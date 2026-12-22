using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Reflection;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

namespace Verge {
 public partial class Client:Window {
  Options cfg=new Options(); Radio radio; Sample sample=new Sample(-1); bool demo,closing,broken,orphan;
  volatile bool disposed;
  bool sampling,repeat,stopping,exitAfterStop,recovering,failed;
  int revision,queued;
  DateTime retryRadio;
  readonly Stopwatch sampleAge=new Stopwatch();
  int page,wizard;string search="",state="off",token;
  Process child;EventWaitHandle cancel;Forms.NotifyIcon tray;
  readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
  readonly Applications processes=new Applications();
  readonly Dictionary<string,TextBlock> badges=new Dictionary<string,TextBlock>();
  readonly Dictionary<string,DateTime> sent=new Dictionary<string,DateTime>();
  TextBlock statusLabel,ssidLabel,checkLabel,lastLabel;
  string recent="";
  bool Active {get{return child!=null;}}
  public Client(bool preview,bool login){
   demo=preview;Title="Verge Wi-Fi Guard";Width=1040;Height=735;MinWidth=940;MinHeight=635;
   SizeChanged+=delegate{FitContent();};
   if(!demo){
    Rect area=SystemParameters.WorkArea;
    MinWidth=Math.Min(720,area.Width);MinHeight=Math.Min(460,area.Height);
    Width=Math.Min(Width,area.Width);Height=Math.Min(Height,area.Height);
   }
   UseLayoutRounding=true;FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");WindowStartupLocation=WindowStartupLocation.CenterScreen;
   var im=new BitmapImage();im.BeginInit();im.StreamSource=Assembly.GetExecutingAssembly().GetManifestResourceStream("Guard.png");im.CacheOption=BitmapCacheOption.OnLoad;im.EndInit();Icon=im;
   if(demo)return;
   if(File.Exists(Files.Config))try{cfg=Files.Decode(File.ReadAllBytes(Files.Config));}catch{broken=true;}
   wizard=broken||cfg.Completed?0:1;
   orphan=Broker.Leftovers();
   tray=new Forms.NotifyIcon{Text=Title,Icon=Drawing.Icon.ExtractAssociatedIcon(Program.Exe),Visible=true};
   tray.DoubleClick+=delegate{Open(0);};TrayMenu();SetTrayIcon();
   Loaded+=delegate{
    state=orphan?"orphan":"off";Render();SetTrayIcon();
    timer.Tick+=delegate{
     if(sampling&&sampleAge.ElapsedMilliseconds>6000){sample=new Sample(-1);Tick();}
     RefreshNetwork();
    };timer.Start();RefreshNetwork();
    if(broken)Info(T("配置损坏。请在设置中恢复备份，原有规则可能仍然存在。","Profile damaged. Restore a backup in Settings. Old rules may remain."));
    else if(orphan)Info(T("发现上次会话的规则。请在设置中核对并手动恢复。","Previous rules remain. Review Recovery in Settings."));
    else if(login&&cfg.Resume&&cfg.Ready())Safe(Start);
    if(login&&cfg.Tray&&Active)Hide();
   };
   StateChanged+=delegate{if(WindowState==WindowState.Minimized&&cfg.Tray)Hide();};
   Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
    if(!closing&&cfg.Tray){e.Cancel=true;Hide();return;}
    if(Active||recovering){
     e.Cancel=true;
     if(Active)Safe(delegate{Stop(true);});
     return;
    }
    disposed=true;timer.Stop();if(radio!=null)radio.Dispose();
    tray.Visible=false;var icon=tray.Icon;var menu=tray.ContextMenuStrip;tray.Dispose();
    if(icon!=null)icon.Dispose();if(menu!=null)menu.Dispose();
   };
  }
  public void RestoreWindow(){
   if(closing||disposed)return;
   Show();if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;Activate();
  }
  void ExitGuard(){Show();closing=true;Close();closing=false;}
  void Open(int id){RestoreWindow();Navigate(id);}
  void TrayMenu(){
   var m=new Forms.ContextMenuStrip();
   m.Items.Add(T("打开概览","Open overview"),null,delegate{Open(0);});
   m.Items.Add(T("当前网络及保护状态","Network and protection"),null,delegate{Open(0);Info(sample.Key.Replace('\0',' ')+"\n"+Word(state));});
   m.Items.Add(Active?T("停用保护","Pause"):T("启用保护","Resume"),null,delegate{Open(0);Safe(Toggle);});
   m.Items.Add(T("保护记录","Activity"),null,delegate{Open(3);});
   m.Items.Add(T("设置","Settings"),null,delegate{Open(4);});
   m.Items.Add(T("退出","Exit"),null,delegate{ExitGuard();});
   var previous=tray.ContextMenuStrip;tray.ContextMenuStrip=m;if(previous!=null)previous.Dispose();
  }
  string Word(string x){
   switch(x){
    case "open":return T("允许网络 · 已停用阻断规则","Allowed · block rules disabled");
    case "restricted":return T("受限网络 · 阻断规则已核对","Restricted · block rules verified");
    case "unknown":return T("网络未知 · 阻断规则已核对","Unknown · block rules verified");
    case "checking":return T("确认网络中 · 规则保持阻断","Confirming · block rules enabled");
    case "stopping":return T("正等待移除规则，请核对权限提示","Waiting for rule cleanup");
    case "pending":return T("已请求启用规则，等待核对","Rules requested · awaiting verification");
    case "error":return T("保护失败 · 检查防火墙或配置","Protection failed · check policy");
    case "orphan":return T("有残留规则 · 请检查恢复工具","Rules remain · review Recovery");
    case "stale":return T("未收到有效状态 · 请检查保护","Verification unavailable");
    case "off":return T("保护已停用","Protection off");
    case "running":return T("运行中","Running");
    case "idle":return T("未运行","Not running");
    case "missing":return T("路径失效","Missing file");
    case "changed":return T("文件变化，请重新确认","File changed · review");
    case "requested":return T("已请求正常退出","Close requested");
    case "nowindow":return T("没有可关闭的窗口","No main window");
    case "exited":return T("已确认强制退出，请检查系统代理","Exit confirmed · check proxy");
    case "gone":return T("目标进程已不在运行","Target no longer running");
    case "unconfirmed":return T("无法确认目标退出","Cannot confirm exit");
    default:return T("无法确认","Unverified");
   }
  }
  void Record(string key){
   recent=DateTime.Now.ToString("HH:mm")+"   "+Word(key);Files.Log(cfg.Days,key+"   "+Word(key));
   DateTime when;if(!cfg.Alerts||sent.TryGetValue(key,out when)&&(DateTime.UtcNow-when).TotalSeconds<cfg.Interval)return;
   sent[key]=DateTime.UtcNow;
   if(page==3&&wizard==0)Render();
   if(key!="checking"&&key!="pending")tray.ShowBalloonTip(5000,Title,Word(key),key=="error"||key=="orphan"?Forms.ToolTipIcon.Error:Forms.ToolTipIcon.Info);
  }
  void UpdateLabels(){
   if(statusLabel==null||page!=0||wizard!=0)return;
   statusLabel.Text=Word(state);
   statusLabel.Foreground=state=="open"?ColorOf(dark?"63DDB6":"117756"):state=="restricted"||state=="error"?ColorOf(dark?"FFA698":"B13937"):TextInk;
   ssidLabel.Text=sample.Names.Length==0?T("未确认连接","No confirmed Wi-Fi"):String.Join("  ·  ",sample.Names);
   checkLabel.Text=sample.Error==5?T("位置权限不足，请检查 Windows 隐私设置。","Check Windows location permissions."):
    sample.Error!=0?T("连接未知或切换中","Unknown or transitioning"):sample.Names.Length==0?T("未连接无线网络","No Wi-Fi"):T("已识别当前 Wi-Fi","Wi-Fi detected");
   lastLabel.Text=recent.Length>0?recent:T("暂无本次会话记录","No activity this session");
  }
  bool ConfirmDeny(){
   using(var key=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(Broker.Key)){
    if(key==null||!new WindowsFilter(key,cfg).Read(true))return false;
   }
   var current=radio.Read();return current.Error==0&&cfg.Match(current)==Verdict.Deny;
  }
  void NetworkChanged(){
   Interlocked.Increment(ref revision);
   if(disposed||Interlocked.Exchange(ref queued,1)!=0)return;
   Dispatcher.BeginInvoke(new Action(delegate{
    Interlocked.Exchange(ref queued,0);
    if(disposed)return;
    sample=new Sample(-2);processes.Cancel();
    if(Active&&state!="error"){state="pending";SetTrayIcon();}
    UpdateLabels();RefreshNetwork();
   }));
  }
  // Queue at most one native query at a time. Never delay the first paint on WLAN.
  void RefreshNetwork(){
   if(disposed||demo)return;
   if(sampling){repeat=true;return;}
   if(radio==null&&DateTime.UtcNow<retryRadio){Tick();return;}
   sampling=true;sampleAge.Restart();
   int version=Volatile.Read(ref revision);
   Radio reader=radio;
   ThreadPool.QueueUserWorkItem(delegate{
    Sample result;
    try{
     if(reader==null)reader=new Radio(NetworkChanged);
     result=reader.Read();
    }catch{result=new Sample(-1);}
    if(disposed){if(reader!=null&&reader!=radio)reader.Dispose();return;}
    Dispatcher.BeginInvoke(new Action(delegate{
     if(disposed){if(reader!=null&&reader!=radio)reader.Dispose();return;}
     radio=reader;sampling=false;
     if(radio!=null&&!radio.Listening){radio.Dispose();radio=null;}
     bool changed=version!=Volatile.Read(ref revision);
     if(radio==null){retryRadio=DateTime.UtcNow.AddSeconds(30);result=new Sample(result.Error!=0?result.Error:-1);}
     if(!changed){sample=result;Tick();}
     if(repeat||changed){repeat=false;RefreshNetwork();}
    }));
   });
  }
  void Tick(){
   if(demo||disposed)return;
   string before=state;
   try{
    if(Active&&child.HasExited){
     int exit=child.ExitCode;child.Dispose();child=null;cancel.Dispose();stopping=false;
     failed=exit!=0&&exit!=2;orphan=Broker.Leftovers();
     if(exit==0||exit==2){cfg.Resume=false;Save();}
     TrayMenu();Render();
     bool quit=exitAfterStop&&!orphan&&exit==0;exitAfterStop=false;
     if(quit)Dispatcher.BeginInvoke(new Action(ExitGuard));
    }
    state=Active?stopping?"stopping":Broker.Report(token):orphan?"orphan":failed?"error":"off";
    if(state=="open"&&cfg.Match(sample)!=Verdict.Pass||state=="restricted"&&(sample.Error!=0||cfg.Match(sample)!=Verdict.Deny))state="pending";
    bool close=Active&&state=="restricted"&&sample.Error==0&&cfg.Match(sample)==Verdict.Deny;
    if(!close)processes.Cancel();
    if(close&&cfg.CloseMode!=0||page==2&&IsVisible){
     foreach(Item a in cfg.Targets()){
      string outcome=processes.Inspect(a,close?cfg.CloseMode:0,()=>Active&&!child.HasExited&&Broker.Report(token)=="restricted"&&ConfirmDeny(),Record);
      TextBlock badge;if(badges.TryGetValue(a.Value,out badge))badge.Text=Word(outcome);
     }
    }
   }catch{state="error";processes.Cancel();}
   if(before!=state){Record(state);SetTrayIcon();if(page==2&&wizard==0)Render();}
   UpdateLabels();
  }
  [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
  void SetTrayIcon(){
   var color=state=="open"?Drawing.Color.SeaGreen:state=="off"?Drawing.Color.SlateGray:
    state=="error"||state=="restricted"||state=="orphan"?Drawing.Color.Firebrick:Drawing.Color.DarkOrange;
   using(var img=new Drawing.Bitmap(32,32))using(var g=Drawing.Graphics.FromImage(img))
   using(var brush=new Drawing.SolidBrush(color))using(var pen=new Drawing.Pen(Drawing.Color.White,3)){
    g.SmoothingMode=Drawing.Drawing2D.SmoothingMode.AntiAlias;g.FillEllipse(brush,1,1,30,30);
    if(state=="open")g.DrawLines(pen,new[]{new Drawing.Point(7,16),new Drawing.Point(14,22),new Drawing.Point(25,9)});
    else if(state=="off"||state=="restricted")g.DrawLine(pen,8,16,24,16);
    else{g.DrawLine(pen,16,6,16,18);g.DrawLine(pen,16,21,16,25);}
    var h=img.GetHicon();var old=tray.Icon;tray.Icon=(Drawing.Icon)Drawing.Icon.FromHandle(h).Clone();DestroyIcon(h);if(old!=null)old.Dispose();
   }
   tray.Text="Verge · "+Word(state);
  }
  bool Editable(bool repair=false){
   if(broken&&!repair){Info(T("配置损坏，请先在设置中恢复或重置。","Restore or reset the damaged profile in Settings first."));return false;}
   if(Active||recovering){Info(T("请先停用当前保护，修改后重新启用。","Pause protection before editing."));return false;}
   return true;
  }
  void Save(){if(broken)throw new InvalidDataException(T("请先恢复备份或重置。","Restore or reset first."));Files.Save(Files.Config,cfg);}
  void Toggle(){if(Active)Stop();else Start();}
  void Start(){
   if(recovering||Active||!Editable())return;
   if(!cfg.Ready()){Info(T("请先完成引导，至少启用一个 Wi-Fi 和一个程序。","Complete setup with a network and an application."));return;}
   if(Broker.Leftovers()){Recover();return;}
   foreach(var a in cfg.Targets())if(!Options.DiskFile(a.Value)||Files.Digest(a.Value)!=a.Digest){Info(Word("changed")+"\n"+a.Value);return;}
   if(radio==null||!radio.Listening){
    Info(T("无法监听无线网络变化，未启用保护。请检查 Windows 无线网络服务和权限。","Protection not started. Check the Windows WLAN service and permissions."));
    return;
   }
   if(!Yes(Impact()))return;
   cfg.Resume=true;Save();token=Guid.NewGuid().ToString("N");
   cancel=new EventWaitHandle(false,EventResetMode.ManualReset,Broker.StopName(token));
   try{child=Broker.Launch("--protect "+token+" "+Files.Digest(Files.Config)+" "+Process.GetCurrentProcess().Id);}
   catch{cancel.Dispose();cfg.Resume=false;Save();throw;}
   failed=false;state="pending";Record(state);SetTrayIcon();TrayMenu();Render();
  }
  void Stop(bool quit=false){
   if(!Active)return;
   if(stopping){exitAfterStop|=quit;return;}
   if(!Yes(T("停用并移除本次规则？程序可能立即恢复联网。","Remove this session’s blocks? Apps may reconnect immediately.")))return;
   if(!Active)return;
   stopping=true;exitAfterStop=quit;cancel.Set();Tick();
   if(Active){
    child.Exited+=delegate{if(!disposed)Dispatcher.BeginInvoke(new Action(Tick));};
    child.EnableRaisingEvents=true;
   }
  }
  void Recover(){
   if(!Editable(true))return;
   if(!Broker.Leftovers()){Info(T("未发现本账户的规则。","No rules for this account."));return;}
   if(!Yes(T("紧急停用会移除本账户的规则。请先确认网络安全。继续？","Emergency deactivation removes owned rules. Confirm your network is safe. Continue?")))return;
   var p=Broker.Launch("--recover");recovering=true;
   p.Exited+=delegate{
    Dispatcher.BeginInvoke(new Action(delegate{
     int code=p.ExitCode;p.Dispose();recovering=false;
     orphan=Broker.Leftovers();failed=code!=0&&code!=2;Tick();Render();
     Info(code==2?T("已取消","Cancelled"):Word(state));
    }));
   };
   p.EnableRaisingEvents=true;
  }
 }
}
