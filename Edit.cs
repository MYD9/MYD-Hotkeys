using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Generic;
using Map=System.Collections.Generic.Dictionary<string,object>;
class Edit {
 internal string path,bak;
 internal byte[] before,after;
 static Exception Changed(){return new Exception("配置已变化或格式不支持，已停止操作。请重新扫描，或在原软件中设置。");}
 internal static byte[] Patch(Binding b,int next,byte[] old){
  if(next!=0&&!Key.Allow(next))throw Changed();
  int v=next&255,m=next>>8;
  if(b.kind=="link"){
   if(old.Length<76||BitConverter.ToInt32(old,0)!=76||!old.Skip(4).Take(16).SequenceEqual(new Guid("00021401-0000-0000-C000-000000000046").ToByteArray()))throw Changed();
   if((m&8)!=0)throw new Exception("快捷方式不支持 Win 键。");
   int prior=old[65];if((old[64]+((prior&1)*1024)+((prior&2)*256)+((prior&4)*64))!=b.key)throw Changed();
   byte[] ret=(byte[])old.Clone();ret[64]=(byte)v;ret[65]=(byte)(((m&1)<<2)|(m&2)|((m&4)>>2));return ret;
  }
  string s=new UTF8Encoding(false,true).GetString(old);
  string field="\""+Regex.Escape(b.field)+"\"\\s*:\\s*";
  string changed;
  if(b.kind=="ev"){changed=AppSwitch.ChangeEv(b,s,next);}
  else if(b.kind=="snip"){
   string raw=Inventory.SnipValue(s,b.field);
   var ns=Regex.Matches(raw,@"\d+").Cast<Match>().ToArray();
   if(ns.Length<1||ns.Length>2||ns.Any(t=>Inventory.Qt(int.Parse(t.Value))!=b.key)||!Regex.IsMatch(raw,"^\"?[0-9 ,]+\"?$"))throw Changed();
   if(v>=112&&v<=135)v+=0x1000030-112;
   else if(next!=0&&!(v>=48&&v<=57||v>=65&&v<=90||v==32))throw new Exception("Snipaste 写回支持字母、数字、空格和功能键。");
   int val=v+((m&1)*0x8000000)+((m&2)*0x2000000)+((m&4)*0x800000)+((m&8)*0x2000000);
   string find=b.field+"="+raw;var hits=Regex.Matches(s,@"(?m)^"+Regex.Escape(find)+@"(?=\r?$)");
   if(hits.Count!=1)throw Changed();
   changed=s.Remove(hits[0].Index,find.Length).Insert(hits[0].Index,b.field+"="+(next==0?"":Regex.Replace(raw,@"\d+",val.ToString())));
  }else{
   Map root=Store.Json().Deserialize<Map>(s.TrimStart('\ufeff'));
   if(b.kind=="st"){
    var hits=Regex.Matches(s,field+"\\{\\s*\"Key\"\\s*:\\s*\"(?<k>[^\"\\\\]*)\"\\s*\\}");
    if(hits.Count!=1||Key.Parse(Inventory.Get(Inventory.Obj(root,b.field),"Key"))!=b.key)throw Changed();
    if(v!=0&&!(v>=48&&v<=57||v>=65&&v<=90||v>=112&&v<=135||v==32||v==188||v==191))throw new Exception("此配置仅支持字母、数字、功能键、空格、逗号和斜杠。");
    var g=hits[0].Groups["k"];string text=next==0?"None":Key.Name(next).Replace("+"," + ").Replace(",","OemComma").Replace("/","OemQuestion");
    changed=s.Remove(g.Index,g.Length).Insert(g.Index,text);
   }else if(b.kind=="pt"||b.kind=="cmd"){
    if(next==0)throw new Exception("此模块可能自动恢复默认键。请使用“移开原键”。");
    var hits=Regex.Matches(s,field+"(?:\\{\\s*\"value\"\\s*:\\s*)?(?<x>\\{[^{}]*\\})");
    if(hits.Count!=1)throw Changed();
    var g=hits[0].Groups["x"];var obj=Store.Json().Deserialize<Map>(g.Value);
    if(Inventory.Decode(obj)!=b.key||obj.Count!=6||!obj.ContainsKey("key")||!obj.ContainsKey("code"))throw Changed();
    string text=g.Value;
    foreach(string k in new[]{"win","ctrl","alt","shift","code","key"}){
     int bit=k=="win"?8:k=="ctrl"?2:k=="alt"?1:4;
     string pattern="(\""+k+"\"\\s*:\\s*)(true|false|\\d+|\"[^\"\\\\]*\")";
     if(Regex.Matches(text,pattern).Count!=1)throw Changed();
     text=Regex.Replace(text,pattern,match=>match.Groups[1].Value+(k=="code"?v.ToString():k=="key"?"\"\"":(m&bit)!=0?"true":"false"));
    }
    if(Inventory.Decode(Store.Json().Deserialize<Map>(text))!=next)throw Changed();
    changed=s.Remove(g.Index,g.Length).Insert(g.Index,text);
   }else throw Changed();
   Store.Json().Deserialize<Map>(changed.TrimStart('\ufeff'));
  }
  if(changed==s)throw Changed();
  return Encoding.UTF8.GetBytes(changed);
 }
 static bool Running(string name){
  var ps=Process.GetProcessesByName(name);foreach(var p in ps)p.Dispose();return ps.Length>0;
 }
 internal static void Check(Binding b){
  if(b.kind==""||!File.Exists(b.path)||(File.GetAttributes(b.path)&(FileAttributes.ReparsePoint|FileAttributes.ReadOnly))!=0)throw Changed();
  if(!String.IsNullOrEmpty(b.process)&&(Running(b.process)||(AppSwitch.Moves(b)&&Running("PowerToys"))))
   throw new Exception("请从托盘完全退出 "+b.app+"，再写入或恢复，以免被软件覆盖。也请检查后台进程是否仍在运行。");
 }
 internal static void Replace(string path,byte[] original,byte[] bytes,out string bak,string tag=""){
  string suffix=".myd-"+tag+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N").Substring(0,8);
  string tmp=path+suffix+".tmp";bak=path+suffix+".bak";
  if(!File.ReadAllBytes(path).SequenceEqual(original))throw Changed();
  using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write)){f.Write(bytes,0,bytes.Length);f.Flush(true);}
  if(!File.ReadAllBytes(path).SequenceEqual(original))throw Changed();
  File.Replace(tmp,path,bak);
  if(!File.ReadAllBytes(bak).SequenceEqual(original)||!File.ReadAllBytes(path).SequenceEqual(bytes))
    throw new IOException("写入期间配置发生变化，请核对备份 "+bak);
 }
 internal Binding source;
 internal static Edit Apply(Binding b,int next,string tag=""){
  Check(b);var e=new Edit{source=b,path=b.path};
  if(new FileInfo(e.path).Length>4000000)throw Changed();
  e.before=File.ReadAllBytes(e.path);e.after=Patch(b,next,e.before);
  Check(b);Replace(e.path,e.before,e.after,out e.bak,tag);return e;
 }
 internal void Undo(){Check(source);string backup;Replace(path,after,before,out backup);}
}
