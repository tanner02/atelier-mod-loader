using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace AtelierModLoader {
public static class Sessions {
 public static string Marker(string game) { return Path.Combine(game, ".atelier-loader-session.json"); }
 public static bool GameRunning() {
  var processes = Process.GetProcessesByName("AtelierReslerianaRW");
  try { return processes.Length != 0; }
  finally { foreach (var process in processes) process.Dispose(); }
 }
 public static MutexLease Acquire(string game, int timeout = 0) {
  return new MutexLease("Local\\AtelierModLoader-" + Storage.Key(Path.GetFullPath(game)), timeout);
 }
 public static void ValidateGame(string game) {
  if (!File.Exists(Path.Combine(game, "AtelierReslerianaRW.exe"))) throw new IOException("Choose the folder containing AtelierReslerianaRW.exe.");
  Storage.Safe(game, "AtelierReslerianaRW_Data/StreamingAssets");
 }
 public static Journal Plan(string game, List<Mod> mods) {
  ValidateGame(game);
  if(mods.Select(m=>m.id).Distinct().Count()!=mods.Count)throw new IOException("Selected mod appears more than once.");
  if(mods.Any(m=>!m.enabled))throw new IOException("The saved startup selection includes a disabled mod. Reopen the loader to refresh the selection before launching.");
  ModManagement.RequireCompatibility(game,mods);
  ModManagement.RequireConflictsAccepted(mods);
  var plan = new Journal { gamePath = Path.GetFullPath(game), backupPath = ".atelier-loader-backups/" + Guid.NewGuid().ToString("N") };
  var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach (var mod in ModManagement.Ordered(mods)) foreach (var item in ModManagement.ActiveFiles(mod)) {
   if (!Storage.IsAsset(item.path)) throw new IOException("Unsupported asset path.");
   string target = Storage.Safe(game, item.path);
   string source = CharacterAssets.Source(mod,item);
   if (Storage.Hash(source) != item.sha256) throw new IOException("Mod library checksum mismatch: " + mod.name);
   string original = File.Exists(target) ? Storage.Hash(target) : null;
   if (!String.IsNullOrEmpty(item.original_sha256) && original != item.original_sha256)
    throw new IOException("Original game asset differs: " + item.path + ". Restore an earlier installation or use a clean game copy first.");
   if (File.Exists(target + ".atelier-loader-writing")) throw new IOException("Recover the previous temporary file first: " + item.path);
   // Validate every contributor, including shadowed files, but redirect each path once.
   // The highest-priority mod wins; approval binds the complete current overlap set.
   if(targets.Add(item.path))plan.files.Add(new Entry { path = item.path, source = source, originalHash = original, modHash = item.sha256 });
  }
  CharacterAssets.ValidatePlan(game,mods,plan);
  return plan;
 }
 public static void Apply(Journal plan, Action<string> log) {
  string game = plan.gamePath;
  if (File.Exists(Marker(game))) throw new IOException("Recover the previous session first.");
  // Write the complete journal durably before the first game-file mutation.
  Storage.Save(Marker(game), plan);
  foreach (var entry in plan.files) {
   string target = Storage.Safe(game, entry.path);
   string backup = Storage.Safe(game, plan.backupPath + "/" + entry.path);
   string current = File.Exists(target) ? Storage.Hash(target) : null;
   if (current != entry.originalHash) throw new IOException("Game asset changed during launch: " + entry.path);
   Directory.CreateDirectory(Path.GetDirectoryName(target));
   if (current != null) {
    Directory.CreateDirectory(Path.GetDirectoryName(backup)); File.Move(target, backup);
   }
   string temp = target + ".atelier-loader-writing";
   File.Copy(entry.source, temp);
   if (Storage.Hash(temp) != entry.modHash) throw new IOException("Mod copy failed verification.");
   File.Move(temp, target); log("Loaded " + entry.path);
  }
 }
 public static void Restore(string game, Action<string> log) {
  string marker = Marker(game);
  if (!File.Exists(marker)) return;
  var plan = Storage.Read<Journal>(marker);
  if (!Path.GetFullPath(plan.gamePath).Equals(Path.GetFullPath(game), StringComparison.OrdinalIgnoreCase)) throw new IOException("Recovery journal belongs to another folder.");
  if (!plan.backupPath.StartsWith(".atelier-loader-backups/", StringComparison.Ordinal)) throw new IOException("Invalid recovery backup path.");
  // Preflight every original and target before any restore mutation.
  foreach (var entry in plan.files) {
   if (!Storage.IsAsset(entry.path)) throw new IOException("Invalid recovery asset.");
   string target = Storage.Safe(game, entry.path);
   string backup = Storage.Safe(game, plan.backupPath + "/" + entry.path);
   if (File.Exists(backup)) {
    if (Storage.Hash(backup) != entry.originalHash) throw new IOException("Original backup is damaged: " + backup);
   } else if (entry.originalHash != null && (!File.Exists(target) || Storage.Hash(target) != entry.originalHash))
    throw new IOException("Original backup is missing: " + entry.path);
   if (File.Exists(target)) {
    string hash = Storage.Hash(target);
    if (hash != entry.originalHash && hash != entry.modHash) throw new IOException("File changed outside the loader. Recovery preserved it and its backup: " + entry.path);
   }
  }
  foreach (var entry in plan.files) {
   string target = Storage.Safe(game, entry.path);
   string backup = Storage.Safe(game, plan.backupPath + "/" + entry.path);
   if (File.Exists(backup)) {
    if (File.Exists(target)) File.Delete(target);
    File.Move(backup, target);
   } else if (entry.originalHash == null && File.Exists(target)) File.Delete(target);
   string temp = target + ".atelier-loader-writing";
   // This name is reserved during preflight. It may contain a partial copy after power loss.
   if (File.Exists(temp)) File.Delete(temp);
   log("Restored " + entry.path);
  }
  File.Delete(marker); log("Original game files restored.");
 }
 public static void ValidateRuntime(string game, List<Mod> mods) {
  ModManagement.RequireCompatibility(game,mods);
  if (!mods.Any(m => m.characterMenu)) return;
  if(mods.Any(m=>m.characterMenu&&CombatOptions.Enabled(m)&&!CharacterAssets.Available(m)))throw new IOException("Import the current Character Menu ZIP to install its character assets, or disable its combat option.");
  if (mods.Count(m => m.characterMenu) != 1) throw new IOException("Enable only one Character Menu version.");
  var build = Storage.Read<CharacterBuild>(Path.Combine(Storage.Runtime, "build.json"));
  if (Storage.Hash(Path.Combine(game, "GameAssembly.dll")) != build.native_sha256 ||
   Storage.Hash(Storage.Safe(game, build.metadata_path)) != build.metadata_sha256)
   throw new IOException("Character Menu requires the supported original PC build.");
 }
 public static int Run(string game, string[] ids, int startupPid = 0, string handshake = null,bool redirect=false) {
  bool released = false;
  string logPath = Path.Combine(Storage.Root, "session.log");
  object gate = new object();
  Action<string> log = message => { lock (gate) File.AppendAllText(logPath, DateTime.Now.ToString("HH:mm:ss ") + message + Environment.NewLine); };
  try {
   using (var mutex = Acquire(game, startupPid == 0 ? 0 : 15000)) {
    if (startupPid == 0) {
     if (GameRunning()) throw new IOException("Close the game before starting a managed session.");
    } else {
     using (var caller = Process.GetProcessById(startupPid))
      if (!Matches(caller, game) || caller.ProcessName != "AtelierReslerianaRW") throw new IOException("Startup caller is not this game.");
     var others = Process.GetProcessesByName("AtelierReslerianaRW");
     try { if (others.Any(p => p.Id != startupPid)) throw new IOException("Another copy of the game is running."); }
     finally { foreach (var other in others) other.Dispose(); }
    }
    Restore(game, log);
    var mods = Storage.Mods().Where(m => ids.Contains(m.id)).ToList();
    if (mods.Count != ids.Length) throw new IOException("Selected mod disappeared from the library.");
    Mod native = mods.FirstOrDefault(m => m.characterMenu);
    ValidateRuntime(game, mods);
    var plan = Plan(game, mods);
    Task runtime = null;
    using var cancellation = new CancellationTokenSource();
    try {
     if(redirect){Overlay.Write(game,startupPid,plan);log("Prepared "+plan.files.Count+" asset redirects. Original game assets remain in place.");}
     else Apply(plan, log);
     if (startupPid != 0) { Startup.Signal(handshake + "-ready"); released = true; log("Normal launch: enabled assets ready."); }
     else {
      log("Starting game. Load your save to enable Character Menu.");
      string executable = File.Exists(Path.Combine(game, "Launcher.exe")) ? "Launcher.exe" : "AtelierReslerianaRW.exe";
      var start = new ProcessStartInfo(Path.Combine(game, executable)) { WorkingDirectory = game, UseShellExecute = false };
      start.EnvironmentVariables["ATELIER_LOADER_MANAGED"] = "1";
      using (var launched = Process.Start(start)) { }
     }
     DateTime deadline = DateTime.UtcNow.AddSeconds(90);
     bool seenGame = false, attached = false;
     while (true) {
      var processes = Process.GetProcessesByName("AtelierReslerianaRW");
      bool running;int activePid=0;
      try {var active=processes.FirstOrDefault(p => (startupPid == 0 || p.Id == startupPid) && Matches(p, game));running=active!=null;if(running)activePid=active.Id;} finally { foreach (var p in processes) p.Dispose(); }
      if (running) seenGame = true;
      if (native != null && running && !attached) {
       int pid=activePid;
       runtime = Task.Run(() => CharacterActivation.Run(pid,game,log,cancellation.Token,native)); attached = true;
       _=runtime.ContinueWith(t=>log("Character Menu activation failed: "+t.Exception.GetBaseException().Message),TaskContinuationOptions.OnlyOnFaulted);
      }
      if (!running && seenGame) { Thread.Sleep(1500); if (startupPid != 0 || !GameRunning()) break; }
      if (!seenGame && DateTime.UtcNow > deadline) throw new IOException("Game did not start within 90 seconds.");
      Thread.Sleep(500);
     }
    } finally {
     try {
      if (runtime != null) {
       cancellation.Cancel();
       try { runtime.GetAwaiter().GetResult(); }
       catch (OperationCanceledException) { }
       catch (Exception error) { log("Character Menu: " + error.Message); }
      }
     } finally {
      // Wait even after errors so asset recovery cannot race the running game.
      while ((startupPid == 0 || released) && (startupPid == 0 ? GameRunning() : Alive(startupPid))) Thread.Sleep(1000);
      if(redirect)Overlay.Finish(game,startupPid,plan,log);else Restore(game, log);
     }
    }
    return 0;
   }
  } catch (Exception error) {
   try { log("ERROR: " + error.Message); } catch { }
   if (startupPid != 0 && !released) { try { Startup.Signal(handshake + "-failed"); } catch { } }
   return 1;
  }
 }
 public static bool Matches(Process process, string game) {
  try { return Path.GetDirectoryName(process.MainModule.FileName).Equals(game, StringComparison.OrdinalIgnoreCase); } catch { return false; }
 }
 public static bool Alive(int pid) { try { using (var process = Process.GetProcessById(pid)) return !process.HasExited; } catch (ArgumentException) { return false; } }
 public static string Quote(string value) { return "\"" + value.TrimEnd('\\').Replace("\"", "") + "\""; }
}
}
