using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

sealed class Diagnostic {
 public string severity{get;set;}
 public string label{get;set;}
 public string reason{get;set;}
 public string[] steps{get;set;}
 public object[] candidates{get;set;}
 public bool managerActive{get;set;}
 public int hits{get;set;}
 public string manager{get;set;}
 public bool ownerConfirmed{get;set;}
 public ProcessInfo receiver{get;set;}
 public Observation observation{get;set;}
 internal static string Scope(Binding b){
  string s=b.scope??"";
  if(b.off||s=="模块已关闭")return "disabled";
  if(s.StartsWith("应用内")||s=="窗口内配置"||s=="浏览器内"||s=="本地配置")return "local";
  if(s.StartsWith("全局候选"))return "conditional";
  if(s.StartsWith("全局")||s.StartsWith("模块")||s=="启动热键"||b.kind=="cmd"||b.kind=="pt")return "global";
  return "unknown";
 }
 internal static string Running(Inventory inv,Binding b){
  if(String.IsNullOrEmpty(b.process))return "unknown";
  return inv.processes.Contains(b.process)?"running":inv.processErrors.Contains(b.process)?"unknown":"not_detected";
 }
 internal static string Grade(Inventory inv,Row r,Rule rule,bool live){
  var enabled=r.items.Where(b=>Scope(b)!="disabled").ToArray();
  var global=enabled.Where(b=>Scope(b)=="global").ToArray();
  bool inUse=r.error==1409;
  bool manager=live&&rule!=null&&!rule.Dormant&&(!Desk.IsOn(rule,r.key)||rule.New==r.key);
  int running=global.Where(b=>Running(inv,b)=="running").Select(b=>b.process).Distinct(StringComparer.OrdinalIgnoreCase).Count();
  if(running>=2||manager&&(inUse||running>0))return "high";
  if(global.Length>1||manager&&enabled.Length>0||enabled.Length>1&&enabled.Any(b=>Scope(b)!="local")
    ||inUse&&enabled.Any(b=>Scope(b)=="local")||global.Length==1&&r.system!=""&&inUse)return "medium";
  if(enabled.Length>1)return "low";
  if(r.error!=0&&r.error!=1409||inUse&&global.Length==0)return "unknown";
  return "none";
 }
 internal static string Label(string s){
  return s=="high"?"高风险":s=="medium"?"需排查":s=="low"?"局部重复":s=="unknown"?"待核实":"未见冲突";
 }
 internal static Diagnostic Build(Inventory data,Row r,Rule rule,bool paused,bool live,int hits,Observation obs=null){
  var d=new Diagnostic{severity=Grade(data,r,rule,live&&!paused),managerActive=live&&!paused,hits=hits,observation=obs};
  d.label=Label(d.severity);d.receiver=obs==null?null:obs.receiver;
  d.ownerConfirmed=d.receiver!=null;
  d.candidates=r.items.Select(b=>(object)new{id=Cli.BindingId(b),b.app,b.action,scope=Scope(b),state=Running(data,b),pids=data.Pids(b),source=b.path}).ToArray();
  var facts=new List<string>();var steps=new List<string>();
  if(obs!=null){
   facts.Add(obs.Summary());
   if(obs.consumed&&obs.managerHits==0)steps.Add("检测到其他处理器阻止传递。逐个暂停重映射、截图或启动器的快捷键功能后再测，确认哪一项导致变化。");
   if(obs.receiver!=null)steps.Add("先检查 "+obs.receiver.exe+" 的快捷键设置，修改后重启该程序并重新检测。");
   else if(!obs.pressed&&obs.managerHits==0)steps.Add("未捕获目标组合，请核对修饰键、键盘布局和前台窗口的权限，再按住目标组合约半秒。");
   else if(obs.foreground!=null)steps.Add("窗口切换只是响应线索。手动退出该应用再重新扫描，检查占用是否释放。");
  }
  d.manager=rule==null?"no_rule":paused?"paused":!live?"offline":!Desk.IsOn(rule,r.key)?"block":rule.New==r.key?"remap":"pass";
  if(rule!=null&&rule.Dormant){
   d.manager="temporary_stopped";d.managerActive=false;facts.Add("临时规则已停止。打开管家并选择临时生效可再次启用。");
  }else if(rule!=null&&rule.Scope!=null){
   var policy=rule.Scope;d.manager=policy.Paused?"scope_disabled":paused?"paused":!live?"offline":"scope_"+policy.Mode;
   facts.Add("前台应用范围为"+policy.Summary+"。"+(policy.Paused?"此过滤已停用。":paused?"所有规则已暂停。":!live?"引擎未运行。":"累计拦截 "+hits+" 次。"));
   steps.Add("按下快捷键前先切换到目标窗口。放行只表示管家不拦截，其他软件已注册的全局热键仍可能响应。");
  }else if(d.manager=="block"||d.manager=="remap"){
   facts.Add((d.manager=="block"?"管家已设置拦截":"管家将此键转发到 "+Key.Name(rule.Old))+"，累计命中 "+hits+" 次。");
   steps.Add(hits==0?"若实测仍未命中，请检查前台权限和其他重映射工具，再用“重启拦截”复测。":"如需排除管家影响，先暂停规则，再手动复测。");
  }else if(d.manager=="paused"||d.manager=="offline"){
   facts.Add(paused?"管家规则已暂停。":"已有规则，但拦截引擎未运行。");
   steps.Add(paused?"要让管家接管按键，请恢复规则。":"打开管家确认启用规则，再核对命中次数。");
  }else facts.Add(rule==null?"管家没有拦截此键的规则。":"管家当前放行此键。");
  var active=r.items.Where(b=>Scope(b)=="global").ToArray();
  int local=r.items.Count(b=>Scope(b)=="local");
  facts.Add("系统探测为"+r.State+"。全局配置 "+active.Length+" 项，应用内 "+local+" 项。");
  if(r.system!="")facts.Add("系统也使用该组合，"+r.system+"。");
  if(active.Length==0&&r.items.Any(b=>Scope(b)=="disabled"))facts.Add("已关闭的绑定不参与冲突计算。");
  if(active.Length>1){
   facts.Add("多项全局配置使用同一组合，实际响应可能随启动顺序变化。");
   steps.Add("保留需要的绑定。对其他来源逐项调整，避免用全局拦截影响所有应用。");
  }
  if(active.Length==1&&local>0||active.Length==0&&local>0&&r.error==1409)steps.Add("全局占用可能先于应用内快捷键响应。分别在目标窗口和其他窗口测试，并检查全局绑定。");
  if(local>0&&active.Length==0&&r.error==0)steps.Add("应用内绑定通常仅在窗口聚焦时生效。切换前台应用复测，再决定是否修改。");
  if(active.Any(b=>b.app=="PowerToys Keyboard Manager"))steps.Add("打开 PowerToys 的键盘管理器，检查“重新映射快捷键”中的全局和指定应用规则。");
  if(active.Any(b=>AppSwitch.Moves(b)))steps.Add("退出 PowerToys 和相关模块，在“仅此软件”中选准模块，用“移开原键”指定替代键。");
  if(active.Any(b=>AppSwitch.Can(b)&&!AppSwitch.Moves(b)))steps.Add("退出目标软件，在“仅此软件”点“关闭绑定”或“修改原绑定”，保留备份。");
  if(r.items.Any(b=>Scope(b)!="disabled"&&!AppSwitch.Can(b)))steps.Add("只读来源请在原软件的快捷键设置中修改。可查看下方配置路径。");
  if(r.error==1409&&d.receiver==null)steps.Add("已注册也可能是系统保留。请实测响应，不能单凭配置或运行状态认定占用者。");
  if(r.error==0&&active.Length>0)steps.Add("可注册仍可能存在应用钩子、重映射或未运行的模块。检查模块开关和应用设置。");
  if(!Key.Allow(r.key))steps.Add("此键受保护或不适合全局映射。请在系统或原应用内修改。");
  steps.Add("修改后重启相关应用并重新扫描。更新软件前可保存快照，之后用“快照对比”检查变化。");
  d.reason=String.Join(" ",facts);d.steps=steps.Distinct().ToArray();return d;
 }
 internal string Report(Inventory data,Row r){
  string body=Key.Name(r.key)+"    ·    "+label+"\n\n"+reason+"\n\n建议步骤\n"+
   String.Join("\n",steps.Select((s,i)=>(i+1)+". "+s));
  foreach(var b in r.items){
   var ids=data.Pids(b);
   body+="\n\n"+b.app+" · "+b.action+"    "+b.scope+"\n"+(b.off?"已关闭或移开":ids.Length>0?"候选进程 "+Software.Executable(b)+"  PID "+String.Join(", ",ids):Running(data,b)=="unknown"?"进程状态未知":"未检测到对应进程")+"\n"+b.path;
  }
  if(observation!=null)body+="\n\n消息诊断    "+observation.trace;
  return body;
 }
}
sealed class ProcessInfo {
 public int pid{get;set;}
 public string exe{get;set;}
 public string path{get;set;}
 internal static ProcessInfo Get(int pid){
  if(pid<=0)return null;
  try{using(var p=Process.GetProcessById(pid)){
   if(p.SessionId!=Process.GetCurrentProcess().SessionId)return null;
   var result=new ProcessInfo{pid=pid,exe=p.ProcessName+".exe"};
   try{result.path=p.MainModule.FileName;}catch{}
   return result;
  }}catch{return null;}
 }
 public override string ToString(){return exe+"  PID "+pid+(path==null?"":"\n"+path);}
}

