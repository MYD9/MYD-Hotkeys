using System;
using System.IO;
using System.Windows.Forms;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Runtime.InteropServices;
class Program {
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [STAThread] static void Main(string[] args){
  if(args.Length>0&&args[0]=="--resident"){
   SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   Environment.ExitCode=Handoff.Receive(args);return;
  }
  if(args.Length>0&&args[0]!="--startup"){
   Environment.ExitCode=Agent.Run(args[0]=="--cli"?args.Skip(1).ToArray():args);return;
  }
  string token=args.Length==2&&args[0]=="--startup"?args[1]:null;
  SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  bool first;using(var mutex=new Mutex(true,Agent.MutexId,out first)){
   if(!first){if(token==null)try{Agent.Remote(new[]{"show","--apply"});}catch{Notice.ShowText(null,"快捷键管家","管家正在运行，请从托盘打开或稍后再试。");}return;}
   try{using(var window=new Desk(false,null,token))Application.Run(window);}
   catch(Exception e){MessageBox.Show(e.Message,"快捷键管家");}
  }
 }
}
