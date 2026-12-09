using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AtelierModLoader {
public sealed class CombatAssetManifest {
 public List<ModFile> files=new List<ModFile>();
 public List<CombatDependency> required_originals=new List<CombatDependency>();
}
public sealed class CombatDependency {public string path,sha256,expected_redirect_sha256;}
// Data belongs to the installed Character Menu mod. The loader supplies code,
// not models, portraits, catalogs or other game assets.
public static class CharacterAssets {
 internal static string[] Folders=>CombatCatalog.Choices.Select(c=>c.AssetFolder).Append("auto/").Distinct(StringComparer.Ordinal).ToArray();
 public static string Root(Mod mod)=>Storage.Safe(Storage.ModFolder(mod),"character-assets");
 public static bool Available(Mod mod)=>mod.characterMenu&&mod.characterAssets&&File.Exists(Storage.Safe(Root(mod),"auto/manifest.json"));
 static bool Active(Mod mod)=>mod.characterMenu&&CombatOptions.Enabled(mod);
 static string Folder(Mod mod)=>CombatOptions.FollowsSelection(mod)?"auto/":CombatOptions.SelectedChoice(mod)?.AssetFolder??throw new IOException("Combat assets require an enabled combat character.");
 static bool Hash(string value)=>value!=null&&value.Length==64&&value.All(Uri.IsHexDigit);
 static CombatAssetManifest Read(string root,string folder){
  string path=Storage.Safe(root,folder+"manifest.json");
  if(!File.Exists(path))throw new IOException("Character assets are missing. Import the current Character Menu ZIP into the loader.");
  var manifest=Storage.Read<CombatAssetManifest>(path);
  if(manifest?.files==null||manifest.files.Count==0||manifest.files.Count>64)throw new IOException("Invalid Character Menu asset manifest.");
  var targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var file in manifest.files){
   if(file==null||!Storage.IsAsset(file.path)||!targets.Add(file.path)||!Hash(file.sha256)||(file.original_sha256!=null&&!Hash(file.original_sha256))||file.source!=null||file.when!=null||file.character_asset_id!=null)throw new IOException("Invalid Character Menu asset entry.");
   Storage.Safe(root,folder+"files/"+file.path);
  }
  if((manifest.required_originals?.Count??0)>4096)throw new IOException("Too many Character Menu dependencies.");
  foreach(var file in manifest.required_originals??new List<CombatDependency>())if(file==null||!Storage.IsAsset(file.path)||!Hash(file.sha256)||(file.expected_redirect_sha256!=null&&!Hash(file.expected_redirect_sha256)))throw new IOException("Invalid Character Menu dependency.");
  return manifest;
 }
 static CombatAssetManifest Manifest(Mod mod)=>Read(Root(mod),Folder(mod));
 internal static List<string> ValidateDirectory(string root,bool allowOldExtras=false){
  var expected=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(string folder in Folders){
   var manifest=Read(root,folder);expected.Add(folder+"manifest.json");
   foreach(var file in manifest.files){string path=folder+"files/"+file.path;expected.Add(path);string source=Storage.Safe(root,path);if(!File.Exists(source)||Storage.Hash(source)!=file.sha256)throw new IOException("Character Menu asset checksum mismatch: "+path);}
  }
  if(!allowOldExtras)foreach(string path in Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories)){
   string relative=Path.GetRelativePath(root,path).Replace('\\','/');Storage.Safe(root,relative);
   if(!expected.Contains(relative))throw new IOException("Unexpected file in Character Menu assets: "+relative);
  }
  return expected.ToList();
 }
 // Commit the new receipt only after every asset has been copied and verified.
 // Folder replacement and receipt failure restore the previous installed data.
 internal static void Install(string source,Mod mod,Action commit,bool legacy=false){
  if(Sessions.GameRunning())throw new IOException("Close the game before updating Character Menu assets.");
  var files=ValidateDirectory(source,legacy);string parent=Storage.ModFolder(mod);
  string root=Root(mod),stage=Storage.Safe(parent,"character-assets.pending-"+Guid.NewGuid().ToString("N")),backup=Storage.Safe(parent,"character-assets.previous-"+Guid.NewGuid().ToString("N"));
  bool movedOld=false,activated=false,committed=false;
  try{
   Directory.CreateDirectory(stage);
   foreach(string relative in files){string from=Storage.Safe(source,relative),to=Storage.Safe(stage,relative);Directory.CreateDirectory(Path.GetDirectoryName(to));File.Copy(from,to);if(Storage.Hash(from)!=Storage.Hash(to))throw new IOException("Character asset changed during import: "+relative);}
   ValidateDirectory(stage);
   if(Sessions.GameRunning())throw new IOException("The game started during import. Close it and import the ZIP again.");
   if(Directory.Exists(root)){Directory.Move(root,backup);movedOld=true;}
   Directory.Move(stage,root);activated=true;commit();committed=true;
  }finally{
   if(!committed){if(activated&&Directory.Exists(root))Directory.Delete(root,true);if(movedOld)Directory.Move(backup,root);}
   if(Directory.Exists(stage))Directory.Delete(stage,true);
   if(committed&&Directory.Exists(backup))try{Directory.Delete(backup,true);}catch(Exception error){Storage.Log("Old character asset cleanup: "+error.Message);}
  }
 }
 public static void MigrateLegacy(){
  string old=Storage.Safe(Storage.Runtime,"combat");if(!Directory.Exists(old)||Sessions.GameRunning())return;
  var mods=Storage.Mods().Where(m=>m.characterMenu).ToArray();
  try{
   foreach(var mod in mods.Where(m=>!Available(m))){
    Install(old,mod,()=>{mod.characterAssets=true;ModManagement.SaveMod(mod);},true);
    Storage.Log("Moved cached character assets into "+mod.name+"; kept its ID, profiles and settings.");
   }
   if(!Sessions.GameRunning()&&mods.All(Available))Directory.Delete(old,true);
  }catch(Exception error){Storage.Log("Character asset migration: "+error.Message+" Re-import the current Character Menu ZIP to complete the update.");}
 }
 public static List<ModFile> Apply(Mod mod,List<ModFile> files){
  // Keep the library usable while an older package is waiting to be upgraded.
  // Launch preflight rejects enabled combat until the package data is available.
  if(!Active(mod)||!Available(mod))return files;
  var result=new List<ModFile>(files);
  foreach(var file in Manifest(mod).files){result.RemoveAll(f=>f.path.Equals(file.path,StringComparison.OrdinalIgnoreCase));result.Add(new ModFile{path=file.path,sha256=file.sha256,original_sha256=file.original_sha256,character_asset_id=file.path});}
  return result;
 }
 public static string Source(Mod mod,ModFile file){
  if(file.character_asset_id==null)return Storage.Safe(Path.Combine(Storage.ModFolder(mod),"files"),ModManagement.SourcePath(file));
  if(!Active(mod)||!Available(mod))throw new IOException("Character Menu assets are unavailable for this mod. Import the current Character Menu ZIP.");
  var expected=Manifest(mod).files.SingleOrDefault(f=>f.path.Equals(file.character_asset_id,StringComparison.OrdinalIgnoreCase));
  if(expected==null||expected.path!=file.path||expected.sha256!=file.sha256||expected.original_sha256!=file.original_sha256)throw new IOException("Character asset does not match the installed mod manifest.");
  return Storage.Safe(Root(mod),Folder(mod)+"files/"+expected.path);
 }
 public static void ValidatePlan(string game,IEnumerable<Mod> mods,Journal plan){
  var active=mods.Where(Active).ToArray();if(active.Length==0)return;
  if(active.Any(m=>!Available(m)))throw new IOException("Import the current Character Menu ZIP to install its character assets, or disable its combat option.");
  if(active.Select(m=>CombatOptions.FollowsSelection(m)?CombatOptions.FollowSelection:CombatOptions.SelectedChoice(m).Key).Distinct().Count()!=1)throw new IOException("Choose one combat mode for this game session.");
  var manifest=Manifest(active[0]);
  foreach(var file in manifest.files)if(!plan.files.Any(f=>f.path.Equals(file.path,StringComparison.OrdinalIgnoreCase)&&f.modHash==file.sha256))throw new IOException("The combat character needs its catalog and model files to take priority. Move Character Menu above conflicting mods and review the file priority.");
  foreach(var file in manifest.required_originals??new List<CombatDependency>()){
   string source=Storage.Safe(game,file.path);if(!File.Exists(source)||Storage.Hash(source)!=file.sha256)throw new IOException("Combat character requires the supported original dependency: "+file.path);
   var redirect=plan.files.FirstOrDefault(f=>f.path.Equals(file.path,StringComparison.OrdinalIgnoreCase));
   if(redirect!=null&&redirect.modHash!=file.sha256&&redirect.modHash!=file.expected_redirect_sha256&&!manifest.files.Any(f=>f.path.Equals(file.path,StringComparison.OrdinalIgnoreCase)&&f.sha256==redirect.modHash))throw new IOException("Another mod changes a required combat dependency: "+file.path);
  }
 }
}
}
