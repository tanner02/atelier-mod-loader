$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$workspace = Split-Path (Split-Path $project)
$output = Join-Path $workspace 'outputs/Atelier-Mod-Loader'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$support = Join-Path $project 'support'
if(-not (Test-Path -LiteralPath $support)) { $support = Join-Path $workspace 'outputs/Resleriana-PC-Character-Menu/mod' }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$arguments = @('/nologo','/target:winexe','/platform:x64','/optimize+','/utf8output',('/out:'+(Join-Path $output 'AtelierModLoader.exe')),
 '/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Core.dll','/r:System.Web.Extensions.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
foreach ($file in @('build.json','payload-manifest.json','Run-Mod.ps1','runtime/layout.json','runtime/selector.bin','runtime/ReslerianaRuntime.cs')) {
 $arguments += '/resource:'+(Join-Path $support $file)+',support/'+$file
}
$arguments += @(Get-ChildItem -LiteralPath $project -Filter '*.cs' | ForEach-Object FullName)
$arguments += '/resource:'+(Join-Path $project 'native/version.dll')+',bootstrap/version.dll'
$arguments += '/resource:'+(Join-Path $project 'Interface.config')+',interface/config'
$arguments += '/win32manifest:'+(Join-Path $project 'app.manifest')
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
Write-Output (Join-Path $output 'AtelierModLoader.exe')
