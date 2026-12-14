using System;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Diagnostics;

partial class Desk {
 internal void SaveScope(int key,AppPolicy scope){
  var prior=RuleFor(key);
  if(prior!=null&&!prior.Dormant&&scope.Same(prior.Scope))return;
  var candidate=rules.Where(t=>t!=prior).ToList();
  candidate.Add(new Rule(key,0){Scope=scope,Background=Chosen(key)});
  Commit(candidate);
  Notify(Key.Name(key)+"  ·  "+scope.Summary+(paused?"  ·  全部规则已暂停":"  ·  只按前台应用判断"));
 }
 void EditScope(){
  if(Current==null||testing||!Key.Allow(Current.key))return;
  int key=Current.key;var old=RuleFor(key);
  var apps=inv.rows.Values.SelectMany(r=>r.items).Select(Software.Executable).Where(s=>!String.IsNullOrEmpty(s)).ToList();
  foreach(var p in Process.GetProcesses())using(p){
   try{if(p.MainWindowHandle!=IntPtr.Zero)apps.Add(p.ProcessName+".exe");}catch{}
  }
  var scope=old==null?null:old.Scope;
  using(var dlg=new ScopeDialog(key,scope,apps)){
   if(dlg.ShowDialog(this)!=DialogResult.OK||dlg.Result==null)return;
   if(old!=null&&scope==null&&!Confirm("保存应用范围会替换整条旧规则。\n\n原规则    "+old+"\n新规则    "+dlg.Result.Summary+"\n\n确认替换？"))return;
   SaveScope(key,dlg.Result);
  }
 }
}

