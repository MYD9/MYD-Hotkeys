using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
class Picker:Surface {
 int old,next,result;bool direct;string hint;int probed;
 readonly int[] bits={2,1,4,8};readonly string[] labels={"Ctrl","Alt","Shift","Win"};
 int[] vals=Key.names.Keys.Where(v=>Key.Allow(512+v)).OrderBy(v=>v>=65&&v<=90?0:1).ThenBy(v=>v).ToArray();
 internal Picker(int key,bool source,int suggestion=0){
  direct=source;old=key;next=suggestion==0?key:suggestion;Text=suggestion!=0?"移开原键 · 选择替代键":direct?"修改原绑定":"全局改键";StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
  using(var dc=CreateGraphics())scale=Math.Max(.78f,dc.DpiX/130f);
  ClientSize=new Size(Px(632),Px(416));ready=true;SizeUI();RoundBounds();UpdateHint();
 }
 void UpdateHint(){
  probed=next==old||!Key.Allow(next)?-1:Key.Probe(next);
  hint=next==old?"请选择与原键不同的新组合。":!Key.Allow(next)?"该按键受保护，请重新选择。":probed==0?"可临时注册，应用内仍可能有同键功能。":"该组合已被占用或无法验证，建议更换。";Invalidate();
 }
 void Ok(){
  if(next==old||!Key.Allow(next))return;
  if(Key.Probe(next)!=0&&MessageBox.Show(this,"组合已占用或无法验证，可能覆盖其他功能，仍要继续？","新键冲突",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  result=next;DialogResult=DialogResult.OK;
 }
 protected override bool Movable(float x,float y){return y<72&&x<550;}
 protected override bool ProcessCmdKey(ref Message m,Keys keys){
  if(keys==Keys.Escape){DialogResult=DialogResult.Cancel;return true;}return base.ProcessCmdKey(ref m,keys);
 }
 protected override void PaintScreen(){
  g.Clear(paper);Txt(Text,30,40,515,24,ink,true);
  Add("x",560,16,48,48,Close);IconAt("x",584,40,19,ink);Line(0,77,W);
  Txt("原键",33,126,92,18,secondary);Chord(old,115,126,470,false);
  Txt("新键",33,202,86,18,secondary);
  for(int i=0;i<4;i++){
   int ix=i;float x=114+86*i;bool enabled=(next>>8&bits[i])!=0;
   bool h=Add(labels[i],x,178,76,48,()=>{next^=bits[ix]*256;UpdateHint();});
   Box(x,178,76,48,11,enabled?pale:h?back:paper,enabled?teal:line,1.4f);Txt(labels[i],x,202,76,18,enabled?teal:ink,true,1,true);
  }
  Add("key",458,178,144,48,()=>MenuAt(vals.Select(v=>Key.Name(v)),Array.IndexOf(vals,next&255),458,227,i=>{next=(next&3840)|vals[i];UpdateHint();}));
  Box(458,178,144,48,11,back,line);Txt(Key.Name(next&255),469,202,98,19,ink,true);IconAt("down",578,202,20,ink);
  Txt(direct?"写入原配置    "+Key.Name(next):"按 "+Key.Name(next)+"  →  触发 "+Key.Name(old),33,271,566,20,ink,true);
  Txt(hint,33,307,570,17,probed==0?teal:secondary);ButtonAt("取消","",319,349,126,46,Close);
  ButtonAt("继续","",460,349,142,46,next!=old&&Key.Allow(next)?(Action)Ok:null,1);
 }
 internal static int Ask(Form parent,int old,bool direct,int suggestion=0){using(var f=new Picker(old,direct,suggestion))return f.ShowDialog(parent)==DialogResult.OK?f.result:0;}
}
