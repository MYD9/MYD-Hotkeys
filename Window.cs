using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
partial class Desk:Surface {
 internal readonly TextBox query=new TextBox();
 internal int mode,index,source,first;
 readonly string[] filters={"常用与已登记","已注册或保留","七组关注键","多项配置同键","有软件配置","我的全局规则","与快照不同","全部组合","已关闭或移开"};
 List<Row> shown=new List<Row>();
 internal Row Current{get{return index>=0&&index<shown.Count?shown[index]:null;}}
 internal Binding Selected{get{return Current==null?null:Current.items.ElementAtOrDefault(source);}}
 float leftEnd,rightX,rightW,searchEnd,rowH,barTop,thumbY,thumbHeight;
 int visible;
 bool readyList,drag;
 float dragOffset;
 internal string status="",subtitle="正在扫描当前桌面…";
 readonly NotifyIcon tray=new NotifyIcon();
 readonly Timer timer=new Timer();
 readonly ToolTip tips=new ToolTip{AutoPopDelay=11000,InitialDelay=450};
 internal Desk(bool test=false,string dir=null,string loginToken=null){
  Text="MYD 快捷键管家 2.4";canSize=true;
  profiles=new Profiles(dir??AppDomain.CurrentDomain.BaseDirectory);
  var a=Screen.PrimaryScreen.WorkingArea;
  using(var dc=CreateGraphics())natural=Math.Max(.72f,dc.DpiX/144f);
  if(test)natural=1;
  float s=test?1:Math.Min(natural,Math.Min(a.Width*.94f/1536f,a.Height*.94f/1024f));
  MinimumSize=new Size(Math.Min(a.Width-12,920),Math.Min(a.Height-12,615));
  ClientSize=new Size((int)(1536*s),(int)(1024*s));MaximizedBounds=new Rectangle(0,0,a.Width,a.Height);
  query.BorderStyle=BorderStyle.None;query.BackColor=paper;query.ForeColor=ink;query.AccessibleName="搜索快捷键、软件、进程名或功能";
  query.MaxLength=1024;query.Visible=false;Controls.Add(query);
  query.TextChanged+=delegate{mode=query.Text.Length==0&&appFilter==""?0:7;RefreshRows();};
  query.LostFocus+=delegate{Invalidate();};query.GotFocus+=delegate{focus=-1;Invalidate();};
  ready=true;SizeUI();RoundBounds();
  startup=new StartupLink(test?dir:Environment.GetFolderPath(Environment.SpecialFolder.Startup),Application.ExecutablePath);
  ReadStartup();
  if(test)return;
  if(loginToken!=null){ShowInTaskbar=false;WindowState=FormWindowState.Minimized;}
  Activated+=delegate{ReadStartup();};
  tray.Icon=Icon;tray.Text="MYD 快捷键管家";tray.DoubleClick+=delegate{Reveal();};
  var menu=new ContextMenuStrip();menu.Items.Add("打开管家",null,(s1,e)=>Reveal());menu.Items.Add("暂停 / 恢复规则",null,(s1,e)=>Run(Toggle));
  startupMenu=new ToolStripMenuItem("开机自启动");startupMenu.Click+=delegate{Run(ToggleStartup);};
  menu.Items.Add(startupMenu);menu.Opening+=delegate{ReadStartup();};
  menu.Items.Add("退出并停止规则",null,(s1,e)=>Close());tray.ContextMenuStrip=menu;
  Shown+=delegate{
   tray.Visible=true;
   if(LoadState(loginToken))Hide();
   else if(loginToken!=null)Reveal();
   tray.Text=paused?"MYD 快捷键管家 · 已暂停":"MYD 快捷键管家";
   Scan();
  };
  int count=0;timer.Interval=400;timer.Tick+=delegate{if(engine.hits!=count){count=engine.hits;Invalidate();}if(engine.failed!=0){engine.failed=0;Notify("改键输入未成功，请检查目标窗口权限。");tray.ShowBalloonTip(3000,Text,status,ToolTipIcon.Warning);}};timer.Start();
 }
 Font searchFont;
 float natural=1;
 protected override void SizeUI(){
  scale=Math.Max(.4f,Math.Min(natural,Math.Min(ClientSize.Width/1480f,ClientSize.Height/1000f)));
  base.SizeUI();rightW=482+Math.Min(135,(W-1536)*.25f);rightX=W-43-rightW;leftEnd=rightX-61;searchEnd=leftEnd-416;
  barTop=H-158;visible=Math.Max(1,(int)Math.Floor((barTop-345)/64f));rowH=(barTop-350)/visible;
  if(searchFont==null||Math.Abs(searchFont.Size-20*scale)>.1f){var old=searchFont;query.Font=searchFont=new Font("Microsoft YaHei UI",20*scale,GraphicsUnit.Pixel);if(old!=null)old.Dispose();}
  query.SetBounds(Px(81),Px(173)-query.PreferredHeight/2,Px(searchEnd-142),query.PreferredHeight);
  Ensure();
 }
 void Ensure(){if(index<first)first=index;if(index>=first+visible)first=index-visible+1;first=Math.Max(0,Math.Min(first,shown.Count-visible));}
 internal void SelectIndex(int i){index=Math.Min(shown.Count-1,Math.Max(0,i));source=Current==null?0:Preferred(Current);Ensure();Invalidate();}
 internal void SetMode(int val){mode=val;RefreshRows();}
 internal void RefreshRows(){
  if(inv==null)return;
  int keep=Current==null?288:Current.key;
  string q=Key.Clean(query.Text);int main;int mask=Compose.Read(q,out main);
  shown=inv.rows.Values.Where(r=>{
   bool watch=Key.Watch.Contains(r.key),has=RuleFor(r.key)!=null;
   if(!(mode==0&&(r.error==1409||watch||has||r.items.Count>0)||mode==1&&r.error==1409||mode==2&&watch||mode==3&&r.items.Count(t=>!t.off)>1||mode==4&&r.items.Count>0||mode==5&&has||mode==6&&Diff(r)||mode==7||mode==8&&r.items.Any(v=>v.off)))return false;
   return Matches(r,q,mask,main);
  }).OrderBy(r=>Key.Watch.Contains(r.key)?Array.IndexOf(Key.Watch,r.key):RuleFor(r.key)!=null?7:r.key==324?8:r.items.Count>1?9:r.items.Count>0?10:r.error!=0?11:12).ThenBy(r=>r.key).ToList();
  first=0;SelectIndex(shown.FindIndex(r=>r.key==keep));readyList=true;
  if(mode==6&&baseline==null)Notify("请先保存一次快照，更新应用后重新扫描。");
  else {status="";Invalidate();}
 }
 void FocusSearch(){query.Visible=true;query.Focus();query.SelectAll();Invalidate();}
 void ResetSearch(){appFilter="";query.Clear();ActiveControl=null;query.Visible=false;SetMode(0);}
 protected override bool ProcessCmdKey(ref Message m,Keys k){
  if(k==(Keys.Control|Keys.F)){FocusSearch();return true;}
  if(k==Keys.Escape){ResetSearch();return true;}
  if(k==Keys.F5){Scan();return true;}
  if(k==Keys.F1){Help();return true;}
  if(k==Keys.Down||k==Keys.Up||k==Keys.PageDown||k==Keys.PageUp){SelectIndex(index+(k==Keys.Up?-1:k==Keys.Down?1:k==Keys.PageUp?-visible:visible));return true;}
  if(!query.Focused&&(k==Keys.Home||k==Keys.End)){SelectIndex(k==Keys.Home?0:shown.Count-1);return true;}
  if(query.Focused&&k==Keys.Enter){ActiveControl=null;if(query.Text.Length==0)query.Visible=false;return true;}
  return base.ProcessCmdKey(ref m,k);
 }
 protected override void HandleScroll(int d){first=Math.Max(0,Math.Min(first+d,shown.Count-visible));Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);float x=e.X/scale,y=e.Y/scale;if(query.TextLength==0&&!(x>=34&&x<=searchEnd&&y>=146&&y<=200))query.Visible=false;
  if(e.Button==MouseButtons.Left&&shown.Count>visible&&x>=leftEnd-14&&x<=leftEnd+5&&y>=335&&y<barTop-18){
   drag=true;dragOffset=y>=thumbY&&y<=thumbY+thumbHeight?y-thumbY:thumbHeight*.5f;Capture=true;MoveBar(y);}
 }
 void MoveBar(float y){float t=(y-dragOffset-336)/Math.Max(1,barTop-354-thumbHeight);first=(int)Math.Round(Math.Max(0,Math.Min(1,t))*(shown.Count-visible));Invalidate();}
 protected override void OnMouseMove(MouseEventArgs e){
  string prior=hovered;base.OnMouseMove(e);if(drag){MoveBar(e.Y/scale);return;}
  if(prior==hovered)return;
  string tip="";int i;
  if(hovered=="开机自启动")tip=startupIssue!=""?startupIssue:otherVersion!=null?"当前启动项指向 "+otherVersion:"登录 Windows 后自动运行并收到托盘。仅影响当前用户。";
  else if(hovered=="重启拦截")tip="重新加载当前全局规则，清零本轮计数。不会改写软件配置。";
  else if(hovered=="toggleKey")tip="只控制管家的全局放行。点击后切换放行或拦截，影响所有应用。";
  else if(hovered=="appFilter")tip="选择已识别的软件，也可以在搜索框输入名称、进程名或 EXE 路径。";
  else if(hovered=="appSwitch")tip="只改选中软件的这一项。确认前退出目标软件，保存后重开该软件。";
  else if(hovered.StartsWith("chip:"))tip="单击加入组合，再点取消。也可以继续键入字母。";
  else if(hovered=="sources"&&Selected!=null)tip=Selected+"\n"+Software.Executable(Selected)+"\n"+Selected.path;
  else if(hovered.StartsWith("row")&&int.TryParse(hovered.Substring(3),out i)&&i<shown.Count)tip=Key.Name(shown[i].key)+"  ·  "+shown[i].State+"\n"+shown[i].Summary;
  else if(hovered=="导出配置")tip="将规则、暂停状态和比较快照导出为一个 JSON 文件。";
  else if(hovered=="恢复配置")tip="恢复上次修改前的管家配置，保留当前版本用于撤回。";
  tips.SetToolTip(this,tip);
 }
 protected override void OnMouseUp(MouseEventArgs e){if(drag){drag=false;Capture=false;pressed="";}base.OnMouseUp(e);}
 protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)drag=false;}
 protected override void WndProc(ref Message m){
  if(m.Msg==0xa3&&m.WParam==(IntPtr)2){Maximize();m.Result=IntPtr.Zero;return;}base.WndProc(ref m);
 }
 void Maximize(){
  if(WindowState==FormWindowState.Normal){var sc=Screen.FromControl(this);var a=sc.WorkingArea;MaximizedBounds=new Rectangle(a.X-sc.Bounds.X,a.Y-sc.Bounds.Y,a.Width,a.Height);WindowState=FormWindowState.Maximized;}else WindowState=FormWindowState.Normal;
 }
 protected override void Dispose(bool disposing){if(disposing){timer.Dispose();tray.Dispose();engine.Dispose();tips.Dispose();}base.Dispose(disposing);if(disposing&&searchFont!=null){searchFont.Dispose();searchFont=null;}}
 void HeaderArea(){
  Box(3,3,W-6,104,0,paper);Line(3,107,W-3);
  Box(35,28,56,56,14,teal);IconAt("keyboard",63,56,36,paper);
  Txt("快捷键管家",112,39,430,29,ink,true);
  Txt(loading?"正在扫描当前桌面和软件配置…":subtitle,112,76,W-914,18,secondary);
  StartupButton();
  ButtonAt(paused?"恢复规则":"暂停规则",paused?"play":"pause",W-577,31,157,50,Toggle);
  ButtonAt("重新扫描","rescan",W-406,31,161,50,loading?null:(Action)Scan,1);
  Stroke(line,1.3f,W-212,37,W-212,72);
  Caption("min",W-166,()=>WindowState=FormWindowState.Minimized);Caption(WindowState==FormWindowState.Maximized?"normal":"max",W-107,Maximize);Caption("x",W-48,Close);
 }
 void Caption(string id,float x,Action fn){
  bool hot=Add(id,x-27,28,54,52,fn);if(hot)Box(x-25,31,50,46,10,id=="x"?danger:back);
  IconAt(id,x,54,23,hot&&id=="x"?paper:ink);
 }
 string AppIcon(Binding b){
  if(b==null)return "none";var n=b.app;
  return n.StartsWith("PowerToys")?"pt":n=="Snipaste"?"sn":n=="STranslate"?"st":n=="Everything"?"ev":n.Substring(0,1);
 }
 string Short(Binding b){
  if(b==null)return "暂无匹配配置";
  if(b.app=="PowerToys 命令面板")return "PowerToys · 命令面板";
  if(b.app=="PowerToys AlwaysOnTop"||b.app=="PowerToys Measure Tool")return "PowerToys · "+b.action;
  return b.app+" · "+b.action;
 }
 void SearchBar(){
  Box(34,146,searchEnd-34,54,12,paper,query.Focused?teal:line,1.5f);IconAt("search",57,173,25,secondary);
  Add("search",34,146,searchEnd-34,54,FocusSearch);
  if(!query.Visible){Txt("搜快捷键、软件或进程名",81,173,searchEnd-205,19,secondary);
   Cap("Ctrl",searchEnd-119,159,41,27,15,false);Cap("F",searchEnd-72,159,29,27,15,false);}
  SoftwareBox();
  if(query.Text.Length>0||mode!=0||appFilter!=""){if(Add("reset",searchEnd-40,150,38,45,ResetSearch))Dot(searchEnd-21,173,14,back);IconAt("x",searchEnd-21,173,14,secondary);}
  bool hot=Add("filter",searchEnd+197,146,219,54,()=>MenuAt(filters,mode,searchEnd+197,203,SetMode));
  Box(searchEnd+197,146,219,54,12,hot?back:paper,line,1.5f);
  IconAt("filter",searchEnd+221,173,22,ink);Txt(filters[mode],searchEnd+242,173,136,18,ink);IconAt("down",leftEnd-32,173,22,ink);
 }
 void Table(){
  Box(34,269,leftEnd-34,53,12,C(0xf3f5f8));Box(34,295,leftEnd-34,27,0,C(0xf3f5f8));
  Txt("快捷键",54,296,275,19,ink);Txt("系统探测",347,296,140,19,ink);Txt("应用与功能",496,296,235,19,ink);
  if(mode!=0||!String.IsNullOrEmpty(query.Text))Txt(shown.Count+" 组",leftEnd-132,296,110,17,muted,false,2);
  if(shown.Count==0)Txt(!readyList?"正在读取配置…":mode==6?(baseline==null?"请先保存快照":"与快照一致"):"此范围没有匹配项",34,482,leftEnd-34,22,muted,false,1);
  for(int i=0;i<visible&&i+first<shown.Count;i++){
   int ix=i+first;Row r=shown[ix];float cy=322+(i+.5f)*rowH;
   bool chosen=ix==index,hot=Add("row"+ix,34,cy-rowH/2,leftEnd-47,rowH,()=>SelectIndex(ix));
   if(chosen||hot)Box(34,cy-rowH/2+1,leftEnd-46,rowH-2,16,chosen?C(0xddf3f1):C(0xf4f7f9));
   if(chosen)Box(34,cy-rowH/2+6,5,rowH-12,3,teal);
   if(!chosen&&ix+1!=index)Line(36,cy+rowH/2,leftEnd-17);
   Chord(r.key,56,cy,274,false);
   Dot(356,cy,5.4f,r.error==0?teal:r.error==1409?C(0xf39b1c):muted);
   Txt(r.error==0?"可注册":r.error==1409?"已注册":r.error==-12?"保留键":"异常",375,cy,116,20,ink);
   var b=chosen?Selected:r.items.ElementAtOrDefault(Preferred(r));string s=b==null&&r.system!=""?r.system:Short(b);
   if(b!=null&&b.off)s=(b.moved==0?"已关闭 · ":"已移开 · ")+s;
   var rule=RuleFor(r.key);if(rule!=null)s=(paused?"暂停 · ":"")+(!IsOn(rule,r.key)?"拦截 · "+s:rule.New==r.key?"改键 → "+Key.Name(rule.Old):"原键可用 · "+s);
   IconAt(AppIcon(b),517,cy,33,ink);
   float max=leftEnd-593-(r.items.Count>1&&rule==null?60:0);
   Txt(s,556,cy,max,20,!paused&&!IsOn(rule,r.key)?danger:b==null&&rule==null?secondary:ink);
   if(r.items.Count>1&&rule==null){float bx=556+Math.Min(max,Measure(s,20))+15;Box(bx,cy-14,44,28,6,chosen?C(0xcbebe8):back,C(0xc2d9db));Txt("+"+(r.items.Count-1),bx,cy,44,17,ink,false,1,true);}
  }
  if(shown.Count>visible){
   float track=barTop-354;thumbHeight=Math.Max(52,track*visible/shown.Count);
   thumbY=336+(track-thumbHeight)*first/(shown.Count-visible);Box(leftEnd-7,336,9,track,5,C(0xf1f2f4));Box(leftEnd-7,thumbY,9,thumbHeight,5,drag?teal:C(0xc6c9cd));
  }
 }
 void FooterArea(){
  Line(34,barTop,leftEnd);
  float y=barTop+10;
  ButtonAt("保存快照","snap",47,y,137,46,SaveSnapshot,4,19);
  ButtonAt("导出","list",197,y,94,46,Export,4,19);
  ButtonAt("收到托盘","tray",304,y,131,46,HideTray,4,19);
  Stroke(line,1.3f,445,y+9,445,y+37);
  float start=Math.Max(452,leftEnd-456);
  ButtonAt("导入配置","import",start,y,142,46,()=>Import(false),4,19);
  ButtonAt("导出配置","export",start+150,y,142,46,ExportProfile,4,19);
  ButtonAt("恢复配置","restore",start+300,y,142,46,()=>Import(true),4,19);
  Line(3,H-68,W-3);
  string note=status!=""?status:appFilter!=""?"正在筛选 "+appFilter+"，可继续点选按键，或用“清空”取消全部条件。":"可输入软件名或进程名，例如 CmdPal、Snipaste.exe";
  Txt(note,35,H-39,W-465,18,secondary);
  if(rules.Count>0||baseline!=null)Txt("规则 "+rules.Count+(paused?" · 已暂停":"")+(baseline==null?"":"    快照 "+baselineTime+" · "+diffCount+" 组变化"),W-466,H-39,325,16,teal,false,2);
  ButtonAt("帮助","help",W-128,H-63,110,49,Help,4,19);
 }
 void Inspector(){
  float x=rightX,w=rightW;
  Txt("快捷键详情",x,172,w,23,ink,true);
  var r=Current;if(r==null){Txt("请选择左侧的快捷键",x,249,w,21,muted);if(edits.Count!=0)ButtonAt("撤销上次修改","undo",x,340,206,46,Undo,3);return;}
  Chord(r.key,x+2,247,w-6,true);
  var rule=RuleFor(r.key);bool editRule=Key.Allow(r.key)&&(rule==null||rule.Old==r.key);
  string desc=rule!=null?rule.ToString():r.system!=""?r.system:r.State+"    ·    "+(r.items.Count>0?r.items.First().action:"暂无配置线索");
  if(rule==null&&Selected!=null&&Software.Executable(Selected)!="")desc=Software.Executable(Selected)+(inv.processes.Contains(Selected.process)?"    ·    进程运行中":"");
  Txt(desc,x,326,w,21,secondary);Line(x,367,x+w);
  Txt("全局规则",x,408,112,23,ink,true);Txt(paused?"·   已暂停，开关状态暂不生效":"·   所有应用，退出管家失效",x+119,408,w-120,19,secondary);
  float half=(w-18)/2;
  ButtonAt("全局改键","edit",x,449,half,54,editRule?(Action)(()=>SetRule()):null,1,21);
  SingleSwitch(r.key,x+half+18,449,half);
  ButtonAt("解除规则","undo",x,515,152,44,rule==null?null:(Action)Remove,3);
  if(rule!=null&&!paused&&(!IsOn(rule,r.key)||rule.New==r.key)){
   int count=engine.Count(r.key);
   Txt(!engine.Live?"未运行":count==0?"本键未命中":"本键命中 "+count+" 次",x+142,537,w-250,17,count>0?teal:secondary,false,1);
   ButtonAt("重启拦截","",x+w-102,517,102,40,RestartRules,4,17);
  }else Txt(paused?"全局规则已暂停":"全局放行 · 不改变软件设置",x+149,537,w-149,16,secondary,false,2);
  Line(x,570,x+w);Txt("仅此软件",x,604,141,23,ink,true);
  Txt(r.items.Count==0?"未找到软件配置":(AppSwitch.Can(Selected)?"退出管家仍保留":"配置来源")+"   ·   "+r.items.Count+" 项",x+138,605,w-138,17,secondary,false,2);
  var b=Selected;bool hot=Add("sources",x,634,w,46,b==null?null:(Action)(()=>MenuAt(r.items.Select(v=>v.ToString()),source,x,682,i=>{if(Current==r){source=i;Invalidate();}})));
  Box(x,634,w,46,11,hot?back:paper,line,1.3f);IconAt(AppIcon(b),x+30,657,26,ink);
  Txt(b==null?"暂无匹配配置":b.app+" · "+b.action,x+60,657,w-110,19,ink);IconAt("down",x+w-26,657,20,ink);
  bool run=b!=null&&b.process!=""&&inv.processes.Contains(b.process);
  bool can=AppSwitch.Can(b),off=b!=null&&b.off,move=b!=null&&AppSwitch.Moves(b);
  string label=b==null?"未定位到可修改的绑定":!can?"只读，请在原软件内设置":off?b.scope:b.origin!=0?"原键 "+Key.Name(b.origin):move?"需指定替代键":"当前配置已绑定";
  Dot(x+10,721,5,off?muted:can?teal:muted);
  Txt(label,x+25,721,w-229,17,secondary);
  string act=!can?"不可修改":b.origin!=0?"查看原键":off?move?"恢复原键":"重新启用":move?"移开原键":"关闭绑定";
  float ax=x+w-195;
  bool ah=Add("appSwitch",ax,697,195,48,can&&!loading?(Action)AppToggle:null);
  Box(ax,697,195,48,12,!can||loading?back:ah?C(0xcdece8):pale,can?C(0xaeddd8):line);
  Txt(act,ax+5,721,can&&!move?116:185,18,can?teal:muted,true,1);
  if(can&&!move){Box(ax+121,707,55,28,14,off?muted:teal);Dot(ax+(off?135:162),721,10,paper);}
  string desc2=Over("sources")&&b!=null?b.scope+" · "+b.path:!can?"":run?"请先从托盘退出该软件，写入后重新启动。":b.kind=="link"?"快捷方式变更可能需要重新登录。":off?"可在这里恢复原绑定，写入后重启软件。":"仅改所选配置项，请先退出对应软件。";
  if(!Over("sources")&&b!=null&&b.kind=="cmd"&&!b.off&&b.origin==0)desc2="仍弹出？先解除规则，退出命令面板后移开原键。";
  Txt(desc2,x+2,772,w-4,16,run?C(0x99650c):secondary);
  bool editable=can&&!off&&b.origin==0&&!loading;
  ButtonAt("修改原绑定","edit",x,800,half,49,editable?(Action)(()=>EditApp(true)):null);
  ButtonAt("删除原绑定","del",x+half+18,800,half,49,editable&&!move?(Action)(()=>EditApp(false)):null,2);
  ButtonAt("撤销上次修改","undo",x,863,210,46,edits.Count==0||loading?null:(Action)Undo,3);
 }
 protected override void PaintScreen(){
  HeaderArea();
  Shadow(19,127,leftEnd-5,H-214,26,11,1);Box(19,127,leftEnd-5,H-214,26,paper);
  Shadow(rightX-27,127,rightW+50,H-214,26,8,2);Box(rightX-27,127,rightW+50,H-214,26,paper);
  SearchBar();QuickStrip();Table();Inspector();FooterArea();
 }
}
