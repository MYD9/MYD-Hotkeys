using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Map=System.Collections.Generic.Dictionary<string,object>;

partial class Inventory {
 internal readonly Dictionary<string,int[]> pids=new Dictionary<string,int[]>(StringComparer.OrdinalIgnoreCase);
 internal readonly List<string> scannedFiles=new List<string>();
 internal readonly HashSet<string> processErrors=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 internal void InspectProcesses(){
  foreach(var n in rows.Values.SelectMany(r=>r.items).Select(b=>b.process).Where(n=>!String.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase)){
   try{
    var found=Process.GetProcessesByName(n);
    try{
     int session=Process.GetCurrentProcess().SessionId;
     var list=new List<int>();
     foreach(var p in found)try{if(p.SessionId==session)list.Add(p.Id);}catch{processErrors.Add(n);}
     pids[n]=list.ToArray();if(list.Count!=0)processes.Add(n);
    }finally{foreach(var p in found)p.Dispose();}
   }catch{processErrors.Add(n);issues.Add(n+" 进程状态不可用");}
  }
 }
 internal int[] Pids(Binding b){
  int[] list;return !string.IsNullOrEmpty(b.process)&&pids.TryGetValue(b.process,out list)?list:new int[0];
 }
 // Remove JSONC comments and trailing commas only outside string literals.
 internal static string Jsonc(string raw){
  var s=new StringBuilder();bool inside=false;
  for(int i=0;i<raw.Length;i++){
   char c=raw[i];char n=i+1<raw.Length?raw[i+1]:'\0';
   if(inside&&c=='\\'){s.Append(c).Append(n);i++;continue;}
   if(c=='"')inside=!inside;
   if(!inside&&c=='/'&&n=='/'){while(i<raw.Length&&raw[i]!='\n')i++;s.Append(' ');continue;}
   if(!inside&&c=='/'&&n=='*'){
    int end=raw.IndexOf("*/",i+2,StringComparison.Ordinal);
    if(end<0)throw new InvalidDataException();i=end+1;s.Append(' ');continue;
   }
   if(!inside&&(c==']'||c=='}')){
    int j=s.Length-1;while(j>=0&&Char.IsWhiteSpace(s[j]))j--;
    if(j>=0&&s[j]==',')s.Remove(j,1);
   }
   s.Append(c);
  }
  return s.ToString();
 }
 static IEnumerable<Map> Items(object o){
  var a=o as System.Collections.IEnumerable;
  return a==null?Enumerable.Empty<Map>():a.Cast<object>().OfType<Map>();
 }
 internal void Editor(string file,string label,string exe){
  var entries=Store.Json().DeserializeObject(Jsonc(Store.Load(file)));
  foreach(var it in Items(entries)){
   string key=Get(it,"key").Trim(),command=Get(it,"command");
   if(command==""||command.StartsWith("-")||Regex.IsMatch(key,@"\s"))continue;
   int k=Key.Parse(key);
   Add(k,label,command,Get(it,"when")==""?"应用内":"应用内 · 条件生效",file,command,exe);
  }
 }
 internal void Terminal(string file,string label){
  var root=Store.Json().Deserialize<Map>(Jsonc(Store.Load(file)));
  var seen=new HashSet<string>();
  foreach(var group in new[]{"keybindings","actions"}){
   if(root==null||!root.ContainsKey(group))continue;
   foreach(var it in Items(root[group])){
    string id=Get(it,"id");
    if(id=="")id=Obj(it,"command")==null?Get(it,"command"):Get(Obj(it,"command"),"action");
    if(id==""||id=="unbound"||!it.ContainsKey("keys"))continue;
    foreach(string key in it["keys"] is string?new[]{Get(it,"keys")}:((it["keys"] as object[])??new object[0]).OfType<string>()){
     int k=Key.Parse(key);if(seen.Add(k+"|"+id))Add(k,label,id,"应用内",file,id,"WindowsTerminal");
    }
   }
  }
 }
 internal static int KeyList(string seq){
  int main=0,mask=0;
  foreach(var part in seq.Split(';')){
   int v;if(!int.TryParse(part,out v)||v<=0||v>255)return 0;
   if(v==16||v==160||v==161)mask|=4;
   else if(v==17||v==162||v==163)mask|=2;
   else if(v==18||v==164||v==165)mask|=1;
   else if(v==91||v==92)mask|=8;
   else if(main!=0)return 0;else main=v;
  }
  return main==0?0:main+256*mask;
 }
 internal void KeyboardManager(string file,bool disabled){
  var root=Read(file);
  foreach(string node in new[]{"remapShortcuts","remapShortcutsToText"}){
   var shortcuts=Obj(root,node);if(shortcuts==null)continue;
   foreach(string group in new[]{"global","appSpecific"}){
    if(!shortcuts.ContainsKey(group))continue;
    foreach(var m in Items(shortcuts[group])){
     string original=Get(m,"originalKeys");
     string target=Get(m,"targetApp");
     string scope=disabled?"模块已关闭":group=="global"?"全局重映射":"应用内 · "+target;
     int key=KeyList(original);if(key==0||Get(m,"originalKeys").Contains(","))continue;
     Add(key,"PowerToys Keyboard Manager",group=="global"?"快捷键映射":"指定应用映射",scope,file,node+"."+group+"."+original+"."+target,"PowerToys.KeyboardManagerEngine");
    }
   }
  }
 }
 internal void Obs(string file){
  bool section=false;
  foreach(string line in Store.Load(file).Split('\n')){
   string row=line.Trim();if(row.StartsWith("[")){section=row=="[Hotkeys]";continue;}
   int eq=row.IndexOf('=');if(!section||eq<1)continue;
   Map item=Store.Json().Deserialize<Map>(row.Substring(eq+1));if(item==null||!item.ContainsKey("bindings"))continue;
   foreach(var k in Items(item["bindings"])){
    string name=Get(k,"key");if(!name.StartsWith("OBS_KEY_"))continue;
    int v=Key.Parse(name.Substring(8));if(v==0)continue;
    int mask=(Get(k,"control")=="True"?2:0)|(Get(k,"shift")=="True"?4:0)|(Get(k,"alt")=="True"?1:0)|(Get(k,"command")=="True"?8:0);
    Add(mask*256+v,"OBS Studio",row.Substring(0,eq),"全局候选 · 场景与焦点设置可能限制",file,row.Substring(0,eq),"obs64");
   }
  }
 }
 void Extra(Map switches){
  foreach(var app in new[]{"Code","Code - Insiders","Cursor","Windsurf","VSCodium"}){
   string root=Path.Combine(roaming,app,"User");
   string label=app=="Code"?"VS Code":app=="Code - Insiders"?"VS Code Insiders":app;
   string exe=app=="Code - Insiders"?"Code - Insiders":app;
   string file=Path.Combine(root,"keybindings.json");
   Try(file,()=>Editor(file,label,exe));
  }
  foreach(var dir in new[]{"Microsoft.WindowsTerminal_8wekyb3d8bbwe","Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe",""}){
   string file=dir==""?Path.Combine(local,"Microsoft","Windows Terminal","settings.json"):Path.Combine(local,"Packages",dir,"LocalState","settings.json");
   Try(file,()=>Terminal(file,dir.Contains("Preview")?"Windows Terminal Preview":"Windows Terminal"));
  }
  string settings=Path.Combine(pt,"Keyboard Manager","settings.json");string config="default";
  Try(settings,delegate{
   string name=Get(Obj(Obj(Read(settings),"properties"),"activeConfiguration"),"value");
   if(name!=""&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0&&name!="."&&name!="..")config=Path.GetFileNameWithoutExtension(name);
  });
  string path=Path.Combine(pt,"Keyboard Manager",config+".json");
  Try(path,()=>KeyboardManager(path,Get(switches,"Keyboard Manager")=="False"||Get(switches,"KeyboardManager")=="False"));
  string obs=Path.Combine(roaming,"obs-studio","basic","profiles");
  Try(obs,delegate{
   foreach(var dir in Directory.GetDirectories(obs).Take(60)){
    if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
    string file=Path.Combine(dir,"basic.ini");Try(file,()=>Obs(file));
   }
  });
 }
}
