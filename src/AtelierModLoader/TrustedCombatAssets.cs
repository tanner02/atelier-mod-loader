using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
namespace AtelierModLoader {
public sealed class CombatAssetManifest {
 public List<ModFile> files=new List<ModFile>();
 public List<CombatDependency> required_originals=new List<CombatDependency>();
}
public sealed class CombatDependency {public string path,sha256,expected_redirect_sha256;}
public static class TrustedCombatAssets {
 static bool Active(Mod mod)=>mod.characterMenu&&CombatOptions.Enabled(mod);
 static string Folder(Mod mod)=>CombatOptions.FollowsSelection(mod)?"auto/":CombatOptions.SelectedChoice(mod)?.AssetFolder??throw new IOException("Combat assets require an enabled combat character.");
 static CombatAssetManifest Manifest(Mod mod){
  string folder=Folder(mod);
  var assembly=Assembly.GetExecutingAssembly();string requested="support/combat/"+folder+"manifest.json";
  string resource=assembly.GetManifestResourceNames().SingleOrDefault(n=>n.Replace('\\','/')==requested);
  using var input=resource==null?null:assembly.GetManifestResourceStream(resource);
  if(input==null)throw new IOException("This loader build does not include the selected combat character assets.");
  using var reader=new StreamReader(input);var manifest=Storage.Json.Deserialize<CombatAssetManifest>(reader.ReadToEnd());
  if(manifest?.files==null||manifest.files.Count==0||manifest.files.Count>64)throw new IOException("Invalid bundled combat asset manifest.");
  var targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var file in manifest.files){if(!Storage.IsAsset(file.path)||!targets.Add(file.path)||!Hash(file.sha256)||(file.original_sha256!=null&&!Hash(file.original_sha256)))throw new IOException("Invalid bundled combat asset entry.");Storage.Safe(Storage.Runtime,"combat/"+folder+"files/"+file.path);}
  foreach(var file in manifest.required_originals??new List<CombatDependency>())if(!Storage.IsAsset(file.path)||!Hash(file.sha256)||(file.expected_redirect_sha256!=null&&!Hash(file.expected_redirect_sha256)))throw new IOException("Invalid bundled combat dependency.");
  return manifest;
 }
 static bool Hash(string value)=>value!=null&&value.Length==64&&value.All(Uri.IsHexDigit);
 public static List<ModFile> Apply(Mod mod,List<ModFile> files){
  if(!Active(mod))return files;
  var result=new List<ModFile>(files);
  foreach(var file in Manifest(mod).files){result.RemoveAll(f=>f.path.Equals(file.path,StringComparison.OrdinalIgnoreCase));result.Add(new ModFile{path=file.path,sha256=file.sha256,original_sha256=file.original_sha256,builtin_id=file.path});}
  return result;
 }
 public static string Source(Mod mod,ModFile file){
  if(file.builtin_id==null)return Storage.Safe(Path.Combine(Storage.ModFolder(mod),"files"),ModManagement.SourcePath(file));
  if(!Active(mod))throw new IOException("Built-in combat assets are unavailable for this mod.");
  var expected=Manifest(mod).files.SingleOrDefault(f=>f.path.Equals(file.builtin_id,StringComparison.OrdinalIgnoreCase));
  if(expected==null||expected.path!=file.path||expected.sha256!=file.sha256||expected.original_sha256!=file.original_sha256)throw new IOException("Combat asset does not match the bundled manifest.");
  return Storage.Safe(Storage.Runtime,"combat/"+Folder(mod)+"files/"+expected.path);
 }
 public static void ValidatePlan(string game,IEnumerable<Mod> mods,Journal plan){
  var active=mods.Where(Active).ToArray();if(active.Length==0)return;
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
