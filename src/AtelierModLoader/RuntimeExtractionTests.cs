using System;
using System.IO;
using System.Text;
namespace AtelierModLoader {
internal static class RuntimeExtractionTests {
 public static void Run(){
  string previous=Storage.Root;Storage.Root=Path.Combine(previous,"runtime-extraction-fixture");
  try{
   string[] names={"support/runtime/selector.bin","support/build.json"};
   Stream Open(string name)=>new MemoryStream(Encoding.UTF8.GetBytes(name));
   if(Storage.UnpackRuntimeResources(names,Open)!=0||Storage.UnpackRuntimeResources(names,Open)!=2)throw new IOException("Runtime extraction/reuse failed.");
   File.WriteAllText(Path.Combine(Storage.Runtime,"runtime/selector.bin"),"corrupt");
   if(Storage.UnpackRuntimeResources(names,Open)!=1)throw new IOException("Runtime repair failed.");
   bool rejected=false;try{Storage.UnpackRuntimeResources(new[]{"support/combat/fixture.bundle"},Open);}catch(IOException){rejected=true;}
   if(!rejected)throw new IOException("Loader must reject embedded character assets.");
   Console.WriteLine("PASS small runtime extraction, reuse, corruption repair and embedded character asset rejection");
  }finally{string fixture=Storage.Root;Storage.Root=previous;if(Directory.Exists(fixture))Directory.Delete(fixture,true);}
 }
}
}
