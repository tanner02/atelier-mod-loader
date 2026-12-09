using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
namespace AtelierModLoader {
public static class AutoCombatOptions {
 public const int StateOffset=0x15000,DescriptorOffset=0x10000,DescriptorStride=0x50;
 public const uint StateMagic=0x31545541;
 public static byte[] InitialState {get {var bytes=new byte[0x1000];Buffer.BlockCopy(BitConverter.GetBytes(StateMagic),0,bytes,0,4);Buffer.BlockCopy(BitConverter.GetBytes(UInt32.MaxValue),0,bytes,4,4);Buffer.BlockCopy(BitConverter.GetBytes(UInt32.MaxValue),0,bytes,8,4);return bytes;}}
 public static byte[] Prepare(byte[] original,CharacterLayout layout,Mod mod) {
  if(layout.new_rva!=0x6710000||original.Length<8192||original.Length>0x6000)throw new IOException("Follow-R3 combat requires the supported Character Menu runtime.");
  byte[] baseline=original.AsSpan(0,8192).ToArray(),outfitUnwind=Convert.FromHexString("01110800110111000af008e006d004c002300150");
  if(original.Length>=0x2004&&original.AsSpan(0x1ff0,20).SequenceEqual(outfitUnwind))Array.Clear(baseline,0x1ff0,16);
  if(Convert.ToHexString(SHA256.HashData(baseline)).ToLowerInvariant()!="aed3d9497f990da80fb510b1dc53d53303064ae15ea1bec13858cf152138ab95")throw new IOException("Follow-R3 selector checksum mismatch.");
  var getter=layout.patches.Single(p=>p.rva==0x29fa270);byte[] getterBytes=Convert.FromHexString(getter.after);
  if(getterBytes.Length!=11||getterBytes[0]!=0xe9)throw new IOException("Unsupported final field-model getter hook.");
  long currentGetter=getter.rva+5+BitConverter.ToInt32(getterBytes,1);
  if(currentGetter!=layout.new_rva+0xb00&&currentGetter!=layout.new_rva+0x4000)throw new IOException("Unsupported field-model getter chain; restart with the current loader.");
  byte[] result=new byte[0x14000];Buffer.BlockCopy(original,0,result,0,original.Length);var functions=layout.runtime_functions_relative.ToList();
  Put(0x7000,AutoCombatCode.load,0x7e10);Put(0x7400,AutoCombatCode.weapon,0x7e10);Put(0x7500,AutoCombatCode.timeline,0x7e10);Put(0x7800,AutoCombatCode.capture,0x7e10);Put(0x7d00,AutoCombatCode.clear,0x7e00);Put(0x8000,AutoCombatCode.prewarm,0x8f00);Put(0xd400,AutoCombatCode.frozen,0x7e00);
  Write(0x7e00,"01000000");Write(0x7e10,"01110800110111000af008e006d004c002300150");Write(0x8f00,"01110800110119000af008e006d004c002300150");Write(0x10000,AutoCombatCode.Data);
  Buffer.BlockCopy(BitConverter.GetBytes(checked((int)(currentGetter-layout.new_rva-AutoCombatCode.GetterFixup-4))),0,result,AutoCombatCode.GetterFixup,4);
  byte[] wrapped=(byte[])getterBytes.Clone();Buffer.BlockCopy(BitConverter.GetBytes(checked((int)(layout.new_rva+0x7800-getter.rva-5))),0,wrapped,1,4);getter.after=Convert.ToHexString(wrapped).ToLowerInvariant();
  var patches=layout.patches.ToList();Add(0x2529b1f,0x7000,"e8cc2b2b00",0xe8);Add(0x27db87a,0x7400,"e8317c0000",0xe8);Add(0x27dd4ce,0x7400,"e8dd5f0000",0xe8);Add(0x1b63ee2,0x8000,"e899ae6602",0xe8);Add(0x2350af3,0x7500,"e8a88ed300",0xe8);Add(0x1b56450,0x7d00,"48894c2408",0xe9);
  layout.patches=patches.ToArray();layout.runtime_functions_relative=functions.OrderBy(f=>f[0]).ToArray();layout.external_rel32_fixups=layout.external_rel32_fixups.Concat(AutoCombatCode.Fixups).ToArray();
  return CombatDynamicUIOptions.Prepare(result,layout);
  void Write(int offset,string hex){byte[] b=Convert.FromHexString(hex);Buffer.BlockCopy(b,0,result,offset,b.Length);}
  void Put(int offset,string hex,int unwind){byte[] b=Convert.FromHexString(hex);if(functions.Any(f=>offset<f[1]&&offset+b.Length>f[0]))throw new IOException("Follow-R3 runtime overlaps an existing helper.");Buffer.BlockCopy(b,0,result,offset,b.Length);functions.Add(new uint[]{(uint)offset,(uint)(offset+b.Length),(uint)unwind});}
  void Add(long site,int offset,string before,byte opcode){if(patches.Any(p=>p.rva==site))throw new IOException("A combat hook is already active in this layout.");byte[] b=new byte[5];b[0]=opcode;Buffer.BlockCopy(BitConverter.GetBytes(checked((int)(layout.new_rva+offset-site-5))),0,b,1,4);patches.Add(new CharacterPatch{rva=site,before=before,after=Convert.ToHexString(b).ToLowerInvariant()});}
 }
}
}