class ScopeDialog:Surface {
 readonly TextBox query=new TextBox();
 readonly List<string> names=new List<string>();
 readonly HashSet<string> chosen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 readonly int key;
 readonly bool inactive;
 const int Page=6;
 int offset;
 bool onlyAllow;
 string note="";
 internal AppPolicy Result;
 internal ScopeDialog(int chord,AppPolicy scope,IEnumerable<string> choices){
  key=chord;Text="应用范围";StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
  using(var dc=CreateGraphics()){
   var area=Screen.FromPoint(Cursor.Position).WorkingArea;
   scale=Math.Min(Math.Max(.75f,dc.DpiX/130f),Math.Min((area.Height-50)/720f,(area.Width-40)/760f));
  }
  ClientSize=new Size(Px(760),Px(720));
  if(scope!=null){
   onlyAllow=scope.Mode=="allow";inactive=scope.Paused;
   foreach(var value in scope.Apps){chosen.Add(value);names.Add(value);}
  }
  foreach(var item in choices.OrderBy(v=>v,StringComparer.OrdinalIgnoreCase)){
   try{string n=AppPolicy.Normalize(item);if(!names.Contains(n,StringComparer.OrdinalIgnoreCase))names.Add(n);}catch(InvalidDataException){}
  }
  query.BorderStyle=BorderStyle.None;query.BackColor=paper;query.ForeColor=ink;query.MaxLength=1024;
  query.Font=new Font("Microsoft YaHei UI",18*scale,GraphicsUnit.Pixel);
  query.AccessibleName="搜索进程或输入 EXE 名称";
  query.SetBounds(Px(72),Px(229)-query.PreferredHeight/2,Px(386),query.PreferredHeight);
  query.TextChanged+=delegate{offset=0;note="";Invalidate();};
  query.GotFocus+=delegate{focus=-1;Invalidate();};query.LostFocus+=delegate{Invalidate();};
  Controls.Add(query);ready=true;SizeUI();RoundBounds();
 }
 protected override bool Movable(float x,float y){return y<68&&x<W-72;}
 List<string> Filtered(){
  string text=query.Text.Trim();
  return names.Where(n=>n.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0).ToList();
 }
 protected override void HandleScroll(int n){offset=Math.Max(0,Math.Min(offset+n,Filtered().Count-Page));Invalidate();}
 protected override bool ProcessCmdKey(ref Message m,Keys k){
  if(k==Keys.Escape){DialogResult=DialogResult.Cancel;return true;}
  if(k==Keys.PageDown||k==Keys.PageUp){HandleScroll(k==Keys.PageUp?-Page:Page);return true;}
  if(k==Keys.Enter&&query.Focused){Run(Manual);return true;}
  return base.ProcessCmdKey(ref m,k);
 }
 void Toggle(string n){
  note="";
  if(!chosen.Remove(n)){
   if(chosen.Count>=64){note="每个组合最多选择 64 项。";return;}
   chosen.Add(n);
  }
  Invalidate();
 }
 void SelectEntry(string value){
  string name=AppPolicy.Normalize(value);
  if(!chosen.Contains(name)&&chosen.Count>=64)throw new InvalidDataException("每个组合最多选择 64 项。");
  chosen.Add(name);names.RemoveAll(x=>String.Equals(x,name,StringComparison.OrdinalIgnoreCase));
  names.Insert(0,name);offset=0;query.Clear();note="";Invalidate();
 }
 void Manual(){
  string name=query.Text.Trim();
  if(name.Length==0)return;
  if(!name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name+=".exe";
  SelectEntry(name);
 }
 void Browse(){
  using(var dialog=new OpenFileDialog{Title="按完整路径选择应用",Filter="应用程序 (*.exe)|*.exe",CheckFileExists=true,Multiselect=true,RestoreDirectory=true}){
   if(dialog.ShowDialog(this)==DialogResult.OK)foreach(var path in dialog.FileNames)SelectEntry(path);
  }
 }
 void Save(){
  if(chosen.Count==0)return;
  Result=AppPolicy.Make(onlyAllow?"allow":"block",names.Where(chosen.Contains),inactive);
  DialogResult=DialogResult.OK;
 }
 protected override void PaintScreen(){
  Box(2,2,W-4,H-4,13,White(180));IconAt("apps",46,38,27,accent);
  Txt("应用范围",75,38,168,24,ink,true);Chord(key,232,38,425,false);
  Add("x",W-66,11,50,50,Close);IconAt("x",W-42,37,18,ink);Line(0,74,W);
  for(int i=0;i<2;i++){
   bool allow=i==1,selected=allow==onlyAllow;float x=31+i*355;string label=allow?"仅放行所选应用":"仅拦截所选应用";
   bool hot=Add(label,x,94,343,54,()=>{onlyAllow=allow;note="";Invalidate();});
   Box(x,94,343,54,7,selected?softBlue:hot?back:paper,selected?accent:line,1.5f);
   IconAt(allow?"check":"banned",x+81,121,23,selected?accent:secondary);
   Txt(label,x+105,121,223,19,selected?accent:ink,selected);
  }
  Txt(onlyAllow?"仅当所选应用在前台时放行。其他窗口及无法识别的窗口均拦截。":"仅当所选应用在前台时拦截。其他窗口及无法识别的窗口均放行。",32,175,W-64,17,secondary);
  Box(31,206,445,46,6,paper,query.Focused?accent:line,1.3f);IconAt("search",52,229,20,secondary);
  ButtonAt("添加名称","",489,206,108,46,query.TextLength>0?(Action)Manual:null,0,17);
  ButtonAt("选择 EXE","",608,206,121,46,Browse,0,17);
  var list=Filtered();int total=list.Count;
  Txt("搜索或输入进程名，如 chrome.exe",32,274,400,16,secondary);
  Txt("已选 "+chosen.Count+" 项",464,274,263,17,accent,false,2);
  Box(31,295,698,273,9,paper,line);
  if(total==0)Txt("没有匹配项，可点击“添加名称”",40,425,680,19,muted,false,1);
  for(int i=0;i<Page&&i+offset<total;i++){
   string n=list[offset+i];float y=321+i*44;
   bool selected=chosen.Contains(n),hot=Add("app:"+n,37,y-21,686,42,()=>Toggle(n));
   if(hot||selected)Box(37,y-21,686,42,5,selected?softBlue:back);
   Box(51,y-10,20,20,4,selected?accent:paper,selected?accent:muted,1.25f);
   if(selected)Stroke(paper,2,55,y,60,y+5,68,y-5);
   Txt(Path.GetFileName(n),87,y,275,18,ink,selected,0,true);
   Txt(n.Contains("\\")?Path.GetDirectoryName(n):"同名进程",370,y,333,16,secondary,false,2);
  }
  ButtonAt("上一页","",33,576,90,38,offset==0?null:(Action)(()=>HandleScroll(-Page)),4,16);
  Txt(total==0?"0":(offset+1)+" – "+Math.Min(offset+Page,total)+" / "+total,124,595,138,16,secondary,false,1,true);
  ButtonAt("下一页","",261,576,90,38,offset+Page>=total?null:(Action)(()=>HandleScroll(Page)),4,16);
  ButtonAt("查看已选","",490,576,119,38,chosen.Count==0?null:(Action)(()=>Notice.ShowText(this,"已选应用",String.Join("\n",names.Where(chosen.Contains)),false)),4,16);
  ButtonAt("清空选择","",615,576,110,38,chosen.Count==0?null:(Action)(()=>{chosen.Clear();Invalidate();}),4,16);
  Txt(note!=""?note:inactive?"此规则已停用，保存后可用开关重新启用。":"放行后由 Windows 分发按键，后台全局热键仍可能响应。",33,631,698,16,note==""?secondary:danger);
  ButtonAt("取消","",464,657,120,44,Close,0,18);
  ButtonAt("保存范围","",597,657,132,44,chosen.Count==0?null:(Action)Save,1,18);
 }
}
