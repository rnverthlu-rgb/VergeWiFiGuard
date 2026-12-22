using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.IO;

namespace Installer {
 // IShellLinkW is Unicode throughout, including the working directory.
 [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellLinkW {
  void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int chars,IntPtr data,uint flags);
  void GetIDList(out IntPtr pidl);
  void SetIDList(IntPtr pidl);
  void GetDescription(IntPtr text,int chars);
  void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
  void GetWorkingDirectory(IntPtr text,int chars);
  void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
  void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder args,int chars);
  void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
  void GetHotkey(out short key);
  void SetHotkey(short key);
  void GetShowCmd(out int cmd);
  void SetShowCmd(int cmd);
  void GetIconLocation(IntPtr text,int chars,out int index);
  void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path,int index);
  void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path,int reserved);
  void Resolve(IntPtr window,uint flags);
  void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
 }
 static class ShortcutFile {
  static IShellLinkW Create(){
   return (IShellLinkW)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
  }
  public static string Read(string link){
   if(!File.Exists(link))return null;
   var s=Create();
   try{
    ((IPersistFile)s).Load(link,0);
    var buf=new StringBuilder(32768);
    s.GetArguments(buf,buf.Capacity);
    if(buf.Length!=0)return "";
    s.GetPath(buf,buf.Capacity,IntPtr.Zero,4);
    return buf.ToString();
   }finally{Marshal.FinalReleaseComObject(s);}
  }
  public static void Save(string link,string path){
   var s=Create();
   try{
    s.SetPath(path);s.SetWorkingDirectory(Path.GetDirectoryName(path));
    ((IPersistFile)s).Save(link,true);
   }finally{Marshal.FinalReleaseComObject(s);}
   if(!String.Equals(path,Read(link),StringComparison.OrdinalIgnoreCase))
    throw new IOException("Desktop shortcut verification failed / 桌面快捷方式校验失败");
  }
 }
}
