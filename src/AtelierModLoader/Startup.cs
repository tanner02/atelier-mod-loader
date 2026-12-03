using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
namespace AtelierModLoader {
public class StartupConfig { public string libraryRoot, proxyHash, minhookHash; public bool redirect=true; public string[] mods; }
public static class Startup {
 public static string Folder(string game) { return Storage.Safe(game, ".atelier-loader"); }
 public static string Settings(string game) { return Path.Combine(Folder(game), "startup.json"); }
 public static bool Installed(string game) { return !String.IsNullOrEmpty(game) && File.Exists(Settings(game)); }
 static byte[] Proxy() {
  using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("bootstrap/version.dll"))
  using (var output = new MemoryStream()) { stream.CopyTo(output); return output.ToArray(); }
 }
 static byte[] HookLibrary(){using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("bootstrap/minhook.dll"))using(var output=new MemoryStream()){stream.CopyTo(output);return output.ToArray();}}
 public static void Install(string game) {
  Sessions.ValidateGame(game);
  if (Sessions.GameRunning()) throw new IOException("Close the game before changing automatic startup.");
  using (var lease = Sessions.Acquire(game)) {
   Sessions.Restore(game, s => { });
   var mods = Storage.Mods().Where(m => m.enabled).ToList();
   Sessions.ValidateRuntime(game, mods); Sessions.Plan(game, mods);
   string dll = Storage.Safe(game, "version.dll");
   if (File.Exists(dll)) {
    if (!Installed(game) || Storage.Hash(dll) != Storage.Read<StartupConfig>(Settings(game)).proxyHash)
     throw new IOException("A different version.dll is already installed. It was left untouched. Remove its loader first, or use session launch.");
   } else if (Directory.Exists(Folder(game)) && !Installed(game))
    throw new IOException("The .atelier-loader folder already exists without an installation receipt. Review it before installing.");
   Directory.CreateDirectory(Folder(game));
   string hook=Path.Combine(Folder(game),"minhook.x64.dll");
   if(File.Exists(hook)&&(!Installed(game)||Storage.Read<StartupConfig>(Settings(game)).minhookHash!=Storage.Hash(hook)))throw new IOException("The private hook library changed outside the loader and was preserved.");
   string worker = Path.Combine(Folder(game), "AtelierModLoader.exe");
   string source = AppPaths.Executable;
   if (!Path.GetFullPath(source).Equals(Path.GetFullPath(worker), StringComparison.OrdinalIgnoreCase)) {
    File.Copy(source, worker + ".writing", true);
    if (File.Exists(worker)) File.Replace(worker + ".writing", worker, null); else File.Move(worker + ".writing", worker);
   }
   File.WriteAllBytes(dll + ".atelier-loader-writing", Proxy());
   File.WriteAllBytes(hook+".writing",HookLibrary());
   if(File.Exists(hook))File.Replace(hook+".writing",hook,null);else File.Move(hook+".writing",hook);
   var config = new StartupConfig { libraryRoot = Storage.Root, mods = mods.Select(m => m.id).ToArray(), proxyHash = Storage.Hash(dll + ".atelier-loader-writing"),minhookHash=Storage.Hash(hook),redirect=true };
   // Receipt and independent worker are ready before the proxy becomes visible.
   Storage.Save(Settings(game), config);
   if (File.Exists(dll)) File.Replace(dll + ".atelier-loader-writing", dll, null); else File.Move(dll + ".atelier-loader-writing", dll);
  }
 }
 public static void Sync(string game) {
  if (!Installed(game)) return;
  var config = Storage.Read<StartupConfig>(Settings(game));
  if (!Path.GetFullPath(config.libraryRoot).Equals(Path.GetFullPath(Storage.Root), StringComparison.OrdinalIgnoreCase))
   throw new IOException("Automatic startup belongs to another mod library.");
  config.mods = Storage.Mods().Where(m => m.enabled).Select(m => m.id).ToArray();
  Storage.Save(Settings(game), config);
 }
 public static void Uninstall(string game) {
  if (Sessions.GameRunning()) throw new IOException("Close the game before removing automatic startup.");
  using (var lease = Sessions.Acquire(game)) {
   Sessions.Restore(game, s => { });
   if (!Installed(game)) return;
   var config = Storage.Read<StartupConfig>(Settings(game));
   string dll = Storage.Safe(game, "version.dll");
   if (File.Exists(dll) && Storage.Hash(dll) != config.proxyHash) throw new IOException("version.dll changed outside the loader. It was preserved.");
   string hook=Path.Combine(Folder(game),"minhook.x64.dll");
   if(File.Exists(hook)&&Storage.Hash(hook)!=config.minhookHash)throw new IOException("The private hook library changed outside the loader and was preserved.");
   if(File.Exists(hook))File.Delete(hook);
   if (File.Exists(dll)) File.Delete(dll);
   File.Delete(Settings(game));
   string worker = Path.Combine(Folder(game), "AtelierModLoader.exe");
   if (!Path.GetFullPath(worker).Equals(Path.GetFullPath(AppPaths.Executable), StringComparison.OrdinalIgnoreCase) && File.Exists(worker)) File.Delete(worker);
   foreach(string generated in Directory.EnumerateFiles(Folder(game),"redirect-*"))if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(generated),@"^redirect-\d+\.(bin|log)(\.writing)?$"))File.Delete(generated);
   if (!Directory.EnumerateFileSystemEntries(Folder(game)).Any()) Directory.Delete(Folder(game));
  }
 }
 [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenEvent(uint access, bool inherit, string name);
 [DllImport("kernel32.dll")] static extern bool SetEvent(IntPtr handle);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 public static void Signal(string name) {
  IntPtr handle = OpenEvent(2, false, name);
  if (handle == IntPtr.Zero) throw new IOException("Startup handshake disappeared.");
  try { if (!SetEvent(handle)) throw new IOException("Could not signal game startup."); } finally { CloseHandle(handle); }
 }
 public static int Run(int pid, string handshake) {
  string game = Path.GetDirectoryName(Path.GetDirectoryName(AppPaths.Executable));
  try {
   var config = Storage.Read<StartupConfig>(Settings(game));
   Storage.Root = config.libraryRoot; Directory.CreateDirectory(Storage.Root); Storage.UnpackRuntime();
   if(config.redirect&&Storage.Hash(Path.Combine(Folder(game),"minhook.x64.dll"))!=config.minhookHash)throw new IOException("Private redirection library checksum mismatch. Reinstall the loader with the game closed.");
   return Sessions.Run(game, config.mods, pid, handshake,config.redirect);
  } catch (Exception error) {
   try { File.AppendAllText(Path.Combine(Storage.Root, "session.log"), "Startup failed: " + error.Message + Environment.NewLine); } catch { }
   try { Signal(handshake + "-failed"); } catch { }
   return 1;
  }
 }
}
}
