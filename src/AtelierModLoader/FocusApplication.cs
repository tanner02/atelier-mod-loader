using System;
using System.Threading;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AtelierModLoader {
public sealed partial class FocusApplication : Application {
 FocusWindow window;
 readonly bool fixture;
 public FocusApplication(bool fixture) {
  this.fixture=fixture;
  Storage.Log("Focus application initializing.");
  try{InitializeComponent();}catch(Exception error){Storage.Log("Focus resources: "+error);throw;}
  UnhandledException+=(s,e)=>{Storage.Log("WinUI: "+e.Exception);};
 }
 protected override void OnLaunched(LaunchActivatedEventArgs args) {
  try{window=new FocusWindow(fixture);window.AppWindow.Show();window.Activate();}catch(Exception error){Storage.Log("Focus launch: "+error);throw;}
 }
 public static void Run(bool fixture) {
  WinRT.ComWrappersSupport.InitializeComWrappers();
  Application.Start(callback=>{
   SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
   _=new FocusApplication(fixture);
  });
 }
}
}
