using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
namespace AtelierModLoader {
public class CharacterBuild {
 public string native_sha256,metadata_path,metadata_sha256;
 public long field_manager_type_rva;
 public List<ModFile> runtime_files;
}
public class CharacterPatch { public long rva; public string before,after; }
public class CharacterLayout {
 public long new_rva;
 public uint[][] runtime_functions_relative;
 public int[] external_rel32_fixups;
 public CharacterPatch[] patches;
 public long[][] weapon_grip_rules;
}
public static class CharacterActivation {
 public static void Run(int pid,string game,Action<string> log,CancellationToken cancel,Mod mod=null) {
  var build=Storage.Read<CharacterBuild>(Path.Combine(Storage.Runtime,"build.json"));
  foreach(var file in build.runtime_files.Where(f=>f.path.EndsWith(".bin")||f.path.EndsWith(".json")))
   if(Storage.Hash(Storage.Safe(Storage.Runtime,file.path))!=file.sha256)throw new IOException("Runtime payload checksum mismatch.");
  var layout=Storage.Read<CharacterLayout>(Path.Combine(Storage.Runtime,"runtime/layout.json"));
  log("Waiting for free roam to enable Character Menu.");
  while(!cancel.IsCancellationRequested) {
   cancel.ThrowIfCancellationRequested();
   if(!Sessions.Alive(pid))return;
   long address=0;
   using(var process=Process.GetProcessById(pid)) {
    try {foreach(ProcessModule module in process.Modules)if(module.ModuleName.Equals("GameAssembly.dll",StringComparison.OrdinalIgnoreCase)){address=module.BaseAddress.ToInt64();break;}}
    catch(System.ComponentModel.Win32Exception){ }
   }
   if(address!=0&&ReslerianaRuntime.FieldReady(pid,address,build.field_manager_type_rva)) {
    cancel.ThrowIfCancellationRequested();
    var code=File.ReadAllBytes(Path.Combine(Storage.Runtime,"runtime/selector.bin"));
    code=CharacterOptions.Prepare(code,layout,mod);
    code=OutfitOptions.Prepare(code,layout,mod);
    code=CombatOptions.Prepare(code,layout,mod);
    code=CombatPortraitOptions.Prepare(code,layout,mod);
    code=CombatVoiceOptions.Prepare(code,layout,mod);
    ReslerianaRuntime.Activate(pid,address,layout.new_rva,code,layout.external_rel32_fixups,layout.runtime_functions_relative.SelectMany(r=>r).ToArray(),layout.patches.Select(p=>p.rva).ToArray(),layout.patches.Select(p=>Convert.FromHexString(p.before)).ToArray(),layout.patches.Select(p=>Convert.FromHexString(p.after)).ToArray(),CombatOptions.FollowsSelection(mod)?AutoCombatOptions.InitialState:null);
    if(Storage.Hash(Path.Combine(game,"GameAssembly.dll"))!=build.native_sha256)throw new IOException("Original game DLL changed on disk.");
    log("Character selector enabled. Press R3.");return;
   }
   if(cancel.WaitHandle.WaitOne(500))cancel.ThrowIfCancellationRequested();
  }
  cancel.ThrowIfCancellationRequested();
 }
}
}
