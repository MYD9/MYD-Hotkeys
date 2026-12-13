using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using Map=System.Collections.Generic.Dictionary<string,object>;

// Recovery records are adjacent backups, looked up only beside files found by the scanner.
// No pathname or edit instruction comes from imported portable profiles.
static class AppSwitch {
 internal static bool Moves(Binding b){return b.kind=="cmd"||b.kind=="pt";}
 internal static bool Can(Binding b){return b!=null&&Key.Allow(b.key)&&(b.kind=="st"||b.kind=="snip"||b.kind=="link"||b.kind=="ev"||Moves(b));}
 internal static int EvKey(int i){return (i&255)+((i&256)!=0?512:0)+((i&512)!=0?256:0)+(i&3072);}
 static Exception Conflict(){return new IOException("此项已被其他程序修改，或无法安全识别。请重新扫描，在原软件内核对。");}
 static byte[] Read(string path){
  var f=new FileInfo(path);if(!f.Exists||f.Length>4000000||(f.Attributes&FileAttributes.ReparsePoint)!=0)throw Conflict();
  return File.ReadAllBytes(path);
 }
 static string Pattern(Binding b){
  if(!Regex.IsMatch(b.field,@"^[a-zA-Z0-9_. -]{1,80}$"))throw Conflict();
  string name=Regex.Escape(b.field);
  if(b.kind=="ev"||b.kind=="snip")return @"(?m)^"+name+@"=(?<x>[^\r\n]*)(?=\r?$)";
  string start="\""+name+"\"\\s*:\\s*";
  if(b.kind=="st")return start+"\\{\\s*\"Key\"\\s*:\\s*\"(?<x>[^\"\\\\]*)\"\\s*\\}";
  if(Moves(b))return start+"(?:\\{\\s*\"value\"\\s*:\\s*)?(?<x>\\{[^{}]*\\})";
  throw Conflict();
 }
 static Group Part(Binding b,string s){
  var found=Regex.Matches(s,Pattern(b));if(found.Count!=1)throw Conflict();return found[0].Groups["x"];
 }
 internal static string ChangeEv(Binding b,string raw,int next){
  var part=Part(b,raw);
  if(!Regex.IsMatch(part.Value,@"^[0-9]+(,[0-9]+)*$")||!b.field.EndsWith("_keys"))throw Conflict();
  var numbers=part.Value.Split(',').Select(int.Parse).ToList();
  if(numbers.Count(n=>EvKey(n)==b.key)!=1||next!=0&&numbers.Any(n=>EvKey(n)==next))throw Conflict();
  int i=numbers.FindIndex(n=>EvKey(n)==b.key);
  if(next==0)numbers.RemoveAt(i);
  else numbers[i]=(numbers[i]&~4095)|(next&255)|((next&256)<<1)|((next&512)>>1)|(next&3072);
  return raw.Remove(part.Index,part.Length).Insert(part.Index,string.Join(",",numbers));
 }
 internal static Edit Disable(Binding b,int move){
  if(!Can(b)||b.off||Moves(b)!=(move!=0)||move==b.key)throw Conflict();
  if(b.kind!="link")Pattern(b);
  if(move!=0&&Key.Probe(move)!=0)throw new Exception("候选键已被占用或不可用，请重新选择。");
  string tag="off-"+b.key+"-"+move+"-"+(b.kind=="link"?"link":b.field)+"-";
  return Edit.Apply(b,move,tag);
 }
 static byte[] RestoreOnly(Binding b,byte[] current){
  var original=Read(b.recovery);
  var expected=Edit.Patch(b,b.moved,original);
  if(current.SequenceEqual(expected))return original;
  if(b.kind=="link")throw Conflict();
  var utf=new UTF8Encoding(false,true);string text=utf.GetString(current);
  var actual=Part(b,text);var wanted=Part(b,utf.GetString(expected));var saved=Part(b,utf.GetString(original));
  if(Moves(b)){
   var now=Store.Json().Deserialize<Map>(actual.Value);
   if(now.Count!=6||!new[]{"alt","win","ctrl","shift","code","key"}.All(k=>now.ContainsKey(k))||Inventory.Decode(now)!=b.moved)throw Conflict();
  }else if(b.kind=="st"){
   if(actual.Value!="None")throw Conflict();
  }else if(actual.Value!=wanted.Value)throw Conflict();
  string fixedText=text.Remove(actual.Index,actual.Length).Insert(actual.Index,saved.Value);
  var result=utf.GetBytes(fixedText);
  var check=Edit.Patch(b,b.moved,result);
  if(!Moves(b)&&!check.SequenceEqual(current))throw Conflict();
  return result;
 }
 internal static Edit Enable(Binding b){
  if(!Can(b)||!b.off)throw Conflict();
  Edit.Check(b);var e=new Edit{source=b,path=b.path,before=Read(b.path)};
  e.after=RestoreOnly(b,e.before);Edit.Check(b);
  Edit.Replace(b.path,e.before,e.after,out e.bak);return e;
 }
 internal static void Discover(Inventory inv,string path,string kind,string app,string process,Func<string,string> label){
  string prefix=Path.GetFileName(path)+".myd-off-";
  var seen=new HashSet<string>();
  foreach(string file in Directory.EnumerateFiles(Path.GetDirectoryName(path),prefix+"*.bak").OrderByDescending(f=>f.Length>31?f.Substring(f.Length-31):f,StringComparer.Ordinal)){
   string n=Path.GetFileName(file);if(!n.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))continue;
   var m=Regex.Match(n.Substring(prefix.Length),@"^(\d{1,4})-(\d{1,4})-([a-zA-Z0-9_. -]{1,80})-\d{8}-\d{9}-[a-f0-9]{8}\.bak$");
   if(!m.Success)continue;
   string field=m.Groups[3].Value;
   if(!seen.Add(field))continue;
   int k=int.Parse(m.Groups[1].Value),moved=int.Parse(m.Groups[2].Value);
   if(!inv.rows.ContainsKey(k)||!Key.Allow(k)||moved==k||moved!=0&&!Key.Allow(moved))continue;
   if(kind=="link"&&field!="link"||kind=="cmd"&&field!="Hotkey"||kind=="st"&&!field.EndsWith("Hotkey")||kind=="ev"&&!field.EndsWith("_keys"))continue;
   var b=new Binding{app=app,action=label(field),process=process,kind=kind,field=kind=="link"?"":field,key=k,path=path,recovery=file,moved=moved,scope=moved==0?"此项已关闭":"已移至 "+Key.Name(moved)};
   if(Moves(b)!=(moved!=0))continue;
   try{
    if(inv.rows[k].items.Any(t=>t.path==path&&t.field==b.field))continue;
    RestoreOnly(b,Read(path));
    inv.rows[k].items.Add(b);
    if(moved!=0)foreach(var alt in inv.rows[moved].items.Where(t=>t.path==path&&t.field==field))alt.origin=k;
   }catch{inv.issues.Add(app+" · "+field+" 的原备份与当前配置不符，未自动恢复。");}
  }
 }
}
