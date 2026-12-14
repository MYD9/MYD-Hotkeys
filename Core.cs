using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Text;
using System.ComponentModel;
using System.Web.Script.Serialization;
[assembly:System.Reflection.AssemblyTitle("MYD 快捷键管家")]
[assembly:System.Reflection.AssemblyVersion("2.11.0.0")]
static class Key {
 internal static Dictionary<int,string> names=new Dictionary<int,string>();
 internal static int[] Watch;
 static Key(){
  int[] codes=new[]{3,8,9,12,13,19,20,21,23,24,25,27,28,29,30,31,93,95,144,145,226,246,247,248,249,250,251,252,253,254}
   .Concat(Enumerable.Range(32,26)).Concat(Enumerable.Range(65,26)).Concat(Enumerable.Range(96,40)).Concat(Enumerable.Range(166,18)).Concat(Enumerable.Range(186,7)).Concat(Enumerable.Range(219,5)).ToArray();
  foreach(int i in codes) names[i]=((Keys)i).ToString();
  for(int i=48;i<=57;i++)names[i]=((char)i).ToString();
  foreach(string item in "3:Break 13:Enter 20:CapsLock 27:Esc 33:PageUp 34:PageDown 44:PrintScreen 93:Menu 107:NumAdd 109:NumSub 186:; 187:= 188:, 189:- 190:. 191:/ 192:反引号 219:[ 220:\\ 221:] 222:' 226:OEM102".Split(' ')){
   var x=item.Split(':'); names[int.Parse(x[0])]=x[1];}
  Watch=new[]{68,65,90,88,67,86}.Select(i=>i+1536).Concat(new[]{288}).ToArray();
 }
 internal static string Name(int k){
  if(k==0)return "无";
  int m=k>>8,v=k&255;
  return ((m&8)>0?"Win+":"")+((m&2)>0?"Ctrl+":"")+((m&1)>0?"Alt+":"")+((m&4)>0?"Shift+":"")+(names.ContainsKey(v)?names[v]:"VK"+v);
 }
 internal static string Clean(string s){return s.Trim().ToLowerInvariant().Replace(" ","").Replace("空格","space").Replace("逗号",",").Replace("control","ctrl").Replace("windows","win").Replace("oemcomma",",").Replace("oemquestion","/").Replace("\u0060","反引号");}
 internal static int Parse(string s){
  var p=Clean(s).Split('+');int m=0;
  for(int i=0;i<p.Length-1;i++){int n=p[i]=="ctrl"?2:p[i]=="shift"?4:p[i]=="alt"?1:p[i]=="win"?8:0;if(n==0||(m&n)>0)return 0;m|=n;}
  int v=names.FirstOrDefault(x=>Clean(x.Value)==p.Last()).Key;
  return v==0?0:(m<<8)|v;
 }
 internal static bool Allow(int k){
  int v=k&255,m=k>>8;
  if(!names.ContainsKey(v)||m<0||m>15||v==123||v==95||v==20||v==144||v==145||v>=246||v==3)return false;
  if(m==0 && !(v>=112&&v<=135) && v!=44 && !(v>=166&&v<=183))return false;
  if(m==4 && v<112 && v!=44)return false;
  if((m&8)!=0&&v==76 || (m&3)==3&&v==46 || v==27 || v==9 || m==1&&v==115 || m==8&&v==85)return false;
  return true;
 }
 [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr w,int id,uint m,uint v);
 [DllImport("user32.dll",SetLastError=true)] static extern bool UnregisterHotKey(IntPtr w,int id);
 internal static int Probe(int k){
  if((k&255)==123)return -12;
  if(!RegisterHotKey(IntPtr.Zero,0x6a92,(uint)(k>>8),(uint)(k&255))){
   int e=Marshal.GetLastWin32Error();return e!=0?e:-1;}
  if(!UnregisterHotKey(IntPtr.Zero,0x6a92))throw new Win32Exception();
  return 0;
 }
}
class Rule {
 public int Old {get;set;} public int New {get;set;}
 public bool AllowOriginal {get;set;}
 public bool DisableNew {get;set;}
 internal static bool Search(Rule rule,string text){
  return rule!=null&&rule.Scope!=null&&rule.Scope.Apps.Any(a=>a.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0);
 }
 public bool Background {get;set;}
 internal bool Dormant;
 internal string Lifetime{get{return Background?"后台常驻":Dormant?"临时已停":"临时生效";}}
 public AppPolicy Scope {get;set;}
 public Rule(){} public Rule(int old,int next){Old=old;New=next;}
 public override string ToString(){return Lifetime+" · "+(Scope!=null?Key.Name(Old)+" · "+Scope.Summary:New==0?"已关闭 "+Key.Name(Old):Key.Name(New)+(DisableNew?" 已关闭 → ":" → ")+Key.Name(Old)+(AllowOriginal?" · 原键可用":" · 原键关闭"));}
 internal static void Validate(IEnumerable<Rule> rules){
  HashSet<int> used=new HashSet<int>();
  if(rules.Any(r=>r==null||r.New==0&&(r.DisableNew||r.AllowOriginal)))throw new Exception("无效的快捷键状态。");
  foreach(var r in rules)if(r.Scope!=null){
   if(r.New!=0||r.AllowOriginal||r.DisableNew)throw new InvalidDataException("应用范围与改键规则不能合并。");
   r.Scope.Validate();
  }
  foreach(var r in rules)foreach(int k in r.New==0?new[]{r.Old}:new[]{r.Old,r.New}){
   if(!Key.Allow(k))throw new Exception("不支持 "+Key.Name(k)+"。请使用带 Ctrl、Alt 或 Win 的组合键，避开系统保护键。");
   if(!used.Add(k))throw new Exception(Key.Name(k)+" 重复，无法让两条规则同时使用同一按键。");
  }
 }
}
static class Store {
 internal static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=8000000};}
 internal static void Write(string path,string text){
  string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  using(var fs=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write)){byte[] b=new UTF8Encoding(false).GetBytes(text);fs.Write(b,0,b.Length);fs.Flush(true);}
  if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
 }
 internal static string Load(string f){
  using(var s=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   if(s.Length>8000000)throw new Exception("文件过大");using(var reader=new StreamReader(s,new UTF8Encoding(false,true),true))return reader.ReadToEnd();}
 }
}
