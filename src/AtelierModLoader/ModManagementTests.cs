using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace AtelierModLoader {
public static class ModManagementTests {
 static void Check(bool value,string label){if(!value)throw new Exception("Mod management: "+label);}
 static void Reject(Action action,string label){bool rejected=false;try{action();}catch(IOException){rejected=true;}Check(rejected,label);}
 public static void Run(string root) {
  string previous=Storage.Root;Storage.Root=Path.Combine(root,"Management");Directory.CreateDirectory(Storage.Root);
  try {
   string game=Path.Combine(Storage.Root,"Game");Directory.CreateDirectory(game);File.WriteAllText(Path.Combine(game,"AtelierReslerianaRW.exe"),"fixture");
   string path="AtelierReslerianaRW_Data/StreamingAssets/test.txt";string target=Storage.Safe(game,path);Directory.CreateDirectory(Path.GetDirectoryName(target));File.WriteAllText(target,"original");
   Mod Make(string name,string text,int priority) {
    var mod=new Mod{id=Guid.NewGuid().ToString("N"),name=name,version="1",priority=priority};
    string source=Storage.Safe(Path.Combine(Storage.ModFolder(mod),"files"),path);Directory.CreateDirectory(Path.GetDirectoryName(source));File.WriteAllText(source,text);
    mod.files.Add(new ModFile{path=path,sha256=Storage.Hash(source),original_sha256=Storage.Hash(target)});ModManagement.SaveMod(mod);return mod;
   }
   var first=Make("First","first",1);var second=Make("Second","second",2);var same=Make("Same","first",0);
   var mods=new List<Mod>{first,second};
   Check(ModManagement.FindConflicts(mods).Single().winner==second,"higher priority wins in preview");
   Reject(()=>Sessions.Plan(game,mods),"different replacements require approval");
   ModManagement.AcceptConflicts(mods);var plan=Sessions.Plan(game,mods);
   Check(plan.files.Count==1&&plan.files[0].modHash==second.files[0].sha256,"one approved winning redirect");
   first.priority=3;Reject(()=>Sessions.Plan(game,mods),"priority changes invalidate approval");first.priority=1;
   Check(Sessions.Plan(game,new List<Mod>{first,same}).files.Count==1,"identical files coalesce without approval");
   File.WriteAllText(Storage.Safe(Path.Combine(Storage.ModFolder(first),"files"),path),"damaged");Reject(()=>Sessions.Plan(game,mods),"shadowed corrupted source still rejected");File.WriteAllText(Storage.Safe(Path.Combine(Storage.ModFolder(first),"files"),path),"first");
   ModManagement.MovePriority(new List<Mod>{first,second,same},first.id,-1);
   Check(Storage.Mods().First().id==first.id,"priority persists and orders library");
   first.options.Add(new SettingDefinition{key="color",label="Color",type="choice",defaultValue="Blue",choices=new[]{"Blue","Red"}});
   first.options.Add(new SettingDefinition{key="enabledFeature",label="Feature",type="bool",defaultValue="false"});
   first.options.Add(new SettingDefinition{key="offset",label="Offset",type="number",defaultValue="0",min=-2,max=2});
   ModManagement.SaveSettings(first,new Dictionary<string,string>{{"color","Red"},{"offset","1.25"}});
   Check(first.settings["color"]=="Red"&&first.settings["enabledFeature"]=="false","settings defaults and values");
   Reject(()=>ModManagement.SaveSettings(first,new Dictionary<string,string>{{"offset","NaN"}}),"NaN rejected");
   Reject(()=>ModManagement.SaveSettings(first,new Dictionary<string,string>{{"offset","3"}}),"range enforced");
   Reject(()=>ModManagement.SaveSettings(first,new Dictionary<string,string>{{"color","Green"}}),"unknown choice rejected");
   Reject(()=>ModManagement.SaveSettings(first,new Dictionary<string,string>{{"unknown","value"}}),"unknown setting rejected");
   first=Storage.Mods().First(m=>m.id==first.id);same.enabled=false;ModManagement.SaveMod(same);
   var profile=ModManagement.SaveProfile("Adventure",new List<Mod>{first,second,same});
   first.settings["color"]="Blue";first.enabled=false;ModManagement.SaveMod(first);
   Check(profile.mods.First(m=>m.id==first.id).settings["color"]=="Red","profile snapshots settings deeply");
   var applied=ModManagement.ApplyProfile(profile.id);first=Storage.Mods().First(m=>m.id==first.id);
   Check(applied.missingMods.Count==0&&first.enabled&&first.settings["color"]=="Red","profile restores enable state and settings");
   ModManagement.ApplyProfile("vanilla");Check(Storage.Mods().All(m=>!m.enabled),"Vanilla disables all mods");
   ModManagement.ApplyProfile(profile.id);string secondReceipt=Path.Combine(Storage.ModFolder(second),"installed.json");File.Move(secondReceipt,secondReceipt+".hidden");
   var before=Storage.Mods().Select(m=>Storage.Json.Serialize(m)).ToArray();applied=ModManagement.ApplyProfile(profile.id);
   Check(applied.missingMods.Contains(second.id)&&Storage.Mods().Select(m=>Storage.Json.Serialize(m)).SequenceEqual(before),"missing enabled mod leaves current profile unchanged");File.Move(secondReceipt+".hidden",secondReceipt);
   ModManagement.DeleteProfile(profile.id);Check(!ModManagement.LoadProfiles().profiles.Any(),"profile delete");
   string native=Path.Combine(game,"GameAssembly.dll");File.WriteAllText(native,"native");first.compatibility=new ModCompatibility{native_sha256=new[]{Storage.Hash(native)}};first.enabled=true;
   Check(!ModManagement.CheckCompatibility(game,new[]{first}).Any(i=>i.error),"matching build accepted");
   File.WriteAllText(native,"updated native");Reject(()=>Sessions.Plan(game,new List<Mod>{first}),"changed game build blocks launch");
   Check(ModManagement.CheckCompatibility(game,new[]{second}).Any(i=>!i.error),"unspecified compatibility reported as unknown");
   var variant=new Mod{name="Variants",version="1",options=new List<SettingDefinition>{new SettingDefinition{key="color",label="Color",type="choice",defaultValue="Blue",choices=new[]{"Blue","Red"}}},files=new List<ModFile>()};
   string archive=Path.Combine(Storage.Root,"variants.zip");
   string blueSource="variants/blue.txt",redSource="variants/red.txt";
   string blueFile=Path.Combine(Storage.Root,"blue.txt"),redFile=Path.Combine(Storage.Root,"red.txt");File.WriteAllText(blueFile,"blue");File.WriteAllText(redFile,"red");
   variant.files.Add(new ModFile{path=path,source=blueSource,sha256=Storage.Hash(blueFile),when=new Dictionary<string,string>{{"color","Blue"}}});
   variant.files.Add(new ModFile{path=path,source=redSource,sha256=Storage.Hash(redFile),when=new Dictionary<string,string>{{"color","Red"}}});
   using(var zip=ZipFile.Open(archive,ZipArchiveMode.Create)) {
    using(var output=new StreamWriter(zip.CreateEntry("atelier-mod.json").Open()))output.Write(Storage.Json.Serialize(variant));
    using(var output=new StreamWriter(zip.CreateEntry("files/"+blueSource).Open()))output.Write("blue");
    using(var output=new StreamWriter(zip.CreateEntry("files/"+redSource).Open()))output.Write("red");
   }
   variant=Storage.Import(archive);File.Delete(archive);
   Check(ModManagement.ActiveFiles(variant).Single().source==blueSource,"variant default selects source");
   Check(Sessions.Plan(game,new List<Mod>{variant}).files.Single().source.EndsWith("blue.txt"),"default variant planned from unpacked library");
   ModManagement.SaveSettings(variant,new Dictionary<string,string>{{"color","Red"}});
   Check(Sessions.Plan(game,new List<Mod>{variant}).files.Single().source.EndsWith("red.txt"),"saved option changes redirected source");
   variant.files[0].when.Clear();Reject(()=>ModManagement.ValidateManifest(variant),"overlapping variants rejected");
   variant.files[0].when=new Dictionary<string,string>{{"unknown","Blue"}};Reject(()=>ModManagement.ValidateManifest(variant),"undeclared condition rejected");
  } finally {Storage.Root=previous;}
 }
}
}