sealed class Observation {
 public bool pressed{get;set;}
 public bool monitored{get;set;}
 public bool consumed{get;set;}
 public ProcessInfo receiver{get;set;}
 public ProcessInfo foreground{get;set;}
 public int managerHits{get;set;}
 public string trace{get;set;}
 public int probeBefore{get;set;}
 public int probeAfter{get;set;}
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int v);
 static bool Down(int v){return GetAsyncKeyState(v)<0;}
 static int Front(){int pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);return pid;}
 internal static void Validate(int key){
  if(!Key.Allow(key))throw new CliError(4,"实测仅支持允许改键的组合。普通文字、锁屏、退出等保护键不可实测。");
 }
 internal static Observation Watch(int key,int seconds,Func<int> counter,Func<bool> cancelled){
  Validate(key);
  var o=new Observation{probeBefore=Key.Probe(key)};
  using(var trace=new Receipt(key))using(var check=new ChordTest(key)){
   o.monitored=check.Available;
   int own=Process.GetCurrentProcess().Id;
   int before=counter(),front=Front(),v=key&255;bool released=!Down(v);
   var watch=Stopwatch.StartNew();long seen=-1;
   while(watch.ElapsedMilliseconds<seconds*1000&&!cancelled()){
    check.Pump();o.consumed=check.Stopped;
    bool down=Down(v);
    if(!down)released=true;
    int hits=counter()-before;
    if(hits>0)o.managerHits=hits;
    if(!o.pressed){
     int mask=(Down(18)?1:0)|(Down(17)?2:0)|(Down(16)?4:0)|(Down(91)||Down(92)?8:0);
     if(check.Seen||o.managerHits>0||released&&down&&mask==(key>>8)||trace.Pid>0){
      o.pressed=true;seen=watch.ElapsedMilliseconds;
     }else{int pid=Front();if(pid>0)front=pid;}
    }
    if(o.pressed){
     int pid=Front();
     if(pid>0&&pid!=front&&pid!=own&&o.foreground==null)o.foreground=ProcessInfo.Get(pid);
     if(watch.ElapsedMilliseconds-seen>1800)break;
    }
    Thread.Sleep(12);
   }
   check.Dispose();trace.Stop();o.receiver=ProcessInfo.Get(trace.Pid);o.trace=trace.Status;
   if(o.receiver!=null)o.pressed=true;
  }
  o.probeAfter=Key.Probe(key);return o;
 }
 internal string Summary(){
  var parts=new List<string>();
  if(receiver!=null)parts.Add("观察到该组合的 WM_HOTKEY 接收进程 "+receiver+"。");
  else parts.Add(pressed?"检测到目标组合，未能核实系统热键接收进程。":"本轮未观察到目标组合，原因未确定。");
  if(consumed)parts.Add(managerHits>0?"本轮管家规则命中，按键在处理链中被拦截。":"目标键在处理链中被拦截，未看到管家命中，无法仅凭这次返回值识别拦截程序。");
  if(!monitored)parts.Add("本轮无法检查按键处理链。");
  if(managerHits>0)parts.Add("本轮管家命中 "+managerHits+" 次。");
  if(foreground!=null)parts.Add("按键后切换到 "+foreground+"，仅为窗口响应线索。");
  if(probeBefore==1409&&probeAfter==0)parts.Add("本轮结束时占用已释放。");
  return String.Join("\n",parts);
 }
}
