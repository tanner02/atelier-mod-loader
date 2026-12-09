using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace AtelierModLoader {
public class ModCompatibility {
 public string[] native_sha256, metadata_sha256;
 public string game_version;
}
public class SettingDefinition {
 public string key, label, type = "text", defaultValue = "";
 public double? min, max;
 public string[] choices;
}
public class ModConflict {
 public string path;
 public Mod winner;
 public List<Mod> providers;
 public bool identical;
}
public class CompatibilityIssue {
 public string modId, message;
 public bool error;
 public override string ToString() { return message; }
}
public class ProfileMod {
 public string id;
 public bool enabled;
 public int priority;
 public Dictionary<string,string> settings = new Dictionary<string,string>();
}
public class ModProfile {
 public string id, name;
 public List<ProfileMod> mods = new List<ProfileMod>();
 public string approvedConflicts;
}
public class ProfileStore {
 public string activeId = "";
 public List<ModProfile> profiles = new List<ModProfile>();
}
public class ProfileResult {
 public List<string> missingMods = new List<string>();
 public int applied;
}
public class ConflictApproval { public string signature; }
public static class ModManagement {
 static string ProfilesPath { get { return Path.Combine(Storage.Root,"profiles.json"); } }
 static string ConflictPath { get { return Path.Combine(Storage.Root,"conflicts.json"); } }
 static Dictionary<string,string> Copy(Dictionary<string,string> source) { return source == null ? new Dictionary<string,string>() : new Dictionary<string,string>(source,StringComparer.Ordinal); }
 public static string SourcePath(ModFile file) { return String.IsNullOrEmpty(file.source)?file.path:file.source; }
 public static List<ModFile> ActiveFiles(Mod mod) {
  var values=ValidateSettings(mod,mod.settings);
  var active=mod.files.Where(f=>f.when==null||f.when.All(p=>values.TryGetValue(p.Key,out string value)&&value==p.Value)).ToList();
  if(active.GroupBy(f=>f.path,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))throw new IOException("More than one variant selects the same file in "+mod.name+".");
  return CharacterAssets.Apply(mod,active);
 }
 public static List<Mod> Ordered(IEnumerable<Mod> mods) { return mods.OrderByDescending(m=>m.priority).ThenBy(m=>m.name,StringComparer.OrdinalIgnoreCase).ThenBy(m=>m.id,StringComparer.Ordinal).ToList(); }
 public static List<ModConflict> FindConflicts(IEnumerable<Mod> mods) {
  return Ordered(mods.Where(m=>m.enabled)).SelectMany(m=>ActiveFiles(m).Select(f=>new {mod=m,file=f}))
   .GroupBy(x=>x.file.path,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1)
   .Select(g=>new ModConflict{path=g.First().file.path,winner=g.First().mod,providers=g.Select(x=>x.mod).ToList(),identical=g.Select(x=>x.file.sha256.ToLowerInvariant()).Distinct().Count()==1})
   .OrderBy(c=>c.path,StringComparer.OrdinalIgnoreCase).ToList();
 }
 public static string ConflictSignature(IEnumerable<Mod> mods) {
  var conflicts=FindConflicts(mods).Where(c=>!c.identical).ToList();
  if(conflicts.Count==0)return "";
  string content=String.Join("\n",conflicts.Select(c=>c.path.ToUpperInvariant()+"|"+String.Join("|",c.providers.Select(m=>m.id+":"+ActiveFiles(m).First(f=>f.path.Equals(c.path,StringComparison.OrdinalIgnoreCase)).sha256.ToLowerInvariant()))));
  return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
 }
 public static bool ConflictsAccepted(IEnumerable<Mod> mods) { string signature=ConflictSignature(mods);return signature==""||(File.Exists(ConflictPath)&&Storage.Read<ConflictApproval>(ConflictPath).signature==signature); }
 public static void AcceptConflicts(IEnumerable<Mod> mods) { Storage.Save(ConflictPath,new ConflictApproval{signature=ConflictSignature(mods)}); }
 public static void RequireConflictsAccepted(IEnumerable<Mod> mods) {
  if(!ConflictsAccepted(mods))throw new IOException("Enabled mods replace the same files. Review Conflicts in the loader and confirm the priority order before launching.");
 }
 public static void SaveMod(Mod mod) { Storage.Save(Path.Combine(Storage.ModFolder(mod),"installed.json"),mod); }
 static void SaveMods(List<Mod> mods) {
  // Preflight and retain all receipts before changing any of them. A failed write
  // rolls back completed writes, so a failed profile/priority operation is not partial.
  var before=mods.ToDictionary(m=>m.id,m=>Storage.Read<Mod>(Path.Combine(Storage.ModFolder(m),"installed.json")));
  var written=new List<Mod>();
  try {foreach(var mod in mods){SaveMod(mod);written.Add(mod);}}
  catch(Exception error) {
   var failures=new List<string>();foreach(var mod in written)try{SaveMod(before[mod.id]);}catch(Exception rollback){failures.Add(rollback.Message);}
   if(failures.Count>0)throw new IOException("Library write failed and rollback could not finish: "+String.Join("; ",failures),error);
   throw;
  }
 }
 public static void MovePriority(List<Mod> mods,string id,int direction) {
  var ordered=Ordered(mods);int at=ordered.FindIndex(m=>m.id==id),target=at+Math.Sign(direction);
  if(at<0||target<0||target>=ordered.Count)return;
  var moved=ordered[at];ordered.RemoveAt(at);ordered.Insert(target,moved);
  for(int i=0;i<ordered.Count;i++)ordered[i].priority=ordered.Count-i;
  SaveMods(ordered);
  MarkCustom();
 }
 public static void SaveSettings(Mod mod,Dictionary<string,string> settings) {
  mod.settings=ValidateSettings(mod,settings);SaveMod(mod);MarkCustom();
 }
 public static Dictionary<string,string> ValidateSettings(Mod mod,Dictionary<string,string> values) {
  var result=new Dictionary<string,string>();var definitions=mod.options??new List<SettingDefinition>();
  foreach(var pair in values??new Dictionary<string,string>()) {
   if(mod.characterMenu&&pair.Key==CharacterOptions.SettingsKey){CharacterOptions.Validate(pair.Value);result[pair.Key]=pair.Value;continue;}
   if(mod.characterMenu&&pair.Key==OutfitOptions.SettingsKey){OutfitOptions.Validate(pair.Value);result[pair.Key]=pair.Value;continue;}
   if(mod.characterMenu&&pair.Key==CombatOptions.SettingsKey){CombatOptions.Validate(pair.Value);result[pair.Key]=pair.Value;continue;}
   var definition=definitions.FirstOrDefault(d=>d.key==pair.Key);
   if(definition==null)throw new IOException("Unknown setting: "+pair.Key);
   result[pair.Key]=ValidateValue(definition,pair.Value);
  }
  foreach(var definition in definitions)if(!result.ContainsKey(definition.key)){
   string fallback=mod.characterMenu&&definition.key==CombatOptions.FollowOption&&definition.type=="bool"&&result.TryGetValue(CombatOptions.SettingsKey,out string legacy)&&legacy=="off"?"false":definition.defaultValue;
   result[definition.key]=ValidateValue(definition,fallback);
  }
  return result;
 }
 public static string ValidateValue(SettingDefinition definition,string value) {
  value=value??"";
  if(value.Length>4096)throw new IOException("Setting is too long: "+definition.label);
  if(definition.type=="bool") { if(!Boolean.TryParse(value,out bool parsed))throw new IOException("Choose on or off for "+definition.label);return parsed?"true":"false"; }
  if(definition.type=="choice"&&!(definition.choices??Array.Empty<string>()).Contains(value))throw new IOException("Invalid choice for "+definition.label);
  if(definition.type=="number") {
   if(!Double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out double parsed)||!Double.IsFinite(parsed)||(definition.min.HasValue&&parsed<definition.min)||(definition.max.HasValue&&parsed>definition.max))throw new IOException("Value is outside the supported range for "+definition.label);
   return parsed.ToString("R",CultureInfo.InvariantCulture);
  }
  return value;
 }
 public static void ValidateManifest(Mod mod) {
  var compatibility=mod.compatibility;
  if(compatibility!=null)foreach(var list in new[]{compatibility.native_sha256,compatibility.metadata_sha256}) {
   if(list!=null&&(list.Length==0||list.Length>32||list.Any(h=>h==null||h.Length!=64||h.Any(c=>!Uri.IsHexDigit(c)))))throw new IOException("Compatibility checks need SHA-256 hashes (up to 32 per file).");
  }
  var keys=new HashSet<string>(StringComparer.Ordinal);
  if((mod.options?.Count??0)>128)throw new IOException("Mod declares too many settings.");
  foreach(var definition in mod.options??new List<SettingDefinition>()) {
   if(definition.key==CharacterOptions.SettingsKey||definition.key==OutfitOptions.SettingsKey||definition.key==CombatOptions.SettingsKey)throw new IOException("This setting key is reserved for the built-in Character Menu.");
   if(String.IsNullOrWhiteSpace(definition.key)||definition.key.Length>128||!keys.Add(definition.key)||String.IsNullOrWhiteSpace(definition.label)||!new[]{"bool","choice","number","text"}.Contains(definition.type))throw new IOException("Invalid or duplicate mod setting.");
   if((definition.min.HasValue&&!Double.IsFinite(definition.min.Value))||(definition.max.HasValue&&!Double.IsFinite(definition.max.Value))||(definition.min.HasValue&&definition.max.HasValue&&definition.min>definition.max))throw new IOException("Invalid setting range.");
   ValidateValue(definition,definition.defaultValue);
  }
  foreach(var file in mod.files) {
   if(file.character_asset_id!=null)throw new IOException("Package files cannot declare internal character asset markers.");
   if(file.sha256==null||file.sha256.Length!=64||file.sha256.Any(c=>!Uri.IsHexDigit(c)))throw new IOException("Invalid asset checksum.");
   Storage.Safe(Storage.Root,SourcePath(file));
   foreach(var pair in file.when??new Dictionary<string,string>()) {
    var definition=(mod.options??new List<SettingDefinition>()).FirstOrDefault(d=>d.key==pair.Key)??throw new IOException("Variant uses unknown setting: "+pair.Key);
    if(ValidateValue(definition,pair.Value)!=pair.Value)throw new IOException("Variant condition must use canonical setting value: "+pair.Key);
   }
  }
  foreach(var group in mod.files.GroupBy(f=>f.path,StringComparer.OrdinalIgnoreCase)) {
   var variants=group.ToList();
   for(int a=0;a<variants.Count;a++)for(int b=a+1;b<variants.Count;b++) {
    var left=variants[a].when??new Dictionary<string,string>();var right=variants[b].when??new Dictionary<string,string>();
    if(!left.Any(p=>right.TryGetValue(p.Key,out string value)&&value!=p.Value))throw new IOException("Overlapping variants for "+group.Key+". Each target must select at most one source.");
   }
  }
 }
 public static List<CompatibilityIssue> CheckCompatibility(string game,IEnumerable<Mod> mods) {
  var result=new List<CompatibilityIssue>();var hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var mod in mods.Where(m=>m.enabled)) {
   var c=mod.compatibility;
   if(c==null&&!mod.characterMenu){result.Add(new CompatibilityIssue{modId=mod.id,message=mod.name+": game compatibility not specified by the author."});continue;}
   if(c==null)continue; // Character Menu's exact native/metadata guard is checked by ValidateRuntime.
   foreach(var check in new[]{new {path="GameAssembly.dll",hashes=c.native_sha256},new {path="AtelierReslerianaRW_Data/il2cpp_data/Metadata/global-metadata.dat",hashes=c.metadata_sha256}}) {
    if(check.hashes==null)continue;
    string file=Storage.Safe(game,check.path);
    if(!hashes.TryGetValue(file,out string hash)){hash=File.Exists(file)?Storage.Hash(file):"";hashes[file]=hash;}
    if(!check.hashes.Contains(hash,StringComparer.OrdinalIgnoreCase))result.Add(new CompatibilityIssue{modId=mod.id,error=true,message=mod.name+": unsupported "+Path.GetFileName(check.path)+". This mod requires a different game build."});
   }
   if(!String.IsNullOrEmpty(c.game_version)) {
    string executable=Path.Combine(game,"AtelierReslerianaRW.exe");string version=File.Exists(executable)?FileVersionInfo.GetVersionInfo(executable).FileVersion:null;
    if(c.game_version!=version)result.Add(new CompatibilityIssue{modId=mod.id,error=true,message=mod.name+": requires game version "+c.game_version+" (installed: "+(version??"unknown")+")."});
   }
  }
  return result;
 }
 public static void RequireCompatibility(string game,IEnumerable<Mod> mods) {
  var errors=CheckCompatibility(game,mods).Where(i=>i.error).ToList();if(errors.Count>0)throw new IOException(String.Join(Environment.NewLine,errors.Select(i=>i.message)));
 }
 public static ProfileStore LoadProfiles() { var store=File.Exists(ProfilesPath)?Storage.Read<ProfileStore>(ProfilesPath):new ProfileStore();if(store.profiles==null)store.profiles=new List<ModProfile>();return store; }
 public static ModProfile SaveProfile(string name,List<Mod> mods) {
  name=(name??"").Trim();if(name.Length==0||name.Length>80||name.Equals("Vanilla",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a profile name of 1–80 characters other than Vanilla.");
  var store=LoadProfiles();var profile=store.profiles.FirstOrDefault(p=>p.name.Equals(name,StringComparison.OrdinalIgnoreCase));
  if(profile==null){profile=new ModProfile{id=Guid.NewGuid().ToString("N"),name=name};store.profiles.Add(profile);}
  profile.mods=mods.Select(m=>new ProfileMod{id=m.id,enabled=m.enabled,priority=m.priority,settings=Copy(m.settings)}).ToList();
  profile.approvedConflicts=ConflictsAccepted(mods)?ConflictSignature(mods):null;
  store.activeId=profile.id;Storage.Save(ProfilesPath,store);return profile;
 }
 public static ProfileResult ApplyProfile(string id) {
  var store=LoadProfiles();var mods=Storage.Mods();var result=new ProfileResult();
  ModProfile profile=id=="vanilla"?new ModProfile{id="vanilla",name="Vanilla"}:store.profiles.FirstOrDefault(p=>p.id==id)??throw new IOException("Profile was not found.");
  foreach(var saved in profile.mods)if(saved.enabled&&!mods.Any(m=>m.id==saved.id))result.missingMods.Add(saved.id);
  if(result.missingMods.Count>0)return result; // No partial application when an enabled mod was removed.
  foreach(var mod in mods) {
   var saved=profile.mods.FirstOrDefault(p=>p.id==mod.id);mod.enabled=saved?.enabled??false;
   if(saved!=null){mod.priority=saved.priority;mod.settings=ValidateSettings(mod,Copy(saved.settings));}
  }
  SaveMods(mods);
  Storage.Save(ConflictPath,new ConflictApproval{signature=profile.approvedConflicts});store.activeId=id;Storage.Save(ProfilesPath,store);result.applied=mods.Count;return result;
 }
 public static void DeleteProfile(string id) { var store=LoadProfiles();store.profiles.RemoveAll(p=>p.id==id);if(store.activeId==id)store.activeId="";Storage.Save(ProfilesPath,store); }
 public static void MarkCustom() { var store=LoadProfiles();if(store.activeId!=""){store.activeId="";Storage.Save(ProfilesPath,store);} }
}
}
