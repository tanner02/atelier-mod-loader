using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace AtelierModLoader {
public sealed class OutfitChoice {
 public string key, label;
 public int character, costume;
 public long model;
 public override string ToString()=>label;
}
public static partial class OutfitOptions {
 public const string SettingsKey="outfit-options";
 static readonly OutfitChoice Default=new OutfitChoice{key="default",label="Original outfit"};
 static readonly OutfitChoice Equipped=new OutfitChoice{key="equipped",label="Use outfit equipped in game"};
 public static bool Supports(int index)=>index==0||index==5;
 public static OutfitChoice[] Choices(int index)=>Supports(index)?new[]{Default,Equipped}.Concat(Costumes.Where(c=>c.character==index)).ToArray():new[]{Default};
 static string[] Read(string value) {
  if(String.IsNullOrEmpty(value))return Enumerable.Repeat("default",CharacterOptions.Roster.Length).ToArray();
  if(value.Length>4096)throw new IOException("Outfit settings are too large.");
  var choices=Storage.Json.Deserialize<string[]>(value);
  if(choices==null||choices.Length!=CharacterOptions.Roster.Length)throw new IOException("Outfit settings do not match the supported roster.");
  for(int i=0;i<choices.Length;i++)if(!Choices(i).Any(c=>c.key==choices[i]))throw new IOException("Unsupported outfit for "+CharacterOptions.Roster[i].name+".");
  return choices;
 }
 static string[] Read(Mod mod)=>Read(mod?.settings!=null&&mod.settings.TryGetValue(SettingsKey,out string value)?value:null);
 public static void Validate(string value)=>Read(value);
 public static string Get(Mod mod,int index){if(index<0||index>=CharacterOptions.Roster.Length)throw new ArgumentOutOfRangeException(nameof(index));return Read(mod)[index];}
 public static void Set(Mod mod,int index,string choice){
  if(mod==null||!mod.characterMenu)throw new IOException("This mod has no Character Menu outfits.");
  if(index<0||index>=CharacterOptions.Roster.Length)throw new ArgumentOutOfRangeException(nameof(index));
  var choices=Read(mod);choices[index]=choice;string serialized=Storage.Json.Serialize(choices);Validate(serialized);mod.settings??=new Dictionary<string,string>();
  if(choices.All(c=>c=="default"))mod.settings.Remove(SettingsKey);else mod.settings[SettingsKey]=serialized;
 }
 static void Write(byte[] data,int at,byte[] value)=>Buffer.BlockCopy(value,0,data,at,value.Length);
 public static byte[] Prepare(byte[] original,CharacterLayout layout,Mod mod){
  var choices=Read(mod);if(choices.All(c=>c=="default"))return original;
  if(layout.new_rva!=0x6710000||original.Length<8192||original.Length>0x4000||Convert.ToHexString(SHA256.HashData(original.AsSpan(0,8192))).ToLowerInvariant()!="aed3d9497f990da80fb510b1dc53d53303064ae15ea1bec13858cf152138ab95")throw new IOException("Outfit settings require the supported Character Menu runtime. Reinstall the current loader.");
  var payload=new byte[0x6000];Write(payload,0,original);byte[] helper=Convert.FromHexString(OutfitOptionCode.code);Write(payload,0x4000,helper);
  for(int i=0;i<choices.Length;i++){
   int at=0x5000+i*24;string choice=choices[i];var specific=Costumes.FirstOrDefault(c=>c.key==choice&&c.character==i);
   Write(payload,at,BitConverter.GetBytes(choice=="equipped"?1:specific!=null?2:0));
   if(specific!=null){Write(payload,at+4,BitConverter.GetBytes(specific.costume));Write(payload,at+8,BitConverter.GetBytes(specific.model));}
  }
  int allowed=0x5300;foreach(int index in new[]{0,5})foreach(var costume in Costumes.Where(c=>c.character==index)){Write(payload,allowed,BitConverter.GetBytes(costume.model));allowed+=8;}
  // Same six-push / 136-byte frame as the selector's standard helpers.
  Write(payload,0x1ff0,Convert.FromHexString("01110800110111000af008e006d004c002300150"));
  layout.external_rel32_fixups=layout.external_rel32_fixups.Concat(OutfitOptionCode.fixups.Select(i=>i+0x4000)).ToArray();
  layout.runtime_functions_relative=layout.runtime_functions_relative.Concat(new[]{new uint[]{0x4000,(uint)(0x4000+helper.Length),0x1ff0}}).OrderBy(r=>r[0]).ToArray();
  var patch=layout.patches.Single(p=>p.rva==0x29fa270);var instruction=new byte[11];Array.Fill(instruction,(byte)0x90);instruction[0]=0xe9;Write(instruction,1,BitConverter.GetBytes(checked((int)(layout.new_rva+0x4000-patch.rva-5))));patch.after=Convert.ToHexString(instruction).ToLowerInvariant();
  return payload;
 }
}
}
