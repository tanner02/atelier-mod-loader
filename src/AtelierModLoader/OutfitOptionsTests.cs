using System;
using System.IO;
using System.Linq;

namespace AtelierModLoader {
internal static class OutfitOptionsTests {
 static void Check(bool value,string label){if(!value)throw new IOException("FAIL: "+label);}
 static void Reject(Action action,string label){try{action();}catch(IOException){return;}throw new IOException("FAIL: "+label);}
 public static void Run(){
  var mod=new Mod{characterMenu=true};
  Check(OutfitOptions.Get(mod,0)=="default","outfit defaults migrate existing mods");
  Check(OutfitOptions.Choices(0).Length==11&&OutfitOptions.Choices(5).Length==11,"protagonist outfit catalog");
  Check(!OutfitOptions.Supports(1)&&OutfitOptions.Choices(1).Length==1,"guest alternates stay unavailable until their field controllers are supported");
  Reject(()=>OutfitOptions.Validate("[]"),"reject incomplete outfit configuration");
  Reject(()=>OutfitOptions.Set(mod,1,"equipped"),"reject unsupported guest outfit mode");
  Reject(()=>OutfitOptions.Set(mod,0,"COSTUME_P_BM_HERO_01"),"reject another character's outfit");
  OutfitOptions.Set(mod,0,"equipped");Check(OutfitOptions.Get(mod,0)=="equipped","equipped outfit persists");
  OutfitOptions.Set(mod,0,"default");Check(!mod.settings.ContainsKey(OutfitOptions.SettingsKey),"default outfit setting remains compact");
  byte[] original=File.ReadAllBytes(Path.Combine(Storage.Runtime,"runtime/selector.bin"));
  CharacterLayout Layout()=>Storage.Read<CharacterLayout>(Path.Combine(Storage.Runtime,"runtime/layout.json"));
  Check(Object.ReferenceEquals(original,OutfitOptions.Prepare(original,Layout(),mod)),"default outfits preserve baseline payload");
  OutfitOptions.Set(mod,5,"COSTUME_P_BM_HERO_01");var layout=Layout();byte[] customized=OutfitOptions.Prepare(original,layout,mod);
  Check(customized.Length==0x6000&&BitConverter.ToInt32(customized,0x5000+5*24)==2,"specific outfit encoded for runtime ownership validation");
  Check(layout.runtime_functions_relative.Any(f=>f[0]==0x4000)&&layout.external_rel32_fixups.Contains(0x4000+28),"outfit helper has relocation and unwind metadata");
  Check(customized.Take(0x1ff0).SequenceEqual(original.Take(0x1ff0)),"outfit customization preserves selector baseline functions and data");
  Export("outfit",customized,layout);
  for(int i=0;i<CharacterOptions.Roster.Length;i++)CharacterOptions.Set(mod,i,new CharacterPreference{equipment="rod"});layout=Layout();byte[] equipment=CharacterOptions.Prepare(original,layout,mod);customized=OutfitOptions.Prepare(equipment,layout,mod);
  Check(customized.Length==0x6000&&customized.Skip(0x2400).Take(0x100).SequenceEqual(equipment.Skip(0x2400).Take(0x100)),"outfit and equipment settings compose without overwriting their helpers");
  Export("outfit-equipment",customized,layout);
  Console.WriteLine("PASS protagonist outfit settings, validation, migration, ownership payload and equipment composition");
 }
 static void Export(string name,byte[] payload,CharacterLayout layout){string output=Environment.GetEnvironmentVariable("ATELIER_OPTIONS_TEST_OUTPUT");if(String.IsNullOrEmpty(output))return;Directory.CreateDirectory(output);File.WriteAllBytes(Path.Combine(output,name+".bin"),payload);Storage.Save(Path.Combine(output,name+".json"),layout);}
}
}
