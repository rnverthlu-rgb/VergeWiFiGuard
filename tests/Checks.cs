using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
namespace Verge {
 sealed class MemoryFilter:IFilter {
  public bool Blocked,Exists,FailWrite,FailVerify;
  public void Write(bool b){if(FailWrite)throw new IOException();Exists=true;Blocked=b;}
  public bool Read(bool b){return Exists&&!FailVerify&&Blocked==b;}
 }
 public class Checks {
  static int n,bad;
  static void Test(string id,Func<bool> body){
   n++;
   try{if(!body())throw new Exception("assertion");Console.WriteLine("PASS "+id);}
   catch(Exception e){bad++;Console.WriteLine("FAIL "+id+" "+e);}
  }
  static bool Throws(Action f){try{f();return false;}catch{return true;}}
  static Options Rules(bool strict=false){
   var c=new Options{Completed=true,Strict=strict};
   c.Wifi.Add(new Item("Orchid Lab"));c.Apps.Add(new Item(@"D:\Demo\Aster.exe"){Digest=new string('A',64)});return c;
  }
  static bool CheckGate(Options c,params long[] times){
   var gate=new Stability();bool result=false;foreach(long t in times)result=gate.CanOpen(c,new Sample(0,"Lily"),t);return result;
  }
  [STAThread] public static int Main(){
   var lab=new Sample(0,"Orchid Lab");var other=new Sample(0,"Lily");
   Test("01 fresh profile",()=>new Options().Match(lab)==Verdict.Off);
   Test("02 add",()=>Rules().Valid());
   Test("03 edit",()=>{var v=Rules();v.Wifi[0].Value="Lily";return v.Match(other)==Verdict.Deny;});
   Test("04 delete",()=>{var v=Rules();v.Wifi.Clear();return !v.Ready();});
   Test("05 duplicate",()=>{var v=Rules();v.Wifi.Add(new Item("Orchid Lab"));return !v.Valid();});
   Test("06 UTF-8",()=>Options.ValidSSID("示例空间")&&!Options.ValidSSID(new string('月',11)));
   Test("07 symbols",()=>Options.ValidSSID(" #% &+<a>  ")&&!Options.ValidSSID("\0"));
   Test("08 blocklist",()=>Rules().Match(lab)==Verdict.Deny&&Rules().Match(other)==Verdict.Pass);
   Test("09 strict",()=>Rules(true).Match(lab)==Verdict.Pass&&Rules(true).Match(other)==Verdict.Deny);
   Test("10 multiple",()=>{var v=Rules();v.Wifi.Add(new Item("Lily"));return v.Match(other)==Verdict.Deny;});
   Test("11 adapters",()=>Rules(true).Match(new Sample(0,"Orchid Lab","Lily"))==Verdict.Deny);
   Test("12 offline",()=>Rules(true).Match(new Sample(0))==Verdict.Unclear);
   Test("13 unknown",()=>Rules(true).Match(new Sample(-2,"Orchid Lab"))==Verdict.Unclear);
   Test("14 transitions",()=>{var g=new Stability();for(int i=0;i<200;i++)if(g.CanOpen(Rules(),i%2==0?lab:other,i*500))return false;return true;});
   Test("15 access denied",()=>Rules().Match(new Sample(5))==Verdict.Unclear);
   Test("16 stable startup",()=>!CheckGate(Rules(),0,1000)&&CheckGate(Rules(),0,1000,3000));
   Test("17 existing app",()=>Applications.ActionFor(1,true,-1)==1&&Applications.ActionFor(0,true,-1)==0);
   Test("18 re-launch",()=>Applications.ActionFor(2,true,7000)==2&&Applications.ActionFor(2,true,-1)==1);
   Test("19 linked core",()=>{var c=Rules();c.Apps.Add(new Item(@"D:\Demo\Core.exe"){Parent=c.Apps[0].Value,Digest=new string('B',64)});bool linked=c.Valid()&&c.Targets().Count()==2;c.Apps[0].On=false;return linked&&!c.Targets().Any();});
   Test("20 multiple apps",()=>{var c=Rules();c.Apps.Add(new Item("mock"));return c.Targets().Count()==2;});
   Test("21 namesake",()=>!Applications.Identity(@"D:\Fake\A.exe",@"D:\Real\A.exe",false,true));
   Test("22 path change",()=>!Options.LocalExe(@"\\server\demo\tool.exe")&&!Applications.Identity("x","y",false,true));
   Test("23 create memory rule",()=>{var m=new MemoryFilter();return !Enforcement.Change(m,false,null)&&m.Exists&&m.Blocked;});
   Test("24 enable and disable",()=>{var m=new MemoryFilter();Enforcement.Change(m,false,null);return Enforcement.Change(m,true,()=>true)&&!m.Blocked;});
   Test("25 write error",()=>Throws(()=>Enforcement.Change(new MemoryFilter{FailWrite=true},true,()=>true)));
   Test("26 owned only",()=>Enforcement.Own("a","b","C","a","b","c")&&!Enforcement.Own("a","b","C","a","x","c"));
   Test("27 UI crash signal",()=>{var m=new MemoryFilter();return !Enforcement.Change(m,true,()=>false)&&m.Blocked;});
   Test("28 readback error",()=>{var m=new MemoryFilter{FailVerify=true};return Throws(()=>Enforcement.Change(m,true,()=>true))&&m.Blocked;});
   Test("29 resume",()=>!CheckGate(Rules(),0,3000,99000));
   Test("30 cold start",()=>!CheckGate(Rules(true),0));
   Test("31 bad configuration",()=>Throws(()=>Files.Decode(Encoding.UTF8.GetBytes("{"))));
   Test("32 backup",()=>{string p=Path.Combine("dist","profile-test.json");Files.Save(p,Rules());Files.Save(p,Rules(true));return Files.Decode(File.ReadAllBytes(p)).Strict&&!Files.Decode(File.ReadAllBytes(p+".bak")).Strict;});
   Test("33 second instance mutex",()=>{string id="VWG-"+Guid.NewGuid().ToString("N");bool first,second;using(var a=new System.Threading.Mutex(true,id,out first))using(var b=new System.Threading.Mutex(true,id,out second))return first&&!second;});
   Test("34 admin and identity",()=>!Broker.Authorized(false,"a","a")&&!Broker.Authorized(true,"b","c"));
   Test("35 policy error mapping",()=>Broker.LaunchError(1260).StartsWith("Blocked")&&Broker.LaunchError(577).StartsWith("Blocked"));
   Test("legacy allowlist import",()=>{
    var list=Files.ImportNetworks(Encoding.UTF8.GetBytes("{\"mode\":\"allow\",\"networks\":[\"Orchid Lab\"]}"));
    if(list.Ready()||list.Match(other)!=Verdict.Off)return false;
    var current=Rules(false);
    current.ReplaceNetworks(list);
    return current.Targets().Count()==1&&current.Match(other)==Verdict.Deny&&current.Match(lab)==Verdict.Pass;
   });
   Test("missing configuration schema",()=>Throws(()=>Files.Decode(Encoding.UTF8.GetBytes("{}"))));
   Test("case sensitive",()=>Rules().Match(new Sample(0,"orchid lab"))==Verdict.Pass);
   Test("invalid paths",()=>!Options.LocalExe(@"D:\Data\..\tool.exe")&&!Options.LocalExe(@"D:\Tests\tool.exe:stream.exe"));
   Test("disabled list",()=>{var c=Rules(true);c.Wifi.First().On=false;return !c.Ready();});
   Test("critical app",()=>!Applications.Identity("x","x",true,true));
   Test("other session",()=>!Applications.Identity("x","x",false,false));
   Test("unknown never kills",()=>Applications.ActionFor(2,false,18000)==0);
   Test("stale permit",()=>{var m=new MemoryFilter();int i=0;return !Enforcement.Change(m,true,()=>++i==1)&&m.Blocked;});
   Test("complete ledger",()=>Enforcement.ExactTargets(new[]{"A","B"},new[]{"b","a"}));
   Test("partial ledger",()=>!Enforcement.ExactTargets(new[]{"A","B"},new[]{"A"}));
   Test("duplicate ledger",()=>!Enforcement.ExactTargets(new[]{"A","B"},new[]{"a","A"}));
   Test("foreign path",()=>!Enforcement.ExactTargets(new[]{"A"},new[]{"X"}));
   Test("empty ledger",()=>!Enforcement.ExactTargets(new string[0],new string[0]));
   Test("failed connection transition",()=>Radio.EndsTransition(11)&&!Radio.EndsTransition(9)&&!Radio.EndsTransition(20)&&Radio.EndsTransition(21));
   Test("resume needs fresh samples",()=>{var gate=new Stability();gate.CanOpen(Rules(),other,0);gate.Reset();return !gate.CanOpen(Rules(),other,3500);});
   Test("diagnostic privacy",()=>!Program.Diagnostic(new IOException("Sample profile name")).Contains("Sample"));
   Test("restore keeps usable backup",()=>{
    string p=Path.Combine("dist","backup-test.json");
    Files.Save(p,Rules(true));Files.Save(p,Rules(false));File.WriteAllText(p,"{");
    Files.Save(p,Files.Decode(File.ReadAllBytes(p+".bak")),true);
    return Files.Decode(File.ReadAllBytes(p)).Strict&&Files.Decode(File.ReadAllBytes(p+".bak")).Strict;
   });
   Test("39 WPF light and dark rendering",()=>{Render.Capture();return Directory.GetFiles("dist/screens","*.png").Length>=3;});
   Console.WriteLine("{0} executed, {1} passed, {2} failed",n,n-bad,bad);
   return bad==0?0:1;
  }
 }
}
