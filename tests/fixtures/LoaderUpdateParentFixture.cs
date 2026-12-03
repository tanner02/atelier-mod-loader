using System;using System.Diagnostics;using System.IO;using System.Threading;
class ParentFixture {
 static string Q(string value){return "\""+value.Replace("\"","")+"\"";}
 static int Main(string[] args){
  string signal="Local\\AtelierUpdateFixture-"+Guid.NewGuid().ToString("N");
  using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,signal)){
   var start=new ProcessStartInfo(args[0],"--apply-update "+Q(Process.GetCurrentProcess().MainModule.FileName)+" "+Process.GetCurrentProcess().Id+" "+args[1]+" "+Q(args.Length>2?args[2]:"")+" "+Q(signal)){UseShellExecute=false,CreateNoWindow=true};
   start.EnvironmentVariables["ATELIER_LOADER_UPDATE_FIXTURE"]="1";
   using(var child=Process.Start(start)){return ready.WaitOne(45000)?0:1;}
  }
 }
}
