using System;
using System.Threading;
using System.Runtime.InteropServices;
using System.ComponentModel;

// Optional x64 Windows real-time diagnostic. No trace file. Only enable with
// both an event ID allow-list and the WM_HOTKEY payload predicate installed.
// Never consume text, raw keyboard events, other messages or other shortcuts.
sealed class Receipt:IDisposable {
 static Guid provider=new Guid("8c416c79-d49b-4f01-a467-e56d3aa8234c");
 [StructLayout(LayoutKind.Sequential)] struct Event {
  internal ushort id;internal byte version,channel,level,opcode;internal ushort task;internal ulong keyword;
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Predicate {
  [MarshalAs(UnmanagedType.LPWStr)] internal string field;
  internal ushort op;
  [MarshalAs(UnmanagedType.LPWStr)] internal string value;
 }
 [StructLayout(LayoutKind.Sequential)] struct Descriptor {internal ulong ptr;internal uint size,type;}
 [StructLayout(LayoutKind.Sequential)] struct Parameters {
  internal uint version,property,control;internal Guid source;internal IntPtr descriptors;internal uint count;
 }
 [DllImport("tdh.dll")]static extern int TdhCreatePayloadFilter(ref Guid guid,ref Event evt,byte matchAny,int count,ref Predicate pred,out IntPtr filter);
 [DllImport("tdh.dll")]static extern int TdhAggregatePayloadFilters(int count,ref IntPtr filter,IntPtr flags,out Descriptor result);
 [DllImport("tdh.dll")]static extern int TdhDeletePayloadFilter(ref IntPtr filter);
 [DllImport("tdh.dll")]static extern int TdhCleanupPayloadEventFilterDescriptor(ref Descriptor descriptor);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]static extern int StartTraceW(out ulong handle,string name,IntPtr props);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]static extern int ControlTraceW(ulong handle,string name,IntPtr props,uint code);
 [DllImport("advapi32.dll")]static extern int EnableTraceEx2(ulong h,ref Guid g,uint control,byte level,ulong any,ulong all,uint timeout,ref Parameters parameters);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern ulong OpenTraceW(IntPtr info);
 [DllImport("advapi32.dll")]static extern int ProcessTrace(ref ulong h,uint count,IntPtr start,IntPtr end);
 [DllImport("advapi32.dll")]static extern int CloseTrace(ulong h);
 [UnmanagedFunctionPointer(CallingConvention.Winapi)]delegate void Callback(IntPtr evt);
 readonly int key;
 volatile int pid;
 internal int Pid{get{return pid;}}
 internal string Status="未启动";
 ulong session,consumer=ulong.MaxValue;
 IntPtr props,info,name;
 Thread worker;
 Callback callback;
 volatile int processingError;
 static IntPtr Allocate(int n){IntPtr p=Marshal.AllocHGlobal(n);Marshal.Copy(new byte[n],0,p,n);return p;}
 static void Check(int result){if(result!=0)throw new Win32Exception(result);}
 internal static bool Matches(int target,int message,long param){
  return message==0x312&&((param>>16)&65535)==(target&255)&&(param&15)==(target>>8);
 }
 void Accept(IntPtr e){
  // EVENT_RECORD x64, event 61 v0: byte, four pointers, message, ...
  if(pid!=0||Marshal.ReadInt16(e,40)!=61||Marshal.ReadByte(e,42)!=0||
    (Guid)Marshal.PtrToStructure(IntPtr.Add(e,24),typeof(Guid))!=provider)return;
  int width=(Marshal.ReadInt16(e,4)&32)!=0?4:8;
  if((ushort)Marshal.ReadInt16(e,86)<1+4*width+4)return;
  IntPtr p=Marshal.ReadIntPtr(e,96);
  if(p==IntPtr.Zero||Marshal.ReadInt32(p,1+4*width)!=0x312)return;
  if(Matches(key,0x312,Marshal.ReadInt32(p,1+3*width))){
   int candidate=Marshal.ReadInt32(e,12);
   if(ProcessInfo.Get(candidate)!=null)pid=candidate;
  }
 }
 static Descriptor Filter(){
  var evt=new Event{id=61,channel=21,level=4,task=65,keyword=0x400000000400000UL};
  var pred=new Predicate{field="message",op=0,value="786"};IntPtr filter;
  Check(TdhCreatePayloadFilter(ref provider,ref evt,0,1,ref pred,out filter));
  try{Descriptor d;Check(TdhAggregatePayloadFilters(1,ref filter,IntPtr.Zero,out d));return d;}
  finally{TdhDeletePayloadFilter(ref filter);}
 }
 internal static void TestFilter(){var d=Filter();TdhCleanupPayloadEventFilterDescriptor(ref d);}
 internal Receipt(int target){
  key=target;
  if(IntPtr.Size!=8){Status="当前架构不支持消息诊断";return;}
  try{
   string title="MYD-Hotkeys-"+Guid.NewGuid().ToString("N");
   // EVENT_TRACE_PROPERTIES followed by the session name, real-time only.
   props=Allocate(1024);Marshal.WriteInt32(props,0,1024);Marshal.WriteInt32(props,44,0x20000);
   Marshal.WriteInt32(props,64,0x100);Marshal.WriteInt32(props,68,1);Marshal.WriteInt32(props,116,120);
   ulong handle;Check(StartTraceW(out handle,title,props));session=handle;
   name=Marshal.StringToHGlobalUni(title);info=Allocate(512);
   // EVENT_TRACE_LOGFILEW x64, PROCESS_TRACE_MODE_REAL_TIME | EVENT_RECORD.
   callback=Accept;Marshal.WriteIntPtr(info,8,name);Marshal.WriteInt32(info,28,0x10000100);
   Marshal.WriteIntPtr(info,424,Marshal.GetFunctionPointerForDelegate(callback));
   consumer=OpenTraceW(info);if(consumer==ulong.MaxValue)throw new Win32Exception(Marshal.GetLastWin32Error());
   var payload=Filter();var ids=Allocate(8);var ptr=Allocate(32);
   try{
    Marshal.WriteByte(ids,0,1);Marshal.WriteInt16(ids,2,1);Marshal.WriteInt16(ids,4,61);
    var selector=new Descriptor{ptr=(ulong)ids.ToInt64(),size=6,type=0x80000200};
    Marshal.StructureToPtr(selector,ptr,false);Marshal.StructureToPtr(payload,IntPtr.Add(ptr,16),false);
    var options=new Parameters{version=2,descriptors=ptr,count=2};
    Check(EnableTraceEx2(session,ref provider,1,4,0x400000,0,2000,ref options));
   }finally{TdhCleanupPayloadEventFilterDescriptor(ref payload);Marshal.FreeHGlobal(ptr);Marshal.FreeHGlobal(ids);}
   ulong local=consumer;
   worker=new Thread(delegate(){processingError=ProcessTrace(ref local,1,IntPtr.Zero,IntPtr.Zero);});
   worker.IsBackground=true;worker.Start();Status="已启用限定 WM_HOTKEY 的实时诊断";
  }catch(Win32Exception e){Status=e.NativeErrorCode==5?"无实时诊断权限，仅检查窗口、配置、按键处理链和管家命中":"Windows 消息诊断不可用，代码 "+e.NativeErrorCode;Stop();}
   catch(Exception e){Status="消息诊断不可用 "+e.GetType().Name;Stop();}
 }
 internal void Stop(){
  if(session!=0){
   int result=ControlTraceW(session,null,props,1);
   if(result!=0&&result!=4201)Status+=" · 结束诊断返回 "+result;
   session=0;
  }
  if(consumer!=ulong.MaxValue){
   if(worker!=null&&worker.IsAlive)worker.Join(1200);
   CloseTrace(consumer);consumer=ulong.MaxValue;
   if(worker!=null&&worker.IsAlive)worker.Join();
   if(processingError!=0&&processingError!=1223)Status+=" · 未完成 "+processingError;
  }
  if(info!=IntPtr.Zero){Marshal.FreeHGlobal(info);info=IntPtr.Zero;}
  if(name!=IntPtr.Zero){Marshal.FreeHGlobal(name);name=IntPtr.Zero;}
  if(props!=IntPtr.Zero){Marshal.FreeHGlobal(props);props=IntPtr.Zero;}
  GC.KeepAlive(callback);
 }
 public void Dispose(){Stop();}
}
