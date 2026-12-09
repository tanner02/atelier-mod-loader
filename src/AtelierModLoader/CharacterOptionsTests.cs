using System;
using System.IO;
using System.Linq;
namespace AtelierModLoader {
public static class CharacterOptionsTests {
 public static void Run() {
  void Check(bool value,string label){if(!value)throw new IOException("Character options test failed: "+label);}
  void Reject(Action action){bool failed=false;try{action();}catch(IOException){failed=true;}Check(failed,"invalid settings rejected");}
  var mod=new Mod{characterMenu=true};byte[] original=File.ReadAllBytes(Path.Combine(Storage.Runtime,"runtime/selector.bin"));
  CharacterLayout Layout(){return Storage.Read<CharacterLayout>(Path.Combine(Storage.Runtime,"runtime/layout.json"));}
  Check(Object.ReferenceEquals(original,CharacterOptions.Prepare(original,Layout(),mod)),"default payload unchanged");
  CharacterOptions.Set(mod,22,new CharacterPreference());Check(!mod.settings.ContainsKey(CharacterOptions.SettingsKey),"semantic defaults removed");
  mod.id=Guid.NewGuid().ToString("N");mod.name="Character options fixture";mod.version="1";
  CharacterOptions.Set(mod,1,new CharacterPreference{equipment="none",x=.1f});ModManagement.SaveSettings(mod,mod.settings);
  var profile=ModManagement.SaveProfile("Character settings fixture",new System.Collections.Generic.List<Mod>{mod});
  CharacterOptions.Set(mod,1,new CharacterPreference());ModManagement.SaveSettings(mod,mod.settings);Check(ModManagement.ApplyProfile(profile.id).missingMods.Count==0,"profile apply");
  var restored=Storage.Mods().Single(m=>m.id==mod.id);Check(CharacterOptions.Get(restored,1).equipment=="none"&&CharacterOptions.Get(restored,1).x==.1f,"profile settings roundtrip");
  Check(ModManagement.ActiveFiles(restored).Count==0,"settings leave asset choice intact");Directory.Delete(Storage.ModFolder(restored),true);ModManagement.DeleteProfile(profile.id);
  Reject(()=>CharacterOptions.Set(mod,0,new CharacterPreference{x=Single.NaN}));Reject(()=>CharacterOptions.Set(mod,0,new CharacterPreference{equipment="other"}));Reject(()=>CharacterOptions.Validate("[]"));
  foreach(string mode in new[]{"rod","none","grip"}) {
   mod=new Mod{characterMenu=true};for(int i=0;i<CharacterOptions.Roster.Length;i++)CharacterOptions.Set(mod,i,new CharacterPreference{equipment=mode=="grip"?"default":mode,x=mode=="grip"?.1f:0,pitch=mode=="grip"?15:0});
   var layout=Layout();byte[] customized=CharacterOptions.Prepare(original,layout,mod);Check(customized.Length==0x4000,"payload size");
   Check(layout.runtime_functions_relative.Any(r=>r[0]==0x2400&&r[2]==0x1f80),"unwind registration");
   Check(layout.external_rel32_fixups.Distinct().Count()==layout.external_rel32_fixups.Length,"unique relocation fixups");
   for(int i=0;i<CharacterOptions.Roster.Length;i++){Check(BitConverter.ToInt64(customized,0x3000+i*128)==CharacterOptions.Roster[i].id,"row identity");Check(BitConverter.ToInt32(customized,0x3000+i*128+100)==(mode=="rod"?1:mode=="none"?2:0),"row policy");}
   string output=Environment.GetEnvironmentVariable("ATELIER_OPTIONS_TEST_OUTPUT");
   if(!String.IsNullOrEmpty(output)){Directory.CreateDirectory(output);File.WriteAllBytes(Path.Combine(output,mode+".bin"),customized);Storage.Save(Path.Combine(output,mode+".json"),layout);}
  }
  Console.WriteLine("PASS Character options defaults, validation, per-character policies, pose tables, relocation and unwind metadata");
 }
}
}
