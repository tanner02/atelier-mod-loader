using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace AtelierModLoader {
internal static class CharacterAssetsTests {
 static void Check(bool value,string label){if(!value)throw new IOException("FAIL character assets: "+label);}
 static void Reject(Action action){try{action();}catch(IOException){return;}throw new IOException("Expected invalid character assets to be rejected.");}
 internal static void PrepareFixture(Mod mod){
  string root=CharacterAssets.Root(mod);
  foreach(string folder in CharacterAssets.Folders){
   string relative="AtelierReslerianaRW_Data/StreamingAssets/aa/catalog.json";
   string path=Storage.Safe(root,folder+"files/"+relative);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,"fixture "+folder);
   Storage.Save(Storage.Safe(root,folder+"manifest.json"),new CombatAssetManifest{files=new List<ModFile>{new ModFile{path=relative,sha256=Storage.Hash(path)}}});
  }
  mod.characterAssets=true;
 }
 public static void Run(){
  Check(!typeof(Storage).Assembly.GetManifestResourceNames().Any(n=>n.Replace('\\','/').Contains("support/combat/")||n.EndsWith(".bundle")),"no character assets embedded in loader");
  var mod=new Mod{id=Guid.NewGuid().ToString("N"),name="Character fixture",characterMenu=true,priority=7};
  var original=new List<ModFile>();CombatOptions.Set(mod,false);Check(Object.ReferenceEquals(original,CharacterAssets.Apply(mod,original)),"disabled unchanged");
  CombatOptions.Set(mod,true);Check(CharacterAssets.Apply(mod,original).Count==0,"missing legacy data remains browsable");
  Reject(()=>CharacterAssets.ValidatePlan(Storage.Root,new[]{mod},new Journal()));
  PrepareFixture(mod);ModManagement.SaveMod(mod);
  var active=CharacterAssets.Apply(mod,original);Check(active.Count>0&&mod.files.Count==0,"private assets selected without mutating base manifest");
  foreach(var file in active)Check(CharacterAssets.Source(mod,file).StartsWith(Storage.ModFolder(mod))&&Storage.Hash(CharacterAssets.Source(mod,file))==file.sha256,"mod-owned sources verified");
  var forged=Storage.Json.Deserialize<ModFile>(Storage.Json.Serialize(active[0]));forged.sha256=new string('0',64);Reject(()=>CharacterAssets.Source(mod,forged));Reject(()=>CharacterAssets.Source(new Mod(),active[0]));
  Reject(()=>ModManagement.ValidateManifest(new Mod{files=active}));
  string source=CharacterAssets.Source(mod,active[0]);byte[] before=File.ReadAllBytes(source);
  Reject(()=>CharacterAssets.Install(CharacterAssets.Root(mod),mod,()=>throw new IOException("receipt failure")));
  Check(File.ReadAllBytes(source).SequenceEqual(before),"failed commit restores old assets");
  ModManagement.SaveSettings(mod,mod.settings);var profile=ModManagement.SaveProfile("Character migration fixture",new List<Mod>{mod});
  string old=Storage.Safe(Storage.Runtime,"combat");Directory.CreateDirectory(Storage.Runtime);Directory.Move(CharacterAssets.Root(mod),old);mod.characterAssets=false;ModManagement.SaveMod(mod);
  CharacterAssets.MigrateLegacy();var migrated=Storage.Mods().Single(m=>m.id==mod.id);
  Check(CharacterAssets.Available(migrated)&&migrated.priority==7&&migrated.enabled&&CombatOptions.Enabled(migrated)&&!Directory.Exists(old),"cache migrated with ID, priority, enabled state and settings preserved");
  ModManagement.ApplyProfile(profile.id);Check(CombatOptions.Enabled(Storage.Mods().Single(m=>m.id==mod.id)),"profile preserved");
  Check(File.ReadAllBytes(source).SequenceEqual(before),"migration preserves bytes");
  Directory.Delete(Storage.ModFolder(mod),true);ModManagement.DeleteProfile(profile.id);
  Console.WriteLine("PASS mod-owned character assets, no embedded game data, checksum validation, transactional rollback, legacy migration and profile persistence");
 }
}
}
