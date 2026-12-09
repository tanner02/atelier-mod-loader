using System;
using System.IO;
using System.Linq;

namespace AtelierModLoader {
internal static class CombatOptionsTests {
 static void Check(bool value,string label){if(!value)throw new IOException("FAIL: combat "+label);}
 static void Reject(Action action,string label){try{action();}catch(IOException){return;}throw new IOException("FAIL: combat "+label);}
 public static void Run(){
  var mod=new Mod{characterMenu=true};byte[] original=File.ReadAllBytes(Path.Combine(Storage.Runtime,"runtime/selector.bin"));
  CharacterLayout Layout()=>Storage.Read<CharacterLayout>(Path.Combine(Storage.Runtime,"runtime/layout.json"));
  Check(!CombatOptions.Enabled(mod)&&!CombatOptions.Enabled(null),"default off for existing installs");
  Check(Object.ReferenceEquals(original,CombatOptions.Prepare(original,Layout(),mod)),"default keeps exact payload reference");
  Check(Object.ReferenceEquals(original,CombatPortraitOptions.Prepare(original,Layout(),mod)),"disabled portraits preserve exact payload");
  foreach(string value in new[]{"off","default",""}){mod.settings[CombatOptions.SettingsKey]=value;Check(!CombatOptions.Enabled(mod),"explicit disabled setting");}
  Reject(()=>CombatOptions.Set(new Mod(),true),"only trusted Character Menu supports prototype");Reject(()=>CombatOptions.Validate("enabled"),"reject unsupported modes");
  CombatOptions.Set(mod,true);Check(CombatOptions.Enabled(mod),"enabled mode saved");var layout=Layout();byte[] customized=CombatOptions.Prepare(original,layout,mod);
  Check(customized.Length==0xa000&&customized.Take(8192).SequenceEqual(original),"combat appends without changing selector");
  Check(layout.runtime_functions_relative.Count(f=>f[0]==0x7000||f[0]==0x7400||f[0]==0x8000)==3,"framed and leaf helpers registered for unwind");
  foreach(long site in new long[]{0x2529b1f,0x27db87a,0x27dd4ce,0x1b63ee2}){var patch=layout.patches.Single(p=>p.rva==site);byte[] bytes=Convert.FromHexString(patch.after);long target=site+5+BitConverter.ToInt32(bytes,1);Check(bytes[0]==0xe8&&target==layout.new_rva+(site==0x2529b1f?0x7000:site==0x1b63ee2?0x8000:0x7400),"patch calls correct helper");}
  customized=CombatPortraitOptions.Prepare(customized,layout,mod);Check(layout.runtime_functions_relative.Count(f=>f[0]>=0x9000&&f[0]<0x9e00)==4,"portrait helpers registered");
  foreach(long site in new long[]{0x21f0c21,0x1c71177,0x1c71877,0x1c746a2,0x1c74758}){var patch=layout.patches.Single(p=>p.rva==site);byte[] call=Convert.FromHexString(patch.after);long target=site+5+BitConverter.ToInt32(call,1);Check(call[0]==0xe8&&target==layout.new_rva+(site==0x21f0c21?0x9000:site==0x1c71177||site==0x1c71877?0x9020:0x9040),"portrait call site target");}
  Export("combat",customized,layout);Reject(()=>CombatPortraitOptions.Prepare(customized,layout,mod),"reject repeated portrait composition");Reject(()=>CombatOptions.Prepare(customized,layout,mod),"reject repeated composition");
  byte[] damaged=(byte[])original.Clone();damaged[0]^=1;Reject(()=>CombatOptions.Prepare(damaged,Layout(),mod),"reject altered native payload");
  var wrong=Layout();wrong.new_rva++;Reject(()=>CombatOptions.Prepare(original,wrong,mod),"reject unsupported layout");
  CharacterOptions.Set(mod,8,new CharacterPreference{equipment="rod",x=.1f,pitch=5});OutfitOptions.Set(mod,0,"equipped");layout=Layout();byte[] equipment=CharacterOptions.Prepare(original,layout,mod);byte[] outfits=OutfitOptions.Prepare(equipment,layout,mod);customized=CombatOptions.Prepare(outfits,layout,mod);
  Check(customized.Take(outfits.Length).SequenceEqual(outfits),"equipment and outfits compose exactly");customized=CombatPortraitOptions.Prepare(customized,layout,mod);Check(customized.Take(outfits.Length).SequenceEqual(outfits),"portraits preserve equipment and outfit helpers");Check(layout.runtime_functions_relative.Any(f=>f[0]==0x4000)&&layout.runtime_functions_relative.Any(f=>f[0]==0x2400),"existing helper metadata retained");Export("combat-equipment-outfit",customized,layout);
  CombatOptions.Set(mod,false);Check(!mod.settings.ContainsKey(CombatOptions.SettingsKey),"disabled setting remains compact");Check(Object.ReferenceEquals(outfits,CombatOptions.Prepare(outfits,Layout(),mod)),"disabled keeps composed baseline");
  Console.WriteLine("PASS opt-in combat settings, exact payload guard, awaited preload, five scoped portrait hooks, equipment/outfit composition and disabled identity");
 }
 static void Export(string name,byte[] payload,CharacterLayout layout){string output=Environment.GetEnvironmentVariable("ATELIER_OPTIONS_TEST_OUTPUT");if(String.IsNullOrEmpty(output))return;Directory.CreateDirectory(output);File.WriteAllBytes(Path.Combine(output,name+".bin"),payload);Storage.Save(Path.Combine(output,name+".json"),layout);}
}
}
