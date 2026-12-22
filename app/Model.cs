using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Globalization;

namespace Verge {
 public sealed class Item {
  public string Value {get;set;}
  public bool On {get;set;}
  public string Digest {get;set;}
  public string Parent {get;set;}
  public Item(){On=true;}
  public Item(string name):this(){Value=name;}
 }
 public class Options {
  public int Schema {get;set;}
  public bool Strict {get;set;}
  public List<Item> Wifi {get;set;}
  public List<Item> Apps {get;set;}
  public int CloseMode {get;set;}
  public int Theme {get;set;}
  public bool English {get;set;}
  public bool Tray {get;set;}
  public bool Alerts {get;set;}
  public int Interval {get;set;}
  public int Days {get;set;}
  public bool Resume {get;set;}
  public bool Completed {get;set;}
  public Options(){
   Schema=2;Wifi=new List<Item>();Apps=new List<Item>();Tray=Alerts=true;
   English=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh";
   Days=14;Interval=45;
  }
  public IEnumerable<Item> Targets(){return Apps.Where(x=>x.On && (String.IsNullOrEmpty(x.Parent)||Apps.Any(y=>y.On&&y.Value==x.Parent)));}
  public bool Ready(){return Completed&&Targets().Any()&&Wifi.Any(n=>n.On);}
  public void ReplaceNetworks(Options list){
   if(list==null||!list.Valid())throw new InvalidDataException();
   Wifi=list.Wifi;Strict=list.Strict;
  }
  public bool Valid(){
   return Schema==2&&Wifi!=null&&Apps!=null&&Wifi.Count<=256&&Apps.Count<=32&&
    Wifi.All(w=>w!=null&&ValidSSID(w.Value))&&Wifi.Select(w=>w.Value).Distinct(StringComparer.Ordinal).Count()==Wifi.Count&&
    Apps.All(a=>a!=null&&LocalExe(a.Value)&&a.Digest!=null&&a.Digest.Length==64&&a.Digest.All(Uri.IsHexDigit)&&
     (String.IsNullOrEmpty(a.Parent)||Apps.Any(y=>y!=null&&String.IsNullOrEmpty(y.Parent)&&y.Value==a.Parent)))&&
    Apps.Select(a=>a.Value).Distinct(StringComparer.OrdinalIgnoreCase).Count()==Apps.Count&&
    Theme>=0&&Theme<=2&&CloseMode>=0&&CloseMode<=2&&Days>=1&&Days<=90&&Interval>=5&&Interval<=3600;
  }
  public static bool ValidSSID(string s){
   return !String.IsNullOrWhiteSpace(s)&&new UTF8Encoding(false,true).GetByteCount(s)<=32&&!s.Any(Char.IsControl);
  }
  public static bool LocalExe(string p){
   return !String.IsNullOrWhiteSpace(p)&&p.Length>=7&&p.Length<260&&Char.IsLetter(p[0])&&p.Substring(1,2)==":\\"&&p.IndexOf(':',2)<0&&
    p.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&p.IndexOfAny(Path.GetInvalidPathChars())<0&&p.IndexOfAny(new[]{'*','?','%'})<0&&
    Path.GetFullPath(p)==p&&!p.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase)&&
    !String.Equals(p,System.Reflection.Assembly.GetExecutingAssembly().Location,StringComparison.OrdinalIgnoreCase);
  }
  public static bool DiskFile(string p){
   if(!LocalExe(p)||new DriveInfo(p.Substring(0,3)).DriveType!=DriveType.Fixed||!File.Exists(p))return false;
   for(string t=p;t!=null;t=Path.GetDirectoryName(t)){
    if((File.GetAttributes(t)&FileAttributes.ReparsePoint)!=0)return false;
   }
   return true;
  }
  public Verdict Match(Sample s){
   if(!Ready())return Verdict.Off;
   foreach(string id in s.Names)if(!String.IsNullOrEmpty(id)&&Wifi.Any(x=>x.On&&x.Value==id)!=Strict)return Verdict.Deny;
   if(s.Error!=0||s.Names.Length==0||s.Names.Any(String.IsNullOrEmpty))return Verdict.Unclear;
   return Verdict.Pass;
  }
 }
 public enum Verdict{Off,Unclear,Deny,Pass}
 public class Sample {
  public readonly string[] Names;
  public readonly int Error;
  public Sample(int err,params string[] ids){Error=err;Names=ids.OrderBy(x=>x,StringComparer.Ordinal).ToArray();}
  public string Key {get{return String.Join("\0",Names);}}
 }
 public class Stability {
  string previous;long since,last;
  public void Reset(){previous=null;}
  public bool CanOpen(Options c,Sample s,long ms){
   Verdict v=c.Match(s);
   if(v!=Verdict.Pass){Reset();return false;}
   if(s.Key!=previous||ms<last||ms-last>6500){since=ms;previous=s.Key;}
   last=ms;return ms-since>=3000;
  }
 }
 public static class Files {
  public static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VergeWiFiGuard","Profile");
  public static readonly string Config=Path.Combine(Home,"settings.json");
  public static string Hash(Stream stream){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(stream)).Replace("-","");}
  public static string Digest(string path){using(var f=File.OpenRead(path))return Hash(f);}
  public static byte[] Encode(object o){return Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(o));}
  public static Options Decode(byte[] data){
   if(data.Length>262144)throw new InvalidDataException();
   var codec=new JavaScriptSerializer{RecursionLimit=10};
   var source=new UTF8Encoding(false,true).GetString(data);
   var keys=codec.Deserialize<Dictionary<string,object>>(source);
   if(keys==null||new[]{"Schema","Wifi","Apps","Strict"}.Any(x=>!keys.ContainsKey(x)))throw new InvalidDataException("Invalid profile");
   var v=codec.Deserialize<Options>(source);
   if(v==null||!v.Valid())throw new InvalidDataException();return v;
  }
  public class Legacy {public string mode{get;set;} public string[] networks{get;set;}}
  public static Options ImportNetworks(byte[] bytes){
   if(bytes.Length>262144)throw new InvalidDataException();
   var data=new JavaScriptSerializer{RecursionLimit=10}.Deserialize<Legacy>(new UTF8Encoding(false,true).GetString(bytes));
   if(data==null||data.networks==null)return Decode(bytes);
   var v=new Options{Strict=data.mode=="allow",Wifi=data.networks.Select(x=>new Item(x)).ToList()};
   if(data.mode!="allow"&&data.mode!="block"||!v.Valid())throw new InvalidDataException("Invalid v1 profile");
   return v;
  }
  public static void Save(string p,Options v,bool preserveBackup=false){
   if(!v.Valid())throw new InvalidDataException();
   Directory.CreateDirectory(Path.GetDirectoryName(p));
   string tmp=p+"."+Guid.NewGuid().ToString("N");
   File.WriteAllBytes(tmp,Encode(v));
   try{if(File.Exists(p))File.Replace(tmp,p,preserveBackup?null:p+".bak");else File.Move(tmp,p);}
   finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
  public static void Log(int days,string value){
   try{
    string p=Path.Combine(Home,"events.log");
    Directory.CreateDirectory(Home);
    var keep=File.Exists(p)?File.ReadAllLines(p).Where(x=>x.Length>10&&String.CompareOrdinal(x.Substring(0,10),DateTime.Now.AddDays(-days).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture))>=0).Reverse().Take(499).Reverse():Enumerable.Empty<string>();
    File.WriteAllLines(p,keep.Concat(new[]{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"   "+value}).ToArray(),Encoding.UTF8);
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
}
