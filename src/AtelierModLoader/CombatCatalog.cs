using System;
using System.Linq;
namespace AtelierModLoader {
public sealed class CombatChoice {
 public string Key,Label,RootName,ActionSummary;
 public int GuestRosterId,DonorCharacterId,VoiceCharaId;
 public long SourceModel,SyntheticModel,DonorBaseModel,WeaponModel,PortraitStillId;
 public long[] DonorModels,DonorPortraitKeys;
 public override string ToString()=>Label;
 public string AssetFolder=>Key=="marie-rias"?"":"variants/"+Key+"/";
}
public static partial class CombatCatalog {
 public static readonly CombatChoice Off=new CombatChoice{Key="off",Label="Original battle characters",ActionSummary="Uses the normal party characters. Changes apply on the next launch."};
 static CombatChoice Make(string key,string label,int roster,long synthetic,int donor,string root,long portrait,int voice,string actions){
  long[] models=OutfitOptions.Costumes.Where(c=>c.character==donor).Select(c=>c.model).Distinct().ToArray();
  return new CombatChoice{Key=key,Label=label,GuestRosterId=roster,SourceModel=CharacterOptions.Roster[roster].id,SyntheticModel=synthetic,DonorCharacterId=donor,DonorBaseModel=models[0],WeaponModel=models[0],DonorModels=models,RootName=root,PortraitStillId=portrait,VoiceCharaId=voice,ActionSummary=actions+" Experimental; applies on the next launch.",DonorPortraitKeys=donor==0?new long[]{2037890332964171439L,8127925893649622812L,3349376878508150149L,5676678550637621922L}:new long[]{2917781439605833351L,210957418649255509L,3823850989541282628L,5445664563463950868L}};
 }
 public static CombatChoice Find(string key)=>Choices.FirstOrDefault(c=>c.Key==key);
}
}
