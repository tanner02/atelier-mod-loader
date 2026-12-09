using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Diagnostics;
using System.Threading;
namespace AtelierModLoader {
public static class SelfTest {
 public static void PrepareUiFixture() {
  Storage.Root=Path.Combine(Path.GetTempPath(),"AtelierLoaderUi-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(Storage.Root);
  var mod=new Mod{id=Guid.NewGuid().ToString("N"),name="Resleriana Character Menu",version="2.0",characterMenu=true};
  mod.files.Add(new ModFile{path="AtelierReslerianaRW_Data/StreamingAssets/fixture.txt",sha256=new string('a',64)});ModManagement.SaveMod(mod);
  var variant=new Mod{id=Guid.NewGuid().ToString("N"),name="Configurable asset example",version="1.0",enabled=false,options=new List<SettingDefinition>{new SettingDefinition{key="style",label="Style",type="choice",defaultValue="Original",choices=new[]{"Original","Alternate"}},new SettingDefinition{key="show",label="Show accessory",type="bool",defaultValue="true"}}};
  variant.files.Add(new ModFile{path="AtelierReslerianaRW_Data/StreamingAssets/fixture.txt",sha256=new string('b',64)});ModManagement.SaveMod(variant);
  ModManagement.SaveProfile("My adventure",Storage.Mods());
 }
 static void Check(bool result, string label) { if (!result) throw new Exception("FAIL: " + label); }
 static void Reject(Action action, string label) {
  bool failed = false; try { action(); } catch { failed = true; }
  Check(failed, label);
 }
 public static int Run(string[] arguments) {
  string root = Path.Combine(Path.GetTempPath(), "AtelierLoaderTests-" + Guid.NewGuid().ToString("N"));
  Storage.Root = root; Directory.CreateDirectory(root); Storage.UnpackRuntime();
  string game = Path.Combine(root, "Game with spaces"); Directory.CreateDirectory(game);
  File.WriteAllText(Path.Combine(game, "AtelierReslerianaRW.exe"), "fixture");
  string path = "AtelierReslerianaRW_Data/StreamingAssets/test.txt";
  string target = Storage.Safe(game, path); Directory.CreateDirectory(Path.GetDirectoryName(target)); File.WriteAllText(target, "original");
  string original = Storage.Hash(target);
  string payload = Path.Combine(root, "source.txt"); File.WriteAllText(payload, "modded"); string hash = Storage.Hash(payload);
  var mod = new Mod { name = "Fixture mod", version = "1", files = new List<ModFile> { new ModFile { path = path, sha256 = hash, original_sha256 = original } } };
  string zip = Path.Combine(root, "mod.zip");
  using (var z = ZipFile.Open(zip, ZipArchiveMode.Create)) {
   using (var w = new StreamWriter(z.CreateEntry("wrapper/atelier-mod.json").Open())) w.Write(Storage.Json.Serialize(mod));
   using (var w = new StreamWriter(z.CreateEntry("wrapper/files/" + path).Open())) w.Write("modded");
  }
  try {
   CharacterOptionsTests.Run();
   OutfitOptionsTests.Run();
   CombatOptionsTests.Run();
   ModCombatToggleTests.Run();
   CombatRosterTests.Run();
   CombatVoiceOptionsTests.Run();
   AutoCombatOptionsTests.Run();
   CombatDynamicUIOptionsTests.Run();
   RuntimeExtractionTests.Run();
   TrustedCombatAssetsTests.Run();
   ModManagementTests.Run(root);
#if ATELIER_UPDATER
   Updates.SelfTest(root);
#else
   var loaderAssembly=typeof(SelfTest).Assembly;
   Check(loaderAssembly.GetType("AtelierModLoader.Updates")==null&&loaderAssembly.GetType("AtelierModLoader.UpdatePackage")==null,"updater types are not in the Nexus assembly");
   Check(!loaderAssembly.GetReferencedAssemblies().Any(a=>a.Name.StartsWith("System.Net",StringComparison.Ordinal)), "Nexus assembly has no direct System.Net reference");
#endif
   Mod imported = Storage.Import(zip); Check(File.ReadAllText(target) == "original", "import leaves game untouched");
   Reject(() => Storage.Import(zip), "duplicate package rejected");
   File.Move(zip,zip+".offline"); // Subsequent launches must use the extracted library, never the source ZIP.
   var mods = new List<Mod> { imported };
   var plan = Sessions.Plan(game, mods); Sessions.Apply(plan, s => { });
   Check(Storage.Hash(target) == hash, "normal apply");
   Check(Storage.Hash(Storage.Safe(game, plan.backupPath + "/" + path)) == original, "original retained exactly");
   Sessions.Restore(game, s => { }); Sessions.Restore(game, s => { });
   Check(Storage.Hash(target) == original && !File.Exists(Sessions.Marker(game)), "repeatable restore");
   // Simulate process loss after journal creation, original rename, partial copy, and restored target.
   for (int step = 0; step < 4; step++) {
    plan = Sessions.Plan(game, mods); Storage.Save(Sessions.Marker(game), plan);
    string backup = Storage.Safe(game, plan.backupPath + "/" + path);
    if (step > 0) { Directory.CreateDirectory(Path.GetDirectoryName(backup)); File.Move(target, backup); }
    if (step == 2) File.WriteAllText(target + ".atelier-loader-writing", "partial");
    if (step == 3) File.Move(backup, target);
    Sessions.Restore(game, s => { });
    Check(Storage.Hash(target) == original && !File.Exists(target + ".atelier-loader-writing"), "interrupted stage " + step);
   }
   Reject(() => Sessions.Plan(game, new List<Mod> { imported, imported }), "conflicting mods rejected");
   plan = Sessions.Plan(game, mods); Sessions.Apply(plan, s => { }); File.WriteAllText(target, "external edit");
   Reject(() => Sessions.Restore(game, s => { }), "external changes preserved");
   Check(File.ReadAllText(target) == "external edit" && File.Exists(Sessions.Marker(game)), "recovery journal retained");
   File.WriteAllText(target, "modded"); Sessions.Restore(game, s => { });
   // Added files have no original and disappear at restore.
   imported.files[0].original_sha256 = null; File.Delete(target);
   plan = Sessions.Plan(game, mods); Sessions.Apply(plan, s => { }); Sessions.Restore(game, s => { }); Check(!File.Exists(target), "new file removed on restore");
   File.WriteAllText(target, "original"); imported.files[0].original_sha256 = original;
   // Failed mid-install still restores every original through the durable plan.
   plan = Sessions.Plan(game, mods); plan.files.Add(new Entry { path = "AtelierReslerianaRW_Data/StreamingAssets/missing.txt", source = Path.Combine(root, "missing"), originalHash = null, modHash = hash });
   Reject(() => Sessions.Apply(plan, s => { }), "partial install failure"); Sessions.Restore(game, s => { }); Check(Storage.Hash(target) == original, "failed apply rolled back");
   Reject(() => Storage.Safe(root, "../escape"), "path traversal"); Reject(() => Storage.Safe(root, "C:/escape"), "absolute path"); Reject(() => Storage.Safe(root, "a:stream"), "ADS path");
   string bad = Path.Combine(root, "bad.zip");
   using (var z = ZipFile.Open(bad, ZipArchiveMode.Create)) using (var w = new StreamWriter(z.CreateEntry("../escape.txt").Open())) w.Write("bad");
   Reject(() => Storage.Import(bad), "ZIP traversal rejected");
   string loose = Path.Combine(root, "loose.zip");
   using (var z = ZipFile.Open(loose, ZipArchiveMode.Create)) using (var w = new StreamWriter(z.CreateEntry("folder/" + path).Open())) w.Write("loose");
   Mod looseMod = Storage.Import(loose); Check(looseMod.files.Count == 1 && !looseMod.characterMenu, "raw asset ZIP import");
   Reject(() => Storage.Safe(root, "a/NUL.txt"), "Windows device alias");
   Reject(() => Storage.Safe(root, "a/file. "), "Windows trailing alias");
   if (arguments.Length > 1) {
    Mod character = Storage.Import(arguments[1]);
    Check(character.characterMenu && character.files.Count == 31, "existing PC character package import");
    if(character.options.Any(d=>d.key==CombatOptions.FollowOption)){
     Check(CombatOptions.FollowsSelection(character),"package combat checkbox defaults enabled on import");
     string id=character.id;character.options.Clear();character.version="1.0";character.settings[CombatOptions.SettingsKey]="off";ModManagement.SaveMod(character);
     var upgraded=Storage.Import(arguments[1]);Check(upgraded.id==id&&!CombatOptions.Enabled(upgraded),"package settings upgrade retains ID and explicit legacy opt-out");
     Check(Storage.Mods().Count(m=>m.id==id)==1,"package settings upgrade avoids duplicate mod");
    }
   }
   if (arguments.Length > 2) {
    File.Copy(arguments[2], Path.Combine(game, "AtelierReslerianaRW.exe"), true);
    int result = Sessions.Run(game, new[] { imported.id });
    Check(result == 0 && File.ReadAllText(Path.Combine(game, "fixture-observed.txt")) == "modded", "normal session launch sees enabled asset");
    Check(Storage.Hash(target) == original && !File.Exists(Sessions.Marker(game)), "normal session automatically restores on process exit");
   }
   if (arguments.Length > 3) {
    foreach(var installed in Storage.Mods()) { installed.enabled = installed.id == imported.id; Storage.Save(Path.Combine(Storage.ModFolder(installed), "installed.json"), installed); }
    File.Copy(arguments[3], Path.Combine(game, "AtelierReslerianaRW.exe"), true);
    string exeHash = Storage.Hash(Path.Combine(game, "AtelierReslerianaRW.exe"));
    string proxy = Path.Combine(game, "version.dll");
    File.WriteAllText(proxy, "another loader");
    Reject(() => Startup.Install(game), "existing proxy preserved"); Check(File.ReadAllText(proxy)=="another loader", "foreign DLL untouched"); File.Delete(proxy);
    string overlayOnly="AtelierReslerianaRW_Data/StreamingAssets/only-in-mod.txt";
    string overlaySource=Storage.Safe(Path.Combine(Storage.ModFolder(imported),"files"),overlayOnly);File.WriteAllText(overlaySource,"overlay-only");
    imported.files.Add(new ModFile{path=overlayOnly,sha256=Storage.Hash(overlaySource)});Storage.Save(Path.Combine(Storage.ModFolder(imported),"installed.json"),imported);
    Startup.Install(game); Check(Startup.Installed(game), "startup installation receipt");
    Check(Storage.Hash(Path.Combine(game, "AtelierReslerianaRW.exe")) == exeHash, "game executable unchanged");
    for(int launch=0; launch<2; launch++) {
     File.Delete(Path.Combine(game,"fixture-observed.txt"));
     var startGame=new ProcessStartInfo(Path.Combine(game,"AtelierReslerianaRW.exe")){WorkingDirectory=game,UseShellExecute=false};if(launch==0)startGame.Environment["ATELIER_REDIRECT_EXPECT_EXTRA"]="1";
     using(var process=Process.Start(startGame)) {
      DateTime observed=DateTime.UtcNow.AddSeconds(15);while(!File.Exists(Path.Combine(game,"fixture-observed.txt"))&&!process.HasExited&&DateTime.UtcNow<observed)Thread.Sleep(50);
      Check(!process.HasExited&&Storage.Hash(target)==original,"original asset unchanged while redirected game is actively reading");
      Check(!File.Exists(Storage.Safe(game,overlayOnly)),"mod-only file stays absent from original game directory while game can read it");
      Check(!File.Exists(Sessions.Marker(game)),"redirected session never creates a swap journal");
      Check(process.WaitForExit(30000), "native normal launch finishes");
      Check(process.ExitCode==0, "native entry redirect and VERSION forwarding");
     }
     DateTime until=DateTime.UtcNow.AddSeconds(15);
     while(File.Exists(Sessions.Marker(game)) && DateTime.UtcNow<until) Thread.Sleep(100);
     using(var complete=Sessions.Acquire(game,15000)){}
     Check(File.ReadAllText(Path.Combine(game,"fixture-observed.txt")) == (launch==0 ? "modded" : "original"), "normal launch enabled selection " + launch);
     Check(Storage.Hash(target)==original && !File.Exists(Sessions.Marker(game)), "normal launch restores originals " + launch);
     imported.enabled=false; Storage.Save(Path.Combine(Storage.ModFolder(imported),"installed.json"),imported); Startup.Sync(game);
    }
    imported.enabled=true; Storage.Save(Path.Combine(Storage.ModFolder(imported),"installed.json"),imported); Startup.Sync(game);
    for(int launch=0;launch<2;launch++) {
     using(var process=Process.Start(new ProcessStartInfo(Path.Combine(game,"AtelierReslerianaRW.exe")) {WorkingDirectory=game,UseShellExecute=false})) {
      Check(process.WaitForExit(30000) && process.ExitCode==0, "quick consecutive normal launch " + launch);
     }
    }
    DateTime recovered=DateTime.UtcNow.AddSeconds(15);
    while(File.Exists(Sessions.Marker(game)) && DateTime.UtcNow<recovered) Thread.Sleep(100);
    using(var complete=Sessions.Acquire(game,15000)){}
    Check(Storage.Hash(target)==original && !File.Exists(Sessions.Marker(game)), "quick restart serialized recovery");
    Check(Sessions.Run(game,new[]{imported.id})==0, "GUI session bypasses installed proxy");
    File.WriteAllText(proxy,"external change"); Reject(()=>Startup.Uninstall(game),"changed proxy preserved on uninstall");
    Check(File.ReadAllText(proxy)=="external change", "changed DLL retained");
    File.Delete(proxy); Startup.Uninstall(game);
    Check(!Startup.Installed(game) && !File.Exists(proxy) && Storage.Hash(target)==original, "startup uninstall leaves original game");
   }
   using (var lease = Sessions.Acquire(game)) { }
   using (var lease = Sessions.Acquire(game)) { }
#if ATELIER_UPDATER
   if(arguments.Length>4){
    Startup.Install(game);
    File.Copy(arguments[4],Path.Combine(Startup.Folder(game),"AtelierModLoader.exe"),true);
    string updateFolder=Path.Combine(root,"Update lifecycle");Directory.CreateDirectory(updateFolder);
    string updateTarget=Path.Combine(updateFolder,"AtelierModLoader.exe");File.Copy(arguments[4],updateTarget);
    string updateHash=Storage.Hash(AppPaths.Executable);
    var launch=new ProcessStartInfo(updateTarget){UseShellExecute=false,CreateNoWindow=true};launch.ArgumentList.Add(AppPaths.Executable);launch.ArgumentList.Add(updateHash);launch.ArgumentList.Add(game);launch.Environment["ATELIER_LOADER_TEST_ROOT"]=root;
    using(var parent=Process.Start(launch)){Check(parent.WaitForExit(60000)&&parent.ExitCode==0,"update parent handshake");}
    DateTime deadline=DateTime.UtcNow.AddSeconds(60);
    while(DateTime.UtcNow<deadline&&(!File.Exists(updateTarget)||Storage.Hash(updateTarget)!=updateHash||File.Exists(updateTarget+".update-backup")))Thread.Sleep(200);
    Check(Storage.Hash(updateTarget)==updateHash&&!File.Exists(updateTarget+".update-backup"),"hidden updater replaces EXE, launches new app, confirms health, and clears backup");
    Check(Storage.Hash(Path.Combine(Startup.Folder(game),"AtelierModLoader.exe"))==updateHash,"hidden updater refreshes installed game-folder worker without a GUI");
    Startup.Uninstall(game);
   }
#endif
   string runtimePath=System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription+"; "+String.Join("; ",Process.GetCurrentProcess().Modules.Cast<ProcessModule>().Where(m=>m.ModuleName.Contains("coreclr",StringComparison.OrdinalIgnoreCase)||m.ModuleName.Contains("hostpolicy",StringComparison.OrdinalIgnoreCase)).Select(m=>m.FileName));
   string checkedPaths="import, duplicate, apply/restore, interrupted stages, conflicts, explicit priority approval, identical overlaps, profiles, settings, asset variants, build compatibility, per-character equipment and owned outfit configuration, external edit preservation, partial rollback, unsafe ZIP paths, mutex reacquisition";
   if(arguments.Length>1)checkedPaths+=", compatible Character Menu import";
   if(arguments.Length>2)checkedPaths+=", game process lifecycle";
   if(arguments.Length>3)checkedPaths+=", native normal-launch bootstrap, VERSION forwarding, selection sync, GUI bypass, proxy conflicts/uninstall";
#if ATELIER_UPDATER
   checkedPaths+=", update checksum rejection, replacement/backup/rollback, downgrade/host checks";
   if(arguments.Length>4)checkedPaths+=", hidden updater process lifecycle";
#else
   checkedPaths+=", Nexus updater code and network references absent";
#endif
   File.WriteAllText(Path.Combine(root, "PASS.txt"),"PASS "+checkedPaths+".\r\nLoaded runtime: "+runtimePath);
   File.WriteAllText(Path.Combine(Path.GetDirectoryName(AppPaths.Executable), "self-test-result.txt"), File.ReadAllText(Path.Combine(root, "PASS.txt")) + "\r\nFixture: " + root);
   return 0;
  } catch (Exception e) {
   File.WriteAllText(Path.Combine(Path.GetDirectoryName(AppPaths.Executable), "self-test-result.txt"), e.ToString() + "\r\nFixture: " + root); return 1;
  }
 }
}
}
