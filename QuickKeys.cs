using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

static class Compose {
 internal static readonly string[] Names={"Ctrl","Alt","Shift","Win"};
 internal static readonly int[] Bits={2,1,4,8};
 internal static int Read(string text,out int main){
  string s=Key.Clean(text);main=0;
  if(s=="")return 0;
  string[] tokens=s.TrimEnd('+').Split('+');int mods=0;
  for(int i=0;i<tokens.Length;i++){
   int j=Array.FindIndex(Names,n=>String.Equals(n,tokens[i],StringComparison.OrdinalIgnoreCase));
   if(j>=0){mods|=Bits[j];continue;}
   if(i==tokens.Length-1)main=Key.Parse(tokens[i]);
   if(main==0){main=0;return 0;}
  }
  return mods;
 }
 internal static string Format(int mods,int main){
  if(main!=0)return Key.Name((mods<<8)|main);
  if(mods==0)return "";
  return string.Concat(Names.Where((s,i)=>(mods&Bits[i])!=0).Select(s=>s+"+"));
 }
 internal static bool Match(int key,int mods,int main){
  return main!=0?key==((mods<<8)|main):((key>>8)&mods)==mods;
 }
}
partial class Desk {
 internal int ResultCount {get{return shown.Count;}}
 internal void ComposeKey(int value,bool modifier){
  int main;int mask=Compose.Read(query.Text,out main);
  if(modifier)mask^=value;
  else main=main==value?0:value;
  query.Visible=true;
  query.Text=Compose.Format(mask,main);
  query.Focus();query.SelectionStart=query.TextLength;query.SelectionLength=0;
  focus=-1;Invalidate();
 }
 void ChooseMain(float x){
  var menu=new ContextMenuStrip{ShowImageMargin=false,Font=new Font("Microsoft YaHei UI",10.5f),BackColor=paper,ForeColor=ink};
  int current;Compose.Read(query.Text,out current);
  var pending=new HashSet<int>(Key.names.Keys);
  Action<string,IEnumerable<int>> group=(title,nums)=>{
   var parent=new ToolStripMenuItem(title);parent.Padding=new Padding(10,5,12,5);
   foreach(int n in nums){
    if(!pending.Remove(n))continue;
    int key=n;
    var it=new ToolStripMenuItem(Key.Name(key).Replace("&","&&")){Checked=current==key,Padding=new Padding(5,4,8,4)};
    it.Click+=delegate{Run(()=>ComposeKey(key,false));};
    parent.DropDownItems.Add(it);
   }
   if(parent.DropDownItems.Count!=0)menu.Items.Add(parent);
  };
  group("方向与导航",new[]{37,38,39,40,33,34,36,35,45,46});
  group("常用特殊键",new[]{32,9,13,27,8,44,19,20,144,145,93});
  group("功能键  F1 – F12",Enumerable.Range(112,12));
  group("功能键  F13 – F24",Enumerable.Range(124,12));
  group("字母  A – M",Enumerable.Range(65,13));
  group("字母  N – Z",Enumerable.Range(78,13));
  group("数字  0 – 9",Enumerable.Range(48,10));
  group("小键盘",Enumerable.Range(96,16));
  group("标点与符号",Enumerable.Range(186,7).Concat(Enumerable.Range(219,5)).Concat(new[]{226}));
  group("浏览器与媒体",Enumerable.Range(166,18));
  group("其他键",pending.OrderBy(k=>k).ToArray());
  menu.Closed+=delegate{if(IsHandleCreated&&!IsDisposed)BeginInvoke((Action)menu.Dispose);};
  menu.Show(this,new Point(Px(x),Px(256)));
 }
 void QuickStrip(){
  int main;int mask=Compose.Read(query.Text,out main);
  float x=35;int[] specials={32,9,13,27,8};string[] labels={"空格","Tab","Enter","Esc","退格"};
  for(int i=0;i<9;i++){
   bool mod=i<4;int k=mod?Compose.Bits[i]:specials[i-4];
   string name=mod?Compose.Names[i]:labels[i-4];
   float w=new float[]{72,64,78,66,73,62,78,60,70}[i];
   bool chosen=mod?(mask&k)!=0:main==k;
   bool hot=Add("chip:"+name,x,214,w,39,()=>ComposeKey(k,mod));
   Box(x,214,w,39,10,chosen?pale:hot?C(0xeef3f7):back,chosen?teal:line,chosen?1.6f:1);
   Txt(name,x,233,w,17,chosen?teal:secondary,chosen,1,mod||i==5||i==6||i==7);
   x+=w+9;if(i==3){Stroke(line,1.2f,x+2,221,x+2,246);x+=13;}
  }
  bool more=main!=0&&!specials.Contains(main);
  float mx=x;
  bool active=Add("moreKeys",mx,214,leftEnd-mx-72,39,()=>ChooseMain(mx));
  Box(mx,214,leftEnd-mx-72,39,10,more?pale:active?C(0xeef3f7):back,more?teal:line);
  Txt(more?Key.Name(main):"更多键",mx+3,233,leftEnd-mx-105,16.5f,more?teal:secondary,more,1);
  IconAt("down",leftEnd-91,233,16,more?teal:secondary);
  bool clear=Add("clearKeys",leftEnd-66,214,66,39,ResetSearch);
  Txt("清空",leftEnd-66,233,66,17,clear?teal:secondary,false,1);
 }
 internal static bool IsOn(Rule rule,int k){
  return rule==null||(rule.Old==k?rule.AllowOriginal:!rule.DisableNew);
 }
 internal void Flip(int key){
  if(!Key.Allow(key))return;
  Rule old=RuleFor(key);bool enable=!IsOn(old,key);
  var copy=old==null?new Rule(key,0):new Rule(old.Old,old.New){AllowOriginal=old.AllowOriginal,DisableNew=old.DisableNew};
  if(key==copy.Old)copy.AllowOriginal=enable;else copy.DisableNew=!enable;
  var list=rules.Where(v=>v!=old).ToList();
  if(copy.New!=0||!copy.AllowOriginal)list.Add(copy);
  bool selected=Current!=null&&Current.key==key;
  Commit(list);
  if(selected&&(Current==null||Current.key!=key)){
   int i=shown.FindIndex(v=>v.key==key);
   if(i>=0)SelectIndex(i);
   else{appFilter="";query.Visible=true;query.Text=Key.Name(key);SetMode(7);}
  }
  Notify(Key.Name(key)+(enable?" 已取消拦截":" 已设拦截，请按一次该组合核对本键命中次数")+(paused?"。全部规则暂停中，恢复规则后生效。":"。退出管家即停止。"));
 }
 void SingleSwitch(int k,float x,float y,float w){
  bool allowed=Key.Allow(k),on=IsOn(RuleFor(k),k);
  bool hot=Add("toggleKey",x,y,w,54,allowed?(Action)(()=>{var row=Current;if(row!=null)Flip(row.key);}):null);
  Box(x,y,w,54,12,!allowed?back:hot?(on?pale:C(0xf3f5f7)):paper,hot?teal:line,1.3f);
  string s=!allowed?"保护按键":on?(RuleFor(k)!=null&&RuleFor(k).New==k&&!paused?"改键中":"已放行"):paused?"暂停拦截":!engine.Live?"未运行":engine.Count(k)>0?"已命中":"待验证";
  Txt(s,x+16,y+27,w-107,20,!allowed?muted:on?teal:paused?secondary:danger,true,1);
  float sx=x+w-88;Color track=!allowed?C(0xcdd2d9):on?teal:C(0x8b95a2);
  Box(sx,y+11,63,32,16,track);Dot(sx+(on?47:16),y+27,12,paper);
 }
}
