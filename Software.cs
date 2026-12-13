using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

static class Software {
 internal static string Executable(Binding b){
  if(!string.IsNullOrWhiteSpace(b.process))return b.process+".exe";
  if(b.app.StartsWith("Edge ·"))return "msedge.exe";
  if(b.app.StartsWith("Chrome ·"))return "chrome.exe";
  if(b.app=="Windows Terminal")return "WindowsTerminal.exe";
  if(b.app=="Codex")return "Codex.exe";
  return "";
 }
 internal static string Group(Binding b){
  if(b.app.StartsWith("Edge ·"))return "Edge";
  if(b.app.StartsWith("Chrome ·"))return "Chrome";
  return b.app;
 }
 static string Aliases(Binding b){
  if(b.kind=="cmd")return "Command Palette CmdPal PowerToys.exe 微软命令面板 命令面板 搜索应用 文件和命令";
  if(b.app=="PowerToys Run")return "PowerLauncher 运行 启动器 PowerToys.exe";
  if(b.app.StartsWith("PowerToys "))return "PowerToys.exe";
  if(b.app=="Snipaste")return "截图 贴图";
  if(b.app=="STranslate")return "翻译";
  if(b.app=="Windows Terminal")return "终端 wt.exe";
  if(Group(b)=="Edge")return "Microsoft Edge";
  if(Group(b)=="Chrome")return "谷歌浏览器 Google Chrome";
  return "";
 }
 static string Flat(string s){
  return s.ToLowerInvariant().Replace(" ","").Replace("-","").Replace("_","").Replace(".","").Replace("·","");
 }
 internal static bool Match(Binding b,string raw){
  if(string.IsNullOrWhiteSpace(raw))return true;
  string text=raw.Trim().Trim('"').Replace('/','\\');
  if(text.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))text=text.Substring(text.LastIndexOf('\\')+1);
  string hay=Flat(b.app+"|"+Executable(b)+"|"+Aliases(b)+"|"+b.action+"|"+b.field+"|"+b.scope+"|"+Key.Name(b.key));
  string q=Flat(text);
  if(q.Length==0)return false;
  if(hay.Contains(q))return true;
  var a=text.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
  return a.Length>1&&a.All(t=>Flat(t).Length>0&&(hay.Contains(Flat(t))||Key.Parse(t)==b.key));
 }
}
partial class Desk {
 internal string appFilter="";
 internal void SetSoftware(string group){
  appFilter=group;mode=7;
  if(query.TextLength>0){int main;if(Compose.Read(query.Text,out main)==0&&main==0)query.Clear();}
  if(group==""&&query.TextLength==0)mode=0;
  RefreshRows();
 }
 internal int Preferred(Row r){
  int main;int mask=Compose.Read(query.Text,out main);
  bool text=mask==0&&main==0&&query.TextLength!=0;
  if(mode!=8&&appFilter==""&&!text)return 0;
  int index=r.items.FindIndex(b=>(mode!=8||b.off)&&(appFilter==""||Software.Group(b)==appFilter)&&(!text||Software.Match(b,query.Text)));
  if(index<0)index=r.items.FindIndex(b=>(mode!=8||b.off)&&(appFilter==""||Software.Group(b)==appFilter));
  return Math.Max(0,index);
 }
 bool Matches(Row r,string q,int mask,int main){
  bool typed=q!=""&&mask==0&&main==0;
  if(main!=0||mask!=0){if(!Compose.Match(r.key,mask,main))return false;}
  if(appFilter==""&&!typed)return true;
  bool rowMatch=typed&&(Key.Clean(Key.Name(r.key)).Contains(q)||Key.Clean(r.system).Contains(q));
  if(appFilter==""&&mode!=8&&(rowMatch||typed&&Rule.Search(RuleFor(r.key),query.Text)))return true;
  return r.items.Any(b=>(mode!=8||b.off)&&(appFilter==""||Software.Group(b)==appFilter)&&(!typed||rowMatch||Software.Match(b,query.Text)));
 }
 void AppsAt(float x){
  if(inv==null)return;
  var groups=inv.rows.Values.SelectMany(r=>r.items).GroupBy(Software.Group).OrderBy(g=>g.Key,StringComparer.CurrentCultureIgnoreCase).ToList();
  var labels=new List<string>{"全部软件"};var tags=new List<string>{""};
  foreach(var g in groups){
   string exe=Software.Executable(g.First());
   labels.Add(g.Key+(exe!=""&&!exe.Equals(g.Key+".exe",StringComparison.OrdinalIgnoreCase)?"   ·   "+exe:"")+"     "+g.Select(b=>b.key).Distinct().Count()+" 组");
   tags.Add(g.Key);
  }
  MenuAt(labels,tags.IndexOf(appFilter),x,238,i=>SetSoftware(tags[i]));
 }
 void SoftwareBox(){
  float x=searchEnd+13,w=171;
  bool hot=Add("appFilter",x,184,w,50,inv==null?null:(Action)(()=>AppsAt(x)));
  bool on=appFilter!="";
  Box(x,184,w,50,6,on?softBlue:hot?back:paper,on?accent:line,1.5f);
  string s=on?appFilter.Replace("PowerToys 命令面板","命令面板").Replace("PowerToys Run","PT Run"):"全部软件";
  Txt(s,x+6,209,w-36,19,ink,on,1);IconAt("down",x+w-22,209,19,ink);
 }
}
