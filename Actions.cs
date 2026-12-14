using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text;
partial class Desk {
 Binding follow;
 internal void FocusBinding(Binding b){
  if(b==null||inv==null)return;
  int row=shown.FindIndex(t=>t.key==b.key);
  if(row<0){appFilter="";query.Visible=true;query.Text=Key.Name(b.key);SetMode(7);row=shown.FindIndex(t=>t.key==b.key);}
  if(row<0)return;
  SelectIndex(row);
  int pos=Current.items.FindIndex(t=>t.path==b.path&&t.field==b.field);
  if(pos>=0)source=pos;
  Invalidate();
 }
 internal int Suggest(){
  foreach(int v in new[]{120,121,119,118,117,116,115,114,113,112,74,75,81,90,71}){
   int k=1792+v;
   if(inv.rows[k].error==0&&inv.rows[k].items.Count==0&&RuleFor(k)==null&&Key.Probe(k)==0)return k;
  }
  return 0;
 }
 void CheckField(Binding b){
  if(b.kind=="ev"&&!b.off&&inv.rows.Values.Any(r=>r.items.Any(t=>t.off&&t.path==b.path&&t.field==b.field)))
   throw new Exception("该功能已有一组按键关闭。请先从“已关闭或移开”恢复该项，再修改同一功能的其他绑定。");
 }
 void AppToggle(){
  var b=Selected;if(loading||!AppSwitch.Can(b))return;
  if(b.origin!=0){var original=inv.rows[b.origin].items.FirstOrDefault(t=>t.path==b.path&&t.field==b.field&&t.off);FocusBinding(original);return;}
  if(RuleFor(b.key)!=null||b.moved!=0&&RuleFor(b.moved)!=null)throw new Exception("该键还涉及全局规则。请先在上方选择“解除规则”，否则其他应用也会受影响。");
  CheckField(b);bool move=AppSwitch.Moves(b);int target=0;
  if(!b.off&&move){
   target=Picker.Ask(this,b.key,true,Suggest());if(target==0)return;
   if(inv.rows[target].items.Count!=0||RuleFor(target)!=null)throw new Exception("替代键已有软件配置或管家规则，请选择其他组合。");
  }
  var op=b.off?"恢复 "+Key.Name(b.key):move?"移开 "+Key.Name(b.key)+"  →  "+Key.Name(target):"关闭 "+Key.Name(b.key);
  string hint=b.off?"恢复后，若其他软件占用了此键，仍可能发生冲突。":move?"该模块可能重置空键，将改用上面选定的替代键。可从原键处恢复。":"仅清空此项绑定，可在原键处重新启用。";
  string stop=b.kind=="link"?"快捷方式可能需要重新登录。":"请在确认前从托盘退出 "+(move?"PowerToys 和对应模块":b.app)+"，写入后再启动。";
  if(!Confirm(op+"\n"+b.app+" · "+b.action+"\n"+b.path+"\n\n"+hint+"\n只改所选配置项，退出管家后仍然保留。原文件旁会生成 .bak 备份。\n\n"+stop))return;
  var e=b.off?AppSwitch.Enable(b):AppSwitch.Disable(b,target);
  edits.Push(e);follow=b;
  Info("已核对写入结果。"+(b.kind=="link"?"如未生效，请重新登录。":"请重新启动对应软件，再点“重新扫描”核对。")+"\n\n请保留原文件旁的恢复备份。\n"+e.bak);
  Scan();
 }
 internal Inventory inv;
 internal Profiles profiles;
 internal Profile state=new Profile();
 internal List<Rule> rules{get{return state.Rules;}}
 bool paused{get{return state.Paused;}}
 Dictionary<string,string> baseline{get{return state.Snapshot;}}
 string baselineTime{get{return state.SnapshotTime;}}
 int diffCount;
 bool loading;
 readonly Stack<Edit> edits=new Stack<Edit>();
 readonly Engine engine=new Engine();
 void Notify(string s){status=s;Invalidate();}
 void Info(string s){Notice.ShowText(this,"MYD 快捷键管家",s);}
 bool Confirm(string s){return Notice.ShowText(this,"请确认操作",s,true);}
 void HideTray(){Hide();tray.ShowBalloonTip(1800,"快捷键管家","双击托盘图标恢复窗口，右键可以暂停或退出。",ToolTipIcon.Info);}
 void Reveal(){if(Resident){Resident=false;timer.Start();Scan();}ShowInTaskbar=true;Show();WindowState=FormWindowState.Normal;Activate();}
 internal bool LoadState(string loginToken){
  try{
   state=profiles.Read();
   bool auto=loginToken!=null&&startup.Approved(loginToken,state);
   if(loginToken!=null&&!auto)Reveal();
   if(auto)SleepTemporary(state);
   if(rules.Count>0&&!paused){
    state.Paused=!auto&&!Confirm("发现同目录保存的 "+rules.Count+" 条规则，其中后台常驻 "+rules.Count(v=>v.Background)+" 条。确认后临时规则也会启用。仅在信任此文件时启用。\n\n"+string.Join("\n",rules.Take(10))+"\n\n取消后以暂停状态打开。");
    if(!paused)engine.Apply(rules);
   }
   if(loginToken!=null&&!auto&&!paused&&startupOn)SyncStartup();
   return auto;
  }catch(Exception e){state.Paused=true;if(loginToken!=null)Reveal();Info("配置未启用，请检查文件或恢复备份。\n"+e.Message);return false;}
 }
 internal void FinishScan(Inventory data){
  var prior=follow??Selected;follow=null;inv=data;subtitle=String.Format("已扫描 {0:N0} 组   ·   {1} 组已注册或保留   ·   {2} 条配置",inv.rows.Count,inv.rows.Values.Count(r=>r.error==1409),inv.rows.Values.Sum(r=>r.items.Count));
  diffCount=inv.rows.Values.Count(Diff);RefreshRows();
  if(prior!=null&&Current!=null&&Current.key==prior.key&&mode!=8&&(appFilter==""||appFilter==Software.Group(prior)))FocusBinding(prior);
  if(inv.issues.Count>0)Notify(inv.issues.Count+" 项来源读取异常，详情见帮助。");
 }
 internal async void Scan(){
  if(loading)return;loading=true;Invalidate();
  try{var d=await Task.Run(()=>{var i=new Inventory();i.Scan();return i;});if(!IsDisposed)FinishScan(d);}
  catch(Exception e){if(!IsDisposed)Info(e.Message);}finally{loading=false;if(!IsDisposed)Invalidate();}
 }
 internal static string Finger(Row r){return r.error.ToString()+"|"+string.Join("|",r.items.Select(x=>x.ToString()).OrderBy(x=>x));}
 bool Diff(Row r){string value;return baseline!=null&&(!baseline.TryGetValue(Key.Name(r.key),out value)||value!=Finger(r));}
 Rule RuleFor(int k){return rules.FirstOrDefault(x=>x.Old==k||x.New==k);}
 internal void ApplyProfile(Profile next,bool sync=true){
  if(Resident)SleepTemporary(next);
  next.Check();
  if(!next.Paused)engine.Apply(next.Rules);else engine.Dispose();
  try{profiles.Save(state,next);}catch{if(!paused)engine.Apply(rules);else engine.Dispose();throw;}
  foreach(var saved in next.Rules){backgroundChoice.Remove(saved.Old);backgroundChoice.Remove(saved.New);}
  state=next;if(sync)SyncStartup();tray.Text=paused?"MYD 快捷键管家 · 已暂停":"MYD 快捷键管家";
  if(inv!=null){diffCount=inv.rows.Values.Count(Diff);RefreshRows();}
 }
 void Commit(List<Rule> candidate){
  ApplyProfile(new Profile{Rules=candidate,Paused=candidate.Count>0&&paused,Snapshot=baseline,SnapshotTime=baselineTime});
  Notify(paused?"规则已保存，目前处于暂停状态。":"规则已保存。关闭窗口后仅后台常驻继续运行。");
 }
 void RestartRules(){
  if(paused||rules.Count==0)return;
  try{engine.Restart(rules);Notify("已重新加载全局规则。按一次目标组合，查看“本键命中”次数。");}
  catch{Invalidate();throw;}
 }
 void Toggle(){
  if(rules.Count==0){Notify("还没有全局规则。选中快捷键后可添加改键或禁用规则。");return;}
  ApplyProfile(new Profile{Rules=rules,Paused=!paused,Snapshot=baseline,SnapshotTime=baselineTime});
  Notify(paused?"所有全局规则均已暂停。":"全局规则已恢复。");
 }
 void SaveSnapshot(){
  if(inv==null||loading)return;
  if(baseline!=null&&!Confirm("用本轮扫描替换之前的比较快照？"))return;
  var d=inv.rows.Values.ToDictionary(r=>Key.Name(r.key),Finger);
  ApplyProfile(new Profile{Rules=rules,Paused=paused,Snapshot=d,SnapshotTime=DateTime.Now.ToString("MM-dd HH:mm")});
  Notify("快照已保存。更新后重新扫描，筛选“与快照不同”。");
 }
 void ExportProfile(){
  using(var d=new SaveFileDialog{Filter="快捷键管家配置 (*.json)|*.json",FileName="快捷键配置-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".json",DefaultExt="json",Title="导出全局规则、暂停状态与对比快照"}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;profiles.Export(d.FileName,state);Notify("已导出 "+rules.Count+" 条全局规则"+(baseline==null?"。":"和比较快照。"));}
 }
 void Import(bool recover){
  string f=profiles.previous;
  if(!recover||!File.Exists(f)){
   using(var d=new OpenFileDialog{Filter="快捷键管家配置 (*.json)|*.json",Title=recover?"暂无本地回退点，请选择配置备份":"导入管家配置或旧版规则",CheckFileExists=true}){
    if(d.ShowDialog(this)!=DialogResult.OK)return;f=d.FileName;}}
  var next=Profile.Parse(Store.Load(f),state);
  var summary=String.Join("\n",next.Rules.Take(8));
  if(!Confirm((recover?"恢复配置":"导入配置")+"    "+Path.GetFileName(f)+"\n\n全局规则  "+rules.Count+" → "+next.Rules.Count+" 条"+(next.Paused?"（暂停）":"（启用）")+"\n基准快照    "+(next.Snapshot==null?"无":next.SnapshotTime)+"\n"+summary+(next.Rules.Count>8?"\n…":"")+"\n\n确认替换管家规则和快照？其中后台常驻 "+next.Rules.Count(v=>v.Background)+" 条。会自动保留当前版本。请只导入可信文件。不会修改其他应用的配置。"))return;
  ApplyProfile(next);ResetSearch();if(rules.Count>0)SetMode(5);Notify((recover?"已恢复":"已导入")+"管家配置。如需撤回，点击“恢复配置”。");
 }
 void Help(){
  Info("左下角或托盘菜单可设置开机自启动。登录后收到托盘，移动或移除程序前请先关闭此选项。\n\n用搜索框右侧的“全部软件”筛选已识别的应用，也可搜索进程名、EXE 路径、软件名或功能，例如 Microsoft.CmdPal.UI.exe。点击搜索框下方按键可拼出组合，点“更多键”选择方向键、字母等。只选修饰键可筛选所有含它的组合。也可输入 Ctrl+Shift+D、Alt+空格 或软件名。Ctrl+F 搜索，Esc 清空，F5 重扫。滚轮或方向键浏览。悬停配置来源可查看路径。\n\n可注册仅表示本轮可临时注册。已注册可能包含系统保留。152 个虚拟键 × 16 种修饰组合，跳过调试保留 F12 系列。进程状态与配置仅供排查。\n\n下方“仅此软件”选择来源，在确认前退出目标软件。关闭绑定只改该项，重新启动软件后验证。保留 .myd-off- 备份以便重新启用。命令面板等使用“移开原键”，需选择替代键。退出管家后保留。上方全局放行开关影响全部软件。每次应用规则后可按一次目标键查看“本键命中”。未命中时可点“重启拦截”。命中后仍弹出时请在“仅此软件”调整绑定。命令面板也可在它的设置中修改激活快捷键。放行只表示管家不拦截。关闭只在规则运行时拦截，不会改写原应用。全局改键默认让新键触发原键，同时屏蔽原键。原键和新键可分别开关，改键关系会保留。禁用不释放注册，无法分离同键的两个应用。提权窗口、系统保护键和驱动可能不响应。点击生效方式选择临时生效、后台常驻或永久修改。关闭窗口停止临时规则，独立托盘进程仅运行后台规则。收到托盘保留当前会话。完全退出会停止全部运行时规则。临时设置保留，登录时不会自动启用。仅在启用规则时使用键盘钩子，不记录输入。\n\n修改或删除原绑定前先退出相关软件。只支持部分格式。当前会话可撤销，应用开关可跨会话恢复，其他修改重启后用 .bak 手动恢复。\n\n导出配置包含规则、暂停状态和已保存快照。恢复配置回到上次变更前。配置文件位于 EXE 旁。第三方程序原配置独立于管家配置。导出清单仅保存筛选结果。\n\n"+(inv==null?"":DateTime.Now.ToString("yyyy-MM-dd")+"    已检查 "+inv.links+" 个快捷方式\n"+string.Join("\n",inv.issues.Take(5))));
 }

 void SetRule(){
  if(Current==null)return;int k=Current.key;var prev=RuleFor(k);
  int next=Picker.Ask(this,k,false);if(next==0)return;
  var r=new Rule(k,next){Background=Chosen(k)};var list=rules.Where(x=>x!=prev).ToList();list.Add(r);Rule.Validate(list);
  if(!Confirm(r+"\n\n"+(prev==null?"":"将替换本键已有的规则。\n")+"影响当前桌面上的应用，可能同时影响应用内快捷键。原软件仍占用原键。"+(paused?"\n当前已暂停。":"")))return;
  Commit(list);
 }
 void Remove(){var r=RuleFor(Current.key);if(r!=null&&Confirm("解除这条全局规则？\n"+r))Commit(rules.Where(x=>x!=r).ToList());}
 void EditApp(bool changeKey){
  var b=Selected;if(b==null||b.off||b.origin!=0||loading)return;CheckField(b);int next=changeKey?Picker.Ask(this,b.key,true):0;if(changeKey&&next==0)return;
  if(RuleFor(b.key)!=null||next!=0&&RuleFor(next)!=null)throw new Exception("请先解除涉及这两个按键的管家规则。");
  if(!Confirm(b+"\n"+Key.Name(b.key)+"  →  "+Key.Name(next)+"\n"+b.path+"\n\n仅修改这一条绑定，在原文件旁保留 .bak 备份。重启对应应用后再验证。"))return;
  var e=Edit.Apply(b,next);edits.Push(e);
  Info("已写入，请重启相关软件。快捷方式变更可能需要重新登录。\n备份文件\n"+e.bak);Scan();
 }
 void Undo(){var e=edits.Peek();if(Confirm("恢复上次写入前的配置？\n"+e.path)){e.Undo();edits.Pop();Scan();}}
 void Export(){
  using(var d=new SaveFileDialog{Filter="文本文件|*.txt",FileName="快捷键清单-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt"}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;File.WriteAllLines(d.FileName,new[]{"快捷键\t系统探测\t配置线索\t规则"}.Concat(shown.Select(r=>Key.Name(r.key)+"\t"+r.State+"\t"+r.Summary+"\t"+RuleFor(r.key))),Encoding.UTF8);Notify("已导出当前筛选的 "+shown.Count+" 组。");}
 }
}
