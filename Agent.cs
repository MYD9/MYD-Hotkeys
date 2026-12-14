using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Threading;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

static class Agent {
 internal const string MutexId=@"Local\MYD-Hotkeys-v1";
 static readonly UTF8Encoding Utf=new UTF8Encoding(false,true);
 static string PipeName{get{return "MYD-Hotkeys-211-"+Process.GetCurrentProcess().SessionId+"-"+Cli.Id(Application.ExecutablePath.ToUpperInvariant()+WindowsIdentity.GetCurrent().User.Value);}}
 [DllImport("kernel32.dll")] static extern bool GetNamedPipeClientProcessId(SafePipeHandle h,out int pid);
 [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle h,out int pid);
 [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);
 static void Peer(PipeStream pipe,bool server){
  int pid;
  if(!(server?GetNamedPipeClientProcessId(pipe.SafePipeHandle,out pid):GetNamedPipeServerProcessId(pipe.SafePipeHandle,out pid)))throw new UnauthorizedAccessException();
  using(var peer=Process.GetProcessById(pid)){
   if(peer.SessionId!=Process.GetCurrentProcess().SessionId||!String.Equals(peer.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))throw new UnauthorizedAccessException("仅允许同一路径的管家进程通信。");
  }
 }
 static void Send(PipeStream pipe,string message){
  byte[] bytes=Utf.GetBytes(message),len=BitConverter.GetBytes(bytes.Length);
  pipe.Write(len,0,4);pipe.Write(bytes,0,bytes.Length);pipe.Flush();
 }
 static byte[] Read(PipeStream stream,int n){
  var b=new byte[n];int at=0;
  while(at<n){
   int got=stream.Read(b,at,n-at);if(got==0)throw new EndOfStreamException();at+=got;
  }
  return b;
 }
 static string Receive(PipeStream stream,int max){
  int n=BitConverter.ToInt32(Read(stream,4),0);if(n<1||n>max)throw new InvalidDataException("消息长度无效");
  return Utf.GetString(Read(stream,n));
 }
 internal static string Remote(string[] args){
  using(var client=new NamedPipeClientStream(".",PipeName,PipeDirection.InOut,PipeOptions.None,TokenImpersonationLevel.Identification)){
   try{client.Connect(2200);}
   catch(TimeoutException){throw new CliError(6,"管家启动中、旧版或另一目录正在运行。请稍后重试，或退出其他版本。");}
   Peer(client,false);
   using(var timeout=new System.Threading.Timer(_=>client.Dispose(),null,45000,Timeout.Infinite)){
    try{Send(client,Store.Json().Serialize(args));return Receive(client,32000000);}
    catch(Exception){throw new CliError(6,"连接中断，执行结果未知。先查询状态，勿重复写入。");}
   }
  }
 }
 static string Local(Cli c){
  var dir=AppDomain.CurrentDomain.BaseDirectory;
  var startup=new StartupLink(Environment.GetFolderPath(Environment.SpecialFolder.Startup),Application.ExecutablePath);
  var inventory=c.NeedsScan?Cli.Scan():null;
  c.Observe(null);
  return Cli.Reply(0,c.Run(new Profiles(dir),startup,null,inventory));
 }
 static string Execute(string[] args){
  var c=new Cli(args);
  if(c.cmd=="schema")return Cli.Reply(0,Cli.Schema());
  if(c.cmd=="help"||c.cmd=="version")return Cli.Reply(0,c.cmd=="help"?(object)Cli.usage:"MYD-Hotkeys "+Cli.Version);
  if(c.cmd=="import"||c.cmd=="export"){
   int at=Array.IndexOf(args,args.First(a=>!a.StartsWith("--")&&a.ToLowerInvariant()==c.cmd))+1;
   while(at<args.Length&&args[at].StartsWith("--"))at++;
   args[at]=Path.GetFullPath(args[at]);c=new Cli(args);
  }
  bool first;
  using(var mutex=new Mutex(true,MutexId,out first)){
   if(first&&c.cmd!="show")return Local(c);
  }
  return first?Local(c):Remote(args);
 }
 internal static int Run(string[] args){
  string result;
  try{
   using(var queue=new Mutex(false,@"Local\MYD-Hotkeys-v211-commands")){
    try{if(!queue.WaitOne(15000))throw new CliError(6,"其他命令正在执行。");}catch(AbandonedMutexException){}
    try{result=Execute(args);}finally{queue.ReleaseMutex();}
   }
  }catch(Exception e){result=Cli.Failure(e);}
  try{
   if(Console.OpenStandardOutput()==Stream.Null)AttachConsole(-1);
   var data=Utf.GetBytes(result+"\n");var output=Console.OpenStandardOutput();
   output.Write(data,0,data.Length);output.Flush();
   return (int)Store.Json().Deserialize<System.Collections.Generic.Dictionary<string,object>>(result)["code"];
  }catch{return 5;}
 }
 internal static void Listen(Desk desk){
  var t=new Thread(delegate(){
   var security=new PipeSecurity();var id=WindowsIdentity.GetCurrent();
   security.SetAccessRuleProtection(true,false);
   security.AddAccessRule(new PipeAccessRule(id.User,PipeAccessRights.FullControl,AccessControlType.Allow));
   security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
   bool elevated=new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
   while(!desk.IsDisposed){
    try{
     using(var pipe=new NamedPipeServerStream(PipeName,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.None,16384,16384,security)){
      pipe.WaitForConnection();
      using(var deadline=new System.Threading.Timer(_=>pipe.Dispose(),null,42000,Timeout.Infinite)){
       string result;bool close=false;
       try{
        Peer(pipe,true);
        var request=Receive(pipe,180000);bool trusted=false;
        pipe.RunAsClient(delegate{
         using(var client=WindowsIdentity.GetCurrent(true))
          trusted=client!=null&&client.User.Equals(id.User)&&new WindowsPrincipal(client).IsInRole(WindowsBuiltInRole.Administrator)==elevated;
        });
        if(!trusted)throw new CliError(6,"命令行与管家需使用相同账户及权限级别。");
        var c=new Cli(Store.Json().Deserialize<string[]>(request));
        Inventory scan=c.NeedsScan?Cli.Scan():null;
        c.Observe(desk);
        result=(string)desk.Invoke(new Func<string>(delegate{
         try{
          if(desk.CliBusy)throw new CliError(6,"管家正在扫描或等待确认，请稍后重试。");
          if((c.cmd=="quit"||c.cmd=="close")&&c.apply){
           if(c.cmd=="close"&&desk.Resident)throw new CliError(4,"当前已在后台运行。");
           close=true;desk.ExitAll=c.cmd=="quit";
           return Cli.Reply(0,new{command=c.cmd,applied=true,backgroundRequested=!desk.ExitAll&&desk.WantsResident});
          }
          return Cli.Reply(0,c.Run(desk.profiles,desk.startup,desk,scan));
         }catch(Exception ex){return Cli.Failure(ex);}
        }));
       }catch(Exception e){result=Cli.Failure(e);}
       Send(pipe,result);
       if(close)desk.BeginInvoke((Action)desk.Close);
      }
     }
    }catch(Exception){Thread.Sleep(120);}
   }
  });
  t.IsBackground=true;t.Name="MYD local commands";t.Start();
 }
}
