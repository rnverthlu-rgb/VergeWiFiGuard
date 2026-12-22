using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using Microsoft.Win32;

namespace Verge {
 // Reads only the current association. Never enumerates available networks.
 public sealed class Radio:IDisposable {
  const string Dll="wlanapi.dll";
  [DllImport(Dll)] static extern int WlanOpenHandle(int version,IntPtr reserved,out int negotiated,out IntPtr handle);
  [DllImport(Dll)] static extern int WlanEnumInterfaces(IntPtr h,IntPtr reserved,out IntPtr list);
  [DllImport(Dll)] static extern int WlanQueryInterface(IntPtr h,IntPtr id,int code,IntPtr reserved,out int size,out IntPtr data,IntPtr type);
  [DllImport(Dll)] static extern int WlanCloseHandle(IntPtr h,IntPtr reserved);
  [DllImport(Dll)] static extern void WlanFreeMemory(IntPtr p);
  delegate void Callback(IntPtr info,IntPtr context);
  [DllImport(Dll)] static extern int WlanRegisterNotification(IntPtr h,int source,bool dedup,Callback callback,IntPtr context,IntPtr unused,IntPtr old);
  readonly Action invalidate;
  readonly Callback signal;
  IntPtr handle;
  readonly HashSet<Guid> switching=new HashSet<Guid>();
  public bool Listening{get;private set;}
  public Radio(Action next){
   invalidate=next;
   signal=delegate(IntPtr info,IntPtr ctx){
    if(info==IntPtr.Zero)return;
    int code=Marshal.ReadInt32(info,4);
    if(code==7||code==8||code==26)return;
    var key=(Guid)Marshal.PtrToStructure(IntPtr.Add(info,8),typeof(Guid));
    lock(switching){
     if(code==9||code==20)switching.Add(key);
     if(EndsTransition(code))switching.Remove(key);
    }
    invalidate();
   };
   int v;
   if(WlanOpenHandle(2,IntPtr.Zero,out v,out handle)==0)
    Listening=WlanRegisterNotification(handle,8,false,signal,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==0;
   try{SystemEvents.PowerModeChanged+=Power;}catch{Dispose();throw;}
  }
  public static bool EndsTransition(int code){
   return code==10||code==11||code==14||code==17||code==18||code==21;
  }
  void Power(object sender,PowerModeChangedEventArgs a){
   if(a.Mode==PowerModes.Resume)lock(switching)switching.Clear();
   invalidate();
  }
  public Sample Read(){
   IntPtr z=IntPtr.Zero,l,h;int v;
   int e=WlanOpenHandle(2,z,out v,out h);if(e!=0)return new Sample(e);
   try{
    e=WlanEnumInterfaces(h,z,out l);if(e!=0||l==z)return new Sample(e==0?-1:e);
    try{
     int count=Marshal.ReadInt32(l);if(count<0||count>128)return new Sample(-1);
     List<string> names=new List<string>();int problem=0;
     lock(switching)if(switching.Count!=0)problem=-2;
     for(int i=0;i<count;i++){
      // WLAN_INTERFACE_INFO = GUID + WCHAR[256] + state.
      IntPtr item=IntPtr.Add(l,8+i*532);
      int state=Marshal.ReadInt32(item,528);
      if(state==4)continue;
      if(state!=1){problem=-2;continue;}
      IntPtr d;int size;e=WlanQueryInterface(h,item,7,z,out size,out d,z);
      if(e!=0||d==z){problem=e==0?-1:e;continue;}
      try{
       if(size<556||Marshal.ReadInt32(d)!=1){problem=-2;continue;}
       int n=Marshal.ReadInt32(d,520);
       if(n<=0||n>32){problem=-1;continue;}
       byte[] bytes=new byte[n];Marshal.Copy(IntPtr.Add(d,524),bytes,0,n);
       try{string ssid=new UTF8Encoding(false,true).GetString(bytes);if(Options.ValidSSID(ssid))names.Add(ssid);else problem=-1;}
       catch(DecoderFallbackException){problem=-1;}
      }finally{WlanFreeMemory(d);}
     }
     return new Sample(problem,names.ToArray());
    }finally{WlanFreeMemory(l);}
   }finally{WlanCloseHandle(h,z);}
  }
  public void Dispose(){
   SystemEvents.PowerModeChanged-=Power;
   if(handle!=IntPtr.Zero){WlanCloseHandle(handle,IntPtr.Zero);handle=IntPtr.Zero;}
   GC.KeepAlive(signal);
  }
 }
}
