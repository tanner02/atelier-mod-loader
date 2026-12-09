using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;

namespace AtelierModLoader {
public sealed partial class FocusWindow {
 static IEnumerable<FrameworkElement> Logical(FrameworkElement element){
  yield return element;
  if(element is Panel panel)foreach(var child in panel.Children.OfType<FrameworkElement>())foreach(var nested in Logical(child))yield return nested;
  else if(element is Border border&&border.Child is FrameworkElement body)foreach(var nested in Logical(body))yield return nested;
  else if(element is ContentControl content&&content.Content is FrameworkElement child)foreach(var nested in Logical(child))yield return nested;
 }
 async Task RunFixtureChecks(){
  var checks=new List<string>();
  void Check(bool value,string label){if(!value)throw new IOException("Focus UI fixture: "+label);checks.Add(label);}
  try{
   Check(Logical(cards).OfType<Expander>().Where(e=>e.Header as string=="Mod settings").All(e=>!e.IsExpanded),"all mod settings start collapsed");
   var firstSettings=Logical(cards).OfType<Expander>().First(e=>e.Header as string=="Mod settings");firstSettings.IsExpanded=true;await Task.Delay(350);
   var mod=mods.Single(m=>m.characterMenu);
   var combat=Logical(cards).OfType<CheckBox>().Single(c=>c.Content as string==mod.options[0].label);
   Check(combat.IsChecked==true,"package checkbox renders enabled by default");
   combat.IsChecked=false;await Task.Yield();Check(!CombatOptions.Enabled(Storage.Mods().Single(m=>m.id==mod.id)),"unchecking persists combat off");
   combat.IsChecked=true;await Task.Yield();Check(CombatOptions.Enabled(Storage.Mods().Single(m=>m.id==mod.id)),"checking persists combat on");
   var character=Logical(cards).OfType<ComboBox>().Single(c=>c.Header as string=="Character");character.SelectedIndex=1;
   var equipment=Logical(cards).OfType<ComboBox>().Single(c=>c.Header as string=="Dungeon equipment");equipment.SelectedIndex=1;await Task.Yield();
   Check(CharacterOptions.Get(Storage.Mods().Single(m=>m.id==mod.id),1).equipment=="rod","inline character equipment persists");
   profiles.SelectedItem=profiles.Items.Cast<ProfileItem>().Single(p=>p.Id=="vanilla");await Task.Yield();Check(Storage.Mods().All(m=>!m.enabled),"Vanilla profile disables all mods");
   profiles.SelectedItem=profiles.Items.Cast<ProfileItem>().Single(p=>p.Name=="My adventure");await Task.Yield();Check(Storage.Mods().Single(m=>m.id==mod.id).enabled&&CombatOptions.Enabled(Storage.Mods().Single(m=>m.id==mod.id)),"profile restores enabled mods and package settings");
   Check(CharacterOptions.Get(Storage.Mods().Single(m=>m.id==mod.id),1).equipment=="default","profile restores character equipment");
   notification.IsOpen=false;await Task.Delay(300);root.UpdateLayout();Check(page.ActualWidth<=760&&page.TransformToVisual(root).TransformPoint(new Windows.Foundation.Point()).X+page.ActualWidth<=root.ActualWidth,"desktop layout fits the window");
   await CaptureFixture();
   var settings=Logical(cards).OfType<Expander>().First(e=>e.Header as string=="Mod settings"&&e.IsExpanded);double openHeight=settings.ActualHeight;
   settings.IsExpanded=false;await Task.Delay(100);double middleHeight=settings.ActualHeight;
   await Task.Delay(300);double closedHeight=settings.ActualHeight;
   Check(closedHeight<openHeight,"mod settings collapse removes the content space");
   if(new Windows.UI.ViewManagement.UISettings().AnimationsEnabled)Check(middleHeight>closedHeight&&middleHeight<openHeight,"mod settings height shrinks during collapse instead of snapping at the end");
   settings.IsExpanded=true;await Task.Delay(70);settings.IsExpanded=false;await Task.Delay(70);settings.IsExpanded=true;await Task.Delay(350);
   Check(Math.Abs(settings.ActualHeight-openHeight)<1,"rapid animation reversal restores the full settings layout");
   config.darkMode=false;ApplyTheme();RenderCards();await Task.Delay(200);await CaptureFixture("focus-light.png");Check(root.RequestedTheme==ElementTheme.Light,"light appearance applies");
   config.darkMode=true;ApplyTheme();RenderCards();
   var before=AppWindow.Size;double scale=GetDpiForWindow(Hwnd)/96d;AppWindow.Resize(new SizeInt32((int)(650*scale),before.Height));await Task.Delay(200);root.UpdateLayout();Check(page.ActualWidth+80<=root.ActualWidth+.5,"minimum-width layout fits the window");await CaptureFixture("focus-narrow.png");AppWindow.Resize(before);foreach(var section in Logical(cards).OfType<Expander>().Where(e=>e.Header as string=="Mod settings"))section.IsExpanded=false;await Task.Delay(600);await CaptureFixture("focus-release.png");
   Storage.Save(Path.Combine(Storage.Root,"ui-fixture-result.json"),new{result="PASS",framework="WinUI 3",checks});Storage.Log("PASS Focus UI fixture: "+String.Join(", ",checks));
  }catch(Exception error){Storage.Save(Path.Combine(Storage.Root,"ui-fixture-result.json"),new{result="FAIL",error=error.ToString(),checks});Storage.Log(error.ToString());}
 }
}
}
