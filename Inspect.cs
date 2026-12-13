using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Desk {
 bool testing;
 volatile bool cancelTest;
 string testName="";
 int remaining;
 string Grade(Row r){return Diagnostic.Grade(inv,r,RuleFor(r.key),!paused&&engine.Live);}
 bool AtRisk(Row r){string s=Grade(r);return s=="medium"||s=="high";}
 Color RiskColor(string s){return s=="high"?danger:s=="medium"?C(0x985009):s=="low"?accent:secondary;}
 void Explain(){
  var r=Current;if(r==null)return;
  var d=Diagnostic.Build(inv,r,RuleFor(r.key),paused,engine.Live,engine.Count(r.key));
  DisplayDiagnosis("冲突诊断与解决建议",d.Report(inv,r),r,Selected);
 }
 void DisplayDiagnosis(string title,string report,Row row,Binding selected){
  string path=selected==null?null:selected.path;
  bool locate=!String.IsNullOrWhiteSpace(path)&&Path.IsPathRooted(path)&&!path.StartsWith(@"\\")&&File.Exists(path)&&!path.Contains("\"");
  if(locate)report+="\n\n“定位配置”将选中当前来源的文件    "+selected.app;
  using(var notice=new Notice(title,report,false){diagnosis=true,canLocate=locate,canMeasure=Key.Allow(row.key)&&Current==row&&!testing}){
   var result=notice.ShowDialog(this);
   if(result==DialogResult.Retry)Scan();
   else if(result==DialogResult.Ignore&&Current==row)MeasureKey();
   else if(result==DialogResult.Yes&&locate&&File.Exists(path)){
    var explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(explorer,"/select,\""+path+"\""){UseShellExecute=false});
   }
  }
 }
 void SourcesInfo(){
  if(inv==null)return;
  var files=inv.scannedFiles.Distinct().ToArray();
  string summary="已读取 "+files.Length+" 个配置文件，检查 "+inv.links+" 个快捷方式。\n应用与功能按可识别的配置统计。未发现记录不代表没有快捷键。";
  if(inv.issues.Count>0)summary+="\n\n读取异常\n"+String.Join("\n",inv.issues.Take(30));
  summary+="\n\n识别到的绑定\n"+String.Join("\n",inv.rows.Values.SelectMany(r=>r.items).GroupBy(b=>b.app).OrderBy(g=>g.Key).Select(g=>g.Key+"   ·   "+g.Count()+" 项"));
  summary+="\n\n配置文件\n"+String.Join("\n",files);
  Notice.ShowText(this,"软件配置扫描",summary);
 }
 async void MeasureKey(){
  Row r=Current;if(testing||r==null)return;
  var prior=inv;var chosen=Selected;int key=r.key;testName=Key.Name(key);
  if(!Confirm("接下来 10 秒内，请手动按一次 "+testName+"。按键会执行原本的操作，请先确认不会丢失工作。\n\n本次只核对目标组合、管家命中、窗口切换和可用的热键接收消息，不模拟按键。没有消息权限时不确认占用者。按 Esc 可在管家中取消。"))return;
  testing=true;cancelTest=false;remaining=10;
  using(var t=new Timer{Interval=1000}){
   t.Tick+=delegate{remaining=Math.Max(0,remaining-1);Invalidate();};
   t.Start();Invalidate();
   try{
    var obs=await Task.Run(()=>Observation.Watch(key,10,()=>engine.Count(key),()=>cancelTest||IsDisposed));
    if(cancelTest||IsDisposed||Disposing)return;
    var d=Diagnostic.Build(prior,r,RuleFor(key),paused,engine.Live,engine.Count(key),obs);
    t.Stop();testing=false;Invalidate();
    DisplayDiagnosis("实测结果 · "+testName,d.Report(prior,r),r,chosen);
   }catch(Exception ex){if(!IsDisposed)Info(ex.Message);}
   finally{testing=false;if(!IsDisposed)Invalidate();}
  }
 }
}
