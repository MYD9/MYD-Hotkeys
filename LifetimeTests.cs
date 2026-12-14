using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
static class LifetimeTests {
 internal static void WriteFixture(){
  string folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"MYD-permanent-"+Guid.NewGuid().ToString("N"))).FullName;
  string file=Path.Combine(folder,"fixture.json");
  File.WriteAllText(file,"{\"OpenWindowHotkey\":{\"Key\":\"Alt + G\"},\"Other\":123}");
  var b=new Binding{kind="st",field="OpenWindowHotkey",key=327,path=file,process="",app="Fixture",action="Demo"};
  var edit=AppSwitch.Disable(b,0);
  Check(File.ReadAllText(edit.bak).Contains("Alt + G"),"backup");
  Console.WriteLine(file);
 }
 static void Check(bool b,string msg){if(!b)throw new Exception("lifetime "+msg);}
 internal static void Run(string dir){
  string root=Directory.CreateDirectory(Path.Combine(dir,"lifetime")).FullName;
  const string v4="{\"Format\":\"MYD-Hotkeys\",\"Version\":4,\"Rules\":[{\"Old\":1663,\"New\":0,\"AllowOriginal\":false,\"DisableNew\":false,\"Scope\":null}],\"Paused\":false,\"Snapshot\":null,\"SnapshotTime\":\"\"}";
  var p=new Profiles(root);File.WriteAllText(p.v210,v4);
  var old=p.Read();Check(old.Version==5&&!old.Rules.Single().Background&&p.Reserved(p.v210),"v4 migration");
  var a=Profile.Parse(old.Pack());a.Rules.Add(new Rule(1664,0){Background=true});
  var id=StartupLink.Approval(a);
  a.Rules[1].Background=false;Check(id!=StartupLink.Approval(a),"approval");
  a.Rules[1].Background=true;
  Desk.SleepTemporary(a);Check(a.Rules[0].Dormant&&!a.Rules[1].Dormant,"separation");
  using(var engine=new Engine()){
   engine.Apply(a.Rules);
   Check(engine.Live&&engine.routes.Count==1&&engine.routes.ContainsKey(1664),"resident routes");
   a.Rules[1].Scope=AppPolicy.Make("block",new[]{"dummy.exe"},true);
   engine.Apply(a.Rules);Check(!engine.Live,"no active route");
  }
  a.Paused=true;p.Save(old,a);Check(File.ReadAllText(p.v210)==v4,"old file preserved");
  using(var desk=new TestDesk(root)){
   desk.state=desk.profiles.Read();
   Check(!desk.WantsResident&&desk.rules[1].Background,"paused profile");
   desk.ChangeLifetime(1663,true);
   Check(desk.rules.All(r=>r.Background),"gui promote");
   desk.ChangeLifetime(1663,false);
   desk.ChangeLifetime(1665,true);desk.Flip(1665);
   Check(desk.rules.Last().Background&&!desk.rules.First().Background,"new rule");
   desk.SaveScope(1665,AppPolicy.Make("allow",new[]{"dummy.exe"}));
   desk.Flip(1665);Check(desk.rules.Last().Background&&desk.rules.Last().Scope.Paused,"edit scope");
   desk.state.Paused=false;Check(!desk.WantsResident,"only idle background rules");
   desk.rules.Last().Scope.Paused=false;Check(desk.WantsResident,"active filter");
  }
  bool rejected=false;try{Profile.Parse(a.Pack().Replace("\"Background\":true","\"Background\":\"true\""));}catch{rejected=true;}
  Check(rejected,"invalid mode");
  string login=Directory.CreateDirectory(Path.Combine(root,"login")).FullName;
  using(var desk=new TestDesk(login)){
   var auto=new Profile{Rules=new List<Rule>{new Rule(1663,0),new Rule(1664,0){Background=true,Scope=AppPolicy.Make("block",new[]{"fixture.exe"})}}};
   desk.profiles.Save(desk.profiles.Read(),auto);
   desk.startup.Save(auto,null);
   Check(desk.LoadState(StartupLink.Approval(auto))&&desk.rules[0].Dormant&&!desk.rules[1].Dormant&&desk.CliLive,"approved sign-in isolation");
   desk.startup.Disable();
  }
  Console.WriteLine("Lifetime migration, authorization, temporary isolation, background routing and UI controls PASS");
 }
}
