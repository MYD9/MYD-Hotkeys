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
 readonly string[] filters={"常用与已登记","已注册或保留","七组关注键","多项配置同键","有软件配置","我的全局规则","与快照不同","全部组合","已关闭或移开","冲突排查"};
 List<Row> shown=new List<Row>();
 internal Row Current{get{return index>=0&&index<shown.Count?shown[index]:null;}}
 internal Binding Selected{get{return Current==null?null:Current.items.ElementAtOrDefault(source);}}
 bool compact;
 float content,leftEnd,rightX,rightW,searchEnd,rowH,barTop,thumbY,thumbHeight;
 int visible;
 bool readyList,drag;
 float dragOffset;
 internal string status="",subtitle="正在扫描当前桌面…";
 readonly NotifyIcon tray=new NotifyIcon();
 readonly Timer timer=new Timer();
 readonly ToolTip tips=new ToolTip{AutoPopDelay=11000,InitialDelay=450};
 internal Desk(bool test=false,string dir=null,string loginToken=null,bool resident=false){
  Text="MYD 快捷键管家 2.11";canSize=true;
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
  Resident=resident;
  if(test)return;
  if(loginToken!=null){ShowInTaskbar=false;WindowState=FormWindowState.Minimized;}
  Activated+=delegate{ReadStartup();};
  tray.Icon=Icon;tray.Text="MYD 快捷键管家";tray.DoubleClick+=delegate{Reveal();};
  var menu=MenuGlass();menu.ShowImageMargin=true;menu.Items.Add("打开管家",null,(s1,e)=>Reveal());menu.Items.Add("暂停 / 恢复规则",null,(s1,e)=>Run(Toggle));
  startupMenu=new ToolStripMenuItem("开机自启动");startupMenu.Click+=delegate{Run(ToggleStartup);};
  menu.Items.Add(startupMenu);menu.Opening+=delegate{ReadStartup();};
  foreach(ToolStripItem it in menu.Items)it.Padding=new Padding(6,6,10,6);
  menu.Items.Add("退出并停止规则",null,(s1,e)=>{ExitAll=true;Close();});tray.ContextMenuStrip=menu;
  if(!resident)Shown+=delegate{
   tray.Visible=true;
   if(LoadState(loginToken))Hide();
   else if(loginToken!=null)Reveal();
   tray.Text=paused?"MYD 快捷键管家 · 已暂停":"MYD 快捷键管家";
   Scan();
   Agent.Listen(this);
  };
  int count=0;timer.Interval=400;timer.Tick+=delegate{if(engine.hits!=count){count=engine.hits;Invalidate();}if(engine.failed!=0){engine.failed=0;Notify("改键输入未成功，请检查目标窗口权限。");tray.ShowBalloonTip(3000,Text,status,ToolTipIcon.Warning);}};if(!resident)timer.Start();
 }
 Font searchFont;
 float natural=1;
 protected override void SizeUI(){
  scale=Math.Max(.4f,Math.Min(natural,Math.Min(ClientSize.Width/1480f,ClientSize.Height/1000f)));
  base.SizeUI();content=compact?111:301;
  rightW=396+Math.Min(132,(W-1480)*.24f);rightX=W-60-rightW;leftEnd=rightX-48;searchEnd=leftEnd-184;
  barTop=H-126;visible=Math.Max(1,(int)Math.Floor((barTop-380)/62f));rowH=(barTop-372)/visible;
  if(searchFont==null||Math.Abs(searchFont.Size-20*scale)>.1f){var old=searchFont;query.Font=searchFont=new Font("Microsoft YaHei UI",20*scale,GraphicsUnit.Pixel);if(old!=null)old.Dispose();}
  query.SetBounds(Px(content+47),Px(209)-query.PreferredHeight/2,Px(searchEnd-content-96),query.PreferredHeight);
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
   if(!(mode==0&&(r.error==1409||watch||has||r.items.Count>0)||mode==1&&r.error==1409||mode==2&&watch||mode==3&&r.items.Count(t=>!t.off)>1||mode==4&&r.items.Count>0||mode==5&&has||mode==6&&Diff(r)||mode==7||mode==8&&r.items.Any(v=>v.off)||mode==9&&AtRisk(r)))return false;
   return Matches(r,q,mask,main);
  }).OrderBy(r=>mode==9&&Grade(r)=="high"?-1:Key.Watch.Contains(r.key)?Array.IndexOf(Key.Watch,r.key):RuleFor(r.key)!=null?7:r.key==324?8:r.items.Count>1?9:r.items.Count>0?10:r.error!=0?11:12).ThenBy(r=>r.key).ToList();
  first=0;SelectIndex(shown.FindIndex(r=>r.key==keep));readyList=true;
  if(mode==6&&baseline==null)Notify("请先保存一次快照，更新应用后重新扫描。");
  else {status="";Invalidate();}
 }
 void FocusSearch(){query.Visible=true;query.Focus();query.SelectAll();Invalidate();}
 void ResetSearch(){appFilter="";query.Clear();ActiveControl=null;query.Visible=false;SetMode(0);}
 protected override bool ProcessCmdKey(ref Message m,Keys k){
  if(k==(Keys.Control|Keys.F)){FocusSearch();return true;}
  if(k==Keys.Escape&&testing){cancelTest=true;return true;}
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
  base.OnMouseDown(e);float x=e.X/scale,y=e.Y/scale;if(query.TextLength==0&&!(x>=content&&x<=searchEnd&&y>=184&&y<=234))query.Visible=false;
  if(e.Button==MouseButtons.Left&&shown.Count>visible&&x>=leftEnd-14&&x<=leftEnd+5&&y>=375&&y<barTop-6){
   drag=true;dragOffset=y>=thumbY&&y<=thumbY+thumbHeight?y-thumbY:thumbHeight*.5f;Capture=true;MoveBar(y);}
 }
 void MoveBar(float y){float t=(y-dragOffset-375)/Math.Max(1,barTop-381-thumbHeight);first=(int)Math.Round(Math.Max(0,Math.Min(1,t))*(shown.Count-visible));Invalidate();}
 protected override void OnMouseMove(MouseEventArgs e){
  string prior=hovered;base.OnMouseMove(e);if(drag){MoveBar(e.Y/scale);return;}
  if(prior==hovered)return;
  string tip="";int i;
  if(hovered=="lifetime")tip="临时规则关闭窗口即停。后台规则由独立托盘进程运行。永久修改写入所选软件。";
  else if(hovered=="开机自启动")tip=startupIssue!=""?startupIssue:otherVersion!=null?"当前启动项指向 "+otherVersion:"登录 Windows 后自动运行并收到托盘。仅影响当前用户。";
  else if(hovered=="重启拦截")tip="重新加载当前全局规则，清零本轮计数。不会改写软件配置。";
  else if(hovered=="应用范围"||hovered=="编辑范围")tip="选择前台进程，设置仅拦截或仅放行。管家运行时生效。";
  else if(hovered=="toggleKey"&&Current!=null&&RuleFor(Current.key)!=null&&RuleFor(Current.key).Scope!=null)tip="启用或停用当前应用范围。停用时保留名单并放行。";
  else if(hovered=="toggleKey")tip="只控制管家的全局放行。点击后切换放行或拦截，影响所有应用。";
  else if(hovered=="appFilter")tip="选择已识别的软件，也可以在搜索框输入名称、进程名或 EXE 路径。";
  else if(hovered=="appSwitch")tip="只改选中软件的这一项。确认前退出目标软件，保存后重开该软件。";
  else if(hovered.StartsWith("chip:"))tip="单击加入组合，再点取消。也可以继续键入字母。";
  else if(hovered=="sources"&&Selected!=null)tip=Selected+"\n"+Software.Executable(Selected)+"\n"+Selected.path;
  else if(hovered.StartsWith("row")&&int.TryParse(hovered.Substring(3),out i)&&i<shown.Count)tip=Key.Name(shown[i].key)+"  ·  "+shown[i].State+"\n"+shown[i].Summary;
  else if(hovered=="导出配置")tip="将规则、暂停状态和比较快照导出为一个 JSON 文件。";
  else if(hovered=="恢复配置")tip="恢复上次修改前的管家配置，保留当前版本用于撤回。";
  else if(hovered.StartsWith("nav:")&&int.TryParse(hovered.Substring(4),out i))tip=filters[i];
  else if(hovered=="menu")tip=compact?"展开导航":"收起导航";
  else if(compact)tip=hovered;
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
 protected override bool Movable(float x,float y){return y<63&&x<W-198;}
 readonly string[] pages={"快捷键管理","已注册或保留","关注的快捷键","多项配置同键","软件绑定","全局规则","快照对比","全部组合","已关闭或移开","冲突排查"};
 void HeaderArea(){
  Brand(23,15,32);Txt("快捷键管家",69,31,330,18,ink);
  Caption("min",W-168,()=>WindowState=FormWindowState.Minimized);Caption(WindowState==FormWindowState.Maximized?"normal":"max",W-101,Maximize);Caption("x",W-34,Close);
  Txt(mode==7&&(query.TextLength!=0||appFilter!="")?"搜索结果":pages[mode],content,108,398,35,ink,true);
  Txt(loading?"正在扫描当前桌面和软件配置…":subtitle,content,151,W-content-480,17,secondary);
  ButtonAt(paused?"恢复规则":"暂停规则",paused?"play":"pause",W-371,99,155,48,Toggle,0,19);
  ButtonAt("重新扫描","rescan",W-204,99,168,48,loading?null:(Action)Scan,1,19);
 }
 void Caption(string id,float x,Action fn){
  bool hot=Add(id,x-33,0,66,56,fn);if(hot)Box(x-33,0,66,56,0,id=="x"?danger:Tint(ink,16));
  IconAt(id,x,28,19,hot&&id=="x"?paper:ink);
 }
 void NavLink(string id,string label,string glyph,float y,Action action,bool selected=false){
  float w=compact?56:242;
  bool over=Add(id,10,y,w,52,action);
  if(selected||over)Box(10,y,w,52,7,Tint(ink,selected?16:9));
  if(selected)Box(10,y+12,5,28,2.5f,accent);
  IconAt(glyph,39,y+26,23,selected?accent:ink);
  if(!compact)Txt(label,71,y+26,176,19,ink);
 }
 void Navigation(){
  NavLink("menu","导航","menu",73,()=>{compact=!compact;SizeUI();Invalidate();});

  string[] icons={"keyboard","check","star","overlap","apps","shield","restore","list","banned","radar"};
  int[] order={0,7,1,2,9,4,8,5,6};
  for(int i=0;i<order.Length;i++){
   int k=order[i];NavLink("nav:"+k,pages[k],icons[k],123+i*51,()=>SetMode(k),mode==k);
  }
  Line(22,587,compact?54:240);
  NavLink("保存快照","保存快照","snap",595,SaveSnapshot);
  NavLink("导入配置","导入配置","import",647,()=>Import(false));
  NavLink("导出配置","导出配置","export",699,ExportProfile);
  NavLink("恢复配置","恢复配置","restore",751,()=>Import(true));
  float y=H-174;
  if(!compact)StartupButton();else {
   Add("开机自启动",10,y,56,52,ToggleStartup);Switch(15,y+14,46,24,startupOn);
  }
  NavLink("收到托盘","收到托盘","tray",y+54,HideTray);
  NavLink("帮助","帮助","help",y+108,Help);
 }
 string AppIcon(Binding b){
  if(b==null)return "none";var n=b.app;
  if(n=="浏览器"||n.StartsWith("Edge ·")||n.StartsWith("Chrome ·"))return "browser";
  if(n=="Windows Terminal")return "terminal";
  if(n=="图像编辑器")return "image";
  return n.StartsWith("PowerToys")?"pt":n=="Snipaste"?"sn":n=="STranslate"?"st":n=="Everything"?"ev":n.Substring(0,1);
 }
 string Short(Binding b){
  if(b==null)return "暂无匹配配置";
  if(b.app=="PowerToys 命令面板")return "PowerToys · 命令面板";
  if(b.app=="PowerToys AlwaysOnTop"||b.app=="PowerToys Measure Tool")return "PowerToys · "+b.action;
  return b.app+" · "+b.action;
 }
 void SearchBar(){
  Box(content,184,searchEnd-content,50,6,paper,line,1.5f);
  Stroke(query.Focused?accent:Tint(ink,90),query.Focused?3:1,content+4,233,searchEnd-4,233);
  IconAt("search",content+24,209,21,secondary);
  bool resetVisible=query.TextLength>0||mode!=0||appFilter!="";
  Add("search",content,184,searchEnd-content-(resetVisible?40:0),50,FocusSearch);
  if(!query.Visible){
   Txt("搜索快捷键、软件或进程名",content+46,209,searchEnd-content-178,18,secondary);
   if(mode==0&&appFilter=="")Txt("Ctrl + F",searchEnd-103,209,85,17,muted,false,2,true);
  }
  SoftwareBox();
  if(resetVisible){if(Add("reset",searchEnd-40,189,38,40,ResetSearch))Dot(searchEnd-21,209,14,back);IconAt("x",searchEnd-21,209,14,secondary);}
 }
 void Table(){
  float x=content,sw=leftEnd-x,c2=x+Math.Min(288,sw*.32f),c3=c2+127;
  Box(x,314,sw,barTop-314+57,10,paper,line,1.3f);
  Txt("快捷键",x+21,342,150,17,secondary);Txt("探测与风险",c2,342,113,17,secondary);Txt("应用与功能",c3,342,195,17,secondary);
  Line(x,369,leftEnd);
  if(shown.Count==0)Txt(!readyList?"正在读取配置…":mode==6?(baseline==null?"请先保存快照":"与快照一致"):"此范围没有匹配项",x,490,sw,21,muted,false,1);
  for(int i=0;i<visible&&i+first<shown.Count;i++){
   int ix=i+first;Row r=shown[ix];float cy=370+(i+.5f)*rowH;
   bool chosen=ix==index,hot=Add("row"+ix,x+5,cy-rowH/2,sw-19,rowH,()=>SelectIndex(ix));
   if(chosen||hot)Box(x+6,cy-rowH/2+2,sw-20,rowH-4,7,chosen?softBlue:back);
   if(chosen)Box(x+6,cy-13,4,26,2,accent);
   Chord(r.key,x+21,cy,c2-x-31,false);
   string risk=Grade(r);
   if(risk=="high"||risk=="medium"||risk=="low"){
    Color flag=RiskColor(risk);
    Dot(c2+6,cy,5,flag);Txt(Diagnostic.Label(risk),c2+22,cy,99,17,flag);
   }else{
   if(r.error==0)Ring(c2+6,cy,4.8f,muted,1.35f);else Dot(c2+6,cy,5f,r.error==1409?accent:secondary);
   Txt(r.error==0?"可注册":r.error==1409?"已注册":r.error==-12?"保留键":"异常",c2+22,cy,97,17,r.error==0?secondary:ink);
   }
   var b=chosen?Selected:r.items.ElementAtOrDefault(Preferred(r));string s=b==null&&r.system!=""?r.system:Short(b);
   if(b!=null&&b.off)s=(b.moved==0?"已关闭 · ":"已移开 · ")+s;
   var rule=RuleFor(r.key);if(rule!=null&&rule.Scope!=null)s=(paused?"暂停 · ":"")+rule.Scope.Summary;else if(rule!=null)s=(paused?"暂停 · ":"")+(!IsOn(rule,r.key)?"拦截 · "+s:rule.New==r.key?"改键 → "+Key.Name(rule.Old):"原键可用 · "+s);
   IconAt(AppIcon(b),c3+12,cy,24,ink);
   float max=leftEnd-c3-59-(r.items.Count>1&&rule==null?47:0);
   if(rule!=null)s=rule.Lifetime+" · "+s;else if(b!=null&&(b.off||b.origin!=0))s="永久修改 · "+s;
   Txt(s,c3+35,cy,max,18,rule!=null&&rule.Scope!=null?accent:!paused&&!IsOn(rule,r.key)?danger:b==null&&rule==null?secondary:ink);
   if(r.items.Count>1&&rule==null){float bx=c3+35+Math.Min(max,Measure(s,18))+7;Box(bx,cy-13,40,26,6,White(160),line);Txt("+"+(r.items.Count-1),bx,cy,40,16,accent,false,1,true);}
  }
  if(shown.Count>visible){
   float track=barTop-381;thumbHeight=Math.Max(52,track*visible/shown.Count);
   thumbY=375+(track-thumbHeight)*first/(shown.Count-visible);Box(leftEnd-9,thumbY,5,thumbHeight,2.5f,drag?accent:Tint(ink,83));
  }
 }
 void FooterArea(){
  Line(content,barTop,leftEnd);
  float y=barTop+28;
  bool hot=Add("filter",content+9,y-22,200,44,()=>MenuAt(filters,mode,content+9,y+22,SetMode));
  if(hot)Box(content+9,y-22,200,44,6,back);
  IconAt("filter",content+31,y,20,ink);Txt(filters[mode],content+53,y,135,17,ink);IconAt("down",content+190,y,16,ink);
  Txt(shown.Count.ToString("N0")+" 组",content+230,y,154,17,secondary);
  ButtonAt("导出","export",leftEnd-116,y-21,105,42,Export,4,18);
  string note=status!=""?status:appFilter!=""?"正在筛选 "+appFilter+"，点击“清空”取消筛选。":"Ctrl + F   搜索       F5   重新扫描";
  if(testing)note="实测中 · 请手动按 "+testName+"   "+remaining+" 秒    Esc 取消";
  Txt(note,content,H-34,W-content-215,16,testing?accent:secondary);
  ButtonAt("扫描来源","list",W-189,H-57,150,44,loading?null:(Action)SourcesInfo,4,17);
  if(!testing&&status==""&&appFilter==""&&(rules.Count>0||baseline!=null))Txt("规则 "+rules.Count+(paused?" · 已暂停":"")+(baseline==null?"":"    快照 "+baselineTime+" · "+diffCount+" 组变化"),W-618,H-34,417,16,secondary,false,2);
 }
 void Inspector(){
  float x=rightX,w=rightW;
  Box(x-22,184,w+44,174,10,paper,line,1.3f);
  IconAt("keyboard",x+12,217,24,accent);Txt("快捷键详情",x+37,217,w-37,20,ink,true);
  var r=Current;if(r==null){Txt("请选择左侧的快捷键",x,272,w,21,muted);if(edits.Count!=0)ButtonAt("撤销上次修改","undo",x,300,206,46,Undo,3);return;}
  Box(x-22,372,w+44,199,10,paper,line,1.3f);
  Box(x-22,585,w+44,Math.Max(345,H-654),10,paper,line,1.3f);
  string grade=Grade(r);
  Color risk=RiskColor(grade);
  Box(x+w-103,201,103,32,6,Tint(risk,20));
  Txt(Diagnostic.Label(grade),x+w-103,217,103,16,risk,false,1);
  Chord(r.key,x+2,256,w-6,true);
  var rule=RuleFor(r.key);
  string desc=rule!=null?rule.ToString():r.system!=""?r.system:r.State+"    ·    "+(r.items.Count>0?r.items.First().action:"暂无配置线索");
  if(rule==null&&Selected!=null&&Software.Executable(Selected)!="")desc=Software.Executable(Selected)+(inv.processes.Contains(Selected.process)?"    ·    进程运行中":"");
  Txt(desc,x,294,w,16,secondary);
  bool editRule=Key.Allow(r.key)&&(rule==null||rule.Old==r.key);
  ButtonAt("诊断原因","search",x,311,(w-12)/2,38,loading?null:(Action)Explain,0,17);
  ButtonAt("实测定位","radar",x+(w+12)/2,311,(w-12)/2,38,loading||testing||!Key.Allow(r.key)?null:(Action)MeasureKey,0,17);
  bool scoped=rule!=null&&rule.Scope!=null;
  Txt(scoped?"按应用过滤":"全局规则",x,404,131,20,ink,true);
  LifetimeButton(r.key,x+w-265,385);
  ButtonAt(scoped?"编辑范围":"应用范围","apps",x+w-134,384,134,40,Key.Allow(r.key)&&!testing?(Action)EditScope:null,0,17);
  float half=(w-18)/2;
  if(scoped)ButtonAt(rule.Scope.Caption+" "+rule.Scope.Apps.Length+" 项","filter",x,449,half,54,EditScope,0,18);
  else ButtonAt("全局改键","edit",x,449,half,54,editRule?(Action)(()=>SetRule()):null,0,19);
  SingleSwitch(r.key,x+half+18,449,half);
  ButtonAt("解除规则","undo",x,515,132,44,rule==null?null:(Action)Remove,3);
  if(rule!=null&&!rule.Dormant&&!paused&&(!IsOn(rule,r.key)||rule.New==r.key)){
   int count=engine.Count(r.key);
   Txt(!engine.Live?"未运行":count==0?"本键未命中":"本键命中 "+count+" 次",x+135,537,w-238,16,count>0?ink:secondary,false,1);
   ButtonAt("重启拦截","",x+w-102,517,102,40,RestartRules,4,17);
  }else Txt(rule!=null&&rule.Dormant?"临时已停 · 点击开关重新启用":paused?"全局规则已暂停":scoped?"过滤停用 · 所有应用放行":Chosen(r.key)?"关闭窗口后由托盘进程接管":"临时规则随窗口关闭而停止",x+149,537,w-149,15,secondary,false,2);
  Txt("仅此软件",x,615,141,21,ink,true);
  Txt(r.items.Count==0?"未找到软件配置":(AppSwitch.Can(Selected)?"永久修改 · 退出后保留":"只读来源")+"   ·   "+r.items.Count+" 项",x+138,615,w-138,17,secondary,false,2);
  var b=Selected;bool hot=Add("sources",x,645,w,46,b==null?null:(Action)(()=>MenuAt(r.items.Select(v=>v.ToString()),source,x,693,i=>{if(Current==r){source=i;Invalidate();}})));
  Box(x,645,w,46,6,hot?back:paper,line,1.3f);IconAt(AppIcon(b),x+30,668,26,ink);
  Txt(b==null?"暂无匹配配置":b.app+" · "+b.action,x+60,668,w-110,19,ink);IconAt("down",x+w-26,668,20,ink);
  bool run=b!=null&&b.process!=""&&inv.processes.Contains(b.process);
  bool can=AppSwitch.Can(b),off=b!=null&&b.off,move=b!=null&&AppSwitch.Moves(b);
  string label=b==null?"未定位到可修改的绑定":!can?"只读，请在原软件内设置":off?b.scope:b.origin!=0?"原键 "+Key.Name(b.origin):move?"需指定替代键":"当前配置已绑定";

  Txt(label,x,721,w-196,16,secondary);
  string act=!can?"不可修改":b.origin!=0?"查看原键":off?move?"恢复原键":"重新启用":move?"移开原键":"关闭绑定";
  float ax=x+w-195;
  bool ah=Add("appSwitch",ax,697,195,48,can&&!loading?(Action)AppToggle:null);
  Box(ax,697,195,48,6,!can||loading?Tint(ink,6):ah?pale:White(189),can?line:Color.Empty);
  Txt(act,ax+5,721,can&&!move?116:185,18,can?ink:muted,false,1);
  if(can&&!move){Switch(ax+121,707,55,28,!off);}
  string desc2=Over("sources")&&b!=null?b.scope+" · "+b.path:!can?"":run?"请先从托盘退出该软件，写入后重新启动。":b.kind=="link"?"快捷方式变更可能需要重新登录。":off?"可在这里恢复原绑定，写入后重启软件。":"仅改所选配置项，请先退出对应软件。";
  if(!Over("sources")&&b!=null&&b.kind=="cmd"&&!b.off&&b.origin==0)desc2="若仍弹出，解除规则并退出命令面板后移开原键。";
  Txt(desc2,x+2,772,w-4,16,muted);
  bool editable=can&&!off&&b.origin==0&&!loading;
  ButtonAt("修改原绑定","edit",x,800,half,49,editable?(Action)(()=>EditApp(true)):null);
  ButtonAt("删除原绑定","del",x+half+18,800,half,49,editable&&!move?(Action)(()=>EditApp(false)):null,2);
  ButtonAt("撤销上次修改","undo",x,863,210,46,edits.Count==0||loading?null:(Action)Undo,3);
 }
 protected override void PaintScreen(){
  Box(content-36,63,W-content+52,H-46,13,back,line,1.2f);
  HeaderArea();Navigation();
  SearchBar();QuickStrip();Table();Inspector();FooterArea();
 }
}
