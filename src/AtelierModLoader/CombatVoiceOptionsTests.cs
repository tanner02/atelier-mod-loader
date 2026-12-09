using System;
using System.IO;
using System.Linq;
using System.Text;
namespace AtelierModLoader {
internal static class CombatVoiceOptionsTests {
 static void Check(bool value,string label){if(!value)throw new IOException("FAIL: combat voice "+label);}
 static void Reject(Action action,string label){try{action();}catch(IOException){return;}throw new IOException("FAIL: combat voice "+label);}
 public static void Run() {
  byte[] original=File.ReadAllBytes(Path.Combine(Storage.Runtime,"runtime/selector.bin"));CharacterLayout Layout()=>Storage.Read<CharacterLayout>(Path.Combine(Storage.Runtime,"runtime/layout.json"));
  var mod=new Mod{characterMenu=true};Check(Object.ReferenceEquals(original,CombatVoiceOptions.Prepare(original,Layout(),mod)),"disabled keeps exact input");
  CombatOptions.SetChoice(mod,CombatOptions.FollowSelection);Check(Object.ReferenceEquals(original,CombatVoiceOptions.Prepare(original,Layout(),mod)),"Auto voices are composed only by frozen dynamic presentation");
  foreach(var choice in CombatCatalog.Choices) {
   int expected=choice.GuestRosterId==11?154489490:choice.GuestRosterId==28?415550530:0;
   Check(choice.VoiceCharaId==expected,"only verified Lara/Geron battle banks are eligible; extra/story banks stay unused");
   if(expected!=0)continue;
   CombatOptions.SetChoice(mod,choice.Key);var untouched=Layout();string snapshot=Storage.Json.Serialize(untouched);
   Check(Object.ReferenceEquals(original,CombatVoiceOptions.Prepare(original,untouched,mod)),"every voice-less guest keeps exact input");
   Check(Storage.Json.Serialize(untouched)==snapshot,"voice-less guests add no hooks/fixups/unwind records");
  }
  foreach(string key in new[]{"lara-rias","geron-slade"})foreach(bool combined in new[]{false,true}) {
   mod=new Mod{characterMenu=true};CombatOptions.SetChoice(mod,key);var choice=CombatOptions.SelectedChoice(mod);var layout=Layout();byte[] before=original;
   if(combined){CharacterOptions.Set(mod,8,new CharacterPreference{equipment="rod",x=.1f,pitch=5});OutfitOptions.Set(mod,0,"equipped");before=OutfitOptions.Prepare(CharacterOptions.Prepare(before,layout,mod),layout,mod);}
   before=CombatPortraitOptions.Prepare(CombatOptions.Prepare(before,layout,mod),layout,mod);byte[] result=CombatVoiceOptions.Prepare(before,layout,mod);
   Check(result.Length==0xc000&&result.Take(before.Length).SequenceEqual(before),"voice helper preserves all existing payload bytes");Check(BitConverter.ToInt32(result,0xb800)==choice.VoiceCharaId&&BitConverter.ToInt32(result,0xb804)==choice.DonorCharacterId,"immutable chosen voice/donor");
   int count=BitConverter.ToInt32(result,0xb810),length=BitConverter.ToInt32(result,0xb80c);Check(count==(key=="lara-rias"?47:37),"verified cue whitelist");Check(Encoding.Unicode.GetString(result,0xb818,length*2)==choice.RootName,"actual rendered root provenance");
   int[] cues=Enumerable.Range(0,count).Select(i=>BitConverter.ToInt32(result,0xb900+4*i)).ToArray();Check(cues.Distinct().Count()==count&&!cues.Contains(0x3e41e20c),"missing revival cue retains donor");Check(layout.runtime_functions_relative.Count(f=>f[0]>=0xa000&&f[0]<0xbe00)==3,"all voice functions have unwind metadata");
   foreach(long site in new long[]{0x1cd9bff,0x1ce5eca}){var patch=layout.patches.Single(p=>p.rva==site);byte[] call=Convert.FromHexString(patch.after);Check(call[0]==0xe8&&site+5+BitConverter.ToInt32(call,1)==layout.new_rva+(site==0x1cd9bff?0xa000:0xa020),"scoped voice hook target");}
   Check(layout.external_rel32_fixups.Distinct().Count()==layout.external_rel32_fixups.Length,"unique relocated calls");Reject(()=>CombatVoiceOptions.Prepare(result,layout,mod),"repeated composition fails closed");
   string output=Environment.GetEnvironmentVariable("ATELIER_OPTIONS_TEST_OUTPUT");if(!String.IsNullOrEmpty(output)){Directory.CreateDirectory(output);string name=(key=="lara-rias"?"lara":"geron")+(combined?"-equipment-outfit":"");File.WriteAllBytes(Path.Combine(output,name+".bin"),result);Storage.Save(Path.Combine(output,name+".json"),layout);}
  }
  Console.WriteLine("PASS verified battle voices, exact disabled/all voice-less guests payload, cue fallback, provenance config, unwind and equipment/outfit composition");
 }
}
}
