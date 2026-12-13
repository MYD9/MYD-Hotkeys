using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using Map=System.Collections.Generic.Dictionary<string,object>;
class Binding {
 internal string app,action,scope,path,field,process,kind;
 internal int key,moved,origin;internal string recovery;
 internal bool off{get{return recovery!=null;}}
 public override string ToString(){return app+" · "+action+"（"+scope+"）";}
}
class Row {
 internal int key,error;internal string system="";
 internal List<Binding> items=new List<Binding>();
 internal string State {get{return error==0?"可临时注册":error==1409?"已注册 / 保留":error==-12?"调试保留":"探测异常 "+error;}}
 internal string Summary {get{return items.Count==0?(system==""?"尚未定位":system):string.Join("   /   ",items.Select(b=>b.app+" · "+b.action+(b.off?"（"+b.scope+"）":"")));}}
}
class Inventory {
 internal Dictionary<int,Row> rows=new Dictionary<int,Row>();
 internal List<string> issues=new List<string>();
 internal int links;
 internal HashSet<string> processes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 internal static string Get(Map o,string k){return o!=null&&o.ContainsKey(k)?Convert.ToString(o[k]):"";}
 internal static Map Obj(Map o,string k){return o!=null&&o.ContainsKey(k)?o[k] as Map:null;}
 internal static int Decode(Map x){
  int v;if(!int.TryParse(Get(x,"code"),out v)||v==0)return 0;
  return v+(Get(x,"ctrl")=="True"?512:0)+(Get(x,"shift")=="True"?1024:0)+(Get(x,"alt")=="True"?256:0)+(Get(x,"win")=="True"?2048:0);
 }
 internal void Add(int k,string app,string action,string scope,string path,string field="",string process="",string kind=""){
  if(!rows.ContainsKey(k))return;
  rows[k].items.Add(new Binding{app=app,action=action,scope=scope,path=path,key=k,field=field,process=process,kind=kind});
 }
 internal void Try(string path,Action action){
  try{if(File.Exists(path)||Directory.Exists(path))action();}catch(Exception e){issues.Add(Path.GetFileName(path)+" · "+e.GetType().Name);}
 }
 static Map Read(string path){return Store.Json().Deserialize<Map>(Store.Load(path));}
 static string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 static string roaming=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
 internal static string pt=local+@"\Microsoft\PowerToys";
 internal static string cmd=local+@"\Packages\Microsoft.CommandPalette_8wekyb3d8bbwe\LocalState\settings.json";
 internal static string snip=local+@"\Packages\45479liulios.17062D84F7C46_p7pnf6hceqser\LocalState\config.ini";
 internal static string st=roaming+@"\STranslate\Settings\HotkeySettings.json";
 internal static string everything=roaming+@"\Everything\Everything.ini";
 static string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
 static Dictionary<string,string> labels=new Dictionary<string,string>{
 {"OpenWindowHotkey","打开翻译窗口"},{"InputTranslateHotkey","输入翻译"},{"CrosswordTranslateHotkey","划词翻译"},{"ScreenshotTranslateHotkey","截图翻译"},{"ImageTranslateHotkey","图片翻译"},{"SilentOcrHotkey","静默 OCR"},{"OcrHotkey","OCR 识别"},{"OpenSettingsHotkey","打开设置"},{"OpenHistoryHotkey","历史记录"},{"HideInputHotkey","隐藏输入框"},{"ToggleColorThemeHotkey","切换主题"},{"ToggleTopmostHotkey","切换置顶"},{"SaveToVocabularyHotkey","存入生词本"},{"HistoryNavigePreviousHotkey","上一条历史"},{"HistoryNavigeNextHotkey","下一条历史"},{"AutoTranslateHotkey","自动翻译"},{"ReExecuteOcrHotkey","重新识别"},{"QrCodeHotkey","二维码"},{"SwitchImageHotkey","切换图片"}};
 internal static int Qt(int n){
  int v=n&0x1ffffff;
  if(v>=0x1000030&&v<=0x1000047)v=v-0x1000030+112;
  else if(v>=0x1000000)return 0;
  if(!(v>=48&&v<=57||v>=65&&v<=90||v==32||n%0x2000000>=0x1000030))return 0;
  return v+((n&0x2000000)!=0?1024:0)+((n&0x4000000)!=0?512:0)+((n&0x8000000)!=0?256:0)+((n&0x10000000)!=0?2048:0);
 }
 internal static string SnipValue(string text,string field){
  var m=Regex.Match(text,@"(?ms)^\[Hotkey\]\s*\r?\n(?<part>.*?)(?=^\[|\z)");
  var p=Regex.Match(m.Groups["part"].Value,@"(?m)^"+Regex.Escape(field)+@"=([^\r\n]*)");return p.Groups[1].Value;
 }
 void Apps(){
  Try(st,delegate{
   foreach(var x in Read(st)){
    string val=Get(x.Value as Map,"Key");if(val==""||val=="None")continue;int k=Key.Parse(val);
    bool global=Regex.IsMatch(x.Key,"^(OpenWindow|InputTranslate|CrosswordTranslate|ScreenshotTranslate|ImageTranslate|ReplaceTranslate|MouseHookTranslate|SilentOcr|SilentTts|Ocr|ClipboardMonitor)Hotkey$");
    Add(k,"STranslate",labels.ContainsKey(x.Key)?labels[x.Key]:x.Key,global?"全局配置":"窗口内配置",st,x.Key,"STranslate","st");
   }
   AppSwitch.Discover(this,st,"st","STranslate","STranslate",f=>labels.ContainsKey(f)?labels[f]:f);
  });
  Try(snip,delegate{
   string s=Store.Load(snip);
   foreach(var f in "snip paste hide switch snip_and_copy custom_snip".Split(' ')){
    string val=SnipValue(s,f);var nums=Regex.Matches(val,@"\d+").Cast<Match>().Select(t=>Int32.Parse(t.Value)).ToArray();
    if(nums.Length==0||nums.Any(n=>n!=nums[0]))continue;
    Add(Qt(nums[0]),"Snipaste",f=="snip"?"截图":f=="paste"?"贴图":f,"全局配置 · Qt 键值",snip,f,"Snipaste","snip");
   }
   AppSwitch.Discover(this,snip,"snip","Snipaste","Snipaste",f=>f=="snip"?"截图":f=="paste"?"贴图":f);
  });
  Map on=null;
  Try(pt+@"\settings.json",delegate{on=Obj(Read(pt+@"\settings.json"),"enabled");});
  Func<string,string> state=name=>Get(on,name)=="True"?"模块已启用":Get(on,name)=="False"?"模块已关闭":"模块配置";
  Try(cmd,delegate{Add(Decode(Obj(Read(cmd),"Hotkey")),"PowerToys 命令面板","打开面板",state("CmdPal"),cmd,"Hotkey","Microsoft.CmdPal.UI","cmd");AppSwitch.Discover(this,cmd,"cmd","PowerToys 命令面板","Microsoft.CmdPal.UI",f=>"打开面板");});
  Try(pt,delegate{
   foreach(string dir in Directory.GetDirectories(pt)){
    if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
    string app=Path.GetFileName(dir),file=dir+@"\settings.json";
    Try(file,delegate{
     var props=Obj(Read(file),"properties");if(props==null)return;
     foreach(var item in props){
      if(item.Key.StartsWith("Default"))continue;Map x=item.Value as Map;if(x==null)continue;
      x=Obj(x,"value")??x;if(!x.ContainsKey("ctrl"))continue;
      string title=app=="AlwaysOnTop"?"窗口置顶":app=="PowerToys Run"?"打开启动器":app=="Measure Tool"?"屏幕标尺":app=="Peek"?"文件预览":item.Key;
      string proc=app=="PowerToys Run"?"PowerToys.PowerLauncher":app=="Peek"?"PowerToys.Peek.UI":app=="Measure Tool"?"PowerToys.MeasureTool":app=="AlwaysOnTop"?"PowerToys.AlwaysOnTop":"";
      bool edit=app=="PowerToys Run"||app=="AlwaysOnTop"||app=="Measure Tool"||app=="Peek";
      Add(Decode(x),app.StartsWith("PowerToys")?app:"PowerToys "+app,title,state(app),file,item.Key,proc,edit?"pt":"");
     }
     if(app=="PowerToys Run"||app=="AlwaysOnTop"||app=="Measure Tool"||app=="Peek"){
      AppSwitch.Discover(this,file,"pt",app.StartsWith("PowerToys")?app:"PowerToys "+app,app=="PowerToys Run"?"PowerToys.PowerLauncher":app=="Peek"?"PowerToys.Peek.UI":app=="Measure Tool"?"PowerToys.MeasureTool":"PowerToys.AlwaysOnTop",f=>app=="PowerToys Run"?"打开启动器":app=="AlwaysOnTop"?"窗口置顶":app=="Measure Tool"?"屏幕标尺":"文件预览");
     }
    });
   }});
  Try(everything,delegate{
   foreach(Match x in Regex.Matches(Store.Load(everything),@"(?m)^(\w+)_keys=([0-9,]+)\r?$")){
    foreach(string s in x.Groups[2].Value.Split(',')){
     int i;if(!Int32.TryParse(s,out i))continue;
     int k=AppSwitch.EvKey(i);
     string n=x.Groups[1].Value;
     Add(k,"Everything",n=="file_copy_full_name_to_clipboard"?"复制完整路径":n=="search_edit_focus_search_edit"?"聚焦搜索栏":n.Replace('_',' '),"应用内",everything,n+"_keys","Everything",x.Groups[2].Value.Split(',').Count(z=>AppSwitch.EvKey(int.Parse(z))==k)==1?"ev":"");
    }}
   AppSwitch.Discover(this,everything,"ev","Everything","Everything",f=>f=="file_copy_full_name_to_clipboard_keys"?"复制完整路径":f.Substring(0,f.Length-5).Replace('_',' '));
  });
  string terminal=local+@"\Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json";
  Try(terminal,delegate{var list=Read(terminal)["keybindings"] as System.Collections.IEnumerable;foreach(Map x in list)Add(Key.Parse(Get(x,"keys")),"Windows Terminal",Get(x,"id"),"应用内",terminal);});
  string code=home+@"\.codex\keybindings.json";
  Try(code,delegate{foreach(var x in Store.Json().Deserialize<Map[]>(Store.Load(code)))Add(Key.Parse(Get(x,"key")),"Codex",Get(x,"command"),"本地配置",code);});
  foreach(string browser in new[]{"Edge","Chrome"}){
   var baseDir=local+(browser=="Edge"?@"\Microsoft\Edge\User Data\":@"\Google\Chrome\User Data\");
   Try(baseDir,delegate{
    foreach(string profile in Directory.GetDirectories(baseDir).Where(x=>Regex.IsMatch(Path.GetFileName(x),@"^(Default|Profile \d+)$"))){
     Map set=null;var seen=new HashSet<string>();
     foreach(var fn in new[]{"Secure Preferences","Preferences"}){
      string file=Path.Combine(profile,fn);
      Try(file,delegate{
       var o=Obj(Read(file),"extensions");set=Obj(o,"settings")??set;var commands=Obj(o,"commands");if(commands==null)return;
       foreach(var pair in commands){
        if(!pair.Key.StartsWith("windows:")||!seen.Add(pair.Key))continue;
        Map x=pair.Value as Map;string id=Get(x,"extension"),name=Get(Obj(Obj(set,id),"manifest"),"name");
        if(name.StartsWith("__MSG")||name=="")name="扩展 "+id.Substring(0,Math.Min(id.Length,8));
        Add(Key.Parse(pair.Key.Substring(8)),browser+" · "+name.Split(new[]{" - "},StringSplitOptions.None)[0],Get(x,"command_name"),Get(x,"global")=="True"?"全局配置":"浏览器内",file);
       }});
     }
    }});
  }
 }
 void Links(string dir,int depth){
  if(depth>9||String.IsNullOrEmpty(dir))return;
  Try(dir,delegate{
   foreach(var f in Directory.EnumerateFileSystemEntries(dir))Try(f,delegate{
    var attr=File.GetAttributes(f);if(((int)attr&0x401400)!=0)return;
    if((attr&FileAttributes.Directory)!=0){if(depth>0||dir!=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)&&dir!=Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory))Links(f,depth+1);return;}
    string ext=Path.GetExtension(f).ToLowerInvariant();if(ext!=".lnk"&&ext!=".url")return;
    int z=0;if(ext==".lnk"){
     byte[] b=new byte[76];using(var stream=File.OpenRead(f))if(stream.Read(b,0,76)!=76||BitConverter.ToInt32(b,0)!=76)return;z=BitConverter.ToUInt16(b,64);
    }else{var match=Regex.Match(Store.Load(f),@"(?im)^HotKey=(\d+)");int.TryParse(match.Groups[1].Value,out z);}
    if(ext==".lnk"&&z==0)AppSwitch.Discover(this,f,"link","快捷方式","",x=>Path.GetFileNameWithoutExtension(f));
    links++;if(z!=0)Add((z&255)+((z&256)!=0?1024:0)+(z&512)+((z&1024)!=0?256:0),"快捷方式",Path.GetFileNameWithoutExtension(f),"启动热键",f,"","",ext==".lnk"?"link":"");
   });
  });
 }
 internal void Scan(){
  for(int m=0;m<16;m++)foreach(int v in Key.names.Keys){
   int k=(m<<8)|v;rows.Add(k,new Row{key=k,error=Key.Probe(k)});
  }
  foreach(string item in "Alt+Space 活动窗口菜单|Win+E 文件资源管理器|Win+S 搜索|Win+V 剪贴板|Win+Tab 任务视图|Win+R 运行|Win+Shift+S 截图|Win+Shift+R 录屏|Win+L 锁定|Win+D 桌面|Win+I 设置|Win+X 快速链接|Win+A 快速设置|Win+G 游戏栏|Win+P 投影|Win+K 投放|Win+Space 切换输入法|Win+Z 贴靠布局|Win+H 语音输入|Ctrl+Shift+Esc 任务管理器|Ctrl+Alt+Delete 安全选项|Ctrl+Esc 开始菜单|Alt+Tab 切换窗口|Alt+F4 关闭窗口|Alt+PrintScreen 截取窗口".Split('|')){
   var a=item.Split(' ');rows[Key.Parse(a[0])].system="Windows · "+a[1];}
  Apps();
  foreach(var name in rows.Values.SelectMany(r=>r.items).Select(b=>b.process).Where(n=>!String.IsNullOrEmpty(n)).Distinct()){
   try{var found=Process.GetProcessesByName(name);if(found.Length>0)processes.Add(name);foreach(var p in found)p.Dispose();}catch{issues.Add("进程状态不可用");}
  }
  foreach(var n in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory,Environment.SpecialFolder.StartMenu,Environment.SpecialFolder.CommonStartMenu})Links(Environment.GetFolderPath(n),0);
 }
}
