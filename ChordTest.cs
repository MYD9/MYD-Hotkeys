using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Temporary, pass-through, single-combination test. Stores only two booleans.
// Always return exactly what the next handler returned. Do not synthesize input.
sealed class ChordTest:IDisposable {
 delegate IntPtr Callback(int code,IntPtr msg,IntPtr data);
 [DllImport("user32.dll",SetLastError=true)]static extern IntPtr SetWindowsHookEx(int type,Callback cb,IntPtr module,uint tid);
 [DllImport("user32.dll")]static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr msg,IntPtr data);
 [DllImport("user32.dll")]static extern bool UnhookWindowsHookEx(IntPtr hook);
 [DllImport("kernel32.dll")]static extern IntPtr GetModuleHandle(string module);
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 readonly int target;
 readonly Callback test;
 IntPtr handle;
 internal bool Seen,Stopped;
 internal bool Available{get{return handle!=IntPtr.Zero;}}
 internal ChordTest(int key){
  Observation.Validate(key);
  target=key;test=Inspect;
  handle=SetWindowsHookEx(13,test,GetModuleHandle(null),0);
 }
 static bool Down(int key){return GetAsyncKeyState(key)<0;}
 internal static bool Match(int target,int main,int mask,int flags){
  return (flags&0x90)==0&&main==(target&255)&&(mask|((flags&32)==0?0:1))==(target>>8);
 }
 IntPtr Inspect(int code,IntPtr message,IntPtr data){
  bool matches=false;
  if(code==0&&!Seen&&(message==(IntPtr)0x100||message==(IntPtr)0x104)&&Marshal.ReadInt32(data)==(target&255)){
   int mask=(Down(18)?1:0)|(Down(17)?2:0)|(Down(16)?4:0)|(Down(91)||Down(92)?8:0);
   matches=Match(target,target&255,mask,Marshal.ReadInt32(data,8));
  }
  var result=CallNextHookEx(handle,code,message,data);
  if(matches){Seen=true;Stopped=result!=IntPtr.Zero;}
  return result;
 }
 internal void Pump(){if(Available)Application.DoEvents();}
 public void Dispose(){if(Available)UnhookWindowsHookEx(handle);handle=IntPtr.Zero;GC.KeepAlive(test);}
}
