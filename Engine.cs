using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
class Engine : IDisposable {
 delegate IntPtr Callback(int code,IntPtr msg,IntPtr info);
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int type,Callback cb,IntPtr module,uint id);
 [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
 [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h,int n,IntPtr w,IntPtr l);
 [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int v);
 [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint n,INPUT[] a,int size);
 [StructLayout(LayoutKind.Sequential)] internal struct INPUT {public int type; public Union payload;}
 [StructLayout(LayoutKind.Explicit)] internal struct Union {[FieldOffset(0)] public KBD k;[FieldOffset(0)] public Mouse m;}
 [StructLayout(LayoutKind.Sequential)] internal struct KBD {public ushort key,scan; public uint flags,time;public IntPtr extra;}
 [StructLayout(LayoutKind.Sequential)] internal struct Mouse {public int x,y,data,flags,time;public IntPtr extra;}
 static readonly int[] mods={162,163,164,165,160,161,91,92};
 static readonly int[] masks={2,2,1,1,4,4,8,8};
 static readonly IntPtr signature=new IntPtr(0x4d594448);
 IntPtr hook;Callback callback;
 internal volatile int failed;
 internal volatile int hits;
 Thread worker;Control pump;
 internal volatile Dictionary<int,int> routes=new Dictionary<int,int>();
 readonly HashSet<int> held=new HashSet<int>();
 readonly HashSet<int> syntheticHeld=new HashSet<int>();
 readonly Dictionary<int,int> counters=new Dictionary<int,int>();
 Dictionary<int,AppPolicy> scopes=new Dictionary<int,AppPolicy>();
 readonly HashSet<int> passed=new HashSet<int>(),syntheticPassed=new HashSet<int>();
 internal virtual string CurrentImage(){return ForegroundApp.Current();}
 int downBits;
 internal int Count(int key){lock(held){int n;return counters.TryGetValue(key,out n)?n:0;}}
 internal bool Live{get{return worker!=null&&worker.IsAlive&&hook!=IntPtr.Zero;}}
 internal void Restart(List<Rule> rules){Dispose();Apply(rules);}
 internal void SetRoutes(Dictionary<int,int> map,Dictionary<int,AppPolicy> filters=null){
  lock(held){
   counters.Clear();routes=map;scopes=filters??new Dictionary<int,AppPolicy>();
  }
 }
 internal void Apply(List<Rule> rules){
  Rule.Validate(rules);var routes2=new Dictionary<int,int>();
  var filters=new Dictionary<int,AppPolicy>();
  foreach(var r in rules){
   if(r.Dormant)continue;
   if(r.Scope!=null){
    if(!r.Scope.Paused){routes2[r.Old]=0;filters[r.Old]=AppPolicy.Make(r.Scope.Mode,r.Scope.Apps);}
    continue;
   }
   if(!r.AllowOriginal)routes2[r.Old]=0;
   if(r.New!=0)routes2[r.New]=r.DisableNew?0:r.Old;
  }
  if(routes2.Count==0){Dispose();return;}
  if(worker==null||!worker.IsAlive)Start();
  SetRoutes(routes2,filters);
 }
 // Keep the hook message loop responsive during painting, file IO and modal dialogs.
 void Start(){
  Exception failure=null;
  using(var ready=new ManualResetEvent(false)){
   worker=new Thread(delegate(){
    bool started=false;
    try{
     using(var window=new Control()){
      pump=window;var handle=pump.Handle;
      callback=OnKey;hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
      if(hook==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error(),"无法启用全局规则，请检查系统权限。");
      downBits=0;for(int i=0;i<mods.Length;i++)if(GetAsyncKeyState(mods[i])<0)downBits|=1<<i;
      started=true;ready.Set();Application.Run();
     }
    }catch(Exception e){if(!started)failure=e;else failed=1;}
    finally{if(hook!=IntPtr.Zero){UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}if(!started)ready.Set();}
   });
   worker.IsBackground=true;worker.Name="MYD rules";worker.SetApartmentState(ApartmentState.STA);
   worker.Start();ready.WaitOne();
   if(failure!=null){worker.Join();worker=null;throw failure;}
  }
 }
 internal static INPUT Event(int vk,bool up){
  INPUT e=new INPUT();e.type=1;e.payload.k.key=(ushort)vk;e.payload.k.extra=signature;
  bool ext=(vk>=33&&vk<=46&&vk!=42&&vk!=43)||vk==91||vk==92||vk==163||vk==165||vk==111||vk>=166&&vk<=183;
  e.payload.k.flags=(uint)((up?2:0)+(ext?1:0));return e;
 }
 internal static INPUT[] Sequence(List<int> physical,int dest){
  var a=new List<INPUT>();int mask=dest>>8;
  var drop=physical.Where(v=>(masks[Array.IndexOf(mods,v)]&mask)==0).ToList();
  if(drop.Any(v=>v==164||v==165||v==91||v==92)){a.Add(Event(232,false));a.Add(Event(232,true));}
  if(dest==0)return a.ToArray();
  int have=0; foreach(int v in physical)have|=masks[Array.IndexOf(mods,v)];
  var add=mods.Where((v,i)=>i%2==0 && (mask&masks[i])!=0 && (have&masks[i])==0).ToList();
  foreach(int v in drop)a.Add(Event(v,true));
  foreach(int v in add)a.Add(Event(v,false));
  a.Add(Event(dest&255,false));a.Add(Event(dest&255,true));
  add.Reverse();foreach(int v in add)a.Add(Event(v,true));
  foreach(int v in drop)a.Add(Event(v,false));
  return a.ToArray();
 }
 internal int Decide(int v,bool up,int m){
  bool repeat;return Route(v,up,m,false,out repeat);
 }
 int Route(int v,bool up,int m,bool injected,out bool repeat){
  lock(held){
   var pressed=injected?syntheticHeld:held;
   var pass=injected?syntheticPassed:passed;
   if(up)pass.Remove(v);
   repeat=pressed.Contains(v);
   if(up)return pressed.Remove(v)?0:-1;
   if(repeat)return 0;
   if(pass.Contains(v))return -1;
   int key=(m<<8)|v,dest;
   if(!routes.TryGetValue(key,out dest))return -1;
   // Pin the first decision through auto-repeat and key-up, even if focus moves.
   AppPolicy scope;
   if(scopes.TryGetValue(key,out scope)&&!scope.Block(CurrentImage())){pass.Add(v);return -1;}
   // A synthetic input can be blocked, but never initiate a second remapping.
   if(injected&&dest!=0)return -1;
   pressed.Add(v);hits++;
   int n;counters.TryGetValue(key,out n);counters[key]=n+1;return dest;
  }
 }
 static int Modifier(int vk,int scan,int flags){
  if(vk==16)vk=scan==54?161:160;
  if(vk==17)vk=(flags&1)!=0?163:162;
  if(vk==18)vk=(flags&1)!=0?165:164;
  return Array.IndexOf(mods,vk);
 }
 internal virtual IntPtr Forward(int n,IntPtr msg,IntPtr ptr){return CallNextHookEx(hook,n,msg,ptr);}
 internal virtual void Emit(INPUT[] a){
  if(a.Length>0&&SendInput((uint)a.Length,a,Marshal.SizeOf(typeof(INPUT)))!=a.Length)failed=1;
 }
 internal IntPtr OnKey(int n,IntPtr msg,IntPtr ptr){
  try{
   if(n!=0)return Forward(n,msg,ptr);
   int flags=Marshal.ReadInt32(ptr,8),v=Marshal.ReadInt32(ptr);
   bool injected=(flags&16)!=0;
   if(injected&&Marshal.ReadIntPtr(ptr,16)==signature)return Forward(n,msg,ptr);
   int message=msg.ToInt32();
   bool up=(flags&128)!=0||message==0x101||message==0x105;
   int mod=Modifier(v,Marshal.ReadInt32(ptr,4),flags);
   if(mod>=0){
    if(up)downBits&=~(1<<mod);else downBits|=1<<mod;
    return Forward(n,msg,ptr);
   }
   int bits=downBits;
   if((flags&32)!=0&&(bits&12)==0)bits|=4;
   int mask=0;
   for(int i=0;i<mods.Length;i++)if((bits&(1<<i))!=0)mask|=masks[i];
   bool repeat;int dest=Route(v,up,mask,injected,out repeat);
   if(dest>=0){
    // The decision must survive an error in optional simulated input.
    try{
     if(!up&&!repeat&&(dest!=0||(mask&9)!=0)){
      var keys=new List<int>();for(int i=0;i<mods.Length;i++)if((bits&(1<<i))!=0)keys.Add(mods[i]);
      Emit(Sequence(keys,dest));
     }
    }catch{failed=1;}
    return (IntPtr)1;
   }
  }catch{failed=1;}
  return Forward(n,msg,ptr);
 }
 public void Dispose(){
  SetRoutes(new Dictionary<int,int>());
  if(worker!=null&&worker.IsAlive){
   try{pump.BeginInvoke((Action)Application.ExitThread);}catch(InvalidOperationException){}
   worker.Join();
  }
  worker=null;pump=null;lock(held){held.Clear();syntheticHeld.Clear();passed.Clear();syntheticPassed.Clear();downBits=0;}
 }
}
