using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;
[assembly:System.Reflection.AssemblyVersion("2.11.0.0")]
static class ConsoleHost {
 static string Quote(string arg){
  return "\""+Regex.Replace(arg,@"(\\*)(""|$)",m=>m.Groups[1].Value+m.Groups[1].Value+(m.Groups[2].Length==0?"":"\\\""))+"\"";
 }
 static int Main(string[] args){
  try{
   string program=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"MYD-Hotkeys-v2.11.exe");
   var info=new ProcessStartInfo(program,"--cli "+string.Join(" ",args.Select(Quote))){
    UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true
   };
   using(var p=Process.Start(info)){
    using(var output=Console.OpenStandardOutput()){p.StandardOutput.BaseStream.CopyTo(output);output.Flush();}
    p.WaitForExit();return p.ExitCode;
   }
  }catch{
   Console.WriteLine("{\"ok\":false,\"code\":5,\"version\":\"2.11.0\",\"data\":null,\"error\":\"Cannot run MYD-Hotkeys-v2.11.exe beside myd.exe\"}");
   return 5;
  }
 }
}
