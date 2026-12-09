using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;

namespace AtelierModLoader {
public class ModFile { public string path; public string sha256; public string original_sha256; public string source; public Dictionary<string,string> when; public string builtin_id; }
public class Mod {
 public string id, name, version;
 public string game = "resleriana-rw-pc";
 public bool enabled = true, characterMenu;
 public int priority;
 public Dictionary<string,string> settings = new Dictionary<string,string>();
 public List<SettingDefinition> options = new List<SettingDefinition>();
 public ModCompatibility compatibility;
 public List<ModFile> files = new List<ModFile>();
 public override string ToString() { return name + (enabled ? " · Enabled" : " · Disabled"); }
}
public class Config { public string gamePath = ""; public bool darkMode = true; }
public static class AppPaths { public static string Executable { get { return Environment.ProcessPath ?? throw new IOException("Could not find the loader executable."); } } }
public sealed class JsonCodec {
 readonly JsonSerializerOptions options = new JsonSerializerOptions { IncludeFields = true };
 public string Serialize<T>(T value) { return JsonSerializer.Serialize(value, options); }
 public T Deserialize<T>(string text) { if(text.Length > 16*1024*1024) throw new IOException("JSON exceeds the supported size."); return JsonSerializer.Deserialize<T>(text,options); }
}
public class Entry { public string path, originalHash, modHash, source; }
public class Journal {
 public string gamePath, backupPath;
 public List<Entry> files = new List<Entry>();
}
public static class Storage {
 public static void Log(string message){try{File.AppendAllText(Path.Combine(Root,"session.log"),DateTime.Now.ToString("HH:mm:ss ")+message+Environment.NewLine);}catch{}}
 public static string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AtelierModLoader");
 public static string Library { get { return Path.Combine(Root, "Mods"); } }
 public static string Runtime { get { return Path.Combine(Root, "Runtime-v2"); } }
 public static JsonCodec Json = new JsonCodec();
 public static string Hash(string path) {
  using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
   return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
 }
 public static string Key(string value) {
  using (var sha = SHA256.Create())
   return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value.ToUpperInvariant()))).Replace("-", "").Substring(0, 24);
 }
 public static string Safe(string root, string relative) {
  if (String.IsNullOrWhiteSpace(relative) || relative.Contains(":") || relative.Contains("\\") || relative.Split('/').Any(s => s == ".." || s == "." || s.Length == 0))
   throw new IOException("Invalid package path: " + relative);
  foreach (string component in relative.Split('/')) {
   string basename = component.Split('.')[0].ToUpperInvariant();
   if (component.EndsWith(".") || component.EndsWith(" ") || component.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
    new[] { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" }.Contains(basename))
    throw new IOException("Invalid Windows filename: " + component);
  }
  string fullRoot = Path.GetFullPath(root).TrimEnd('\\') + "\\";
  string result = Path.GetFullPath(Path.Combine(fullRoot, relative.Replace('/', '\\')));
  if (!result.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) throw new IOException("Path escapes its folder.");
  for (string part = result; part != null; part = Path.GetDirectoryName(part))
   if ((File.Exists(part) || Directory.Exists(part)) && (File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
    throw new IOException("Symlink or junction in path: " + part);
  return result;
 }
 public static void Save(string path, object value) {
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  string temp = path + ".writing";
  byte[] data = Encoding.UTF8.GetBytes(Json.Serialize(value));
  using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None)) {
   file.Write(data, 0, data.Length); file.Flush(true);
  }
  if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
 }
 public static T Read<T>(string path) { return Json.Deserialize<T>(File.ReadAllText(path)); }
 public static bool IsAsset(string path) {
  return path != null && path.StartsWith("AtelierReslerianaRW_Data/StreamingAssets/", StringComparison.OrdinalIgnoreCase)
   && !new[] { ".exe", ".dll", ".cmd", ".bat", ".ps1", ".lnk", ".com", ".scr" }.Contains(Path.GetExtension(path).ToLowerInvariant());
 }
 public static List<Mod> Mods() {
  Directory.CreateDirectory(Library);
  return Directory.GetDirectories(Library).Where(p => File.Exists(Path.Combine(p, "installed.json")))
   .Select(p => Read<Mod>(Path.Combine(p, "installed.json"))).OrderByDescending(m => m.priority).ThenBy(m => m.name, StringComparer.OrdinalIgnoreCase).ToList();
 }
 public static string ModFolder(Mod mod) {
  Guid parsed;
  if (!Guid.TryParseExact(mod.id, "N", out parsed)) throw new IOException("Invalid library mod ID.");
  return Path.Combine(Library, mod.id);
 }
 public static void UnpackRuntime() {
  var assembly = Assembly.GetExecutingAssembly();
  // Catalog compression changes distribution size only; extracted bytes retain the existing hashes.
  UnpackRuntimeResources(assembly.GetManifestResourceNames(), name=>{
   var stream=assembly.GetManifestResourceStream(name);
   string normalized=name.Replace('\\','/');
   return normalized.StartsWith("support/combat/",StringComparison.Ordinal)&&normalized.EndsWith("/catalog.json",StringComparison.Ordinal)
    ? new System.IO.Compression.BrotliStream(stream,System.IO.Compression.CompressionMode.Decompress):stream;
  });
 }
 // These hashes are read from this assembly's immutable manifests, never the extracted copies.
 internal static Dictionary<string,string> CombatResourceHashes(IEnumerable<string> names,Func<string,Stream> open) {
  var resources=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(string name in names) {
   string normalized=name.Replace('\\','/');
   if(normalized.StartsWith("support/combat/",StringComparison.Ordinal)&&!resources.TryAdd(normalized,name))throw new IOException("Duplicate bundled combat resource.");
  }
  var hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var entry in resources.Where(p=>p.Key.EndsWith("/manifest.json",StringComparison.Ordinal))) {
   Safe(Runtime,entry.Key.Substring(8));
   using var input=open(entry.Value)??throw new IOException("Missing bundled combat manifest.");
   using var reader=new StreamReader(input);var manifest=Json.Deserialize<CombatAssetManifest>(reader.ReadToEnd());
   if(manifest?.files==null||manifest.files.Count==0||manifest.files.Count>64)throw new IOException("Invalid bundled combat asset manifest.");
   string prefix=entry.Key.Substring(0,entry.Key.Length-"manifest.json".Length)+"files/";
   foreach(var file in manifest.files) {
    if(file==null||!IsAsset(file.path)||file.sha256==null||file.sha256.Length!=64||!file.sha256.All(Uri.IsHexDigit))throw new IOException("Invalid bundled combat asset entry.");
    string resource=prefix+file.path;Safe(Runtime,resource.Substring(8));
    if(!resources.ContainsKey(resource))throw new IOException("Missing bundled combat asset resource: "+resource);
    if(!hashes.TryAdd(resource,file.sha256.ToLowerInvariant()))throw new IOException("Duplicate bundled combat asset entry.");
   }
  }
  return hashes;
 }
 internal static int UnpackRuntimeResources(string[] names,Func<string,Stream> open) {
  Directory.CreateDirectory(Runtime);
  var combatHashes=CombatResourceHashes(names,open);int skipped=0;
  foreach(string resource in names.Where(n=>n.Replace('\\','/').StartsWith("support/",StringComparison.Ordinal))) {
   string normalized=resource.Replace('\\','/'),relative=normalized.Substring(8);
   string target=Safe(Runtime,relative);
   combatHashes.TryGetValue(normalized,out string expected);
   if(expected!=null&&File.Exists(target)&&Hash(target)==expected){skipped++;continue;}
   Directory.CreateDirectory(Path.GetDirectoryName(target));
   string temporary=Safe(Runtime,relative+".writing");
   try {
    using(var input=open(resource)??throw new IOException("Missing bundled support resource."))using(var output=File.Create(temporary))input.CopyTo(output);
    string actual=Hash(temporary);
    if(expected!=null&&actual!=expected)throw new IOException("Bundled combat asset checksum mismatch: "+relative);
    if(File.Exists(target)&&Hash(target)==actual)File.Delete(temporary);
    else if(File.Exists(target))File.Replace(temporary,target,null);
    else File.Move(temporary,target);
   } finally {if(File.Exists(temporary))File.Delete(temporary);}
  }
  return skipped;
 }
 public static Mod Import(string archive) {
  string id = Guid.NewGuid().ToString("N");
  string pending = Path.Combine(Root, "Imports", id);
  Directory.CreateDirectory(pending);
  try {
   using (var zip = ZipFile.OpenRead(archive)) {
    if (zip.Entries.Count > 8192) throw new IOException("Archive has too many files.");
    long total = 0;
    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var item in zip.Entries) {
     string path = item.FullName;
     if (path.EndsWith("/")) { Safe(pending, path.TrimEnd('/')); continue; }
     string target = Safe(pending, path);
     if (!seen.Add(path)) throw new IOException("Duplicate ZIP path: " + path);
     if (((item.ExternalAttributes >> 16) & 0xF000) == 0xA000) throw new IOException("ZIP symlinks are unsupported.");
     total = checked(total + item.Length);
     if (total > 2L * 1024 * 1024 * 1024) throw new IOException("Archive exceeds the 2 GB import limit.");
     Directory.CreateDirectory(Path.GetDirectoryName(target));
     using (var input = item.Open()) using (var output = File.Create(target)) {
      byte[] buffer = new byte[65536]; long copied = 0; int count;
      while ((count = input.Read(buffer, 0, buffer.Length)) > 0) {
       copied += count;
       if (copied > item.Length) throw new IOException("Invalid ZIP entry length.");
       output.Write(buffer, 0, count);
      }
      if (copied != item.Length) throw new IOException("Incomplete ZIP entry.");
     }
    }
   }
   var manifests = Directory.GetFiles(pending, "atelier-mod.json", SearchOption.AllDirectories);
   Mod mod; string payload;
   if (manifests.Length == 1) {
    mod = Read<Mod>(manifests[0]); payload = Path.Combine(Path.GetDirectoryName(manifests[0]), "files");
    mod.characterMenu = false;
    if (mod.game != "resleriana-rw-pc") throw new IOException("This package targets another game.");
   } else {
    var legacy = Directory.GetFiles(pending, "payload-manifest.json", SearchOption.AllDirectories);
    if (manifests.Length != 0 || legacy.Length > 1) throw new IOException("ZIP has ambiguous manifests.");
    if (legacy.Length == 1) {
     string support = Path.GetDirectoryName(legacy[0]);
     string buildPath = Path.Combine(support, "build.json");
     // Prior label-only revisions use the same verified asset manifest.
     // Runtime code always comes from this app, never from an imported ZIP.
     string packageBuildHash=File.Exists(buildPath)?Hash(buildPath):null;
     if(packageBuildHash==null||!new[]{Hash(Path.Combine(Runtime,"build.json")),"7a0bd85a9edf8a8f5f9239b964573299bbbd54dbee1fabfdbe67691cacd3b448","27d3b98fe98ecc932c89bf6a4444c6cb5b4c7d3eb61c6b4bf3a69d1a4c0a0fff","8e0484a11452ccbd52bc80d4ff0158478a5c92d68f07651c8ea54e1eb134c53a","293e531a0aed76540a184c1eca4e6189241d26f4e3ba529095d0f7cb7c23611c","41cb3d6ec6e9e333f8b5e870ecc3190da8125bd32677748174de242f8920d121","7206e3f897ef2d488d6df70eedc3180c1a5057dadf90a7a29e21576b80c1a4dc"}.Contains(packageBuildHash))
      throw new IOException("Unsupported Character Menu version. Use the compatible release listed in README.");
     if (Hash(legacy[0]) != Hash(Path.Combine(Runtime, "payload-manifest.json"))) throw new IOException("Unsupported Character Menu manifest.");
     string optionsPath=Path.Combine(support,"mod-options.json");
     var packageOptions=File.Exists(optionsPath)?Read<Mod>(optionsPath):null;
     mod = new Mod { name = "Resleriana Character Menu", version = packageOptions?.version??"1.0", options=packageOptions?.options??new List<SettingDefinition>(), characterMenu = true, files = Read<List<ModFile>>(legacy[0]) };
     payload = Path.Combine(support, "payload");
    } else {
     var roots = Directory.GetDirectories(pending, "AtelierReslerianaRW_Data", SearchOption.AllDirectories);
     if (roots.Length != 1) throw new IOException("ZIP needs atelier-mod.json or a single AtelierReslerianaRW_Data/StreamingAssets folder. PS5 packages and unrelated ZIPs are unsupported.");
     payload = Path.GetDirectoryName(roots[0]);
     var assets = Directory.GetFiles(roots[0], "*", SearchOption.AllDirectories);
     mod = new Mod { name = Path.GetFileNameWithoutExtension(archive), version = "Imported ZIP" };
     foreach (var asset in assets) {
      string relative = asset.Substring(payload.Length + 1).Replace('\\', '/');
      if (!IsAsset(relative)) throw new IOException("Loose ZIP contains unsupported game files: " + relative);
      mod.files.Add(new ModFile { path = relative, sha256 = Hash(asset) });
     }
     foreach (var file in Directory.GetFiles(pending, "*", SearchOption.AllDirectories)) {
      if (file.StartsWith(roots[0] + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
      string extension = Path.GetExtension(file).ToLowerInvariant();
      if (!new[] { ".txt", ".md", ".png", ".jpg", ".jpeg", ".gif" }.Contains(extension))
       throw new IOException("Loose ZIP contains extra files the loader cannot install: " + Path.GetFileName(file));
     }
    }
   }
   if (String.IsNullOrWhiteSpace(mod.name) || mod.files == null || mod.files.Count == 0 || mod.files.Count > 4096)
    throw new IOException("Mod needs a name and a nonempty files list (maximum 4096).");
   ModManagement.ValidateManifest(mod);
   var sources = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach (var entry in mod.files) {
    if (!IsAsset(entry.path)) throw new IOException("Only Resleriana StreamingAssets are supported: " + entry.path);
    string source = ModManagement.SourcePath(entry);
    if(sources.TryGetValue(source,out string previous)&&previous!=entry.sha256)throw new IOException("Conflicting source checksums: "+source);
    sources[source]=entry.sha256;
    if (Hash(Safe(payload, source)) != entry.sha256) throw new IOException("Package checksum mismatch: " + source);
   }
   foreach (var installed in Mods()) {
    if(installed.name!=mod.name||Json.Serialize(installed.files)!=Json.Serialize(mod.files))continue;
    if(installed.characterMenu&&mod.characterMenu&&(installed.version!=mod.version||Json.Serialize(installed.options)!=Json.Serialize(mod.options))){
     // Package metadata upgrades retain the existing mod ID, profiles and extracted assets.
     // In particular, preserve an explicit legacy opt-out when introducing the checkbox.
     if(!installed.settings.ContainsKey(CombatOptions.FollowOption)&&installed.settings.TryGetValue(CombatOptions.SettingsKey,out string legacyMode)&&legacyMode=="off"&&mod.options.Any(d=>d.key==CombatOptions.FollowOption&&d.type=="bool"))installed.settings[CombatOptions.FollowOption]="false";
     installed.options=mod.options;installed.version=mod.version;installed.settings=ModManagement.ValidateSettings(installed,installed.settings);ModManagement.SaveMod(installed);return installed;
    }
    if(installed.version==mod.version)throw new IOException("This version is already in your mod library.");
   }
   mod.id = id; mod.enabled = true; mod.priority = 0;
   mod.settings = new Dictionary<string,string>();
   string destination = ModFolder(mod); Directory.CreateDirectory(destination);
   try {
    foreach (var source in sources.Keys) {
     string target = Safe(Path.Combine(destination, "files"), source);
     Directory.CreateDirectory(Path.GetDirectoryName(target)); File.Copy(Safe(payload, source), target);
    }
    Save(Path.Combine(destination, "installed.json"), mod);
   } catch { Directory.Delete(destination, true); throw; }
   return mod;
  } finally { Directory.Delete(pending, true); }
 }
}
}
