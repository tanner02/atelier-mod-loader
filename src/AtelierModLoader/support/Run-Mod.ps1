param([string]$GamePath,[switch]$AttachOnly,[int]$WaitSeconds=600)
$ErrorActionPreference='Stop'
function HashFile([string]$p){$s=[IO.File]::OpenRead($p);$h=[Security.Cryptography.SHA256]::Create();try{[BitConverter]::ToString($h.ComputeHash($s)).Replace('-','').ToLowerInvariant()}finally{$h.Dispose();$s.Dispose()}}
function HexBytes([string]$s){$b=New-Object byte[] ($s.Length/2);for($i=0;$i -lt $b.Length;$i++){$b[$i]=[Convert]::ToByte($s.Substring($i*2,2),16)};return ,$b}
try{
 $SupportRoot=$PSScriptRoot
 if([IO.File]::Exists((Join-Path $PSScriptRoot '_ReslerianaCharacterMenuPC/build.json'))){$SupportRoot=Join-Path $PSScriptRoot '_ReslerianaCharacterMenuPC';if(-not $GamePath){$GamePath=$PSScriptRoot}}
 $build=Get-Content -LiteralPath (Join-Path $SupportRoot 'build.json') -Raw|ConvertFrom-Json
 if(-not $GamePath){$GamePath=$build.default_game_path};if(-not $GamePath){$GamePath=(Read-Host 'Game install folder containing AtelierReslerianaRW.exe').Trim().Trim([char]34);if(-not $GamePath){throw 'No game folder entered'}};$GamePath=[IO.Path]::GetFullPath($GamePath).TrimEnd('\','/')
 if((HashFile (Join-Path $GamePath 'GameAssembly.dll')) -ne $build.native_sha256){throw 'The original GameAssembly.dll is required. Restore the previous disk-patched version before enabling this runtime port.'}
 if((HashFile (Join-Path $GamePath $build.metadata_path)) -ne $build.metadata_sha256){throw 'Unsupported PC build.'}
 $manifest=Get-Content -LiteralPath (Join-Path $SupportRoot 'payload-manifest.json') -Raw|ConvertFrom-Json
 foreach($r in $manifest){if((HashFile (Join-Path $GamePath $r.path)) -ne $r.sha256){throw ('Character assets are not installed or differ: '+$r.path+'. Close the game and run Install.cmd first.')}}
 foreach($r in $build.runtime_files){if((HashFile (Join-Path $SupportRoot $r.path)) -ne $r.sha256){throw ('Runtime package checksum mismatch: '+$r.path)}}
 Add-Type -Path (Join-Path $SupportRoot 'runtime/ReslerianaRuntime.cs')
 $deadline=(Get-Date).AddSeconds($WaitSeconds);$announced=$false;$started=$false;$game=$null;$module=$null
 while((Get-Date) -lt $deadline){
  $game=Get-Process -Name AtelierReslerianaRW -ErrorAction SilentlyContinue|Where-Object {$_.Path -and [IO.Path]::GetDirectoryName($_.Path).Equals($GamePath,[StringComparison]::OrdinalIgnoreCase)}|Select-Object -First 1
  if(-not $game -and -not $started -and -not $AttachOnly){
   $exe=Join-Path $GamePath 'Launcher.exe';if(-not [IO.File]::Exists($exe)){$exe=Join-Path $GamePath 'AtelierReslerianaRW.exe'}
   Start-Process -FilePath $exe -WorkingDirectory $GamePath;$started=$true
  }
  if($game){$module=$game.Modules|Where-Object ModuleName -eq GameAssembly.dll|Select-Object -First 1;if($module -and [ReslerianaRuntime]::FieldReady($game.Id,$module.BaseAddress.ToInt64(),[long]$build.field_manager_type_rva)){break}}
  if(-not $announced){Write-Host 'Waiting for free roam. Load your save or start a game; leave this window open.';$announced=$true}
  Start-Sleep -Milliseconds 500
 }
 if(-not $game -or -not $module -or -not [ReslerianaRuntime]::FieldReady($game.Id,$module.BaseAddress.ToInt64(),[long]$build.field_manager_type_rva)){throw 'Timed out waiting for free roam. Launch the game normally, enter free roam, then run Enable-Mod.cmd -AttachOnly.'}
 $x=Get-Content -LiteralPath (Join-Path $SupportRoot 'runtime/layout.json') -Raw|ConvertFrom-Json
 $records=[Collections.Generic.List[uint32]]::new();foreach($r in $x.runtime_functions_relative){foreach($v in $r){$records.Add([uint32]$v)}}
 $hooks=[Collections.Generic.List[long]]::new();$original=[Collections.Generic.List[byte[]]]::new();$templates=[Collections.Generic.List[byte[]]]::new()
 foreach($r in $x.patches){$hooks.Add([long]$r.rva);$original.Add((HexBytes $r.before));$templates.Add((HexBytes $r.after))}
 $code=[IO.File]::ReadAllBytes((Join-Path $SupportRoot 'runtime/selector.bin'))
 $address=[ReslerianaRuntime]::Activate($game.Id,$module.BaseAddress.ToInt64(),[long]$x.new_rva,$code,[int[]]$x.external_rel32_fixups,$records.ToArray(),$hooks.ToArray(),$original.ToArray(),$templates.ToArray())
 if((HashFile (Join-Path $GamePath 'GameAssembly.dll')) -ne $build.native_sha256){throw 'Unexpected disk DLL change detected.'}
 Write-Host 'Character selector enabled. Press R3. The original DLL on disk is unchanged.' -ForegroundColor Green
 Write-Host 'Use Enable-Mod.cmd each time you launch the game. Re-enabling this version is a checked no-op.'
 exit 0
}catch{Write-Host ('ERROR: '+$_.Exception.Message) -ForegroundColor Red;exit 1}
