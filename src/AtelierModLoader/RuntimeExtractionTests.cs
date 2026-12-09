using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
namespace AtelierModLoader {
internal static class RuntimeExtractionTests {
 static void Check(bool value,string label){if(!value)throw new IOException("FAIL runtime extraction: "+label);}
 static void Reject(Action action,string label){try{action();}catch(IOException){return;}throw new IOException("FAIL runtime extraction: "+label);}
 static byte[] Bytes(string value)=>Encoding.UTF8.GetBytes(value);
 static string Digest(byte[] value)=>Convert.ToHexString(SHA256.HashData(value)).ToLowerInvariant();
 public static void Run() {
  string previous=Storage.Root,fixture=Path.Combine(previous,"runtime-extraction-fixture-"+Guid.NewGuid().ToString("N"));Storage.Root=fixture;
  try {
   const string assetPath="AtelierReslerianaRW_Data/StreamingAssets/aa/a.bundle";
   const string first="support/combat/files/"+assetPath,second="support/combat/variants\\fixture\\files/"+assetPath;
   const string baseManifest="support/combat/manifest.json",variantManifest="support/combat/variants\\fixture\\manifest.json",code="support/runtime/selector.bin",config="support/build.json",unlisted="support/combat/files/AtelierReslerianaRW_Data/StreamingAssets/aa/unlisted.bundle";
   byte[] firstBytes=Bytes("base asset"),secondBytes=Bytes("variant asset");
   var resources=new Dictionary<string,byte[]>{{first,firstBytes},{second,secondBytes},{code,Bytes("runtime code")},{config,Bytes("configuration")},{unlisted,Bytes("unlisted asset")}};
   byte[] Manifest(byte[] bytes)=>Bytes(Storage.Json.Serialize(new CombatAssetManifest{files=new List<ModFile>{new ModFile{path=assetPath,sha256=Digest(bytes)}}}));
   resources[baseManifest]=Manifest(firstBytes);resources[variantManifest]=Manifest(secondBytes);
   string[] names=resources.Keys.ToArray();var opens=new Dictionary<string,int>();
   Stream Open(string name){opens[name]=opens.GetValueOrDefault(name)+1;return new MemoryStream(resources[name],false);}
   string Target(string name)=>Storage.Safe(Storage.Runtime,name.Replace('\\','/').Substring(8));
   Check(Storage.UnpackRuntimeResources(names,Open)==0,"first extraction writes assets");
   Check(Storage.Hash(Target(first))==Digest(firstBytes)&&Storage.Hash(Target(second))==Digest(secondBytes),"root and Windows-recursive variant resources map correctly");
   DateTime stamp=new DateTime(2010,1,1,0,0,0,DateTimeKind.Utc);File.SetLastWriteTimeUtc(Target(first),stamp);
   int firstOpens=opens[first],secondOpens=opens[second],codeOpens=opens[code],unlistedOpens=opens[unlisted];
   File.WriteAllText(Target(baseManifest),"untrusted disk manifest");File.WriteAllText(Target(config),"changed config");File.WriteAllText(Target(code),"changed code");
   Check(Storage.UnpackRuntimeResources(names,Open)==2,"repeat extraction skips exactly two known assets");
   Check(opens[first]==firstOpens&&opens[second]==secondOpens&&File.GetLastWriteTimeUtc(Target(first))==stamp,"unchanged assets are never opened/decompressed/replaced");
   Check(opens[code]==codeOpens+1&&opens[unlisted]==unlistedOpens+1,"runtime code and unlisted assets retain normal extraction");
   Check(File.ReadAllBytes(Target(baseManifest)).SequenceEqual(resources[baseManifest])&&File.ReadAllBytes(Target(config)).SequenceEqual(resources[config])&&File.ReadAllBytes(Target(code)).SequenceEqual(resources[code]),"disk manifest/config/code always restored from compiled resources");
   byte[] corrupt=(byte[])firstBytes.Clone();corrupt[0]^=1;File.WriteAllBytes(Target(first),corrupt);File.SetLastWriteTimeUtc(Target(first),stamp);
   Check(Storage.UnpackRuntimeResources(names,Open)==1&&opens[first]==firstOpens+1,"same size and timestamp corruption is rehashed and repaired");
   Check(Storage.Hash(Target(first))==Digest(firstBytes)&&!File.Exists(Target(first)+".writing"),"tampered asset replaced atomically with correct bytes");
   File.Delete(Target(second));Check(Storage.UnpackRuntimeResources(names,Open)==1&&opens[second]==secondOpens+1,"missing asset restored");
   File.WriteAllBytes(Target(first),corrupt);resources[first]=Bytes("bad compiled resource fixture");
   Reject(()=>Storage.UnpackRuntimeResources(names,Open),"resource checksum mismatch rejected before replacement");
   Check(File.ReadAllBytes(Target(first)).SequenceEqual(corrupt)&&!File.Exists(Target(first)+".writing"),"failed validation preserves target and removes temporary file");
   resources[first]=firstBytes;Storage.UnpackRuntimeResources(names,Open);Check(Storage.Hash(Target(first))==Digest(firstBytes),"repair works after validation failure");
   resources[baseManifest]=Bytes(Storage.Json.Serialize(new CombatAssetManifest{files=new List<ModFile>{new ModFile{path="AtelierReslerianaRW_Data/StreamingAssets/../escape.bundle",sha256=Digest(firstBytes)}}}));
   Reject(()=>Storage.UnpackRuntimeResources(names,Open),"unsafe compiled manifest path rejected");
   resources[baseManifest]=Manifest(firstBytes);resources[first]=Bytes("incorrect fixture bytes");
   Check(Storage.UnpackRuntimeResources(names,Open)==2,"valid disk assets skip even if test source would be opened incorrectly");
   Console.WriteLine("PASS immutable-manifest combat asset cache: repeat skip, Windows resource paths, disk manifest rejection, same-size timestamp tamper repair, missing restore, pre-replace checksum and narrow code/config behavior");
  } finally {Storage.Root=previous;if(Directory.Exists(fixture))Directory.Delete(fixture,true);}
 }
}
}
