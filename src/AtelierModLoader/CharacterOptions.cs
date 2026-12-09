using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;

namespace AtelierModLoader {
public sealed class CharacterPreference {
 public string equipment="default";
 public float x,y,z,pitch,yaw,roll;
}
public sealed class CharacterChoice { public int index; public string name; public long id; }
public static partial class CharacterOptions {
 public const string SettingsKey="character-options";
 const int Table=0x3000,Stride=128;
 public static void Validate(string value){Read(value);}
 static CharacterPreference[] Read(string value) {
  if(String.IsNullOrEmpty(value))return Enumerable.Range(0,Roster.Length).Select(_=>new CharacterPreference()).ToArray();
  if(value.Length>16384)throw new IOException("Character settings are too large.");
  var values=Storage.Json.Deserialize<CharacterPreference[]>(value);
  if(values==null||values.Length!=Roster.Length)throw new IOException("Character settings do not match the supported roster.");
  foreach(var item in values)ValidatePreference(item);
  return values;
 }
 static void ValidatePreference(CharacterPreference item) {
   if(item==null||!new[]{"default","rod","none"}.Contains(item.equipment))throw new IOException("Choose character equipment, standard rod, or no weapon.");
   foreach(float number in new[]{item.x,item.y,item.z})if(!Single.IsFinite(number)||Math.Abs(number)>1)throw new IOException("Grip position must be between -1 and 1.");
   foreach(float number in new[]{item.pitch,item.yaw,item.roll})if(!Single.IsFinite(number)||Math.Abs(number)>180)throw new IOException("Grip rotation must be between -180 and 180 degrees.");
 }
 static CharacterPreference[] Read(Mod mod){return Read(mod.settings!=null&&mod.settings.TryGetValue(SettingsKey,out string value)?value:null);}
 public static CharacterPreference Get(Mod mod,int index){if(index<0||index>=Roster.Length)throw new ArgumentOutOfRangeException(nameof(index));return Read(mod)[index];}
 public static void Set(Mod mod,int index,CharacterPreference value) {
  if(!mod.characterMenu)throw new IOException("This mod has no Character Menu settings.");
  ValidatePreference(value);var values=Read(mod);if(index<0||index>=values.Length)throw new ArgumentOutOfRangeException(nameof(index));values[index]=value;
  string serialized=Storage.Json.Serialize(values);Validate(serialized);mod.settings??=new Dictionary<string,string>();
  if(values.All(IsDefault))mod.settings.Remove(SettingsKey);else mod.settings[SettingsKey]=serialized;
 }
 static bool IsDefault(CharacterPreference p){return p.equipment=="default"&&p.x==0&&p.y==0&&p.z==0&&p.pitch==0&&p.yaw==0&&p.roll==0;}
 static void Write(byte[] data,int at,byte[] value){Buffer.BlockCopy(value,0,data,at,value.Length);}
 static void U32(byte[] data,int at,int value){Write(data,at,BitConverter.GetBytes(value));}
 static void Pose(byte[] data,int at,float[] basis,CharacterPreference preference) {
  var rotation=new Quaternion(basis[3],basis[4],basis[5],basis[6]);
  var adjustment=Quaternion.CreateFromYawPitchRoll(preference.yaw*MathF.PI/180,preference.pitch*MathF.PI/180,preference.roll*MathF.PI/180);
  rotation=Quaternion.Normalize(rotation*adjustment);
  float[] result={basis[0]+preference.x,basis[1]+preference.y,basis[2]+preference.z,rotation.X,rotation.Y,rotation.Z,rotation.W};
  for(int n=0;n<result.Length;n++)Write(data,at+n*4,BitConverter.GetBytes(result[n]));
 }
 public static byte[] Prepare(byte[] original,CharacterLayout layout,Mod mod,bool forceCustom=false) {
  var preferences=mod==null?Read((string)null):Read(mod);
  if(!forceCustom&&preferences.All(IsDefault))return original; // Preserve the tested selector exactly for default installations.
  if(layout.new_rva!=0x6710000||original.Length!=8192||Convert.ToHexString(SHA256.HashData(original)).ToLowerInvariant()!="aed3d9497f990da80fb510b1dc53d53303064ae15ea1bec13858cf152138ab95")
   throw new IOException("Character settings require the supported Character Menu runtime. Reinstall the current loader.");
  var payload=new byte[0x4000];Write(payload,0,original);byte[] grip=Convert.FromHexString(CharacterOptionCode.grip),query=Convert.FromHexString(CharacterOptionCode.query);
  Write(payload,0x2400,grip);Write(payload,0x2c00,query);
  float[] right={-.0541627407f,0,-.0139774811f,.5f,-.5f,.5f,-.5f},left={-.0543984324f,0,.0130300801f,.5f,-.5f,-.5f,.5f},book={-.0541627407f,0,-.0239774811f,0,-.7933533402912352f,0,-.6087614290087207f};
  for(int i=0;i<Roster.Length;i++) {
   int at=Table+i*Stride;var option=preferences[i];var old=(layout.weapon_grip_rules??Array.Empty<long[]>()).FirstOrDefault(r=>r[0]==Roster[i].id);int mask=old==null?0:(int)old[1],flags=old==null?0:(int)old[2];
   bool adjusted=option.x!=0||option.y!=0||option.z!=0||option.pitch!=0||option.yaw!=0||option.roll!=0;
   if(adjusted)mask=3;
   if(option.equipment=="none"){flags=16;mask=0;}
   if(option.equipment=="rod"){flags=96;mask=3;}
   Write(payload,at,BitConverter.GetBytes(Roster[i].id));U32(payload,at+8,mask);U32(payload,at+12,flags);
   Pose(payload,at+16,right,option);Pose(payload,at+44,left,option);Pose(payload,at+72,book,option);U32(payload,at+100,option.equipment=="rod"?1:option.equipment=="none"?2:0);
  }
  layout.external_rel32_fixups=layout.external_rel32_fixups.Where(i=>i<0x1400||i>=0x1800).Where(i=>i<0x1a00||i>=0x1b00).Concat(CharacterOptionCode.gripFixups.Select(i=>i+0x2400)).Concat(CharacterOptionCode.queryFixups.Select(i=>i+0x2c00)).ToArray();
  layout.runtime_functions_relative=layout.runtime_functions_relative.Where(r=>r[0]!=0x1400).Concat(new[]{new uint[]{0x2400,(uint)(0x2400+grip.Length),0x1f80}}).OrderBy(r=>r[0]).ToArray();
  foreach(var patch in layout.patches) {
   int target=patch.rva==0xc84131?0x2400:patch.rva==0xf945b4?0x2c00:0;
   if(target==0)continue;byte[] instruction=new byte[5];instruction[0]=0xe8;Write(instruction,1,BitConverter.GetBytes(checked((int)(layout.new_rva+target-patch.rva-5))));patch.after=Convert.ToHexString(instruction).ToLowerInvariant();
  }
  return payload;
 }
}
}
