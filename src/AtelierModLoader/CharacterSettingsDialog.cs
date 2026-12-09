using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AtelierModLoader {
public sealed partial class ModSettingsDialog {
 readonly ComboBox character=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,AccessibleName="Character"};
 readonly ComboBox equipment=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,AccessibleName="Dungeon equipment"};
 readonly ComboBox outfit=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,AccessibleName="Outfit"};
 readonly Dictionary<string,NumericUpDown> grip=new Dictionary<string,NumericUpDown>();
 int characterIndex=-1;
 bool loadingCharacter;
 Control CreateCharacterSettings(){
  var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=0,AutoSize=true,AutoScroll=true};
  panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  void Row(string label,Control control){int at=panel.RowCount++;panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.Controls.Add(new Label{Text=label,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(0,8,12,8)},0,at);control.Margin=new Padding(0,6,0,6);panel.Controls.Add(control,1,at);}
  Row("Character",character);foreach(var item in CharacterOptions.Roster)character.Items.Add(item.name);
  Row("Outfit",outfit);
  var costumeNote=DialogStyle.Paragraph("Outfits currently support Rias and Slade. A costume you do not own falls back to the original outfit.");panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.Controls.Add(costumeNote,0,panel.RowCount++);panel.SetColumnSpan(costumeNote,2);
  equipment.Items.AddRange(new[]{"Character equipment (default)","Standard rod","No weapon"});Row("Dungeon smash",equipment);
  var note=DialogStyle.Paragraph("Grip adjustments are added to the tested placement. Position uses game units; rotation uses degrees. Zero keeps the default grip.");panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.Controls.Add(note,0,panel.RowCount++);panel.SetColumnSpan(note,2);
  foreach(string key in new[]{"x","y","z","pitch","yaw","roll"}){
   bool position=key.Length==1;var number=new NumericUpDown{Minimum=position?-1:-180,Maximum=position?1:180,DecimalPlaces=position?3:1,Increment=position?.005m:1m,Dock=DockStyle.Fill,AccessibleName="Grip "+key};grip.Add(key,number);Row((position?"Position ":"Rotation ")+key.ToUpperInvariant(),number);
  }
  character.SelectedIndexChanged+=(s,e)=>{if(loadingCharacter)return;StoreCharacter();LoadCharacter(character.SelectedIndex);};
  panel.RowCount++;panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));character.SelectedIndex=0;return panel;
 }
 void StoreCharacter(){
  if(characterIndex<0)return;
  var value=CharacterOptions.Get(mod,characterIndex);value.equipment=equipment.SelectedIndex==1?"rod":equipment.SelectedIndex==2?"none":"default";
  value.x=(float)grip["x"].Value;value.y=(float)grip["y"].Value;value.z=(float)grip["z"].Value;value.pitch=(float)grip["pitch"].Value;value.yaw=(float)grip["yaw"].Value;value.roll=(float)grip["roll"].Value;
  CharacterOptions.Set(mod,characterIndex,value);
  OutfitOptions.Set(mod,characterIndex,(outfit.SelectedItem as OutfitChoice)?.key??"default");
 }
 void LoadCharacter(int index){
  if(index<0)return;loadingCharacter=true;
  try{characterIndex=index;var value=CharacterOptions.Get(mod,index);equipment.SelectedIndex=value.equipment=="rod"?1:value.equipment=="none"?2:0;
   outfit.Items.Clear();outfit.Items.AddRange(OutfitOptions.Choices(index));string selected=OutfitOptions.Get(mod,index);outfit.SelectedItem=outfit.Items.Cast<OutfitChoice>().FirstOrDefault(c=>c.key==selected);outfit.Enabled=OutfitOptions.Supports(index);
   float[] values={value.x,value.y,value.z,value.pitch,value.yaw,value.roll};int at=0;foreach(var pair in grip){pair.Value.Value=Math.Clamp((decimal)values[at++],pair.Value.Minimum,pair.Value.Maximum);}
  }finally{loadingCharacter=false;}
 }
 void ResetCharacterSettings(){if(!mod.characterMenu||characterIndex<0)return;CharacterOptions.Set(mod,characterIndex,new CharacterPreference());OutfitOptions.Set(mod,characterIndex,"default");LoadCharacter(characterIndex);}
 void SaveCharacterSettings(){StoreCharacter();foreach(var option in read)mod.settings[option.Key]=option.Value();ModManagement.SaveSettings(mod,mod.settings);}
}
}
