using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using Map=System.Collections.Generic.Dictionary<string,object>;
class Profile {
 public string Format {get;set;}
 public int Version {get;set;}
 public List<Rule> Rules {get;set;}
 public bool Paused {get;set;}
 public string SnapshotTime {get;set;}
 public Dictionary<string,string> Snapshot {get;set;}
 public Profile(){Format="MYD-Hotkeys";Version=5;Rules=new List<Rule>();SnapshotTime="";}
 internal void Check(){
  if(Format!="MYD-Hotkeys"||Version!=5||Rules==null||Rules.Count>2432||Rules.Any(r=>r==null))throw new InvalidDataException("配置版本或规则列表无效。");
  Rule.Validate(Rules);
  if(SnapshotTime==null||SnapshotTime.Length>35||SnapshotTime.Any(Char.IsControl))throw new InvalidDataException("快照时间格式错误。");
  if(Snapshot!=null){
   var valid=new HashSet<string>(Enumerable.Range(0,16).SelectMany(m=>Key.names.Keys.Select(v=>Key.Name(m*256+v))));
   if(Snapshot.Count!=valid.Count||Snapshot.Any(p=>!valid.Contains(p.Key)||p.Value==null||p.Value.Length>16000||p.Value.Any(Char.IsControl)))throw new InvalidDataException("基准快照缺失或含有无效键值。");
  }
 }
 internal string Pack(){
  Check();string s=Store.Json().Serialize(this);if(Encoding.UTF8.GetByteCount(s)>7900000)throw new InvalidDataException("配置过大。");return s;
 }
 internal static Profile Parse(string text,Profile keep=null){
  if(String.IsNullOrWhiteSpace(text)||text.Length>8000000)throw new InvalidDataException("文件为空或过大。");
  var serializer=Store.Json();serializer.RecursionLimit=12;
  var raw=serializer.DeserializeObject(text);var map=raw as Map;bool legacy=raw is object[];
  if(!legacy&&(map==null||!map.ContainsKey("Format")||!map.ContainsKey("Version")||!map.ContainsKey("Rules")||!map.ContainsKey("Snapshot")||!map.ContainsKey("SnapshotTime")||!map.ContainsKey("Paused")||!(map["Paused"] is bool)||map.Count!=6))throw new InvalidDataException("请选择本管家导出的配置 JSON，不能导入普通清单。");
  var records=(legacy?raw:map["Rules"]) as object[];
  if(records==null)throw new InvalidDataException("规则列表无效。");
  foreach(object item in records){
   var r=item as Map;
   bool v5=!legacy&&map["Version"] is int&&(int)map["Version"]==5;
   if(r!=null&&r.Count==6){
    if(!r.ContainsKey("Background")||!(r["Background"] is bool)||(!v5&&(!legacy||(bool)r["Background"])))throw new InvalidDataException("生效方式无效。");
    r.Remove("Background");
   }else if(v5)throw new InvalidDataException("缺少生效方式。");
   if(r!=null&&r.Count==5){
    if(!r.ContainsKey("Scope")||r["Scope"]!=null&&(legacy||!(map["Version"] is int)||((int)map["Version"]!=4&&!v5)))throw new InvalidDataException("规则范围格式无效。");
    if(r["Scope"]!=null){
     var scope=r["Scope"] as Map;
     if(scope==null||scope.Count!=3||!scope.ContainsKey("Mode")||!(scope["Mode"] is string)||!scope.ContainsKey("Paused")||!(scope["Paused"] is bool)||!scope.ContainsKey("Apps")||!(scope["Apps"] is object[])||((object[])scope["Apps"]).Any(x=>!(x is string)))throw new InvalidDataException("应用清单格式错误。");
    }
   }
   if(r!=null&&r.Count>=4&&(!r.ContainsKey("AllowOriginal")||!r.ContainsKey("DisableNew")||!(r["AllowOriginal"] is bool)||!(r["DisableNew"] is bool)))throw new InvalidDataException("快捷键开关值无效。");
   if(r==null||(r.Count!=2&&r.Count!=4&&r.Count!=5)||!r.ContainsKey("Old")||!r.ContainsKey("New")||!(r["Old"] is int)||!(r["New"] is int))throw new InvalidDataException("规则键值无效或不完整。");
  }
  Profile p=legacy?new Profile{Rules=serializer.Deserialize<List<Rule>>(text),Snapshot=keep==null?null:keep.Snapshot,SnapshotTime=keep==null?"":keep.SnapshotTime,Paused=keep!=null&&keep.Paused}:serializer.Deserialize<Profile>(text);
  if(p.Version==2||p.Version==3||p.Version==4)p.Version=5;
  p.Check();return p;
 }
}
class Profiles {
 internal readonly string active,previous,legacy,snapshot,v2,v2prev,v21,v21prev,v22,v22prev,v23,v23prev,v24,v24prev,v25,v25prev,v26,v26prev,v27,v27prev,v28,v28prev,v29,v29prev,v210,v210prev;
 string loaded;
 internal Profiles(string dir){
  active=Path.Combine(dir,"MYD-Hotkeys-v2.11.profile.json");previous=Path.Combine(dir,"MYD-Hotkeys-v2.11.previous.json");
  v210=Path.Combine(dir,"MYD-Hotkeys-v2.10.profile.json");v210prev=Path.Combine(dir,"MYD-Hotkeys-v2.10.previous.json");
  v29=Path.Combine(dir,"MYD-Hotkeys-v2.9.profile.json");v29prev=Path.Combine(dir,"MYD-Hotkeys-v2.9.previous.json");
  v28=Path.Combine(dir,"MYD-Hotkeys-v2.8.profile.json");v28prev=Path.Combine(dir,"MYD-Hotkeys-v2.8.previous.json");
  v27=Path.Combine(dir,"MYD-Hotkeys-v2.7.profile.json");v27prev=Path.Combine(dir,"MYD-Hotkeys-v2.7.previous.json");
  v26=Path.Combine(dir,"MYD-Hotkeys-v2.6.profile.json");v26prev=Path.Combine(dir,"MYD-Hotkeys-v2.6.previous.json");
  v25=Path.Combine(dir,"MYD-Hotkeys-v2.5.profile.json");v25prev=Path.Combine(dir,"MYD-Hotkeys-v2.5.previous.json");
  v24=Path.Combine(dir,"MYD-Hotkeys-v2.4.profile.json");v24prev=Path.Combine(dir,"MYD-Hotkeys-v2.4.previous.json");
  v23=Path.Combine(dir,"MYD-Hotkeys-v2.3.profile.json");v23prev=Path.Combine(dir,"MYD-Hotkeys-v2.3.previous.json");
  v22=Path.Combine(dir,"MYD-Hotkeys-v2.2.profile.json");v22prev=Path.Combine(dir,"MYD-Hotkeys-v2.2.previous.json");
  v21=Path.Combine(dir,"MYD-Hotkeys-v2.1.profile.json");v21prev=Path.Combine(dir,"MYD-Hotkeys-v2.1.previous.json");
  v2=Path.Combine(dir,"MYD-Hotkeys.profile.json");v2prev=Path.Combine(dir,"MYD-Hotkeys.previous.json");
  legacy=Path.Combine(dir,"MYD-Hotkeys.rules.json");snapshot=Path.Combine(dir,"MYD-Hotkeys.snapshot.json");
 }
 internal Profile Read(){
  if(File.Exists(active)){loaded=Store.Load(active);return Profile.Parse(loaded);}
  if(File.Exists(v210))return Profile.Parse(Store.Load(v210));
  if(File.Exists(v29))return Profile.Parse(Store.Load(v29));
  if(File.Exists(v28))return Profile.Parse(Store.Load(v28));
  if(File.Exists(v27))return Profile.Parse(Store.Load(v27));
  if(File.Exists(v26))return Profile.Parse(Store.Load(v26));
  if(File.Exists(v25))return Profile.Parse(Store.Load(v25));
  if(File.Exists(v24))return Profile.Parse(Store.Load(v24));
  if(File.Exists(v23))return Profile.Parse(Store.Load(v23));
  if(File.Exists(v22))return Profile.Parse(Store.Load(v22));
  if(File.Exists(v21))return Profile.Parse(Store.Load(v21));
  if(File.Exists(v2))return Profile.Parse(Store.Load(v2));
  var p=File.Exists(legacy)?Profile.Parse(Store.Load(legacy)):new Profile();
  if(File.Exists(snapshot)){p.Snapshot=Store.Json().Deserialize<Dictionary<string,string>>(Store.Load(snapshot));p.SnapshotTime=File.GetLastWriteTime(snapshot).ToString("MM-dd HH:mm");}
  p.Check();return p;
 }
 internal bool Reserved(string path){
  return new[]{active,previous,legacy,snapshot,v2,v2prev,v21,v21prev,v22,v22prev,v23,v23prev,v24,v24prev,v25,v25prev,v26,v26prev,v27,v27prev,v28,v28prev,v29,v29prev,v210,v210prev}.Any(f=>Path.GetFullPath(f).Equals(Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase));
 }
 internal void Export(string path,Profile p){
  if(Reserved(path))throw new Exception("请选择另一个名称，避免覆盖运行配置。");
  if(!String.Equals(Path.GetExtension(path),".json",StringComparison.OrdinalIgnoreCase))throw new Exception("请使用 .json 文件。");
  Store.Write(path,p.Pack());
 }
 internal void Save(Profile current,Profile next){
  string data=next.Pack();
  if((File.Exists(active)?Store.Load(active):null)!=loaded)throw new Exception("运行配置已被外部修改，请先导出，重启后再试。");
  if(loaded!=null){
   try{Profile.Parse(loaded);}
   catch{Store.Write(active+"."+Guid.NewGuid().ToString("N")+".invalid",loaded);}
  }
  Store.Write(previous,current.Pack());Store.Write(active,data);loaded=data;
 }
}
