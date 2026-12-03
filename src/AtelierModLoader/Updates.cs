using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
namespace AtelierModLoader {
public class ReleaseAsset { public string name,digest,browser_download_url,updated_at; public long size; }
public class LoaderRelease { public string tag_name; public bool draft; public ReleaseAsset[] assets; }
public class UpdatePackage { public string path,hash,tag; public DateTime releaseUtc; }
public static class Updates {
 const string Api="https://api.github.com/repos/tanner02/atelier-mod-loader/releases?per_page=10";
 const long MaximumSize=256L*1024*1024;
 static readonly HttpClient client=CreateClient();
 static string Pending {get{return Storage.Safe(Storage.Root,"Updates/pending.json");}}
 static HttpClient CreateClient(){var value=new HttpClient{Timeout=TimeSpan.FromMinutes(5)};value.DefaultRequestHeaders.UserAgent.ParseAdd("AtelierModLoader/0.3.0");return value;}
 public static void Log(string message){try{File.AppendAllText(Path.Combine(Storage.Root,"session.log"),DateTime.Now.ToString("HH:mm:ss ")+message+Environment.NewLine);}catch{}}
 static DateTime BuildUtc {get{string text=Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a=>a.Key=="BuildUtc")?.Value;return DateTime.TryParse(text,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out var value)?value.ToUniversalTime():DateTime.MaxValue;}}
 public static string EligibleHash(LoaderRelease release,Version current,DateTime build){
  if(release.draft||!Version.TryParse((release.tag_name??"").TrimStart('v','V').Split('-')[0],out var version)||version<new Version(current.Major,current.Minor,current.Build))return null;
  var asset=release.assets?.FirstOrDefault(a=>a.name=="AtelierModLoader.exe");
  if(asset==null||asset.size<=0||asset.size>MaximumSize||asset.digest==null||!asset.digest.StartsWith("sha256:",StringComparison.Ordinal))return null;
  string hash=asset.digest.Substring(7).ToLowerInvariant();if(hash.Length!=64||hash.Any(c=>!Uri.IsHexDigit(c)))return null;
  if(!Uri.TryCreate(asset.browser_download_url,UriKind.Absolute,out var url)||url.Scheme!="https"||url.Host!="github.com"||!url.AbsolutePath.StartsWith("/tanner02/atelier-mod-loader/releases/download/",StringComparison.Ordinal)||!url.AbsolutePath.EndsWith("/AtelierModLoader.exe",StringComparison.Ordinal))return null;
  // Same-version release asset replacements are supported, but local new builds
  // must never downgrade themselves to an older asset still on GitHub.
  if(version==new Version(current.Major,current.Minor,current.Build)&&(!DateTime.TryParse(asset.updated_at,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal,out var updated)||updated.ToUniversalTime()<=build))return null;
  return hash;
 }
 public static async Task<UpdatePackage> Check(bool manual){
  string check=Storage.Safe(Storage.Root,"Updates/last-check.txt");Directory.CreateDirectory(Path.GetDirectoryName(check));
  if(File.Exists(Pending)){
   var pending=Storage.Read<UpdatePackage>(Pending);
   if(pending.hash?.Length==64&&pending.path==Storage.Safe(Storage.Root,"Updates/"+pending.hash+"/AtelierModLoader.exe")&&File.Exists(pending.path)&&Storage.Hash(pending.path)==pending.hash){
    if(Storage.Hash(AppPaths.Executable)==pending.hash)File.Delete(Pending);
    else if(Version.TryParse((pending.tag??"").TrimStart('v','V').Split('-')[0],out var pendingVersion)){
     var local=Assembly.GetExecutingAssembly().GetName().Version;var currentVersion=new Version(local.Major,local.Minor,local.Build);
     if(pendingVersion>currentVersion||(pendingVersion==currentVersion&&pending.releaseUtc>BuildUtc))return pending;
    }
   }
  }
  if(!manual&&File.Exists(check)&&DateTime.UtcNow-File.GetLastWriteTimeUtc(check)<TimeSpan.FromHours(6))return null;
  var releases=Storage.Json.Deserialize<LoaderRelease[]>(await client.GetStringAsync(Api));
  File.WriteAllText(check,DateTime.UtcNow.ToString("O"));
  var current=Assembly.GetExecutingAssembly().GetName().Version;
  foreach(var release in releases.Where(r=>!r.draft).OrderByDescending(r=>Version.TryParse((r.tag_name??"").TrimStart('v','V').Split('-')[0],out var v)?v:new Version(0,0))){
   string hash=EligibleHash(release,current,BuildUtc);if(hash==null)continue;
   if(Storage.Hash(AppPaths.Executable)==hash)return null;
   var asset=release.assets.First(a=>a.name=="AtelierModLoader.exe");
   string path=Storage.Safe(Storage.Root,"Updates/"+hash+"/AtelierModLoader.exe");Directory.CreateDirectory(Path.GetDirectoryName(path));
   if(!File.Exists(path)||Storage.Hash(path)!=hash){
    string temp=path+".download";
    try{
     using var response=await client.GetAsync(asset.browser_download_url,HttpCompletionOption.ResponseHeadersRead);response.EnsureSuccessStatusCode();
     if(response.Content.Headers.ContentLength>MaximumSize)throw new IOException("Update is larger than supported.");
     using(var input=await response.Content.ReadAsStreamAsync())using(var output=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None,65536,true)){
      byte[] buffer=new byte[65536];long total=0;int count;
      while((count=await input.ReadAsync(buffer.AsMemory()))>0){total+=count;if(total>MaximumSize||total>asset.size)throw new IOException("Unexpected update download size.");await output.WriteAsync(buffer.AsMemory(0,count));}
      if(total!=asset.size)throw new IOException("Update download was incomplete.");
     }
     Verify(temp,hash);File.Move(temp,path,true);
    }finally{if(File.Exists(temp))File.Delete(temp);}
   }
   var package=new UpdatePackage{path=path,hash=hash,tag=release.tag_name,releaseUtc=DateTime.Parse(asset.updated_at,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal)};
   Storage.Save(Pending,package);return package;
  }
  return null;
 }
 public static void Verify(string file,string hash){if(Storage.Hash(file)!=hash)throw new IOException("Update checksum mismatch. The current loader was preserved.");}
 public static async Task BeginInstall(UpdatePackage package,string game){
  Verify(package.path,package.hash);
  string signal="Local\\AtelierUpdate-"+Guid.NewGuid().ToString("N");
  using var ready=new EventWaitHandle(false,EventResetMode.ManualReset,signal);
  var start=new ProcessStartInfo(package.path){UseShellExecute=false,CreateNoWindow=true};
  foreach(string arg in new[]{"--apply-update",AppPaths.Executable,Environment.ProcessId.ToString(CultureInfo.InvariantCulture),package.hash,game??"",signal})start.ArgumentList.Add(arg);
  using var helper=Process.Start(start);
  bool success=await Task.Run(()=>ready.WaitOne(TimeSpan.FromSeconds(45)));
  if(!success)throw new IOException("Update helper could not start. The current loader was preserved.");
 }
 public static void ReplaceFile(string source,string target,string hash){
  Verify(source,hash);
  if(!File.Exists(target)||!Path.GetFileName(target).Equals("AtelierModLoader.exe",StringComparison.OrdinalIgnoreCase))throw new IOException("Invalid loader update target.");
  string temp=target+".update-writing",backup=target+".update-backup";
  if(File.Exists(temp)||File.Exists(backup))throw new IOException("An earlier update needs recovery; existing files were preserved.");
  try{File.Copy(source,temp);Verify(temp,hash);File.Replace(temp,target,backup);}finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public static int Apply(string[] args){
  string target=args[1],backup=target+".update-backup";bool replaced=false;
  try{
   Verify(AppPaths.Executable,args[3]);
   using var parent=Process.GetProcessById(Int32.Parse(args[2],CultureInfo.InvariantCulture));
   if(!Path.GetFullPath(parent.MainModule.FileName).Equals(Path.GetFullPath(target),StringComparison.OrdinalIgnoreCase))throw new IOException("Update parent does not match the target.");
   using(var signal=EventWaitHandle.OpenExisting(args[5]))signal.Set();
   if(!parent.WaitForExit(60000))throw new IOException("The loader is still busy. Update deferred.");
   while(Sessions.GameRunning())Thread.Sleep(1000);
   ReplaceFile(AppPaths.Executable,target,args[3]);replaced=true;
   string signalName="Local\\AtelierUpdated-"+Guid.NewGuid().ToString("N");
   using var healthy=new EventWaitHandle(false,EventResetMode.ManualReset,signalName);
   var start=new ProcessStartInfo(target){UseShellExecute=false,CreateNoWindow=true};start.ArgumentList.Add("--update-confirm");start.ArgumentList.Add(signalName);
   using(var opened=Process.Start(start)){
    if(!healthy.WaitOne(45000)){
     if(!opened.HasExited){opened.Kill();opened.WaitForExit(10000);}
     throw new IOException("The new loader did not open successfully. Restoring the previous version.");
    }
   }
   // Finish updating the independent game-folder copy even if the user closes
   // the reopened GUI immediately. A newly started game always gets to finish.
   if(!String.IsNullOrEmpty(args[4])&&Startup.Installed(args[4])){
    try{
     while(Sessions.GameRunning())Thread.Sleep(1000);
     for(int attempt=0;attempt<30;attempt++){
      string worker=Path.Combine(Startup.Folder(args[4]),"AtelierModLoader.exe");
      if(File.Exists(worker)&&Storage.Hash(worker)==args[3])break;
      try{Startup.Install(args[4]);break;}catch(IOException)when(attempt<29){Thread.Sleep(500);}
     }
    }catch(Exception error){Log("Installed loader refresh deferred: "+error.Message);}
   }
   if(File.Exists(backup))File.Delete(backup);
   if(File.Exists(Pending))File.Delete(Pending);
   Log("Loader update installed successfully.");return 0;
  }catch(Exception error){
   Log("Update: "+error.Message);
   if(replaced&&File.Exists(backup)){
    try{File.Move(backup,target,true);Process.Start(new ProcessStartInfo(target){UseShellExecute=false,CreateNoWindow=true});}catch(Exception restore){Log("Update recovery: "+restore.Message);}
   }
   return 1;
  }
 }
 public static void Confirm(string name){try{using var signal=EventWaitHandle.OpenExisting(name);signal.Set();}catch(WaitHandleCannotBeOpenedException){}}
 public static void SelfTest(string root){
  string folder=Path.Combine(root,"Updater");Directory.CreateDirectory(folder);
  string target=Path.Combine(folder,"AtelierModLoader.exe"),source=Path.Combine(folder,"new.exe");
  File.WriteAllText(target,"original loader");File.WriteAllText(source,"updated loader");string hash=Storage.Hash(source);
  bool rejected=false;try{ReplaceFile(source,target,new string('0',64));}catch(IOException){rejected=true;}
  if(!rejected||File.ReadAllText(target)!="original loader"||File.Exists(target+".update-backup"))throw new Exception("Update checksum failure did not preserve the current app.");
  ReplaceFile(source,target,hash);
  if(File.ReadAllText(target)!="updated loader"||File.ReadAllText(target+".update-backup")!="original loader")throw new Exception("Update replacement/backup failed.");
  File.Move(target+".update-backup",target,true);if(File.ReadAllText(target)!="original loader")throw new Exception("Update rollback failed.");
  var asset=new ReleaseAsset{name="AtelierModLoader.exe",digest="sha256:"+hash,size=100,browser_download_url="https://github.com/tanner02/atelier-mod-loader/releases/download/v0.4.0/AtelierModLoader.exe",updated_at=DateTime.UtcNow.ToString("O")};
  var release=new LoaderRelease{tag_name="v0.4.0",assets=new[]{asset}};
  if(EligibleHash(release,new Version(0,3,0),DateTime.UtcNow)!=hash)throw new Exception("New update was not selected.");
  release.tag_name="v0.2.0";if(EligibleHash(release,new Version(0,3,0),DateTime.MinValue)!=null)throw new Exception("Updater allowed a downgrade.");
  release.tag_name="v0.3.0";if(EligibleHash(release,new Version(0,3,0),DateTime.UtcNow.AddMinutes(1))!=null)throw new Exception("Updater selected an old same-version asset.");
  if(EligibleHash(release,new Version(0,3,0),DateTime.UtcNow.AddMinutes(-1))!=hash)throw new Exception("Same-version hotfix was not selected.");
  asset.browser_download_url="https://example.com/AtelierModLoader.exe";if(EligibleHash(release,new Version(0,3,0),DateTime.MinValue)!=null)throw new Exception("Updater accepted an unrelated download host.");
 }
}
}
