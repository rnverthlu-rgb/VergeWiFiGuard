using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using Microsoft.Win32;

namespace Verge {
 public partial class Client {
  string Mode(){return cfg.Strict?T("白名单 · 严格","Allowlist · strict"):T("黑名单","Blocklist");}
  string CloseText(){return new[]{T("只限制通信","Block traffic only"),T("尝试正常退出","Ask apps to close"),T("必要时强制退出","Force if necessary")}[cfg.CloseMode];}
  string Impact(){return Mode()+"  ·  "+CloseText()+"\n"+String.Join("\n",cfg.Wifi.Where(i=>i.On).Select(i=>"Wi-Fi   "+i.Value))+"\n\n"+
   String.Join("\n",cfg.Targets().Select(a=>a.Value))+"\n\n"+
   T("将请求管理员权限，对选定路径创建全机出站阻断。断网、切网和读取失败时也会阻断。若目标提供系统代理，其他应用可能断网。强制退出可能留下代理或 TUN 设置。确认启用？",
   "Requests admin permission for machine-wide outbound blocks on these paths. Unknown or changing Wi-Fi also blocks. Blocking a system proxy may interrupt other apps. Force quit can leave proxy or TUN settings. Enable?");}
  void Wizard(){
   Add(Line(Row(Logo(34),Gap(12),L("Verge Wi-Fi Guard",18,TextInk,true)),Btn(cfg.English?"简体中文":"English",()=>{cfg.English=!cfg.English;TrayMenu();Render();})));
   Add(Gap(30));
   var stages=Row();for(int i=1;i<=4;i++)stages.Children.Add(new Border{Width=100,Height=5,CornerRadius=new CornerRadius(3),Background=wizard>=i?Primary:Edge,Margin=new Thickness(0,0,7,22)});
   Add(stages);
   Add(L("0"+wizard+"    "+new[]{T("让应用跟随 Wi-Fi 规则","Make apps follow your Wi-Fi rules"),T("选择保护模式","Choose a mode"),T("选择网络和应用","Pick networks and apps"),T("检查与确认","Review and confirm")}[wizard-1],26,TextInk,true));Add(Gap(18));
   if(wizard==1){
    Add(Box(Col(L(T("在指定网络上，限制选定程序联网","Limit selected apps on specific networks"),20,TextInk,true),Gap(14),
     Caption(T("所有配置都保存在本机。当前还没有启用任何保护。你随时可以停用并移除自己的规则。","Settings stay on this PC. Protection starts off. You can deactivate and remove owned rules at any time.")),Gap(18),
     Caption(T("应用未签名。若 Windows 阻止运行，请保持安全设置不变。","Unsigned application. If Windows blocks it, keep your security settings."))),Surface,32));
   }else if(wizard==2)Modes();
   else if(wizard==3){
    Add(NetworkButtons());Add(Gap(14));Add(Caption(String.Join("   /   ",cfg.Wifi.Select(x=>x.Value))));
    Section(T("应用及独立核心","Apps and background cores"));Add(Row(Btn(T("选择 EXE","Choose EXE"),()=>Choose(null,null),true)));
    foreach(Item a in cfg.Apps)Add(Caption(a.Value));
   }else{
    Add(Box(Col(Caption(T("Wi-Fi 检测","Wi-Fi detection")),L(sample.Names.Length>0&&sample.Error==0?String.Join(" · ",sample.Names):T("未确认，请检查连接与位置权限","Unknown · check connection and location permission"),17,TextInk,true),
     Gap(12),Caption(radio!=null&&radio.Listening?T("网络通知可用 · 防火墙将在授权后核验","Events ready · firewall checked after consent"):T("无法注册网络通知","Network events unavailable")),Gap(12),Caption(Impact())),Surface,22));
   }
   Add(Gap(24));var actions=Row();
   if(wizard>1)actions.Children.Add(Btn(T("上一步","Back"),()=>{wizard--;Render();}));
   if(wizard==4){
    actions.Children.Add(Btn(T("保存，暂不启用","Save without enabling"),()=>Finish(false)));
    actions.Children.Add(Btn(T("确认并启用","Confirm and enable"),()=>Finish(true),true));
   }else actions.Children.Add(Btn(T("继续","Continue"),()=>{wizard++;Render();},true));
   if(wizard<4)actions.Children.Add(Btn(T("稍后设置","Set up later"),()=>Finish(false)));
   actions.Children.Add(Btn(T("退出助手","Exit Guard"),ExitGuard));
   Add(actions);
  }
  void Finish(bool start){cfg.Completed=true;Save();wizard=0;Navigate(0);if(start)Start();}
  void Dashboard(){
   statusLabel=L("",22,TextInk,true);ssidLabel=L("",18,TextInk,true);checkLabel=Caption("");lastLabel=L("",14,TextInk,false);
   Add(Box(Col(Line(Col(L(T("保护状态","PROTECTION"),12,Primary,true),Gap(7),statusLabel),
    Btn(Active?T("停用保护","Deactivate"):T("启用保护","Enable protection"),Toggle,true)),Gap(10),
    Caption(T("核对规则不代表已验证实际流量。","Rule readback does not verify traffic."))),Surface,23));
   Add(Box(Line(Col(Caption(T("当前 Wi-Fi","Current Wi-Fi")),Gap(5),ssidLabel,checkLabel),
    Btn(T("管理网络","Edit Wi-Fi"),()=>Navigate(1))),Surface,20));
   var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
   string[] nums={Mode(),cfg.Wifi.Count(x=>x.On).ToString(),cfg.Targets().Count().ToString()};
   for(int i=0;i<3;i++){
    int n=i;var tile=Box(Col(Caption(new[]{T("保护模式","Mode"),T("启用的网络","Active networks"),T("管理的应用","Managed apps")}[i]),Gap(6),L(nums[i],18,Primary,true)),Surface,18);
    tile.Margin=new Thickness(i==0?0:6,0,i==2?0:6,0);tile.Cursor=System.Windows.Input.Cursors.Hand;tile.MouseLeftButtonUp+=delegate{Navigate(n==0?4:n);};grid.Children.Add(tile);
   }
   Add(grid);Section(T("最近记录","Recent activity"));Add(Box(Line(lastLabel,Btn(T("查看全部","View all"),()=>Navigate(3))),Surface,16));
   Add(Row(Btn(T("保护设置","Protection settings"),()=>Navigate(4)),Btn(T("恢复工具","Recovery"),Recover)));
  }
  void Modes(){
   for(int i=0;i<2;i++){
    bool strict=i==1;
    Add(Box(Line(Col(L(strict?T("白名单 · 严格模式","Allowlist · strict"):T("黑名单模式","Blocklist"),16,TextInk,true),Gap(5),
     Caption(strict?T("只有所有已连接 Wi-Fi 都在启用名单内才放行。","All connected Wi-Fi names must be on your list."):T("任一 Wi-Fi 在名单内即限制。其他已确认网络允许使用。","Restrict on any listed Wi-Fi. Allow other confirmed networks."))),
     Btn(cfg.Strict==strict?T("已选择","Selected"):T("选择","Select"),()=>{if(Editable()){cfg.Strict=strict;Save();Render();}},cfg.Strict==strict)),Surface,16));
   }
   Add(Caption(T("两种模式在断网、仅网线、未知或切网时均临时阻断。虚拟接口不单独授权。禁用条目不参与匹配。","Both modes block while offline, Ethernet-only, unknown or changing. Virtual links do not grant access. Disabled entries are ignored.")));
  }
  UIElement NetworkButtons(){
   return Row(Btn(T("＋ 手动添加","＋ Add Wi-Fi"),()=>EditNetwork(null,null),true),Btn(T("添加当前 Wi-Fi","Add connected"),()=>{
    if(!Editable())return;
    if(sample.Error!=0||sample.Names.Length==0){Info(T("未能读取 Wi-Fi。请检查连接与位置权限。","No readable Wi-Fi. Check connection and location access."));return;}
    var missing=sample.Names.Distinct().Where(n=>!cfg.Wifi.Any(i=>i.Value==n)).ToArray();
    if(missing.Length==0)Info(T("当前 Wi-Fi 已在名单中。","Connected Wi-Fi already listed."));
    foreach(string n in missing)EditNetwork(null,n);
   }));
  }
  void Networks(){
   Modes();Section(T("网络名单","Wi-Fi list"));Add(Line(NetworkButtons(),Row(Btn(T("导入","Import"),()=>Import(true)),Btn(T("导出","Export"),()=>Export(true)))));
   Add(Gap(12));SearchList(cfg.Wifi,false);
  }
  void EditNetwork(Item old,string name){
   if(!Editable())return;
   string val=name??Input(T("Wi-Fi 名称 · 区分大小写","Wi-Fi name · case sensitive"),old==null?"":old.Value);
   if(val==null)return;
   if(!Options.ValidSSID(val)||cfg.Wifi.Any(n=>n!=old&&n.Value==val)||old==null&&cfg.Wifi.Count>=256){
    Info(T("名称重复、无效或超出限制。最多 32 个 UTF-8 字节，256 条规则。","Duplicate or invalid name. Limit: 32 UTF-8 bytes and 256 entries."));return;}
   if(old==null)cfg.Wifi.Add(new Item(val));else old.Value=val;Save();Render();
  }
  void Choose(Item edit,Item parent){
   if(!Editable())return;
   var dlg=new OpenFileDialog{Filter="Windows EXE|*.exe",CheckFileExists=true};
   if(dlg.ShowDialog(this)!=true)return;
   string file=dlg.FileName;
   if(!Options.DiskFile(file)||cfg.Apps.Any(a=>a!=edit&&a.Value.Equals(file,StringComparison.OrdinalIgnoreCase))||edit==null&&cfg.Apps.Count>=32){
    Info(T("请选择不同的本地程序，不能是系统目录或重定向路径。最多 32 个应用。","Choose a distinct local program outside Windows and redirected folders. Limit 32."));return;}
   string digest=Files.Digest(file);
   if(edit==null)cfg.Apps.Add(new Item(file){Digest=digest,Parent=parent==null?null:parent.Value});
   else{
    foreach(Item childApp in cfg.Apps.Where(a=>a.Parent==edit.Value))childApp.Parent=file;
    edit.Value=file;edit.Digest=digest;
   }
   Save();Render();
  }
  void Apps(){
   Add(Line(Caption(T("选择主程序。使用“关联核心”明确添加后台 EXE。升级后请重新选择文件。","Select an EXE. Link each background core explicitly. Reselect after updates.")),Btn(T("＋ 添加应用","＋ Add app"),()=>Choose(null,null),true)));
   Add(Gap(17));SearchList(cfg.Apps,true);
  }
  void SearchList(List<Item> items,bool apps){
   var field=Field(search);Add(Line(field,Btn(T("搜索","Search"),()=>{search=field.Text;Render();})));Add(Gap(13));
   badges.Clear();var visible=items.Where(x=>x.Value.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0).ToList();
   if(visible.Count==0)Add(Box(Caption(T("没有匹配的项目。","No matching items.")),Surface,22));
   foreach(Item it in visible){
    var actions=Row(Btn(it.On?T("已启用","On"):T("已停用","Off"),()=>{if(Editable()){it.On=!it.On;Save();Render();}},it.On),
     Btn(T("编辑","Edit"),()=>{if(apps)Choose(it,null);else EditNetwork(it,null);}),
     Btn(T("删除","Delete"),()=>{if(Editable()&&Yes(T("移除此项和关联项？","Remove this item and its links?"))){items.RemoveAll(v=>v==it||apps&&v.Parent==it.Value);Save();Render();}}));
    var text=Col(L(apps?Path.GetFileName(it.Value):it.Value,15,TextInk,true));
    if(apps){
     text.Children.Add(Caption(it.Value));
     var badge=Caption(demo?T("未运行","Not running"):T("待检查","Pending"));
     if(!cfg.Targets().Contains(it))badge.Text=T("不参与保护","Excluded");
     badges[it.Value]=badge;text.Children.Add(badge);
     if(!demo&&cfg.Targets().Contains(it))text.Children.Add(Caption(Word(state)));
     if(it.Parent==null)actions.Children.Insert(0,Btn(T("关联核心","Link core"),()=>Choose(null,it)));
     else text.Children.Add(Caption("↳ "+Path.GetFileName(it.Parent)));
    }
    var d=new DockPanel();
    UIElement image=Glyph(apps?"\uECAA":"\uE701",Primary);
    if(apps&&!demo&&Options.DiskFile(it.Value))try{
     using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(it.Value))
      image=new Image{Source=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions()),Height=24,Width=24,Margin=new Thickness(0,0,9,0)};
    }catch{}
    d.Children.Add(image);d.Children.Add(text);
    Add(Box(Line(d,actions),Surface,15));
   }
  }
  void History(){
   string log=Path.Combine(Files.Home,"events.log");var f=Field(search);
   Add(Line(f,Row(Btn(T("筛选","Filter"),()=>{search=f.Text;Render();}),Btn(T("清空","Clear"),()=>{
    if(Yes(T("确认清空本机记录？","Clear local history?"))){if(File.Exists(log))File.Delete(log);recent="";Render();}
   }))));Add(Gap(14));
   var events=!demo&&File.Exists(log)?File.ReadAllLines(log).Reverse().Where(x=>x.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0).ToArray():new string[0];
   if(events.Length==0)Add(Box(Caption(T("没有匹配的事件","No matching events")),Surface,18));
   foreach(string line in events)Add(Box(Caption(line),Surface,11));
  }
  void Import(bool wifi){
   if(!Editable(!wifi))return;
   var d=new OpenFileDialog{Filter="Guard JSON|*.json"};if(d.ShowDialog(this)!=true)return;
   Restore(d.FileName,wifi);
  }
  void Restore(string file,bool wifi){
   if(!Editable(!wifi))return;
   if(wifi&&broken)throw new InvalidDataException(T("请先恢复完整配置。","Restore a full profile first."));
   byte[] bytes=File.ReadAllBytes(file);Options read=wifi?Files.ImportNetworks(bytes):Files.Decode(bytes);
   if(!Yes(T("替换当前配置？请核对来源并重新确认保护。","Replace settings? Review the source before enabling protection.")))return;
   if(wifi){cfg.ReplaceNetworks(read);}
   else{cfg=read;cfg.Resume=false;cfg.CloseMode=0;broken=false;}
   if(wifi)Save();
   else Files.Save(Files.Config,cfg,String.Equals(file,Files.Config+".bak",StringComparison.OrdinalIgnoreCase));
   TrayMenu();Render();
  }
  void Export(bool wifi){
   var d=new SaveFileDialog{Filter="Guard JSON|*.json",FileName=wifi?"wifi-rules.json":"guard-backup.json"};
   if(d.ShowDialog(this)==true){
    if(d.FileName.StartsWith(Files.Home+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a separate file");
    File.WriteAllBytes(d.FileName,Files.Encode(wifi?new Options{Wifi=cfg.Wifi,Strict=cfg.Strict}:cfg));
   }
  }
  void Option(string title,string value,Action action){
   Add(Box(Line(L(title,14,TextInk,true),Btn(value,()=>{if(Editable()){action();Save();TrayMenu();Render();}})),Surface,11));
  }
  string On(bool flag){return flag?T("开启","On"):T("关闭","Off");}
  void Settings(){
   Add(Caption(T("点击右侧切换。保护运行期间请先停用再编辑。","Click values to cycle. Pause before editing.")));Add(Gap(4));
   Section(T("保护与启动","Protection and startup"));
   Add(Box(Line(Caption(Mode()),Btn(T("更改规则","Change rules"),()=>Navigate(1))),Surface,12));
   Option(T("受限时处理方式","Restricted apps"),CloseText(),()=>cfg.CloseMode=(cfg.CloseMode+1)%3);
   bool auto=!demo&&Program.Startup(null);
   Option(T("登录时启动界面","Start at sign-in"),On(auto),()=>Program.Startup(!auto));
   Option(T("关闭窗口时收回托盘","Close to tray"),On(cfg.Tray),()=>cfg.Tray=!cfg.Tray);
   Option(T("语言","Language"),cfg.English?"English":"简体中文",()=>cfg.English=!cfg.English);
   Option(T("主题","Theme"),new[]{T("跟随系统","System"),T("浅色","Light"),T("深色","Dark")}[cfg.Theme],()=>cfg.Theme=(cfg.Theme+1)%3);
   Option(T("消息通知","Notifications"),On(cfg.Alerts),()=>cfg.Alerts=!cfg.Alerts);
   Option(T("重复提醒间隔","Reminder interval"),cfg.Interval+" s",()=>cfg.Interval=cfg.Interval==15?45:cfg.Interval==45?120:15);
   Option(T("日志保存天数（最多 500 条）","Retention in days (500 entries max)"),cfg.Days.ToString(),()=>cfg.Days=cfg.Days==7?14:cfg.Days==14?30:7);
   Section(T("本地数据与恢复","Data and recovery"));
   Add(Row(Btn(T("备份","Back up"),()=>Export(false)),Btn(T("导入","Import"),()=>Import(false)),
    Btn(T("上次备份","Previous"),()=>Restore(Files.Config+".bak",false)),Btn(T("紧急停用","Recovery"),Recover),
    Btn(T("重置","Reset"),()=>{if(Editable(true)&&Yes(T("重置配置？","Reset settings?"))){Program.Startup(false);cfg=new Options();broken=false;Save();wizard=1;TrayMenu();Render();}})));
   Add(Gap(12));Add(Caption(T("恢复备份时自动重置为仅限制通信。紧急停用会解除本账户的阻断。","Imports reset to network-only. Emergency deactivation removes this account's blocks.")));
  }
  void About(){
   Add(Box(Col(Row(Logo(64),Gap(20),Col(L("Verge Wi-Fi Guard",23,TextInk,true),Caption("2.0.0-beta.2    ·    MIT    ·    Windows x64"))),Gap(24),
    Caption(T("本机处理，不上传配置。仅在你主动打开项目或发行页时启动浏览器。此构建未签名。","Local processing only. Links open in your browser on demand. This build is unsigned.")),Gap(18),
    Row(Btn("GitHub",()=>Process.Start(Program.Site)),Btn(T("查看发行与更新","Check releases"),()=>Process.Start(Program.Site+"/releases")),Btn("LICENSE",()=>Process.Start(Program.Site+"/blob/main/LICENSE")))),Surface,25));
  }
 }
}
