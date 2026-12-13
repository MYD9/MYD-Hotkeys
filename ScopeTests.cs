using System;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;
static class ScopeTests {
 sealed class Fake:Engine {
  internal string name;internal int calls;
  internal override string CurrentImage(){calls++;return name;}
 }
 static void Check(bool ok,string label){if(!ok)throw new Exception("scope "+label);}
 static void Reject(Action a){try{a();}catch{return;}throw new Exception("invalid scope accepted");}
 sealed class DialogFixture:ScopeDialog {
  internal DialogFixture():base(288,null,new[]{"Code.exe","chrome.exe"}){}
  internal void ClickTest(string name){
   Refresh();var a=targets.Single(x=>x.name==name).rect;
   var m=new MouseEventArgs(MouseButtons.Left,1,Px(a.X+a.Width/2),Px(a.Y+a.Height/2),0);
   OnMouseDown(m);OnMouseUp(m);Application.DoEvents();
  }
 }
 internal static void Preview(Form owner,string path){
  var scope=AppPolicy.Make("block",new[]{"chrome.exe","Code.exe"});
  using(var dialog=new ScopeDialog(288,scope,new[]{"chrome.exe","Code.exe","msedge.exe","notepad.exe","PowerToys.exe","WindowsTerminal.exe","explorer.exe","Snipaste.exe"})){
   dialog.StartPosition=FormStartPosition.Manual;dialog.Location=new Point(-30000,-30000);
   dialog.Show(owner);Application.DoEvents();
   using(var bitmap=new Bitmap(dialog.Width,dialog.Height)){
    dialog.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(path+".scope.png",System.Drawing.Imaging.ImageFormat.Png);
   }
   dialog.Close();
  }
 }
 internal static void Run(string folder){
  using(var dialog=new DialogFixture()){
   dialog.StartPosition=FormStartPosition.Manual;dialog.Location=new Point(-30000,-30000);
   dialog.Show();Application.DoEvents();
   dialog.ClickTest("仅放行所选应用");dialog.ClickTest("app:Code.exe");dialog.ClickTest("app:chrome.exe");
   dialog.ClickTest("app:Code.exe");dialog.ClickTest("保存范围");
   Check(dialog.Result!=null&&dialog.Result.Mode=="allow"&&dialog.Result.Apps.Single()=="chrome.exe","GUI range selection");
  }
  const int k=1604;
  var apps=new[]{"Code.exe",@"C:\My Apps\Draw.exe","code.EXE"};
  var block=AppPolicy.Make("block",apps);
  var allow=AppPolicy.Make("allow",apps);
  Check(block.Apps.Length==2,"dedup");
  Check(block.Block(@"D:\Editor\CODE.exe")&&!block.Block(@"D:\Editor\code-helper.exe"),"exact");
  Check(!block.Block(@"D:\Other\Draw.exe")&&block.Block(@"c:\my apps\draw.EXE"),"absolute path");
  Check(!allow.Block(@"C:\My Apps\draw.exe")&&allow.Block(@"C:\Other\draw.exe"),"allow inverse");
  Check(!block.Block(null)&&allow.Block(null),"unknown");
  foreach(string bad in new[]{"", "*.exe","foo","..\\foo.exe","Z:fake.exe",@"C:\..\fault.exe","code.exe;code.exe", @"\\remote\dir\test.exe"}){
   Reject(()=>AppPolicy.Make("block",new[]{bad}));
  }
  Reject(()=>AppPolicy.Make("other",apps));
  Reject(()=>AppPolicy.Make("allow",new string[0]));
  Reject(()=>Rule.Validate(new[]{new Rule(k,1664){Scope=block}}));
  Reject(()=>Rule.Validate(new[]{new Rule(k,0){Scope=allow},new Rule(k,0)}));
  Reject(()=>Rule.Validate(new[]{new Rule(9,0){Scope=allow}}));
  var r=new Rule(k,0){Scope=block};
  using(var e=new Fake()){
   var map=new Dictionary<int,int>{{k,0},{1665,0}};
   var filters=new Dictionary<int,AppPolicy>{{k,block}};
   e.SetRoutes(map,filters);e.name="Code.exe";
   Check(e.Decide(65,false,0)==-1&&e.calls==0,"no unrelated lookup");
   Check(e.Decide(68,false,6)==0,"blocked");e.name="other.exe";
   Check(e.Decide(68,false,6)==0&&e.Decide(68,true,0)==0&&e.Count(k)==1,"blocked repeat pinned");
   Check(e.Decide(68,false,6)==-1,"pass");e.name="Code.exe";
   Check(e.Decide(68,false,6)==-1&&e.Decide(68,true,0)==-1&&e.Count(k)==1,"passed repeat pinned");
   filters[k]=allow;
   Check(e.Decide(68,false,6)==-1&&e.Decide(68,true,6)==-1,"allow");
   e.name="other.exe";
   Check(e.Decide(68,false,6)==0&&e.Decide(68,true,6)==0,"outside");
   Check(e.Decide(129,false,6)==0&&e.Decide(129,true,6)==0,"global still works");
   var rare=new Rule(1663,0){Scope=block};
   e.Apply(new List<Rule>{rare});
   e.name="code.exe";Check(e.Decide(127,false,6)==0&&e.Decide(127,true,6)==0,"scoped routing from Apply");
   e.name="other.exe";Check(e.Decide(127,false,6)==-1&&e.Decide(127,true,6)==-1,"scope allow from Apply");
   rare.Scope=AppPolicy.Make("allow",apps,true);e.Apply(new List<Rule>{rare});
   Check(!e.Live&&e.Decide(127,false,6)==-1,"suspended scope releases engine");
   e.Dispose();
  }
  var profile=new Profile{Rules=new List<Rule>{r}};
  var copy=Profile.Parse(profile.Pack());
  Check(copy.Version==4&&copy.Rules.Single().Scope.Same(block),"v4 roundtrip");
  Reject(()=>Profile.Parse(profile.Pack().Replace("\"block\"","\"unknown\"")));
  Reject(()=>Profile.Parse(profile.Pack().Replace("\"Apps\"","\"Other\"")));
  string v3="{\"Format\":\"MYD-Hotkeys\",\"Version\":3,\"Rules\":[{\"Old\":1604,\"New\":0,\"AllowOriginal\":false,\"DisableNew\":false}],\"Snapshot\":null,\"SnapshotTime\":\"\",\"Paused\":false}";
  var store=new Profiles(Directory.CreateDirectory(Path.Combine(folder,"v29-real")).FullName);
  File.WriteAllText(store.v29,v3);var old=store.Read();Check(old.Version==4&&old.Rules[0].Scope==null,"v3 migration");
  store.Save(old,copy);Check(File.ReadAllText(store.v29)==v3&&Profile.Parse(Store.Load(store.previous)).Rules[0].Scope==null,"preserve prior");
  Check(StartupLink.Approval(old)!=StartupLink.Approval(copy),"startup approval reflects scope");
  using(var d=new TestDesk(Directory.CreateDirectory(Path.Combine(folder,"scope-window")).FullName)){
   Check(String.Equals(ForegroundApp.ImageForWindow(d.Handle,false),Application.ExecutablePath,StringComparison.OrdinalIgnoreCase),"window PID to EXE");
   d.state=new Profile{Paused=true};
   d.SaveScope(k,block);d.Flip(k);
   Check(d.rules.Single().Scope.Paused&&d.state.Paused,"toggle off");
   d.Flip(k);Check(d.rules.Single().Scope.Same(block),"toggle on");
   d.SaveScope(k,allow);Check(d.rules.Single().Scope.Same(allow),"edit list");
  }
  Console.WriteLine("Application filters: exact exe/path, deny/allow, focus change, repeat, pause and v3 migration PASS");
 }
}
