using System;
using System.IO;
using System.Linq;
namespace AtelierModLoader {
public static class CombatDynamicUIOptions {
 public static byte[] Prepare(byte[] original,CharacterLayout layout) {
  if(original.Length!=0x14000||layout.new_rva!=0x6710000||!layout.runtime_functions_relative.Any(f=>f[0]==0xd400))throw new IOException("Dynamic battle presentation requires the frozen battle runtime.");
  if(original.AsSpan(0x9000,0x3000).ToArray().Any(b=>b!=0))throw new IOException("Dynamic battle presentation region is already in use.");
  byte[] result=original.ToArray();string[] blocks={AutoCombatPresentationCode.block0,AutoCombatPresentationCode.block1,AutoCombatPresentationCode.block2,AutoCombatPresentationCode.block3,AutoCombatPresentationCode.block4,AutoCombatPresentationCode.block5,AutoCombatPresentationCode.block6,AutoCombatPresentationCode.block7,AutoCombatPresentationCode.block8,AutoCombatPresentationCode.block9,AutoCombatPresentationCode.block10,AutoCombatPresentationCode.block11};
  var functions=layout.runtime_functions_relative.ToList();
  for(int i=0;i<blocks.Length;i++){var bytes=Convert.FromHexString(blocks[i]);int offset=AutoCombatPresentationCode.offsets[i];Buffer.BlockCopy(bytes,0,result,offset,bytes.Length);functions.Add(new uint[]{(uint)offset,(uint)(offset+bytes.Length),(uint)AutoCombatPresentationCode.unwinds[i]});}
  foreach(int at in new[]{0x9e00,0xbe00,0xbe40})Write(at,"01000000");foreach(int at in new[]{0x9e10,0xbe10,0xbe50})Write(at,"01110800110111000af008e006d004c002300150");Write(0xbe70,"010603000642025001300000");
  var patches=layout.patches.ToList();Add(0x21f0c21,0x9000,"e8daf378fe");Add(0x1c71177,0x9020,"e884eed0fe");Add(0x1c71877,0x9020,"e884e7d0fe");Add(0x1c746a2,0x9040,"e859b9d0fe");Add(0x1c74758,0x9040,"e8a3b8d0fe");Add(0x1cd9bff,0xa000,"e84cb7ffff");Add(0x1ce5eca,0xa020,"e881f4feff");Add(0x1017348,0xb000,"e8334b6302");Add(0x10175ca,0xb000,"e8b1486302");Add(0x1018f24,0xb000,"e8572f6302");Add(0x1019567,0xb000,"e814296302");Add(0x25e9322,0xb020,"e8592b0601");Add(0x1c747bf,0xb040,"e8bc769d01");Add(0x1c748eb,0xb040,"e890759d01");layout.patches=patches.ToArray();
  layout.runtime_functions_relative=functions.OrderBy(f=>f[0]).ToArray();layout.external_rel32_fixups=layout.external_rel32_fixups.Concat(AutoCombatPresentationCode.fixups).ToArray();return result;
  void Write(int offset,string hex){byte[] bytes=Convert.FromHexString(hex);Buffer.BlockCopy(bytes,0,result,offset,bytes.Length);}
  void Add(long site,int offset,string before){if(patches.Any(p=>p.rva==site))throw new IOException("Dynamic presentation hook already prepared.");byte[] bytes=new byte[5];bytes[0]=0xe8;Buffer.BlockCopy(BitConverter.GetBytes(checked((int)(layout.new_rva+offset-site-5))),0,bytes,1,4);patches.Add(new CharacterPatch{rva=site,before=before,after=Convert.ToHexString(bytes).ToLowerInvariant()});}
 }
}
}
