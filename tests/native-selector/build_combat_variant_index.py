"""Generate curated native template index and enforce its catalog contract."""
import pathlib,json,sys
from combat_variants import choice,keys,ROOT
all_keys=keys()
lines=['using System;','using System.IO;','using System.Linq;','namespace AtelierModLoader {',
'internal sealed class CombatNativeVariant { internal string Load,Weapon,Prewarm;internal int[] Fixups;internal string[] Portrait;internal int[] PortraitFixups; }',
'internal static class CombatVariantCode { internal static CombatNativeVariant ForChoice(CombatChoice c) {',
'if(c==null)throw new IOException("No combat choice was selected.");switch(c.Key){']
for key in all_keys:
 d=choice(key);stem='' if d['stem']=='Marie' else d['stem'];core='CombatOptionCode'+stem;portrait='CombatPortraitCode'+stem
 allowed=','.join(str(x)+'L' for x in d['allowed']);ps=','.join(str(x)+'L' for x in d['portrait_keys'])
 lines.extend([f'case "{key}":',f'if(c.DonorCharacterId!={d["donor_character"]}||c.SourceModel!={d["source_model"]}L||c.SyntheticModel!={d["synthetic"]}L||c.DonorBaseModel!={d["donor_model"]}L||c.WeaponModel!={d["weapon_model"]}L||c.RootName!="{d["root_name"]}"||c.PortraitStillId!={d["portrait"]}L||c.DonorModels==null||!c.DonorModels.SequenceEqual(new long[]{{{allowed}}})||c.DonorPortraitKeys==null||!c.DonorPortraitKeys.SequenceEqual(new long[]{{{ps}}}))throw new IOException("Combat catalog and native runtime disagree for {key}.");',f'return new CombatNativeVariant{{Load={core}.load,Weapon={core}.weapon,Prewarm={core}.prewarm,Fixups={core}.fixups,Portrait=new string[]{{{portrait}.block0,{portrait}.block1,{portrait}.block2,{portrait}.block3}},PortraitFixups={portrait}.fixups}};'])
lines.extend(['default:throw new IOException("Unsupported native combat choice.");','}}}','}'])
(ROOT/'src/AtelierModLoader/CombatVariantCode.cs').write_text('\n'.join(lines)+'\n');print('PASS generated',len(all_keys),'curated native template contracts')
