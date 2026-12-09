using System;
using System.IO;
using System.Linq;
namespace AtelierModLoader {
public static class CombatPortraitOptions {
 public static byte[] Prepare(byte[] original,CharacterLayout layout,Mod mod) {
  if(CombatOptions.FollowsSelection(mod))return original;
  if(!CombatOptions.Enabled(mod))return original;
  if(original.Length!=0xa000||layout.new_rva!=0x6710000||!layout.patches.Any(p=>p.rva==0x1b63ee2))throw new IOException("Combat portraits require the current Marie combat runtime.");
  if(original.AsSpan(0x9000,0x1000).ToArray().Any(b=>b!=0))throw new IOException("Combat portrait runtime region is already in use.");
  var native=CombatVariantCode.ForChoice(CombatOptions.SelectedChoice(mod));
  byte[] result=original.ToArray();string[] hex=native.Portrait;int[] offsets={0x9000,0x9020,0x9040,0x9100};
  var functions=layout.runtime_functions_relative.ToList();
  for(int i=0;i<hex.Length;i++){var code=Convert.FromHexString(hex[i]);Buffer.BlockCopy(code,0,result,offsets[i],code.Length);functions.Add(new uint[]{(uint)offsets[i],(uint)(offsets[i]+code.Length),(uint)(i==3?0x9e10:0x9e00)});}
  Write(0x9e00,"01000000");Write(0x9e10,"01110800110111000af008e006d004c002300150");
  layout.runtime_functions_relative=functions.OrderBy(f=>f[0]).ToArray();layout.external_rel32_fixups=layout.external_rel32_fixups.Concat(native.PortraitFixups).ToArray();
  var patches=layout.patches.ToList();
  Add(0x21f0c21,0x9000,"e8daf378fe");Add(0x1c71177,0x9020,"e884eed0fe");Add(0x1c71877,0x9020,"e884e7d0fe");Add(0x1c746a2,0x9040,"e859b9d0fe");Add(0x1c74758,0x9040,"e8a3b8d0fe");layout.patches=patches.ToArray();return result;
  void Write(int offset,string value){byte[] data=Convert.FromHexString(value);Buffer.BlockCopy(data,0,result,offset,data.Length);}
  void Add(long site,int offset,string before){if(patches.Any(p=>p.rva==site))throw new IOException("Combat portrait hook was already prepared.");byte[] after=new byte[5];after[0]=0xe8;Buffer.BlockCopy(BitConverter.GetBytes(checked((int)(layout.new_rva+offset-site-5))),0,after,1,4);patches.Add(new CharacterPatch{rva=site,before=before,after=Convert.ToHexString(after).ToLowerInvariant()});}
 }
}
}
