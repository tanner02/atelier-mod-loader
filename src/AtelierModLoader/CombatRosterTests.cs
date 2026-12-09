using System;
using System.IO;
using System.Linq;
namespace AtelierModLoader {
internal static class CombatRosterTests {
 static void Check(bool value,string label){if(!value)throw new IOException("FAIL combat roster: "+label);}
 public static void Run(){
  var mod=new Mod{characterMenu=true};byte[] original=File.ReadAllBytes(Path.Combine(Storage.Runtime,"runtime/selector.bin"));
  CharacterLayout Layout()=>Storage.Read<CharacterLayout>(Path.Combine(Storage.Runtime,"runtime/layout.json"));
  Check(CombatCatalog.Choices.Length==21&&CombatCatalog.Choices.Select(c=>c.GuestRosterId).OrderBy(i=>i).SequenceEqual(Enumerable.Range(8,21)),"all curated guests included in one batch");
  foreach(string skipped in new[]{"oskar-slade","missing-rias","../lara-rias"}){bool rejected=false;try{CombatOptions.SetChoice(mod,skipped);}catch(IOException){rejected=true;}Check(rejected,"excluded and unknown guests stay unsupported");}
  CombatOptions.Set(mod,true);Check(CombatOptions.SelectedChoice(mod).Key=="marie-rias","existing Marie setting retains its selection");
  foreach(var choice in CombatCatalog.Choices){
   CombatOptions.SetChoice(mod,choice.Key);Check(CombatOptions.SelectedChoice(mod)==choice,"curated selection roundtrip");
   var layout=Layout();byte[] code=CombatOptions.Prepare(original,layout,mod);code=CombatPortraitOptions.Prepare(code,layout,mod);code=CombatVoiceOptions.Prepare(code,layout,mod);
   Check(code.Take(original.Length).SequenceEqual(original),"base selector preserved");Check(code.Length==(choice.VoiceCharaId==0?0xa000:0xc000),"voice allocation only for verified banks");
   Check(layout.patches.Count(p=>p.rva==0x1ce5eca)==(choice.VoiceCharaId==0?0:1),"voice hooks match available content");Export(choice.Key,code,layout);
   CharacterOptions.Set(mod,choice.GuestRosterId,new CharacterPreference{equipment="rod",x=.1f,pitch=5});OutfitOptions.Set(mod,choice.DonorCharacterId,"equipped");layout=Layout();
   byte[] equipment=CharacterOptions.Prepare(original,layout,mod);byte[] outfit=OutfitOptions.Prepare(equipment,layout,mod);code=CombatOptions.Prepare(outfit,layout,mod);code=CombatPortraitOptions.Prepare(code,layout,mod);code=CombatVoiceOptions.Prepare(code,layout,mod);
   Check(code.Take(outfit.Length).SequenceEqual(outfit),"guest preserves equipment and outfit settings");Export(choice.Key+"-combined",code,layout);
   mod.settings.Remove(CharacterOptions.SettingsKey);mod.settings.Remove(OutfitOptions.SettingsKey);
  }
  CombatOptions.SetChoice(mod,"off");Check(CombatOptions.SelectedChoice(mod)==null&&!mod.settings.ContainsKey(CombatOptions.SettingsKey),"disabled setting stays compact");
  Console.WriteLine("PASS all 21 guest combat choices, Marie migration, excluded/unknown keys, donor variants, voices and equipment/outfit composition");
 }
 static void Export(string name,byte[] code,CharacterLayout layout){string output=Environment.GetEnvironmentVariable("ATELIER_OPTIONS_TEST_OUTPUT");if(String.IsNullOrEmpty(output))return;Directory.CreateDirectory(output);File.WriteAllBytes(Path.Combine(output,name+".bin"),code);Storage.Save(Path.Combine(output,name+".json"),layout);}
}
}
