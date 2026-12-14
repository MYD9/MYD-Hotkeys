using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
class TestDesk:Desk {
 internal TestDesk(string dir):base(true,dir){}
 internal void CheckHitAreas(){
  Refresh();
  foreach(var area in targets){
   var box=area.rect;
   if(box.Left<0||box.Right>W+1||box.Top<0||box.Bottom>H+1||box.Width<10||box.Height<10)throw new Exception("Control bounds "+area.name+" "+box);
   foreach(var next in targets){
    if(area==next)continue;
    var overlap=RectangleF.Intersect(box,next.rect);
    if(overlap.Width>2&&overlap.Height>2)throw new Exception("Overlap "+area.name+" / "+next.name);
   }
  }
 }
 internal void ClickAt(int x,int y){
  var m=new MouseEventArgs(MouseButtons.Left,1,Px(x),Px(y),0);
  OnMouseDown(m);OnMouseUp(m);Application.DoEvents();
 }
 internal void Wheel(int steps){HandleScroll(steps);Application.DoEvents();}
 internal string[] ControlsReady(){return targets.Select(t=>t.name).ToArray();}
 internal void Keyboard(Keys k){var m=new Message();ProcessCmdKey(ref m,k);Application.DoEvents();}
}
// Send only private messages to a hidden test window. No desktop keyboard input is generated.
sealed class CallbackProbe:Engine {
 internal int forwarded,emitted;
 internal override IntPtr Forward(int n,IntPtr msg,IntPtr ptr){forwarded++;return IntPtr.Zero;}
 internal override void Emit(INPUT[] a){emitted+=a.Length;}
}
sealed class ProbeWindow:NativeWindow,IDisposable {
 const int LocalEvent=0x8000+178;
 internal readonly CallbackProbe engine=new CallbackProbe();
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 internal ProbeWindow(){CreateHandle(new CreateParams{Parent=new IntPtr(-3),Caption="MYD internal test"});}
 internal bool Feed(int key,int flags,int scan=0,bool own=false){
  var p=Marshal.AllocHGlobal(16+IntPtr.Size);
  try{
   Marshal.WriteInt32(p,0,key);Marshal.WriteInt32(p,4,scan);Marshal.WriteInt32(p,8,flags);Marshal.WriteInt32(p,12,0);
   Marshal.WriteIntPtr(p,16,own?Engine.Event(key,false).payload.k.extra:IntPtr.Zero);
   int msg=((flags&32)!=0?0x104:0x100)+((flags&128)!=0?1:0);
   return SendMessage(Handle,LocalEvent,new IntPtr(msg),p)==new IntPtr(1);
  }finally{Marshal.FreeHGlobal(p);}
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==LocalEvent){m.Result=engine.OnKey(0,m.WParam,m.LParam);return;}
  base.WndProc(ref m);
 }
 public void Dispose(){DestroyHandle();engine.Dispose();}
}
class Tests {
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr w,int id,uint mod,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr w,int id);
 static void Assert(bool x,string msg){if(!x)throw new Exception(msg);}
 static void Reject(Action f){try{f();}catch{return;}throw new Exception("expected rejection");}
 static void Roundtrip(string dir,string kind,string field,int key,string sample,string disabled,int move=0){
  string path=Path.Combine(dir,kind+".sample");
  var b=new Binding{kind=kind,key=key,path=path,field=field,app=kind,process="",action=field};
  File.WriteAllText(path,sample);
  var edit=AppSwitch.Disable(b,move);
  Assert(File.ReadAllText(path).Contains(disabled)&&File.ReadAllText(edit.bak)==sample,"disable and backup "+kind);
  var again=new Inventory();again.rows.Add(key,new Row{key=key});if(move!=0)again.rows.Add(move,new Row{key=move});
  AppSwitch.Discover(again,path,kind,kind,"",f=>f);var row=again.rows[key];
  Assert(row.items.Count==1&&row.items[0].off&&row.items[0].moved==move,"discover after restart "+kind);
  var off=row.items[0];
  var updated=File.ReadAllText(path).Replace("other1","other2");
  File.WriteAllText(path,updated.Replace(disabled,"incompatible"));
  Reject(()=>AppSwitch.Enable(off));
  File.WriteAllText(path,updated);
  var restore=AppSwitch.Enable(off);
  Assert(File.ReadAllText(path)==sample.Replace("other1","other2"),"isolated restore "+kind);
  restore.Undo();Assert(File.ReadAllText(path)==updated,"undo restore "+kind);
  AppSwitch.Enable(off);
  row.items.Clear();row.items.Add(b);AppSwitch.Discover(again,path,kind,kind,"",f=>f);
  Assert(row.items.Count==1&&!row.items[0].off,"no stale backup "+kind);
 }
 static void TestCallback(){
  using(var probe=new ProbeWindow()){
   var map=new Dictionary<int,int>{{288,0},{1604,0}};
   probe.engine.SetRoutes(map);
   Assert(!probe.Feed(32,0)&&!probe.Feed(32,128),"Space alone");
   foreach(int alt in new[]{164,165,18}){
    foreach(int flags in new[]{0,16}){
     Assert(!probe.Feed(alt,flags),"Alt itself passes");
     Assert(probe.Feed(32,flags)&&probe.Feed(32,flags)&&probe.Feed(32,flags+128),"Alt down + Space, repeat and release");
     Assert(!probe.Feed(alt,flags+128)&&!probe.Feed(32,flags)&&!probe.Feed(32,flags+128),"Alt up then regular space");
    }
   }
   Assert(probe.engine.Count(288)==6&&probe.engine.Count(1604)==0&&probe.engine.emitted==12,"individual counts");
   Assert(probe.Feed(32,32)&&probe.Feed(32,128),"alt flag fallback");
   Assert(!probe.Feed(32,48,0,true),"pass own generated input");
   probe.Feed(162,0);probe.Feed(164,0);
   Assert(!probe.Feed(32,32)&&!probe.Feed(32,128),"do not swallow Ctrl+Alt+Space");
   probe.Feed(164,128);probe.Feed(160,0);
   Assert(probe.Feed(68,0)&&probe.Feed(68,128),"Ctrl+Shift+D");
   probe.Feed(160,128);probe.Feed(162,128);
   Assert(probe.engine.Count(1604)==1&&probe.engine.Count(288)==7,"counter isolation");
   probe.engine.SetRoutes(new Dictionary<int,int>());
   Assert(!probe.Feed(32,32)&&!probe.Feed(32,128)&&probe.engine.Count(288)==0,"release with no rule");
  }
  Console.WriteLine("message-only window KBDLLHOOKSTRUCT: Alt+Space left/right/generic, injected, repeat, release, unrelated & counters PASS");
 }
 // Public preview uses synthetic data and never scans the desktop.
 static void Demo(string output){
  var demo=new Inventory();
  foreach(int m in Enumerable.Range(0,16))foreach(int vk in Key.names.Keys){
   int k=(m<<8)|vk;demo.rows.Add(k,new Row{key=k,error=vk==123?-12:0});
  }
  string[] keys={"Ctrl+Shift+D","Ctrl+Shift+A","Ctrl+Shift+Z","Ctrl+Shift+X","Ctrl+Shift+C","Ctrl+Shift+V","Alt+Space","Alt+G"};
  string[] apps={"浏览器","STranslate","图像编辑器","Snipaste","Windows Terminal","Windows Terminal","PowerToys 命令面板","STranslate"};
  string[] actions={"收藏所有标签页","划词翻译","重做","截图","复制","粘贴","打开面板","打开翻译窗口"};
  for(int i=0;i<keys.Length;i++){
   int k=Key.Parse(keys[i]);bool global=i==1||i==3||i>=6;
   demo.rows[k].error=global?1409:0;
   demo.Add(k,apps[i],actions[i],global?"全局配置":"应用内","",i==6?"Hotkey":"",i==6?"Microsoft.CmdPal.UI":"",i==6?"cmd":"");
  }
  demo.Add(288,"PowerToys Run","打开启动器","模块配置","","","PowerToys.PowerLauncher","pt");
  using(var d=new TestDesk(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")))){
   d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-30000,-30000);d.ShowInTaskbar=false;d.Show();
   demo.processes.Add("Microsoft.CmdPal.UI");demo.processes.Add("PowerToys.PowerLauncher");demo.pids["Microsoft.CmdPal.UI"]=new[]{5160};demo.pids["PowerToys.PowerLauncher"]=new[]{7020};d.FinishScan(demo);d.subtitle="示例数据   ·   2,432 组按键组合   ·   9 条配置";
   using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(output,System.Drawing.Imaging.ImageFormat.Png);}
   var report=Diagnostic.Build(demo,demo.rows[288],null,false,false,0);
   using(var diag=new Notice("冲突诊断与解决建议 · 示例数据",report.Report(demo,demo.rows[288]),false){diagnosis=true,canMeasure=true}){
    diag.StartPosition=FormStartPosition.Manual;diag.Location=new Point(-30000,-30000);diag.ShowInTaskbar=false;diag.Show();Application.DoEvents();
    using(var shot=new Bitmap(diag.Width,diag.Height)){diag.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));shot.Save(output+".diagnosis.png",System.Drawing.Imaging.ImageFormat.Png);}
    diag.Close();
   }
   ScopeTests.Preview(d,output);
   d.SetMode(9);Assert(d.Current!=null&&d.Current.key==288,"risk navigation");
   d.Close();
  }
 }
 static void StartupCases(string dir){
  var folder=Directory.CreateDirectory(Path.Combine(dir,"模拟 启动")).FullName;
  var a=new StartupLink(folder,Application.ExecutablePath);
  var b=new StartupLink(folder,Path.Combine(folder,"新版 工具.exe"));
  var p=new Profile();string token=StartupLink.Approval(p);string args;
  Assert(a.Read(out args)==null&&!a.Approved(token,p),"off by default");
  a.Save(p,null);Assert(a.Approved(token,p),"link args and target");
  Assert(!b.Approved(token,p),"other exe not trusted");Reject(b.Disable);
  p.Paused=true;p.Rules.Add(new Rule(1663,0));
  Assert(!a.Approved(token,p)&&!a.Approved(StartupLink.Approval(p),p),"unapproved change");
  a.Save(p,a.exe);Assert(a.Approved(StartupLink.Approval(p),p),"approval updated");
  using(var d=new TestDesk(folder)){
   var first=d.profiles.Read();d.profiles.Save(first,p);
   Assert(d.LoadState(StartupLink.Approval(p))&&d.state.Paused&&d.rules.Count==1,"auto login retains pause");
  }
  b.Save(p,a.exe);Assert(b.Approved(StartupLink.Approval(p),p),"version migration");
  b.Disable();Assert(!File.Exists(a.file),"remove owned shortcut");
  File.WriteAllText(a.file,"unrelated");Reject(a.Disable);Reject(()=>a.Save(p,null));
  Assert(File.ReadAllText(a.file)=="unrelated","preserve unrelated link");
  Console.WriteLine("isolated Startup shortcut add, update, launch validation, disable and collision PASS");
 }
 static void AppCases(string dir){
  Roundtrip(dir,"st","SilentOcrHotkey",1624,"{\"SilentOcrHotkey\":{\"Key\":\"Ctrl + Shift + X\"},\"OtherHotkey\":{\"Key\":\"Ctrl + Shift + X\"},\"other\":\"other1\"}","\"None\"");
  Roundtrip(dir,"snip","snip",1626,"[Hotkey]\r\nsnip=\"100663386, 100663386\"\r\npaste=123\r\n[Main]\r\nx=other1\r\n","snip=\r");
  Roundtrip(dir,"ev","file_copy_full_name_to_clipboard_keys",1603,"[Everything]\r\nfile_copy_full_name_to_clipboard_keys=9539,304\r\nnote=other1\r\n","keys=304");
  int move=Enumerable.Range(116,6).Select(v=>1792+v).First(k=>Key.Probe(k)==0);
  string combo="{\"win\":false,\"ctrl\":false,\"alt\":true,\"shift\":false,\"code\":32,\"key\":\"\"}";
  Roundtrip(dir,"cmd","Hotkey",288,"{\"Hotkey\":"+combo+",\"other\":\"other1\"}","\"code\":"+(move&255),move);
  Roundtrip(dir,"pt","open_powerlauncher",288,"{\"properties\":{\"open_powerlauncher\":"+combo+",\"DefaultOpenPowerLauncher\":"+combo+"},\"other\":\"other1\"}","\"code\":"+(move&255),move);
  string path=Path.Combine(dir,"demo.bin");byte[] src=new byte[76];src[0]=76;new Guid("00021401-0000-0000-C000-000000000046").ToByteArray().CopyTo(src,4);
  src[64]=88;src[65]=3;File.WriteAllBytes(path,src);
  var link=new Binding{kind="link",key=1624,path=path,field="",process="",app="test"};
  AppSwitch.Disable(link,0);Assert(BitConverter.ToUInt16(File.ReadAllBytes(path),64)==0,"link off");
  var inv=new Inventory();inv.rows[1624]=new Row{key=1624};AppSwitch.Discover(inv,path,"link","test","",n=>"demo");
  AppSwitch.Enable(inv.rows[1624].items.Single());Assert(File.ReadAllBytes(path).SequenceEqual(src),"link restore");
  Console.WriteLine("6 application switch fixtures, restart recovery, other-field preservation and conflict checks PASS");
 }
 [STAThread] public static int Main(string[] args){
  try{
   SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   if(args.Length>0&&args[0]=="--cli")return Agent.Run(args.Skip(1).ToArray());
   if(args.Length==1&&args[0]=="--filter-test"){Receipt.TestFilter();Console.WriteLine("payload filter OK");return 0;}
   if(args.Length==1&&args[0]=="--write-fixture"){LifetimeTests.WriteFixture();return 0;}
   if(args.Length==1&&args[0]=="--agent-test"){
    bool first;using(var gate=new System.Threading.Mutex(true,Agent.MutexId,out first)){
     if(!first)return 6;
     string temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"MYD-agent-"+Guid.NewGuid().ToString("N"))).FullName;
     using(var testWindow=new TestDesk(temp)){
      testWindow.StartPosition=FormStartPosition.Manual;testWindow.Location=new Point(-30000,-30000);testWindow.ShowInTaskbar=false;
      testWindow.Shown+=delegate{Agent.Listen(testWindow);Console.WriteLine("READY");};
      Application.Run(testWindow);
     }
    }
    return 0;
   }
   if(args.Length==2&&args[0]=="--demo"){Demo(args[1]);return 0;}
   if(args.Length>0&&args[0]=="--icon"){using(var f=new Surface())f.MakeIcon(args[1]);return 0;}var data=new Inventory();data.Scan();
   Console.WriteLine("rows {0} bound {1} links {2} registered {3} issues {4}",data.rows.Count,data.rows.Values.Sum(r=>r.items.Count),data.links,data.rows.Values.Count(r=>r.error==1409),String.Join(", ",data.issues));
   foreach(int k in Key.Watch){var r=data.rows[k];Console.WriteLine("{0} {1} {2}",Key.Name(k),r.error,r.Summary);}
   Assert(data.rows.Count==2432,"coverage");Assert(data.rows.Values.Count(r=>r.error==0)>500,"unavailable");
   foreach(int k in data.rows.Keys)Assert(Key.Parse(Key.Name(k))==k,"key "+Key.Name(k));
   Assert(Key.Parse("Shift + ctrl + z")==1626 && Key.Parse("Alt+空格")==288,"normalize");
   Assert(Marshal.SizeOf(typeof(Engine.INPUT))==(IntPtr.Size==8?40:28),"native layout");
   var rules=new List<Rule>{new Rule(6*256+127,6*256+128),new Rule(6*256+129,0)};
   Reject(()=>Rule.Validate(new[]{new Rule(65,0)}));Reject(()=>Rule.Validate(new[]{new Rule(2124,0)}));Reject(()=>Rule.Validate(new[]{new Rule(814,0)}));
   Reject(()=>Rule.Validate(new[]{new Rule(1601,1602),new Rule(1602,1601)}));
   using(var engine=new Engine()){
    engine.Apply(Store.Json().Deserialize<List<Rule>>(Store.Json().Serialize(rules)));
    Assert(engine.Decide(128,false,6)==1663&&engine.Decide(128,false,6)==0&&engine.Decide(128,true,2)==0,"remap and repeat");
    Assert(engine.Decide(127,false,6)==0&&engine.Decide(127,true,6)==0&&engine.Decide(129,false,6)==0&&engine.Decide(129,true,0)==0,"disable");
    Assert(engine.Decide(129,false,2)==-1&&engine.Decide(65,false,0)==-1,"pass");
    var seq=Engine.Sequence(new List<int>{162,160},288);
    Assert(seq.Select(i=>(int)i.payload.k.key).SequenceEqual(new[]{162,160,164,32,32,164,162,160})&&seq.Select(i=>i.payload.k.flags).SequenceEqual(new uint[]{2,2,0,0,2,2,0,0}),"sequence");
    var changed=new List<Rule>{new Rule(1663,1664){AllowOriginal=true,DisableNew=true},new Rule(1665,0)};
    engine.Apply(changed);
    Assert(engine.Decide(127,false,6)==-1&&engine.Decide(128,false,6)==0&&engine.Decide(128,true,0)==0,"separate keys");
    Assert(engine.Decide(129,false,6)==0&&engine.Decide(129,true,0)==0,"other rule preserved");
    engine.Dispose();Assert(engine.Decide(129,false,6)==-1,"pause");
    int priorHits=engine.hits;
    for(int cycle=0;cycle<3;cycle++){
     engine.Apply(new List<Rule>{new Rule(1663,0)});
     Assert(engine.Decide(127,false,6)==0&&engine.Decide(127,true,0)==0,"rule on");
     engine.Apply(new List<Rule>());Assert(engine.Decide(127,false,6)==-1,"rule off");
    }
    Assert(engine.hits==priorHits+3,"aggregate rule hits");
    engine.routes=new Dictionary<int,int>{{288,0}};
    Assert(engine.Decide(32,false,1)==0&&engine.Decide(32,true,0)==0&&engine.Decide(32,false,0)==-1,"isolated Alt+Space routing");
    engine.Dispose();Assert(engine.Decide(32,false,1)==-1,"Alt+Space released");
    Console.WriteLine("hook thread start/stop and rule checks PASS");
   }
   if(RegisterHotKey(IntPtr.Zero,0x0052,7,134)){
    try{Assert(Key.Probe(7*256+134)==1409,"native occupied");}
    finally{UnregisterHotKey(IntPtr.Zero,0x0052);}
    Assert(Key.Probe(7*256+134)==0,"native free");Console.WriteLine("native occupied/release PASS");
   }
   int count=0;
   foreach(var b in data.rows.Values.SelectMany(r=>r.items).Where(b=>b.kind!="")){
    var bytes=File.ReadAllBytes(b.path);int next=Key.Parse("Ctrl+Alt+Shift+J");
    if(b.key==next)continue;
    var after=Edit.Patch(b,next,bytes);
    Assert(!bytes.SequenceEqual(after),"patch "+b.field);
    if(b.kind=="st"||b.kind=="snip"||b.kind=="link")Assert(!Edit.Patch(b,0,bytes).SequenceEqual(bytes),"clear");
    if(b.kind=="snip"){var raw=Inventory.SnipValue(Encoding.UTF8.GetString(after),b.field);Assert(raw.Contains((0xE00004A).ToString()),"Qt");}
    count++;
   }
   Console.WriteLine("in-memory source checks "+count);
   var test=new Binding{key=Key.Parse("Alt+G"),field="OpenWindowHotkey",kind="st",path=Path.Combine(Path.GetTempPath(),"MYD-"+Guid.NewGuid().ToString("N")+".json"),process=""};
   File.WriteAllText(test.path,"{\"OpenWindowHotkey\":{\"Key\":\"Alt + G\"},\"Other\":123}");
   byte[] orig=File.ReadAllBytes(test.path);
   var edit=Edit.Apply(test,0);Assert(File.ReadAllBytes(edit.bak).SequenceEqual(orig)&&Store.Load(test.path).Contains("None"),"backup");edit.Undo();
   Assert(orig.SequenceEqual(File.ReadAllBytes(test.path)),"restore");
   var edit2=Edit.Apply(test,1601);File.AppendAllText(test.path," ");Reject(edit2.Undo);
   string dir=Path.Combine(Path.GetTempPath(),"MYD-profile-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(dir);
   TestCallback();AppCases(dir);StartupCases(dir);DiagnosisCases.Run(dir);ScopeTests.Run(dir);LifetimeTests.Run(dir);
   {
    string trial=Directory.CreateDirectory(Path.Combine(dir,"agent")).FullName;
    string config=Path.Combine(trial,"sample.json");
    var st=new StartupLink(trial,Application.ExecutablePath);
    var dataSet=new Inventory();dataSet.rows[327]=new Row{key=327};
    File.WriteAllText(config,"{\"OpenWindowHotkey\":{\"Key\":\"Alt + G\"},\"Other\":123}");
    dataSet.Add(327,"Test","Demo","test",config,"OpenWindowHotkey","","st");
    var binding=dataSet.rows[327].items.Single();string id=Cli.BindingId(binding);
    Action<string[]> request=a=>new Cli(a).Run(new Profiles(trial),st,null,dataSet);
    string prior=File.ReadAllText(config);
    request(new[]{"app-disable",id});Assert(prior==File.ReadAllText(config),"dry run");
    request(new[]{"app-disable",id,"--apply"});Assert(File.ReadAllText(config).Contains("None"),"disable ID");
    dataSet.rows[327].items.Clear();AppSwitch.Discover(dataSet,config,"st","Test","",x=>"Demo");
    binding=dataSet.rows[327].items.Single();Assert(binding.off,"find disabled ID");
    Reject(()=>request(new[]{"app-enable",id,"--apply"}));
    request(new[]{"app-enable",Cli.BindingId(binding),"--apply"});Assert(prior==File.ReadAllText(config),"enable ID");
    request(new[]{"startup","on","--apply"});Assert(File.Exists(st.file),"CLI startup on");
    request(new[]{"startup","off","--apply"});Assert(!File.Exists(st.file),"CLI startup off");
    Console.WriteLine("CLI binding preview, isolated disable, stale ID, restore and startup PASS");
   }
   var vault=new Profiles(dir);
   var v2sample="{\"Format\":\"MYD-Hotkeys\",\"Version\":2,\"Rules\":[{\"Old\":1663,\"New\":1664}],\"Paused\":true,\"Snapshot\":null,\"SnapshotTime\":\"\"}";
   var imported=Profile.Parse(v2sample);Assert(imported.Rules.Count==1&&imported.Version==5&&!imported.Rules[0].AllowOriginal&&!imported.Rules[0].DisableNew,"v2 migration");
   var migDir=Directory.CreateDirectory(Path.Combine(dir,"v2"));
   var v2Vault=new Profiles(migDir.FullName);File.WriteAllText(v2Vault.v2,v2sample);
   var v2State=v2Vault.Read();Assert(v2State.Rules[0].New==1664,"v2 disk migration");
   v2Vault.Save(v2State,new Profile());Assert(File.ReadAllText(v2Vault.v2)==v2sample,"v2 file unchanged");
   string v21=Directory.CreateDirectory(Path.Combine(dir,"v21")).FullName;
   var vault29=new Profiles(Directory.CreateDirectory(Path.Combine(dir,"v29")).FullName);
   File.WriteAllText(vault29.v29,imported.Pack());
   var state29=vault29.Read();Assert(state29.Rules.Single().New==1664,"v2.9 settings");
   vault29.Save(state29,new Profile());Assert(File.ReadAllText(vault29.v29)==imported.Pack(),"v2.9 not overwritten");
   var vault28=new Profiles(Directory.CreateDirectory(Path.Combine(dir,"v28")).FullName);
   File.WriteAllText(vault28.v28,imported.Pack());
   var state28=vault28.Read();Assert(state28.Rules.Single().New==1664,"v2.8 settings");
   vault28.Save(state28,new Profile());Assert(File.ReadAllText(vault28.v28)==imported.Pack(),"v2.8 not overwritten");
   var vault27=new Profiles(Directory.CreateDirectory(Path.Combine(dir,"v27")).FullName);
   File.WriteAllText(vault27.v27,imported.Pack());
   var state27=vault27.Read();Assert(state27.Rules.Single().New==1664,"v2.7 settings");
   vault27.Save(state27,new Profile());Assert(File.ReadAllText(vault27.v27)==imported.Pack(),"v2.7 not overwritten");
   var vault26=new Profiles(Directory.CreateDirectory(Path.Combine(dir,"v26")).FullName);
   File.WriteAllText(vault26.v26,imported.Pack());
   var state26=vault26.Read();Assert(state26.Rules.Single().New==1664,"v2.6 settings");
   vault26.Save(state26,new Profile());Assert(File.ReadAllText(vault26.v26)==imported.Pack(),"v2.6 not overwritten");
   var vault25=new Profiles(Directory.CreateDirectory(Path.Combine(dir,"v25")).FullName);
   File.WriteAllText(vault25.v25,imported.Pack());
   var state25=vault25.Read();Assert(state25.Rules.Single().New==1664,"v2.5 settings");
   vault25.Save(state25,new Profile());Assert(File.ReadAllText(vault25.v25)==imported.Pack(),"v2.5 not overwritten");
   var vault24=new Profiles(Directory.CreateDirectory(Path.Combine(dir,"v24")).FullName);
   File.WriteAllText(vault24.v24,imported.Pack());
   var state24=vault24.Read();Assert(state24.Rules.Single().New==1664,"v2.4 settings");
   vault24.Save(state24,new Profile());Assert(File.ReadAllText(vault24.v24)==imported.Pack(),"v2.4 not overwritten");
   var vault23=new Profiles(Directory.CreateDirectory(Path.Combine(dir,"v23")).FullName);
   File.WriteAllText(vault23.v23,imported.Pack());
   var state23=vault23.Read();Assert(state23.Rules.Single().New==1664,"v2.3 settings");
   vault23.Save(state23,new Profile());Assert(File.ReadAllText(vault23.v23)==imported.Pack(),"v2.3 not overwritten");
   var vault22=new Profiles(Directory.CreateDirectory(Path.Combine(dir,"v22")).FullName);
   File.WriteAllText(vault22.v22,imported.Pack());
   var state22=vault22.Read();Assert(state22.Rules.Single().New==1664,"v2.2 settings");
   vault22.Save(state22,new Profile());Assert(File.ReadAllText(vault22.v22)==imported.Pack(),"v2.2 not overwritten");
   var vault21=new Profiles(v21);File.WriteAllText(vault21.v21,imported.Pack());
   var state21=vault21.Read();Assert(state21.Rules.Single().New==1664,"v2.1 settings");
   vault21.Save(state21,new Profile());Assert(File.ReadAllText(vault21.v21)==imported.Pack(),"v2.1 not overwritten");
   Reject(()=>Profile.Parse("[{\"Old\":1663,\"New\":1664,\"AllowOriginal\":0,\"DisableNew\":false}]"));
   foreach(int n in data.rows.Keys){int main;int mask=Compose.Read(Key.Name(n),out main);Assert(Compose.Match(n,mask,main)&&main==(n&255)&&mask==(n>>8),"compose "+Key.Name(n));}
   Console.WriteLine("v2 profile migration and all 2432 key compositions PASS");
   var empty=vault.Read();
   var example=new Profile{Paused=true,Rules=rules,SnapshotTime="12-13 22:12",Snapshot=data.rows.Values.ToDictionary(r=>Key.Name(r.key),Desk.Finger)};
   string filename=Path.Combine(dir,"portable.json");
   vault.Export(filename,example);
   var copy=Profile.Parse(Store.Load(filename));
   Assert(copy.Rules.Count==2&&copy.Paused&&copy.Snapshot.Count==2432&&copy.SnapshotTime==example.SnapshotTime,"import");
   Assert(Profile.Parse(Store.Json().Serialize(rules),copy).Snapshot.Count==2432,"legacy rules");
   Reject(()=>Profile.Parse("{}"));Reject(()=>Profile.Parse("[{\"Old\":1604}]"));
   Reject(()=>Profile.Parse("[{\"Old\":1604,\"New\":1604}]"));
   Reject(()=>Profile.Parse("[{\"Old\":65,\"New\":0}]"));
   Reject(()=>Profile.Parse(copy.Pack().Replace("\"Version\":5","\"Version\":9")));
   Reject(()=>vault.Export(vault.active,example));
   vault.Save(empty,copy);
   Assert(new Profiles(dir).Read().Rules.Count==2,"persistent");
   var old=Profile.Parse(Store.Load(vault.previous));
   Assert(old.Rules.Count==0,"backup");vault.Save(copy,old);
   Assert(new Profiles(dir).Read().Rules.Count==0&&Profile.Parse(Store.Load(vault.previous)).Rules.Count==2,"undo import");
   File.AppendAllText(vault.active," ");Reject(()=>vault.Save(old,copy));
   Console.WriteLine("config migration, export/import, recovery, invalid input and concurrent writes PASS");
   using(var d=new TestDesk(dir)){
    d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-30000,-30000);d.ShowInTaskbar=false;d.Show();Application.DoEvents();
    d.FinishScan(data);Assert(d.Current.key==288,"first launch Alt+Space");d.SetMode(2);d.SelectIndex(0);Application.DoEvents();
    Assert(d.Current.key==1604,"first");
    var demo=data.rows[288];var savedItems=demo.items;
    var run=new Binding{key=288,app="PowerToys Run",action="打开启动器",process="PowerToys.PowerLauncher",kind="pt",field="open_powerlauncher",scope="模块配置",path="demo1"};
    var cmd=new Binding{key=288,app="PowerToys 命令面板",action="打开面板",process="Microsoft.CmdPal.UI",kind="cmd",field="Hotkey",scope="模块配置",path="demo2"};
    demo.items=new List<Binding>{run,cmd};
    foreach(string name in new[]{"命令面板","CmdPal","microsoft.cmdpal.ui.EXE",@"C:\Apps\Microsoft.CmdPal.UI.exe","Command Palette","CmdPal Alt+Space","命令面板 Alt+空格"}){
     d.query.Text=name;Assert(d.Current!=null&&d.Selected==cmd,"app search "+name);
    }
    d.query.Text="PowerToys.PowerLauncher.exe";Assert(d.Selected==run,"other app on same combo");
    d.SetSoftware(cmd.app);d.ComposeKey(1,true);d.ComposeKey(32,false);
    Assert(d.ResultCount==1&&d.Selected==cmd,"app + combo filter");
    d.Keyboard(Keys.Escape);Assert(d.appFilter==""&&d.mode==0,"reset all filters");
    demo.items=savedItems;
    if(demo.items.Any(b=>b.kind=="cmd")){
     d.SetSoftware("PowerToys 命令面板");d.ComposeKey(1,true);d.ComposeKey(32,false);
     Assert(d.Selected!=null&&d.Selected.kind=="cmd","real cmdpal");
     if(args.Length>0)using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(args[0]+".software.png");}
     d.Keyboard(Keys.Escape);
    }
    Console.WriteLine("app, exe, path, alias, selection and combined filter PASS");
    d.query.Text="Ctrl+Shift+Z";Assert(d.Current.key==1626,"lookup");
    d.query.Text="not-found-abcdefgh";Assert(d.Current==null,"empty");
    d.query.Text="Alt+空格";Assert(d.Current.key==288,"lookup alt");
    d.query.Text="";d.SetMode(0);d.RefreshRows();
    if(args.Length>0){using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(args[0]);}}
    Console.WriteLine("DWM acrylic enabled: "+d.acrylic);
    using(var notice=new Notice("请确认操作","确认替换当前管家配置？\n\n操作前会自动保存当前版本。只导入你信任的文件。",true)){
     notice.StartPosition=FormStartPosition.Manual;notice.Location=new Point(-30000,-30000);notice.Show();Application.DoEvents();
     if(args.Length>0)using(var bmp=new Bitmap(notice.Width,notice.Height)){notice.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(args[0]+".notice.png");}
     notice.Close();
    }
    using(var pick=new Picker(288,false)){
     pick.StartPosition=FormStartPosition.Manual;pick.Location=new Point(-30000,-30000);pick.ShowInTaskbar=false;pick.Show();Application.DoEvents();
     if(args.Length>0){using(var bmp=new Bitmap(pick.Width,pick.Height)){pick.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(args[0]+".picker.png");}}
     pick.Close();
    }
    d.Refresh();Application.DoEvents();
    foreach(var name in new[]{"开机自启动","保存快照","导入配置","导出配置","恢复配置","全局改键","lifetime","toggleKey","导出","收到托盘","重新扫描","filter","search","帮助","诊断原因","实测定位","nav:9"})
      Assert(d.ControlsReady().Contains(name),"hit region "+name);
    if(d.Selected!=null&&AppSwitch.Can(d.Selected))Assert(d.ControlsReady().Contains("appSwitch"),"app toggle region");
    d.query.Text="Ctrl+Shift+Z";
    if(args.Length>0)using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(args[0]+".app.png");}
    d.Keyboard(Keys.Escape);d.SelectIndex(6);
    using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));}
    d.CheckHitAreas();d.ClickAt(116,196);Assert(d.mode==7,"all via navigation");d.Refresh();
    d.ClickAt(37,96);d.CheckHitAreas();Assert(d.ControlsReady().Contains("nav:0")&&d.ControlsReady().Contains("导入配置"),"compact navigation");
    d.ClickAt(37,96);d.Refresh();d.ClickAt(109,147);Assert(d.mode==0,"home via navigation");d.Refresh();
    d.ClickAt(365,398);Assert(d.Current.key==1604,"row click");
    d.Wheel(5);Assert(d.first==5,"wheel down");d.Wheel(-8);Assert(d.first==0,"wheel up");
    d.Keyboard(Keys.Down);Assert(d.Current.key==1601,"down key");
    d.ClickAt(446,210);Assert(d.query.Visible,"search focus");
    d.query.Text="Alt+Space";Application.DoEvents();Assert(d.Current.key==288,"query selection");
    d.Keyboard(Keys.Escape);Assert(d.query.Text==""&&d.mode==0,"clear search");
    d.SetMode(7);Assert(d.mode==7,"all");d.SetMode(0);
    Console.WriteLine("UI command regions, selection, scrolling, keyboard navigation and reset PASS");
    d.ClickAt(389,270);
    Assert(d.query.Text=="Alt+"&&d.ResultCount==1216,"Alt filter");
    d.ClickAt(578,270);Assert(d.query.Text=="Alt+Space"&&d.Current.key==288&&d.ResultCount==1,"Alt+Space mouse");
    if(args.Length>0)using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(args[0]+".search.png");}
    d.ClickAt(578,270);Assert(d.query.Text=="Alt+","deselect space");
    d.ClickAt(389,270);Assert(d.query.Text=="","deselect alt");
    d.ClickAt(445,270);d.ClickAt(327,270);
    Assert(d.query.Text=="Ctrl+Shift+"&&d.ResultCount==608,"combination order");
    d.query.AppendText("d");Assert(d.Current.key==1604&&d.ResultCount==1,"modifier and typing");
    d.ComposeKey(37,false);Assert(d.Current.key==1573,"direction key");
    d.ClickAt(1015,270);Assert(d.query.Text.Length==0&&d.mode==0,"clear");
    d.query.Text="Ctrl+Shift+F16";d.Refresh();
    Assert(d.Current.key==1663&&d.ControlsReady().Contains("toggleKey"),"switch ready");
    d.profiles.Read();d.ClickAt(1430,472);
    Assert(d.rules.Count==1&&d.rules[0].Old==1663&&!Desk.IsOn(d.rules[0],1663),"switch off");
    using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));}
    Assert(d.ControlsReady().Contains("重启拦截"),"restart hook control");d.ClickAt(1451,535);
    d.ClickAt(1430,472);Assert(d.rules.Count==0&&Desk.IsOn(null,1663),"switch on");
    d.ApplyProfile(new Profile{Rules=new List<Rule>{new Rule(1663,0),new Rule(1665,0)},Paused=true});
    d.query.Text="";d.SetMode(5);d.SelectIndex(0);d.Flip(1663);
    Assert(d.Current!=null&&d.Current.key==1663&&d.rules.Count==1&&d.rules[0].Old==1665&&d.state.Paused,"keep current after leaving rules filter");
    d.query.Text="Alt+Tab";d.Flip(265);Assert(d.rules.Count==1,"protected key unchanged");
    d.ApplyProfile(new Profile{Rules=rules,Paused=true});
    d.Flip(1663);d.Flip(1664);
    Assert(d.state.Paused&&d.rules.Count==2&&d.rules.Any(r=>r.Old==1665&&r.New==0),"unrelated rule & pause preserved");
    var saved=new Profiles(dir).Read();
    var savedRule=saved.Rules.First(r=>r.Old==1663);
    Assert(savedRule.New==1664&&savedRule.AllowOriginal&&savedRule.DisableNew,"both toggles persisted");
    var tmpFile=Path.Combine(dir,"switches.json");d.profiles.Export(tmpFile,d.state);
    Assert(Profile.Parse(Store.Load(tmpFile)).Rules.First(r=>r.Old==1663).DisableNew,"switches exported");
    d.Flip(1664);d.Flip(1663);
    Assert(d.rules.Any(r=>r.Old==1663&&!r.AllowOriginal&&!r.DisableNew),"mapping restored");
    d.ApplyProfile(new Profile());d.Keyboard(Keys.Escape);d.SetMode(0);d.SelectIndex(6);d.Wheel(-100);
    Console.WriteLine("click composition, key switches, rule isolation and persistence PASS");
    d.ClientSize=new Size(920,615);Application.DoEvents();d.CheckHitAreas();
    d.ClientSize=new Size(1480,1000);Application.DoEvents();d.CheckHitAreas();
    Console.WriteLine("Fluent navigation and control bounds, compact, minimum and full size PASS");
    d.ClientSize=new Size(1100,722);Application.DoEvents();
    if(args.Length>0){using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(args[0]+".small.png");}}
    d.ClickAt(389,270);d.ClickAt(578,270);
    Assert(d.Current.key==288&&d.ResultCount==1,"small layout composition");
    d.Keyboard(Keys.Escape);
    d.ApplyProfile(copy);d.SetMode(5);Assert(d.Current!=null&&d.rules.Count==2,"rule filter");
    d.SetMode(6);Assert(d.Current==null,"diff");d.SetMode(1);Assert(d.Current.error==1409,"registered");
    d.ApplyProfile(Profile.Parse(Store.Load(d.profiles.previous)));Assert(d.rules.Count==0,"restore ui");
    d.Close();
   }
   Console.WriteLine("PASS");return 0;
  }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
 }
}
