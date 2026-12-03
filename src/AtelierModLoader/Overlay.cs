using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
namespace AtelierModLoader {
public static class Overlay {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern uint QueryDosDevice(string device,StringBuilder target,int length);
 public static string MapPath(string game,int pid){return Storage.Safe(game,".atelier-loader/redirect-"+pid+".bin");}
 public static string TracePath(string game,int pid){return Storage.Safe(game,".atelier-loader/redirect-"+pid+".log");}
 static string NtPath(string path){path=Path.GetFullPath(path);return path.StartsWith("\\\\",StringComparison.Ordinal)?"\\??\\UNC\\"+path.Substring(2):"\\??\\"+path;}
 public static void Write(string game,int pid,Journal plan){
  if(plan.files.Count>4096)throw new IOException("The overlay supports up to 4096 replacement assets per session.");
  var aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var entry in plan.files){
   string original=Storage.Safe(game,entry.path),source=Path.GetFullPath(entry.source);
   aliases.Add(NtPath(original),NtPath(source));
   if(original.Length>2&&original[1]==':'){
    var device=new StringBuilder(32768);
    if(QueryDosDevice(original.Substring(0,2),device,device.Capacity)==0)throw new IOException("Could not resolve the game volume for relative file opens.");
    aliases.Add(device.ToString().Split('\0')[0]+original.Substring(2),NtPath(source));
   }else if(original.StartsWith("\\\\",StringComparison.Ordinal))aliases.Add("\\Device\\Mup\\"+original.Substring(2),NtPath(source));
  }
  string path=MapPath(game,pid),temp=path+".writing";Directory.CreateDirectory(Path.GetDirectoryName(path));
  using(var output=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){
   using var writer=new BinaryWriter(output,Encoding.Unicode,true);
   writer.Write(Encoding.ASCII.GetBytes("ATLRMAP1"));writer.Write((uint)aliases.Count);
   foreach(var item in aliases){byte[] original=Encoding.Unicode.GetBytes(item.Key),replacement=Encoding.Unicode.GetBytes(item.Value);if(original.Length>65532||replacement.Length>65532)throw new IOException("Overlay path is too long.");writer.Write((uint)original.Length);writer.Write((uint)replacement.Length);writer.Write(original);writer.Write((ushort)0);writer.Write(replacement);writer.Write((ushort)0);}
   writer.Flush();output.Flush(true);
  }
  File.Move(temp,path,true);
 }
 public static void VerifyOriginals(Journal plan){
  foreach(var entry in plan.files){string path=Storage.Safe(plan.gamePath,entry.path);string hash=File.Exists(path)?Storage.Hash(path):null;if(hash!=entry.originalHash)throw new IOException("An original asset changed outside the overlay: "+entry.path);}
 }
 public static void Finish(string game,int pid,Journal plan,Action<string> log){
  VerifyOriginals(plan);log("Verified "+plan.files.Count+" original assets remained unchanged throughout the redirected session.");
  string trace=TracePath(game,pid);if(File.Exists(trace)){string[] lines=File.ReadAllLines(trace,Encoding.Unicode);log("Redirection trace: "+lines.Count(s=>s.StartsWith("OPEN ",StringComparison.Ordinal))+" distinct mapped opens; "+lines.Count(s=>s.StartsWith("STAT ",StringComparison.Ordinal))+" mapped metadata queries; "+lines.Count(s=>s.StartsWith("FAIL ",StringComparison.Ordinal))+" failures.");}
  string map=MapPath(game,pid);if(File.Exists(map))File.Delete(map);
 }
}
}
