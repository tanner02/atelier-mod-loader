using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace AtelierModLoader {
internal static class TrustedCombatAssetsTests {
 static void Check(bool value,string label){if(!value)throw new IOException("FAIL combat assets: "+label);}
 static void Reject(Action action,string label,string message=null){try{action();}catch(IOException e){if(message!=null&&!e.Message.Contains(message))throw;return;}throw new IOException("FAIL combat assets: "+label);}
 public static void Run(){
  var mod=new Mod{id=Guid.NewGuid().ToString("N"),name="Combat asset fixture",characterMenu=true};
  var originals=new List<ModFile>();Check(Object.ReferenceEquals(originals,TrustedCombatAssets.Apply(mod,originals)),"disabled keeps original file selection");
  CombatOptions.Set(mod,true);var active=ModManagement.ActiveFiles(mod);Check(active.Count>=2,"bundled prototype has model and catalog assets");
  Check(mod.files.Count==0,"optional assets never mutate stored mod manifest");
  foreach(var file in active)Check(file.builtin_id!=null&&Storage.Hash(TrustedCombatAssets.Source(mod,file))==file.sha256,"embedded sources extracted and verified");
  var forged=Storage.Json.Deserialize<ModFile>(Storage.Json.Serialize(active[0]));forged.sha256=new string('0',64);Reject(()=>TrustedCombatAssets.Source(mod,forged),"forged builtin source rejected");
  Reject(()=>TrustedCombatAssets.Source(new Mod(),active[0]),"ordinary mods cannot use builtins");
  var packaged=new Mod{name="Forged package",files=new List<ModFile>{active[0]}};Reject(()=>ModManagement.ValidateManifest(packaged),"archive manifest cannot request builtin resources");
  string game=Path.Combine(Storage.Root,"combat-preflight-fixture");Directory.CreateDirectory(game);File.WriteAllText(Path.Combine(game,"AtelierReslerianaRW.exe"),"fixture");
  var badPlan=new Journal{gamePath=game};Reject(()=>TrustedCombatAssets.ValidatePlan(game,new[]{mod},badPlan),"winning catalog override required","take priority");
  string source=TrustedCombatAssets.Source(mod,active[0]);byte[] before=File.ReadAllBytes(source);
  try{File.WriteAllText(source,"corrupted fixture");Reject(()=>Sessions.Plan(game,new List<Mod>{mod}),"tampered asset rejected before launch","checksum mismatch");}finally{File.WriteAllBytes(source,before);}
  ModManagement.SaveSettings(mod,mod.settings);var profile=ModManagement.SaveProfile("Combat fixture",new List<Mod>{mod});CombatOptions.Set(mod,false);ModManagement.SaveSettings(mod,mod.settings);ModManagement.ApplyProfile(profile.id);
  Check(CombatOptions.Enabled(Storage.Mods().Single(m=>m.id==mod.id)),"combat option survives profile roundtrip");
  File.Delete(Path.Combine(Storage.ModFolder(mod),"installed.json"));ModManagement.DeleteProfile(profile.id);
  string realGame=Environment.GetEnvironmentVariable("ATELIER_COMBAT_TEST_GAME"),package=Environment.GetEnvironmentVariable("ATELIER_COMBAT_TEST_PACKAGE");
  if(!String.IsNullOrEmpty(realGame)&&!String.IsNullOrEmpty(package)){
   var native=Storage.Import(package);native.options.RemoveAll(d=>d.key==CombatOptions.FollowOption);native.settings.Remove(CombatOptions.FollowOption);
   try{foreach(string key in CombatCatalog.Choices.Select(c=>c.Key).Append(CombatOptions.FollowSelection)){CombatOptions.SetChoice(native,key);var mods=new List<Mod>{native};Sessions.ValidateRuntime(realGame,mods);var plan=Sessions.Plan(realGame,mods);Check(plan.files.Any(f=>f.path.Contains("catalog.json")),"real-game catalog preflight");foreach(var file in ModManagement.ActiveFiles(native).Where(f=>f.builtin_id!=null))Check(Storage.Hash(TrustedCombatAssets.Source(native,file))==file.sha256,"selected embedded variant is verified");Console.WriteLine("PASS real-game "+key+" preflight: "+plan.files.Count+" validated redirects, no game writes");}}finally{Directory.Delete(Storage.ModFolder(native),true);}
  }
  Console.WriteLine("PASS opt-in combat asset extraction, immutable base manifest, trusted sources, integrity, priority preflight and profile persistence");
 }
}
}
