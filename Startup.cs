using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// Per-user Startup folder. The file name alone is never proof of ownership.
sealed class StartupLink {
 internal const string Name="MYD 快捷键管家.lnk";
 const string Marker="MYD Hotkeys | 登录后启动快捷键管家";
 internal readonly string file,exe;
 internal StartupLink(string folder,string executable){
  if(!String.IsNullOrEmpty(folder))file=Path.Combine(folder,Name);
  exe=Path.GetFullPath(executable);
 }
 internal static string Approval(Profile profile){
  string text=Store.Json().Serialize(new {profile.Paused,profile.Rules});
  using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","");
 }
 static void Release(object value){if(value!=null&&Marshal.IsComObject(value))Marshal.FinalReleaseComObject(value);}
 void Access(string path,string write,out string target,out string args){
  object shell=null,item=null;
  try{
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
   item=((dynamic)shell).CreateShortcut(path);dynamic shortcut=item;
   if(write!=null){
    shortcut.TargetPath=exe;shortcut.WorkingDirectory=Path.GetDirectoryName(exe);
    shortcut.Arguments="--startup "+write;shortcut.Description=Marker;shortcut.WindowStyle=1;shortcut.Save();
   }
   target=(string)shortcut.TargetPath;args=(string)shortcut.Arguments;
   if((string)shortcut.Description!=Marker||String.IsNullOrEmpty(target)||!Regex.IsMatch(args??"",@"^--startup [A-F0-9]{64}$"))
    throw new IOException("启动文件夹中有同名的其他快捷方式，已保留，未作改动。");
  }finally{Release(item);Release(shell);}
 }
 internal string Read(out string args){
  args=null;
  if(file==null)throw new IOException("未找到当前用户的启动文件夹。");
  if(!File.Exists(file))return null;
  if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException("启动项为重解析点，未改动。");
  string target;Access(file,null,out target,out args);return target;
 }
 internal bool Same(string path){return String.Equals(path,exe,StringComparison.OrdinalIgnoreCase);}
 internal bool Approved(string token,Profile p){
  if(token==null||token!=Approval(p))return false;
  string args;return Same(Read(out args))&&args=="--startup "+token;
 }
 internal void Save(Profile p,string expected){
  string args;var prior=Read(out args);string token=Approval(p);
  if(!String.Equals(prior,expected,StringComparison.OrdinalIgnoreCase))throw new IOException("启动项已变化，请重试。");
  if(Same(prior)&&args=="--startup "+token)return;
  string temp=Path.Combine(Path.GetDirectoryName(file),"MYD-"+Guid.NewGuid().ToString("N")+".lnk");
  try{
   string target,a;Access(temp,token,out target,out a);
   Access(temp,null,out target,out a);
   if(!Same(target)||a!="--startup "+token)throw new IOException("启动项校验失败。请将 EXE 放在较短的本地路径。");
   if(Read(out a)!=prior||args!=a)throw new IOException("启动项已变化，请重试。");
   if(prior==null)File.Move(temp,file);else File.Replace(temp,file,null);
   if(!Approved(token,p))throw new IOException("启动项未能正确保存。");
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 internal void Disable(){
  string args;string prior=Read(out args);if(prior==null)return;
  if(!Same(prior))throw new IOException("启动项指向其他版本，未删除。");
  File.Delete(file);
  if(File.Exists(file))throw new IOException("启动项仍然存在。");
 }
}
partial class Desk {
 internal readonly StartupLink startup;
 ToolStripMenuItem startupMenu;
 bool startupOn;string startupIssue="",otherVersion;
 internal void ReadStartup(){
  startupIssue="";startupOn=false;otherVersion=null;
  try{string args;var target=startup.Read(out args);startupOn=startup.Same(target);if(!startupOn)otherVersion=target;}
  catch(Exception e){startupIssue=e.Message;}
  if(startupMenu!=null){startupMenu.Checked=startupOn;startupMenu.Text=otherVersion==null?"开机自启动":"切换自启动到当前版本";}
  Invalidate();
 }
 internal void ToggleStartup(){
  ReadStartup();
  if(startupIssue!="")throw new IOException(startupIssue);
  try{
   if(startupOn){
    startup.Disable();Notify("开机自启动已关闭。本次运行不受影响。");
   }else{
    string msg=otherVersion==null?"":"现有启动项指向\n"+otherVersion+"\n将切换到当前版本。\n\n";
    if(!Confirm(msg+"登录 Windows 后自动启动并收到托盘？\n"+startup.exe+"\n\n仅对当前用户生效。已确认的全局规则将按保存的状态加载。关闭开关可移除启动项。"))return;
    startup.Save(state,otherVersion);Notify("已添加到当前用户的启动文件夹。下次登录后从托盘打开。");
   }
  }finally{ReadStartup();}
 }
 void SyncStartup(){
  if(!startupOn)return;
  try{startup.Save(state,startup.exe);}
  catch(Exception e){Info("规则已保存，但启动项未同步。登录时可能需重新确认规则。\n"+e.Message);ReadStartup();}
 }
 void StartupButton(){
  float x=W-784;
  bool hot=Add("开机自启动",x,31,193,50,ToggleStartup);
  Box(x,31,193,50,12,hot?pale:paper,startupOn?teal:line,1.2f);
  Txt(startupIssue!=""?"启动项异常":otherVersion!=null?"切换启动项":"开机自启动",x+8,56,117,19,startupIssue!=""?danger:startupOn?teal:ink,false,1);
  Box(x+132,42,48,28,14,startupOn?teal:C(0x98a3b0));Dot(x+(startupOn?166:146),56,10,paper);
 }
}
