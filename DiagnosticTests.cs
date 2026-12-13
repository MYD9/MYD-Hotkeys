using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
static class DiagnosisCases {
 static void Assert(bool v,string s){if(!v)throw new Exception(s);}
 internal static void Run(string dir){
  var data=new Inventory();var r=new Row{key=288};data.rows.Add(288,r);
  var file=Path.Combine(dir,"editor.json");
  File.WriteAllText(file,"[//shortcut\n{\"key\":\"alt+space\",\"when\":\"editorFocus\",\"command\":\"test://x\"},/*skip*/{\"key\":\"alt+space\",\"command\":\"-removed\"},{\"key\":\"ctrl+k ctrl+p\",\"command\":\"chord\"},]");
  data.Editor(file,"VS Code","Code");data.Editor(file,"Cursor","Cursor");
  Assert(r.items.Count==2&&r.items[0].action=="test://x"&&Diagnostic.Grade(data,r,null,false)=="low","local only");
  r.error=1409;Assert(Diagnostic.Grade(data,r,null,false)=="medium","local with external occupancy");
  r.items.Clear();Assert(Diagnostic.Grade(data,r,null,false)=="unknown","unknown");
  File.WriteAllText(file,"{\"remapShortcuts\":{\"global\":[{\"originalKeys\":\"164;32\"}],\"appSpecific\":[{\"originalKeys\":\"18;32\",\"targetApp\":\"demo.exe\"}]}}");
  data.KeyboardManager(file,false);
  Assert(r.items.Count==2&&Diagnostic.Scope(r.items[0])=="global"&&Diagnostic.Scope(r.items[1])=="local","pt");
  r.items.Clear();data.KeyboardManager(file,true);Assert(Diagnostic.Grade(data,r,null,false)=="unknown","disabled module");
  File.WriteAllText(file,"[General]\n[Hotkeys]\nOBSBasic.StartRecording={\"bindings\":[{\"alt\":true,\"key\":\"OBS_KEY_SPACE\"}]}");
  data.Obs(file);Assert(r.items.Count==3&&Diagnostic.Scope(r.items.Last())=="conditional","obs");
  r.items.Clear();
  File.WriteAllText(file,"{\"actions\":[{\"command\":\"copy\",\"keys\":[\"alt+space\"]}],\"keybindings\":[{\"keys\":\"alt+space\",\"id\":\"copy\"}],}");
  data.Terminal(file,"Windows Terminal");Assert(r.items.Count==1,"terminal");
  r.items.Clear();
  data.Add(288,"a","open","全局配置",file,"","one");data.Add(288,"b","toggle","全局配置",file,"","two");
  data.processes.Add("one");Assert(Diagnostic.Grade(data,r,null,false)=="medium","potential conflict");
  data.processes.Add("two");Assert(Diagnostic.Grade(data,r,null,false)=="high","active collision");
  var fg=new ProcessInfo{exe="sample",pid=31};
  var d=Diagnostic.Build(data,r,new Rule(288,0),false,true,1,new Observation{pressed=true,foreground=fg,managerHits=1});
  Assert(!d.ownerConfirmed&&d.manager=="block"&&d.reason.Contains("命中"),"no false attribution");
  Assert(Diagnostic.Build(data,r,null,false,false,0,new Observation{receiver=fg}).ownerConfirmed,"matched receiver");
  Assert(Receipt.Matches(288,0x312,(32<<16)+1)&&!Receipt.Matches(288,0x312,(32<<16)+2)&&!Receipt.Matches(288,0x100,(32<<16)+1),"hotkey filtering");
  Assert(ChordTest.Match(288,32,0,32)&&!ChordTest.Match(288,32,2,32)&&!ChordTest.Match(288,32,1,16)&&!ChordTest.Match(288,65,1,0),"single scoped chord");
  var stopped=Diagnostic.Build(data,r,null,false,false,0,new Observation{monitored=true,consumed=true,pressed=true});
  Assert(stopped.reason.Contains("拦截")&&!stopped.ownerConfirmed,"blocked not attributed");
  Console.WriteLine("Additional config adapters, scope, severity and attribution boundaries PASS");
 }
}
