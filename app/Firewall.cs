using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Threading;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Windows;
using System.Reflection;

namespace Verge {
 public interface IFilter {
  void Write(bool block);
  bool Read(bool block);
 }
 public static class Enforcement {
  public static bool Change(IFilter backend,bool allow,Func<bool> current) {
   try{
    bool grant=allow&&current();
    backend.Write(!grant);
    if(!backend.Read(!grant))throw new InvalidOperationException("Rule verification");
    if(grant&&!current()){
     backend.Write(true);
     if(!backend.Read(true))throw new InvalidOperationException("Revocation");
     return false;
    }
    return grant;
   }catch{try{backend.Write(true);}catch{}throw;}
  }
  public static bool ExactTargets(string[] planned,string[] actual){
   var cmp=StringComparer.OrdinalIgnoreCase;
   return planned!=null&&planned.Length>0&&planned.Length==actual.Length&&
    planned.Distinct(cmp).Count()==planned.Length&&planned.OrderBy(x=>x,cmp).SequenceEqual(actual.OrderBy(x=>x,cmp),cmp);
  }
  public static bool Own(string id,string tag,string path,string name,string description,string app){
   return id==name&&tag==description&&String.Equals(path,app,StringComparison.OrdinalIgnoreCase);
  }
 }
 // The admin component has no process control and never executes a target.
 // Only the small ownership ledger and the last verified state live in HKLM.
 public sealed class WindowsFilter:IFilter {
  readonly RegistryKey ledger;
  readonly dynamic policy;
  public const string Prefix="Verge Wi-Fi Guard 2 / ";
  string[] expected;
  public WindowsFilter(RegistryKey key,Options cfg=null){
   if(cfg!=null)expected=cfg.Targets().Select(a=>a.Value).ToArray();
   ledger=key;policy=Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
  }
  public void CheckEnvironment(){
   if(!policy.FirewallEnabled[1]||!policy.FirewallEnabled[2]||!policy.FirewallEnabled[4]||
      (int)policy.LocalPolicyModifyState!=0)throw new InvalidOperationException("Firewall profile or managed policy");
  }
  string[] Keys(){return ledger.GetValueNames().Where(x=>x.StartsWith("Rule-",StringComparison.Ordinal)).ToArray();}
  string Name(string key){return Prefix+key.Substring(5);}
  string PathOf(string key){return (string)ledger.GetValue(key);}
  dynamic Find(string key){
   dynamic r;
   try{r=policy.Rules.Item(Name(key));}catch(COMException ex){if((uint)ex.HResult==0x80070002)return null;throw;}
   catch(FileNotFoundException){return null;}
   if(r==null)return null;
   if(!Enforcement.Own(Name(key),key,PathOf(key),(string)r.Name,(string)r.Description,(string)r.ApplicationName)
    ||(int)r.Direction!=2||(int)r.Action!=0||(int)r.Protocol!=256||(int)r.Profiles!=2147483647
    ||(string)r.LocalAddresses!="*"||(string)r.RemoteAddresses!="*"||(string)r.InterfaceTypes!="All"
    ||!String.IsNullOrEmpty((string)r.ServiceName)||r.Interfaces!=null)
    throw new InvalidOperationException("Foreign or modified rule");
   return r;
  }
  public void Plan(Options c){
   if(Keys().Length!=0)throw new InvalidOperationException("Recover the previous session first");
   expected=c.Targets().Select(a=>a.Value).ToArray();
   foreach(Item t in c.Targets()){
    if(!Options.DiskFile(t.Value)||Files.Digest(t.Value)!=t.Digest)throw new InvalidDataException("Target changed");
    string key="Rule-"+Guid.NewGuid().ToString("N");
    ledger.SetValue(key,t.Value);
   }
   ledger.Flush();
  }
  public void Write(bool block){
   string[] keys=Keys();
   if(keys.Length==0||(!block&&!Complete(keys)))throw new InvalidOperationException("Incomplete policy");
   Exception failure=null;
   foreach(var k in keys)try{
    dynamic r=Find(k);
    if(r==null){
     r=Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule"));
     r.Name=Name(k);r.Description=k;r.ApplicationName=PathOf(k);
     r.Protocol=256;r.Direction=2;r.Action=0;r.Profiles=2147483647;
     r.InterfaceTypes="All";r.Enabled=true;policy.Rules.Add(r);
     if(!block)throw new InvalidOperationException("Rule rebuilt, waiting for confirmation");
    }else if((bool)r.Enabled!=block)r.Enabled=block;
   }catch(Exception ex){failure=ex;}
   if(failure!=null)throw failure;
  }
  bool Complete(string[] keys){return Enforcement.ExactTargets(expected,keys.Select(PathOf).ToArray());}
  public bool Read(bool block){
   CheckEnvironment();var keys=Keys();if(!Complete(keys))return false;
   foreach(string key in keys){dynamic r=Find(key);if(r==null||(bool)r.Enabled!=block)return false;}
   return true;
  }
  public void Clear(){
   var all=Keys();foreach(var k in all)Find(k);
   foreach(var k in all){
    if(Find(k)!=null)policy.Rules.Remove(Name(k));
    if(Find(k)!=null)throw new InvalidOperationException("Incomplete removal");
    ledger.DeleteValue(k,false);
   }
   ledger.DeleteValue("Report",false);
  }
 }
 public static class Broker {
  public static string Sid {get{return WindowsIdentity.GetCurrent().User.Value;}}
  public static string Key {get{return @"SOFTWARE\Verge Wi-Fi Guard\2\"+Sid;}}
  public static string StopName(string token){return "Local\\VWG.Cancel."+token;}
  public static bool Leftovers(){
   using(var k=Registry.LocalMachine.OpenSubKey(Key))return k!=null&&k.GetValueNames().Any(x=>x.StartsWith("Rule-"));
  }
  public static string Report(string token){
   using(var k=Registry.LocalMachine.OpenSubKey(Key)){
    var fields=(k==null?"":(string)k.GetValue("Report","")).Split('|');long ticks;
    if(fields.Length!=3||fields[0]!=token||!Int64.TryParse(fields[1],out ticks)||ticks>DateTime.UtcNow.Ticks||
       DateTime.UtcNow.Ticks-ticks>TimeSpan.FromSeconds(10).Ticks)return "stale";
    return fields[2];
   }
  }
  public static string LaunchError(int code){return code==1223?"Cancelled / 已取消":code==1260||code==4551||code==577?"Blocked by policy. Keep security enabled. / 系统策略已阻止，请保持安全设置。":"Cannot start / 无法启动"; }
  public static Process Launch(string args){
   try{return Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,args+" "+Sid){UseShellExecute=true,Verb="runas"});}
   catch(System.ComponentModel.Win32Exception e){throw new InvalidOperationException(LaunchError(e.NativeErrorCode)+" ("+e.NativeErrorCode+")");}
  }
  public static bool Authorized(bool admin,string subject,string requester){return admin&&subject==requester;}
  static bool Ask(string s){return MessageBox.Show(s,"Verge Wi-Fi Guard",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;}
  public static int Enter(string[] args){
   try{
    if(!Authorized(new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator),Sid,args.Last()))
     throw new UnauthorizedAccessException("Use the same administrator account.");
    using(var single=new Mutex(false,@"Global\VWG.Policy."+Sid)){
     try{if(!single.WaitOne(0))throw new InvalidOperationException("Pause the active session first.");}catch(AbandonedMutexException){}
     try{
      if(args[0]=="--recover"){
       if(!Ask("Remove only this account’s verified Guard blocks, including strict mode? Apps may reconnect immediately.\n仅清除此账户的已核实规则，包括严格模式。程序可能立即联网，确认停用？"))return 2;
       using(var existing=Registry.LocalMachine.OpenSubKey(Key,true)){
        if(existing!=null)new WindowsFilter(existing).Clear();
       }
       Registry.LocalMachine.DeleteSubKey(Key,false);return 0;
      }
      if(args.Length!=5||args[0]!="--protect"||Leftovers())throw new InvalidOperationException("Check Recovery / 请检查残留规则");
      string token=Guid.ParseExact(args[1],"N").ToString("N");
      byte[] raw=File.ReadAllBytes(Files.Config);
      if(Files.Hash(new MemoryStream(raw))!=args[2])throw new InvalidDataException("Profile changed");
      Options cfg=Files.Decode(raw);if(!cfg.Ready())throw new InvalidDataException("Incomplete profile");
      using(var parent=Process.GetProcessById(Int32.Parse(args[3])))
      using(var stop=EventWaitHandle.OpenExisting(StopName(token))){
       string summary=String.Join("\n",cfg.Targets().Select(a=>a.Value));
       if(!Ask((cfg.English?"Apply outbound blocks for these programs on this PC? Unknown Wi-Fi will also block.":"为以下程序启用本机出站限制？无法确认 Wi-Fi 时也会阻断。")+"\n\n"+summary))return 2;
       if(parent.HasExited||stop.WaitOne(0))return 2;
       int code;
       using(var ledger=Registry.LocalMachine.CreateSubKey(Key)){
        var fw=new WindowsFilter(ledger);fw.CheckEnvironment();
        code=Monitor(cfg,fw,ledger,token,parent,stop,args[2]);
       }
       if(code==0)Registry.LocalMachine.DeleteSubKey(Key,false);
       return code;
      }
     }finally{single.ReleaseMutex();}
    }
   }catch(Exception ex){MessageBox.Show("Protection / recovery failed · 保护或恢复失败\n"+ex.Message+"\nCheck Recovery / 请检查恢复工具","Verge Wi-Fi Guard");return 1;}
  }
  static int Monitor(Options cfg,WindowsFilter fw,RegistryKey ledger,string id,Process parent,EventWaitHandle stop,string hash){
   var stable=new Stability();var clock=Stopwatch.StartNew();int revision=0,lastRevision=0;
   var fingerprints=cfg.Targets().ToDictionary(a=>a.Value,a=>File.GetLastWriteTimeUtc(a.Value));
   using(var changed=new AutoResetEvent(false)){
    try{
     using(var radio=new Radio(delegate{Interlocked.Increment(ref revision);try{changed.Set();}catch(ObjectDisposedException){}})){
      if(!radio.Listening)throw new InvalidOperationException("Wi-Fi events unavailable. No rules applied. / 无法监听无线网络变化，未启用规则。");
      if(parent.HasExited||stop.WaitOne(0))return 2;
      try{fw.Plan(cfg);fw.Write(true);if(!fw.Read(true))throw new InvalidOperationException("Verify failed");}
      catch{fw.Clear();throw;}
      var handles=new WaitHandle[]{stop,changed};
      for(;;){
       if(stop.WaitOne(0)){fw.Clear();return 0;}
       if(parent.HasExited){fw.Write(true);return 3;}
       int version=Volatile.Read(ref revision);
       string result="error";
       try{
        if(version!=lastRevision){stable.Reset();lastRevision=version;}
        if(!radio.Listening||Files.Digest(Files.Config)!=hash||cfg.Targets().Any(a=>!Options.DiskFile(a.Value)||
          File.GetLastWriteTimeUtc(a.Value)!=fingerprints[a.Value]))throw new InvalidOperationException("Profile, target or event stream unavailable");
        var sample=radio.Read();
        bool allowed=stable.CanOpen(cfg,sample,clock.ElapsedMilliseconds);
        bool granted=Enforcement.Change(fw,allowed,delegate{
         var fresh=radio.Read();
         return !stop.WaitOne(0)&&version==Volatile.Read(ref revision)&&cfg.Match(fresh)==Verdict.Pass&&sample.Key==fresh.Key&&!parent.HasExited;
        });
        if(version!=Volatile.Read(ref revision)){
         stable.Reset();fw.Write(true);
         if(!fw.Read(true))throw new InvalidOperationException("Transition verification failed");
         result="pending";
        }else result=granted?"open":sample.Error!=0?"unknown":cfg.Match(sample)==Verdict.Deny?"restricted":cfg.Match(sample)==Verdict.Unclear?"unknown":"checking";
       }catch{stable.Reset();try{fw.Write(true);}catch{}}
       ledger.SetValue("Report",id+"|"+DateTime.UtcNow.Ticks+"|"+result);
       int sig=WaitHandle.WaitAny(handles,result=="checking"?1000:3000);
       if(sig==1){
        stable.Reset();
        ledger.SetValue("Report",id+"|"+DateTime.UtcNow.Ticks+"|pending");
        try{fw.Write(true);}catch{ledger.SetValue("Report",id+"|"+DateTime.UtcNow.Ticks+"|error");}
       }
      }
     }
    }finally{if(Leftovers())try{fw.Write(true);}catch{}}
   }
  }
 }
}
