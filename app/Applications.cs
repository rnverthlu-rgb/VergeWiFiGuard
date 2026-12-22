using System;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Text;
namespace Verge {
 public class Applications {
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern bool QueryFullProcessImageName(IntPtr h,int flags,StringBuilder name,ref int size);
  [DllImport("kernel32.dll")] static extern bool IsProcessCritical(IntPtr h,out bool critical);
  readonly Dictionary<string,long> requests=new Dictionary<string,long>();
  readonly Stopwatch clock=Stopwatch.StartNew();
  public static bool Identity(string actual,string expected,bool critical,bool sameSession){
   return !critical&&sameSession&&String.Equals(actual,expected,StringComparison.OrdinalIgnoreCase);
  }
  static bool IsTarget(Process p,Item app){
   int n=32768;var buf=new StringBuilder(n);bool critical;
   using(var me=Process.GetCurrentProcess())
    return p.Id!=me.Id&&p.SessionId!=0&&QueryFullProcessImageName(p.Handle,0,buf,ref n)&&
     IsProcessCritical(p.Handle,out critical)&&Identity(buf.ToString(),app.Value,critical,p.SessionId==me.SessionId)&&!p.HasExited;
  }
  public void Cancel(){requests.Clear();}
  public static int ActionFor(int level,bool known,long elapsed){
   if(level==0||!known)return 0;
   if(elapsed<0)return 1;
   return level==2&&elapsed>=5500?2:0;
  }
  public string Inspect(Item app,int mode,Func<bool> stillRestricted,Action<string> record){
   if(!Options.DiskFile(app.Value))return "missing";
   bool found=false,uncertain=false;
   var live=new HashSet<string>();
   foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(app.Value)))using(p){
    try{
     if(!IsTarget(p,app))continue;
     found=true;
     if(mode==0)continue;
     string key=app.Value+"|"+p.Id+"|"+p.StartTime.ToUniversalTime().Ticks;live.Add(key);
     long since;long time=clock.ElapsedMilliseconds;
     int what=ActionFor(mode,true,requests.TryGetValue(key,out since)?time-since:-1);
     if(what==0)continue;
     if(Files.Digest(app.Value)!=app.Digest){record("changed");return "changed";}
     if(!IsTarget(p,app)||!stillRestricted()){Cancel();return "uncertain";}
     if(what==1){
      requests[key]=time;
      record(p.CloseMainWindow()?"requested":"nowindow");
     }else{
      p.Kill();record(p.WaitForExit(450)?"exited":"unconfirmed");
      requests.Remove(key);
     }
    }catch{uncertain=true;if(mode>0)record("unconfirmed");}
   }
   foreach(var k in requests.Keys.Where(x=>x.StartsWith(app.Value+"|",StringComparison.Ordinal)&&!live.Contains(x)).ToList()){
    if(!uncertain)record("gone");requests.Remove(k);
   }
   return uncertain?"uncertain":found?"running":"idle";
  }
 }
}
