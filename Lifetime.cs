using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;

// Saved templates and their current activation are deliberately separate.
partial class Desk {
 internal bool Resident,ExitAll;
 readonly HashSet<int> backgroundChoice=new HashSet<int>();
 internal bool Chosen(int key){
  var r=RuleFor(key);return r==null?backgroundChoice.Contains(key):r.Background;
 }
 internal void ChangeLifetime(int key,bool background){
  if(!Key.Allow(key))return;
  var old=RuleFor(key);
  if(old==null){
   if(background)backgroundChoice.Add(key);else backgroundChoice.Remove(key);
   Notify(Key.Name(key)+(background?" · 新建规则后，关闭窗口仍在后台运行。":" · 新建规则后，关闭窗口时停止。"));
   return;
  }
  if(old.Background==background&&!old.Dormant)return;
  var next=new Rule(old.Old,old.New){Background=background,Scope=old.Scope,AllowOriginal=old.AllowOriginal,DisableNew=old.DisableNew};
  Commit(rules.Select(r=>r==old?next:r).ToList());
  backgroundChoice.Remove(old.Old);backgroundChoice.Remove(old.New);
 }
 void PermanentMenu(float x){
  var b=Selected;
  if(!AppSwitch.Can(b)||loading){Info("该来源未提供可写绑定。请选择其他软件配置，或到原软件中修改。");return;}
  if(RuleFor(b.key)!=null){Info("该键已有运行时规则。请先解除规则，再修改所选软件的原绑定。");return;}
  bool move=AppSwitch.Moves(b);
  string title=b.app+" · "+b.action;
  var items=new List<string>{b.origin!=0?"查看原键":b.off?"恢复原键":move?"移开原键":"关闭绑定"};
  if(!b.off&&b.origin==0){items.Add("修改原绑定");if(!move)items.Add("删除原绑定");}
  MenuAt(items.Select(t=>t+"  ·  "+title),-1,x,429,i=>{
   if(Selected!=b||loading)return;
   if(i==0)AppToggle();else EditApp(i==1);
  });
 }
 void LifetimeButton(int key,float x,float y){
  var r=RuleFor(key);
  bool bg=Chosen(key),off=r!=null&&r.Dormant;
  bool hot=Add("lifetime",x,y,121,39,!testing?(Action)(()=>{
   var binding=Selected;
   MenuAt(new[]{"临时生效   ·   关闭窗口后停止","后台常驻   ·   关闭窗口后继续",
    AppSwitch.Can(binding)?"永久修改   ·   选择原绑定操作…":"永久修改   ·   此来源不可写"},off?-1:bg?1:0,x-48,y+43,i=>{
     if(Current==null||Current.key!=key||testing)return;
     if(i==2){if(Selected==binding)PermanentMenu(x-48);return;}
     if(!Key.Allow(key)){Info("保护按键不能添加运行时规则。");return;}
     ChangeLifetime(key,i==1);
    });
  }):null);
  Box(x,y,121,39,6,hot?softBlue:back,line,1.1f);
  Txt(off?"临时已停":bg?"后台常驻":"临时生效",x+3,y+19,91,17,bg?accent:ink,false,1);
  IconAt("down",x+103,y+20,15,secondary);
 }
 internal static void SleepTemporary(Profile p){
  foreach(var r in p.Rules)r.Dormant=!r.Background;
 }
 internal bool WantsResident{get{return !paused&&rules.Any(r=>r.Background&&(r.Scope==null||!r.Scope.Paused));}}
 internal void StartResident(string hash){
  state=profiles.Read();
  if(!WantsResident||StartupLink.Approval(state)!=hash)throw new InvalidDataException("后台规则与保存的配置不一致。");
  SleepTemporary(state);
  var handle=Handle;
  FormClosed+=delegate{Application.ExitThread();};
  tray.Text="MYD 快捷键管家 · 后台常驻";
  engine.Apply(rules);
  tray.Visible=true;
 }
 protected override void OnFormClosing(FormClosingEventArgs e){
  base.OnFormClosing(e);
  if(e.Cancel||ExitAll||Resident||e.CloseReason!=CloseReason.UserClosing||!WantsResident||!tray.Visible)return;
  try{
   if(testing)throw new Exception("请先结束实测。");
   Handoff.Transfer(state,engine);
  }catch(Exception ex){
   e.Cancel=true;
   try{engine.Apply(rules);}catch(Exception restore){state.Paused=true;Info("恢复规则失败，已暂停。\n"+restore.Message);}
   Info("后台交接失败，已保留窗口。请检查配置是否被外部更改。也可从托盘完全退出。\n"+ex.Message);
  }
 }
}

// A separate copy of this executable takes over only the approved background routes.
// No task, service, login shortcut or IPC files are created by closing the window.
static class Handoff {
 const string Prefix=@"Local\MYD-Hotkeys-211-";
 internal static void Transfer(Profile profile,Engine engine){
  string id=Guid.NewGuid().ToString("N"),name=Prefix+id;
  using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,name+"-ready"))
  using(var accept=new EventWaitHandle(false,EventResetMode.ManualReset,name+"-accept"))
  using(var started=new EventWaitHandle(false,EventResetMode.ManualReset,name+"-go"))
  using(var prepared=new EventWaitHandle(false,EventResetMode.ManualReset,name+"-prepared"))
  using(var process=Process.Start(new ProcessStartInfo(Application.ExecutablePath,
    "--resident "+id+" "+Process.GetCurrentProcess().Id+" "+StartupLink.Approval(profile)){
     UseShellExecute=false,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory,CreateNoWindow=true})){
   // Wait for verified startup. No second active hook until the old one stops.
   {
    var clock=Stopwatch.StartNew();
    while(!prepared.WaitOne(50)){
     if(process.HasExited||clock.ElapsedMilliseconds>7000)throw new IOException("无法启动后台进程。");
    }
    engine.Dispose();started.Set();clock.Restart();
    while(!ready.WaitOne(50)){
     if(process.HasExited||clock.ElapsedMilliseconds>7000)throw new IOException("后台进程未能就绪。");
    }
    accept.Set();
   }
  }
 }
 internal static int Receive(string[] args){
  try{
   Guid id;int pid;
   if(args.Length!=4||!Guid.TryParseExact(args[1],"N",out id)||!int.TryParse(args[2],out pid))return 2;
   string name=Prefix+id.ToString("N");
   using(var parent=Process.GetProcessById(pid))
   using(var gate=Mutex.OpenExisting(Agent.MutexId))
   using(var ready=EventWaitHandle.OpenExisting(name+"-ready"))
   using(var accept=EventWaitHandle.OpenExisting(name+"-accept"))
   using(var prepared=EventWaitHandle.OpenExisting(name+"-prepared"))
   using(var go=EventWaitHandle.OpenExisting(name+"-go")){
    if(parent.SessionId!=Process.GetCurrentProcess().SessionId||parent.Id==Process.GetCurrentProcess().Id||
       !String.Equals(parent.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))return 4;
    using(var window=new Desk(false,null,null,true)){
     prepared.Set();if(!go.WaitOne(7000))return 6;
     window.StartResident(args[3]);ready.Set();
     if(!accept.WaitOne(8000)||!parent.WaitForExit(12000))return 6;
     Agent.Listen(window);
     Application.Run();
     GC.KeepAlive(gate);
    }
   }
   return 0;
  }catch{return 5;}
 }
}
