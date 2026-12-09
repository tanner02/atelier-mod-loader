using System;
using System.IO;
using System.Linq;
namespace AtelierModLoader {
internal static class AutoCombatOptionsTests {
 static void Check(bool value,string label){if(!value)throw new IOException("FAIL follow-R3: "+label);}
 public static void Run(){
  var mod=new Mod{characterMenu=true};CombatOptions.SetChoice(mod,CombatOptions.FollowSelection);
  Check(CombatOptions.Enabled(mod)&&CombatOptions.FollowsSelection(mod)&&CombatOptions.SelectedChoice(mod)==null,"automatic mode is enabled without a fixed guest");
  byte[] original=File.ReadAllBytes(Path.Combine(Storage.Runtime,"runtime/selector.bin"));
  CharacterLayout Layout()=>Storage.Read<CharacterLayout>(Path.Combine(Storage.Runtime,"runtime/layout.json"));
  foreach(bool combined in new[]{false,true}){
   var layout=Layout();byte[] before=original;
   if(combined){CharacterOptions.Set(mod,10,new CharacterPreference{equipment="rod",x=.1f});OutfitOptions.Set(mod,0,"equipped");before=OutfitOptions.Prepare(CharacterOptions.Prepare(before,layout,mod),layout,mod);}
   byte[] code=CombatOptions.Prepare(before,layout,mod);
   Check(code.Length==0x14000&&code.Take(before.Length).SequenceEqual(before),"automatic code preserves prepared field selector/equipment/outfits");
   Check(Object.ReferenceEquals(code,CombatPortraitOptions.Prepare(code,layout,mod))&&Object.ReferenceEquals(code,CombatVoiceOptions.Prepare(code,layout,mod)),"manual presentation does not duplicate automatic hooks");
   Check(BitConverter.ToInt32(code,0x13fe0)==27,"all R3 characters except the two protagonists have a descriptor");
   int[] expected=Enumerable.Range(0,29).Where(i=>i!=0&&i!=5).ToArray();
   int voices=0,aliases=0;
   for(int i=0;i<27;i++){
    int at=0x10000+i*0x50,index=BitConverter.ToInt32(code,at);Check(index==expected[i],"sparse roster mapping includes native party choices");
    Check(BitConverter.ToInt64(code,at+0x18)==CharacterOptions.Roster[index].id,"descriptor source model matches actual R3 roster");
    int donor=BitConverter.ToInt32(code,at+4);Check(donor==(new[]{16,19,26,28}.Contains(index)?5:0),"donor identity uses actual CHARACTER_ID, not list position");
    if(BitConverter.ToInt32(code,at+0x30)!=0)voices++;if(BitConverter.ToInt32(code,at+0x48)!=0)aliases++;
   }
   Check(voices==8&&aliases==3,"verified native-six and guest-two voice banks; three own-motion mappings");
   var getter=layout.patches.Single(p=>p.rva==0x29fa270);Check(getter.rva+5+BitConverter.ToInt32(Convert.FromHexString(getter.after),1)==layout.new_rva+0x7800,"captures final field getter after the prepared outfit chain");
   Check(layout.patches.Select(p=>p.rva).Distinct().Count()==layout.patches.Length,"all hooks unique");
   string output=Environment.GetEnvironmentVariable("ATELIER_OPTIONS_TEST_OUTPUT");if(!String.IsNullOrEmpty(output)){Directory.CreateDirectory(output);string name=combined?"auto-combined":"auto";File.WriteAllBytes(Path.Combine(output,name+".bin"),code);Storage.Save(Path.Combine(output,name+".json"),layout);File.WriteAllBytes(Path.Combine(output,"auto-state.bin"),AutoCombatOptions.InitialState);}
  }
  byte[] state=AutoCombatOptions.InitialState;Check(state.Length==0x1000&&BitConverter.ToUInt32(state)==AutoCombatOptions.StateMagic&&BitConverter.ToInt32(state,4)==-1&&BitConverter.ToInt32(state,8)==-1&&BitConverter.ToInt64(state,0x10)==0&&BitConverter.ToInt64(state,0x18)==0,"fresh state has no inherited choice or actor");
  CombatOptions.SetChoice(mod,"off");Check(!CombatOptions.Enabled(mod)&&!CombatOptions.FollowsSelection(mod),"explicit disabled mode");
  Console.WriteLine("PASS follow-R3 mode, all27 descriptors/native party choices, final getter chaining, immutable code/data, dynamic presentation and fresh per-session state");
 }
}
}
