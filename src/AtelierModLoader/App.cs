using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
namespace AtelierModLoader {
public static class Program {
 [STAThread]public static int Main(string[] args){
  Directory.CreateDirectory(Storage.Root);
  if(args.Length==1&&args[0]=="--ui-test-fixture")SelfTest.PrepareUiFixture();
  if(args.Length==2&&(args[0]=="--install-loader"||args[0]=="--uninstall-loader")){
   try{Storage.UnpackRuntime();if(args[0]=="--install-loader")Startup.Install(args[1]);else Startup.Uninstall(args[1]);return 0;}catch(Exception error){Storage.Log(error.Message);return 1;}
  }
  if(args.Length>0&&(args[0]=="--apply-update"||args[0]=="--update-confirm"))return 2;
  if(args.Length==3&&args[0]=="--startup")return Startup.Run(Int32.Parse(args[1]),args[2]);
  if(args.Length>0&&args[0]=="--self-test")return SelfTest.Run(args);
  if(args.Length>1&&args[0]=="--session")return Sessions.Run(args[1],args.Skip(2).ToArray());
  try{using(var lease=new MutexLease("Local\\AtelierModLoader-GUI")){Storage.UnpackRuntime();FocusApplication.Run(args.Contains("--ui-test-fixture"));}return 0;}
  catch(Exception e){NativeError.Show(e.Message);return 1;}
 }
}
internal static class NativeError {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int MessageBoxW(IntPtr owner,string message,string caption,uint type);
 public static void Show(string message)=>MessageBoxW(IntPtr.Zero,message,"Atelier Mod Loader",0x10);
}
public sealed class MutexLease:IDisposable {
 readonly Mutex mutex;
 public MutexLease(string name,int timeout=0){mutex=new Mutex(false,name);bool owned;try{owned=mutex.WaitOne(timeout);}catch(AbandonedMutexException){owned=true;}if(!owned){mutex.Dispose();throw new IOException("Another loader session or window is using this game.");}}
 public void Dispose(){mutex.ReleaseMutex();mutex.Dispose();}
}
}
