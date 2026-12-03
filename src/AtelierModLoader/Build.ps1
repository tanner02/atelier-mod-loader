param([string]$Dotnet='dotnet',[string]$OutputPath)
$ErrorActionPreference='Stop'
if(-not $OutputPath){$OutputPath=Join-Path (Split-Path (Split-Path $PSScriptRoot)) 'outputs/Atelier-Mod-Loader'}
& $Dotnet publish (Join-Path $PSScriptRoot 'AtelierModLoader.csproj') -c Release -r win-x64 --self-contained true -o $OutputPath --nologo
if($LASTEXITCODE -ne 0){throw 'Self-contained publish failed'}
Write-Output (Join-Path $OutputPath 'AtelierModLoader.exe')
