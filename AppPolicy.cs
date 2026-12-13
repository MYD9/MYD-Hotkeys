using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;

// One exact executable list for a single shortcut. Never persist active-window history.
sealed class AppPolicy {
 public string Mode {get;set;}
 public string[] Apps {get;set;}
 public bool Paused {get;set;}
 internal string Caption{get{return Mode=="allow"?"仅放行":"仅拦截";}}
 internal string Summary{get{return Caption+" "+String.Join("、",Apps.Select(a=>Path.GetFileName(a)))+(Paused?"（已停用）":"");}}
 internal static string Normalize(string text){
  if(String.IsNullOrWhiteSpace(text)||text.Length>1024||text.Any(Char.IsControl))throw new InvalidDataException("请指定应用的 EXE 文件名或本地完整路径。");
  string s=text.Trim().Replace('/','\\');
  if(!s.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||s.Length<=4||s.Contains(";")||s.IndexOfAny(new[]{'*','?','"','<','>','|'})>=0)throw new InvalidDataException("请使用完整 EXE 名称，如 notepad.exe，不支持通配符。");
  if(s.Contains("\\")||s.Contains(":")){
   if(s.Length<8||!Char.IsLetter(s[0])||s[1]!=':'||s[2]!='\\'||s.IndexOf(':',2)>=0||s.Substring(3).Split('\\').Any(p=>p==""||p=="."||p==".."||p.EndsWith(" ")||p.EndsWith(".")))throw new InvalidDataException("应用路径需为本地盘符开头的绝对路径。");
   s=Path.GetFullPath(s);
  }
  if(Path.GetFileName(s).Length<=4)throw new InvalidDataException("应用名称无效。");
  return s;
 }
 internal static AppPolicy Make(string mode,IEnumerable<string> names,bool paused=false){
  var p=new AppPolicy{Mode=mode,Apps=names.Select(Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),Paused=paused};
  p.Validate();return p;
 }
 internal void Validate(){
  if((Mode!="block"&&Mode!="allow")||Apps==null||Apps.Length<1||Apps.Length>64||Apps.Any(s=>Normalize(s)!=s)
    ||Apps.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Apps.Length)throw new InvalidDataException("无效的应用范围，需指定 1 至 64 个不同的 EXE。");
 }
 internal bool Matches(string image){
  if(String.IsNullOrEmpty(image))return false;
  int ix=image.LastIndexOf('\\');string file=ix<0?image:image.Substring(ix+1);
  foreach(string app in Apps){
   if(String.Equals(app,app.IndexOf('\\')>=0?image:file,StringComparison.OrdinalIgnoreCase))return true;
  }
  return false;
 }
 internal bool Block(string image){return !Paused&&(Mode=="allow"?!Matches(image):Matches(image));}
 internal bool Same(AppPolicy other){
  return other!=null&&Mode==other.Mode&&Paused==other.Paused&&Apps.Length==other.Apps.Length&&
   new HashSet<string>(Apps,StringComparer.OrdinalIgnoreCase).SetEquals(other.Apps);
 }
}
static class ForegroundApp {
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(IntPtr process,int flags,StringBuilder path,ref int size);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr process);
 // Only called for a matching scoped shortcut, never for unrelated typing.
 internal static string Current(){
  return ImageForWindow(GetForegroundWindow(),true);
 }
 internal static string ImageForWindow(IntPtr window,bool verifyFocus){
  try{
   uint pid;
   if(window==IntPtr.Zero||GetWindowThreadProcessId(window,out pid)==0||pid==0)return null;
   IntPtr handle=OpenProcess(0x1000,false,pid);
   if(handle==IntPtr.Zero)return null;
   try{
    int size=1024;var path=new StringBuilder(size);
    if(!QueryFullProcessImageName(handle,0,path,ref size)||verifyFocus&&GetForegroundWindow()!=window)return null;
    return path.ToString();
   }finally{CloseHandle(handle);}
  }catch{return null;}
 }
}
