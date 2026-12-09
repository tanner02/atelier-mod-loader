using System;
using System.IO;
using System.Linq;
namespace AtelierModLoader {
internal static class CombatDynamicUIOptionsTests {
 static void Check(bool value,string label){if(!value)throw new IOException("FAIL dynamic battle presentation: "+label);}
 static void Reject(Action action,string label){try{action();}catch(IOException){return;}throw new IOException("FAIL dynamic battle presentation: "+label);}
 public static void Run() {
  byte[] input=new byte[0x14000];input[0x7000]=0xc3;input[0xd400]=0xc3;input[0x10000]=27;input[0x13fe0]=27;
  CharacterLayout Layout()=>new CharacterLayout{new_rva=0x6710000,patches=Array.Empty<CharacterPatch>(),external_rel32_fixups=Array.Empty<int>(),runtime_functions_relative=new[]{new uint[]{0xd400,0xd401,0x1f00}}};
  var layout=Layout();byte[] output=CombatDynamicUIOptions.Prepare(input,layout);
  Check(output.Length==0x14000&&output.AsSpan(0,0x9000).SequenceEqual(input.AsSpan(0,0x9000))&&output.AsSpan(0xc000).SequenceEqual(input.AsSpan(0xc000)),"core code and immutable descriptor data unchanged");
  Check(layout.patches.Length==14,"seven Find, five addressed portrait and two voice call sites");Check(layout.runtime_functions_relative.Length==13&&layout.runtime_functions_relative.Count(f=>f[0]==0xb800)==1,"all twelve presentation functions registered");
  Check(layout.external_rel32_fixups.Length==5&&layout.external_rel32_fixups.Distinct().Count()==5,"only module calls relocate; internal descriptor and provenance calls stay local");
  foreach(var patch in layout.patches){byte[] call=Convert.FromHexString(patch.after);long target=patch.rva+5+BitConverter.ToInt32(call,1)-layout.new_rva;Check(call[0]==0xe8&&new long[]{0x9000,0x9020,0x9040,0xa000,0xa020,0xb000,0xb020,0xb040}.Contains(target),"scoped call targets");}
  Reject(()=>CombatDynamicUIOptions.Prepare(output,layout),"repeated composition fails closed");var invalid=Layout();invalid.new_rva++;Reject(()=>CombatDynamicUIOptions.Prepare(input,invalid),"unsupported prefix rejected");Reject(()=>CombatDynamicUIOptions.Prepare(new byte[0xc000],Layout()),"incomplete payload rejected");
  Console.WriteLine("PASS dynamic presentation composition:14 scoped hooks,12 unwind records,5 external fixups, immutable rows/core and repeated-composition guards");
 }
}
}
