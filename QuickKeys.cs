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
  var menu=MenuGlass();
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
   if(parent.DropDownItems.Count!=0){StylePopup(parent.DropDown);menu.Items.Add(parent);}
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
  menu.Show(this,new Point(Px(x),Px(294)));
 }
 void QuickStrip(){
  int main;int mask=Compose.Read(query.Text,out main);
  float x=content;int[] specials={32,9,13,27,8};string[] labels={"空格","Tab","Enter","Esc","退格"};
  float ratio=Math.Min(1.21f,(leftEnd-x-151)/544f);
  for(int i=0;i<9;i++){
   bool mod=i<4;int k=mod?Compose.Bits[i]:specials[i-4];
   string name=mod?Compose.Names[i]:labels[i-4];
   float w=new float[]{51,46,59,52,55,49,61,50,55}[i]*ratio;
   bool chosen=mod?(mask&k)!=0:main==k;
   bool hot=Add("chip:"+name,x,251,w,40,()=>ComposeKey(k,mod));
   Box(x,251,w,40,6,chosen?accent:hot?pale:paper,chosen?accent:line,1.25f);
   Txt(name,x,271,w,17,chosen?paper:ink,false,1,mod||i==5||i==6||i==7);
   x+=w+6*ratio;if(i==3)x+=10*ratio;
  }
  bool more=main!=0&&!specials.Contains(main);
  float mx=x,extra=Math.Min(115,leftEnd-mx-53);
  bool active=Add("moreKeys",mx,251,extra,40,()=>ChooseMain(mx));
  Box(mx,251,extra,40,6,more?accent:active?pale:paper,more?accent:line,1.25f);
  Txt(more?Key.Name(main):"更多键",mx+3,271,extra-25,16,more?paper:ink,false,1);
  IconAt("down",mx+extra-15,271,15,more?paper:ink);
  bool clear=Add("clearKeys",mx+extra,251,53,40,ResetSearch);
  Txt("清空",mx+extra,271,53,17,clear?secondary:accent,false,1);
 }
 internal static bool IsOn(Rule rule,int k){
  if(rule!=null&&rule.Scope!=null)return rule.Scope.Paused;
  return rule==null||(rule.Old==k?rule.AllowOriginal:!rule.DisableNew);
 }
 internal void Flip(int key){
  if(!Key.Allow(key))return;
  Rule old=RuleFor(key);
  if(old!=null&&old.Dormant){ChangeLifetime(key,false);return;}
  if(old!=null&&old.Scope!=null){
   var next=AppPolicy.Make(old.Scope.Mode,old.Scope.Apps,!old.Scope.Paused);
   SaveScope(key,next);return;
  }
  bool enable=!IsOn(old,key);
  var copy=old==null?new Rule(key,0):new Rule(old.Old,old.New){AllowOriginal=old.AllowOriginal,DisableNew=old.DisableNew};
  copy.Background=Chosen(key);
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
  Notify(Key.Name(key)+(enable?" 已取消拦截":" 已设拦截，请按一次该组合核对本键命中次数")+(paused?"。全部规则暂停中，恢复规则后生效。":copy.Background?"。关闭窗口后后台继续运行。":"。关闭窗口后停止。"));
 }
 void SingleSwitch(int k,float x,float y,float w){
  bool allowed=Key.Allow(k),on=IsOn(RuleFor(k),k);
  bool hot=Add("toggleKey",x,y,w,54,allowed?(Action)(()=>{var row=Current;if(row!=null)Flip(row.key);}):null);
  if(hot)Box(x,y,w,54,11,pale);
  string s=!allowed?"保护按键":on?(RuleFor(k)!=null&&RuleFor(k).New==k&&!paused?"改键中":"已放行"):paused?"暂停拦截":!engine.Live?"未运行":engine.Count(k)>0?"已命中":"待验证";
  Rule active=RuleFor(k);
  if(active!=null&&active.Scope!=null){
   on=!active.Scope.Paused;
   s=!on?"已停用":paused?"已暂停":!engine.Live?"未运行":"已启用";
  }
  if(active!=null&&active.Dormant){on=false;s="已停止";}
  Txt(s,x+1,y+27,w-68,18,!allowed?muted:paused&&!on?secondary:ink,false,1);
  Switch(x+w-57,y+13,55,28,on&&allowed,allowed);
 }
}
