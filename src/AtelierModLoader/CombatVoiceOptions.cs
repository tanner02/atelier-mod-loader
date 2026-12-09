using System;
using System.IO;
using System.Linq;
using System.Text;
namespace AtelierModLoader {
public static class CombatVoiceOptions {
 public static byte[] Prepare(byte[] original,CharacterLayout layout,Mod mod) {
  if(CombatOptions.FollowsSelection(mod))return original;
  var choice=CombatOptions.SelectedChoice(mod);
  if(choice==null||choice.VoiceCharaId==0)return original;
  int[] groups=choice.VoiceCharaId==154489490?CombatVoiceCode.cues154489490:choice.VoiceCharaId==415550530?CombatVoiceCode.cues415550530:throw new IOException("No verified battle voice bank for this combat character.");
  if(layout.new_rva!=0x6710000||original.Length!=0xa000||!layout.patches.Any(p=>p.rva==0x1b63ee2))throw new IOException("Combat voices require the current combat runtime.");
  if(choice.DonorCharacterId!=0&&choice.DonorCharacterId!=5)throw new IOException("Unsupported battle voice donor.");
  if(String.IsNullOrEmpty(choice.RootName)||choice.RootName.Length>80||groups.Length>64)throw new IOException("Invalid combat voice provenance.");
  byte[] result=new byte[0xc000];Buffer.BlockCopy(original,0,result,0,original.Length);
  string[] blocks={CombatVoiceCode.block0,CombatVoiceCode.block1,CombatVoiceCode.block2};int[] offsets={0xa000,0xa020,0xa100};
  var functions=layout.runtime_functions_relative.ToList();
  for(int i=0;i<blocks.Length;i++){Write(offsets[i],Convert.FromHexString(blocks[i]));functions.Add(new uint[]{(uint)offsets[i],(uint)(offsets[i]+blocks[i].Length/2),(uint)(i==2?0xbe10:0xbe00)});}
  Write(0xbe00,Convert.FromHexString("01000000"));Write(0xbe10,Convert.FromHexString("01110800110111000af008e006d004c002300150"));
  I32(0xb800,choice.VoiceCharaId);I32(0xb804,choice.DonorCharacterId);I32(0xb808,choice.DonorCharacterId==0?955696985:2146417845);I32(0xb80c,choice.RootName.Length);I32(0xb810,groups.Length);Write(0xb818,Encoding.Unicode.GetBytes(choice.RootName));
  for(int i=0;i<groups.Length;i++)I32(0xb900+i*4,groups[i]);
  var patches=layout.patches.ToList();Add(0x1cd9bff,0xa000,"e84cb7ffff");Add(0x1ce5eca,0xa020,"e881f4feff");layout.patches=patches.ToArray();
  layout.runtime_functions_relative=functions.OrderBy(f=>f[0]).ToArray();layout.external_rel32_fixups=layout.external_rel32_fixups.Concat(CombatVoiceCode.fixups).ToArray();return result;
  void Write(int at,byte[] bytes)=>Buffer.BlockCopy(bytes,0,result,at,bytes.Length);
  void I32(int at,int value)=>Write(at,BitConverter.GetBytes(value));
  void Add(long rva,int offset,string before){if(patches.Any(p=>p.rva==rva))throw new IOException("Combat voice hook was already prepared.");byte[] after=new byte[5];after[0]=0xe8;Buffer.BlockCopy(BitConverter.GetBytes(checked((int)(layout.new_rva+offset-rva-5))),0,after,1,4);patches.Add(new CharacterPatch{rva=rva,before=before,after=Convert.ToHexString(after).ToLowerInvariant()});}
 }
}
}
