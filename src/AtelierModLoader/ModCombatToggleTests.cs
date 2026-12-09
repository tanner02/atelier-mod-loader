using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace AtelierModLoader {
internal static class ModCombatToggleTests {
 static void Check(bool value,string label){if(!value)throw new IOException("FAIL mod combat toggle: "+label);}
 static IEnumerable<Control> Descendants(Control root){foreach(Control child in root.Controls){yield return child;foreach(var nested in Descendants(child))yield return nested;}}
 public static void Run(){
  var mod=new Mod{id=Guid.NewGuid().ToString("N"),name="Mod-defined combat fixture",characterMenu=true,options=new List<SettingDefinition>{new SettingDefinition{key=CombatOptions.FollowOption,label="Package-defined battle checkbox",type="bool",defaultValue="true"}}};
  ModManagement.ValidateManifest(mod);
  Check(CombatOptions.Enabled(mod)&&CombatOptions.FollowsSelection(mod),"package default enables combat");
  using(var dialog=new ModSettingsDialog(mod))Check(Descendants(dialog).OfType<CheckBox>().Single(c=>c.AccessibleName==mod.options[0].label).Checked,"generic settings renders package checkbox checked");
  mod.settings[CombatOptions.SettingsKey]=CombatOptions.FollowSelection;
  mod.settings[CombatOptions.FollowOption]="false";ModManagement.SaveSettings(mod,mod.settings);
  var saved=Storage.Mods().Single(m=>m.id==mod.id);
  Check(!CombatOptions.Enabled(saved)&&!CombatOptions.FollowsSelection(saved),"explicit false survives disk and overrides legacy enabled mode");
  using(var dialog=new ModSettingsDialog(saved))Check(!Descendants(dialog).OfType<CheckBox>().Single(c=>c.AccessibleName==mod.options[0].label).Checked,"reopened checkbox stays unchecked");
  var profile=ModManagement.SaveProfile("Combat checkbox off fixture",new List<Mod>{saved});
  saved.settings[CombatOptions.FollowOption]="true";ModManagement.SaveSettings(saved,saved.settings);ModManagement.ApplyProfile(profile.id);
  Check(!CombatOptions.Enabled(Storage.Mods().Single(m=>m.id==mod.id)),"profile restores explicit false");
  var legacySettings=new Dictionary<string,string>{{CombatOptions.SettingsKey,"off"}};Check(ModManagement.ValidateSettings(mod,legacySettings)[CombatOptions.FollowOption]=="false","legacy profile opt-out migrates to checkbox");
  byte[] baseline=File.ReadAllBytes(Path.Combine(Storage.Runtime,"runtime/selector.bin"));var layout=Storage.Read<CharacterLayout>(Path.Combine(Storage.Runtime,"runtime/layout.json"));
  Check(Object.ReferenceEquals(baseline,CombatOptions.Prepare(baseline,layout,Storage.Mods().Single(m=>m.id==mod.id))),"off leaves combat native payload unchanged");
  saved.settings[CombatOptions.SettingsKey]="lara-rias";Check(Object.ReferenceEquals(baseline,CombatVoiceOptions.Prepare(baseline,layout,saved))&&Object.ReferenceEquals(baseline,CombatPortraitOptions.Prepare(baseline,layout,saved)),"checkbox off suppresses legacy portrait and voice hooks");
  mod.settings.Clear();mod.options[0].defaultValue="false";Check(!CombatOptions.Enabled(mod),"default is controlled by package definition");
  mod.characterMenu=false;mod.options[0].defaultValue="true";Check(!CombatOptions.Enabled(mod),"ordinary mods do not activate Character Menu runtime");
  File.Delete(Path.Combine(Storage.ModFolder(mod),"installed.json"));ModManagement.DeleteProfile(profile.id);
  Console.WriteLine("PASS package-defined combat checkbox, default, generic UI, persistent off, profiles and unchanged disabled payload");
 }
}
}
