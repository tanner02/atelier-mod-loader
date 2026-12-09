using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace AtelierModLoader {
public static class CombatOptions {
 public const string SettingsKey="combat-prototype";
 public const string FollowSelection="follow-r3";
 public const string FollowOption="combat-follow-r3";
 public const long SyntheticModel=8814754287038059081L;
 public static void Validate(string value) {
  if(!String.IsNullOrEmpty(value)&&value!="off"&&value!="default"&&value!=FollowSelection&&CombatCatalog.Find(value)==null)throw new IOException("Unsupported combat prototype setting.");
 }
 static SettingDefinition FollowDefinition(Mod mod)=>mod?.characterMenu==true?mod.options?.FirstOrDefault(d=>d.key==FollowOption&&d.type=="bool"):null;
 public static bool FollowsSelection(Mod mod) {
  var definition=FollowDefinition(mod);
  if(definition!=null){string value=mod.settings!=null&&mod.settings.TryGetValue(FollowOption,out string saved)?saved:definition.defaultValue;return ModManagement.ValidateValue(definition,value)=="true";}
  return mod?.characterMenu==true&&mod.settings!=null&&mod.settings.TryGetValue(SettingsKey,out string legacy)&&legacy==FollowSelection;
 }
 public static bool Enabled(Mod mod) {
  if(FollowDefinition(mod)!=null)return FollowsSelection(mod);
  return FollowsSelection(mod)||SelectedChoice(mod)!=null;
 }
 public static CombatChoice SelectedChoice(Mod mod) {
  if(FollowDefinition(mod)!=null)return null;
  if(mod?.settings==null||!mod.settings.TryGetValue(SettingsKey,out string value))return null;
  Validate(value);return mod.characterMenu?CombatCatalog.Find(value):null;
 }
 public static void SetChoice(Mod mod,string key) {
  if(mod==null||!mod.characterMenu)throw new IOException("The combat prototype requires Character Menu.");
  Validate(key);mod.settings??=new Dictionary<string,string>();
  if(key==FollowSelection||CombatCatalog.Find(key)!=null)mod.settings[SettingsKey]=key;else mod.settings.Remove(SettingsKey);
 }
 public static void Set(Mod mod,bool enabled) {
  SetChoice(mod,enabled?"marie-rias":"off");
 }
 static void Write(byte[] data,int at,byte[] value)=>Buffer.BlockCopy(value,0,data,at,value.Length);
 public static byte[] Prepare(byte[] original,CharacterLayout layout,Mod mod) {
  if(FollowsSelection(mod))return AutoCombatOptions.Prepare(original,layout,mod);
  if(!Enabled(mod))return original;
  if(layout.new_rva!=0x6710000||original.Length<8192||original.Length>0x6000)throw new IOException("Combat prototype requires the supported Character Menu runtime. Reinstall the current loader.");
  var native=CombatVariantCode.ForChoice(SelectedChoice(mod));
  byte[] baseline=original.AsSpan(0,8192).ToArray();
  // OutfitOptions uses this formerly-zero padding for its exact unwind record.
  // Normalize only that known record; all selector instructions remain verified.
  byte[] outfitUnwind=Convert.FromHexString("01110800110111000af008e006d004c002300150");
  if(original.Length>=0x2004&&original.AsSpan(0x1ff0,20).SequenceEqual(outfitUnwind))Array.Clear(baseline,0x1ff0,16);
  if(Convert.ToHexString(SHA256.HashData(baseline)).ToLowerInvariant()!="aed3d9497f990da80fb510b1dc53d53303064ae15ea1bec13858cf152138ab95")throw new IOException("Combat prototype selector checksum mismatch.");
  if(layout.patches.Any(p=>p.rva==0x2529b1f||p.rva==0x27db87a||p.rva==0x27dd4ce||p.rva==0x1b63ee2))throw new IOException("Combat prototype hooks were already prepared.");
  var payload=new byte[0xa000];Write(payload,0,original);byte[] load=Convert.FromHexString(native.Load),weapon=Convert.FromHexString(native.Weapon),prewarm=Convert.FromHexString(native.Prewarm);
  Write(payload,0x7000,load);Write(payload,0x7400,weapon);Write(payload,0x8000,prewarm);Write(payload,0x7e00,Convert.FromHexString("01000000"));
  Write(payload,0x7e10,Convert.FromHexString("01110800110111000af008e006d004c002300150"));Write(payload,0x8f00,Convert.FromHexString("01110800110119000af008e006d004c002300150"));
  layout.external_rel32_fixups=layout.external_rel32_fixups.Concat(native.Fixups).ToArray();
  layout.runtime_functions_relative=layout.runtime_functions_relative.Concat(new[]{new uint[]{0x7000,(uint)(0x7000+load.Length),0x7e10},new uint[]{0x7400,(uint)(0x7400+weapon.Length),0x7e00},new uint[]{0x8000,(uint)(0x8000+prewarm.Length),0x8f00}}).OrderBy(r=>r[0]).ToArray();
  var patches=layout.patches.ToList();
  Add(0x2529b1f,0x7000,"e8cc2b2b00");Add(0x27db87a,0x7400,"e8317c0000");Add(0x27dd4ce,0x7400,"e8dd5f0000");Add(0x1b63ee2,0x8000,"e899ae6602");layout.patches=patches.ToArray();return payload;
  void Add(long site,int offset,string before){var after=new byte[5];after[0]=0xe8;Write(after,1,BitConverter.GetBytes(checked((int)(layout.new_rva+offset-site-5))));patches.Add(new CharacterPatch{rva=site,before=before,after=Convert.ToHexString(after).ToLowerInvariant()});}
 }
}
}
