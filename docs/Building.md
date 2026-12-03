# Building

For development, install the .NET 10 SDK on Windows x64, then run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File src/AtelierModLoader/Build.ps1
```

The result is `outputs/Atelier-Mod-Loader/AtelierModLoader.exe`, a self-contained Windows GUI application. .NET, Windows Desktop support, and the Character Menu activator are included in the single EXE. End users do not need an SDK, a .NET installation, or PowerShell.

Character Menu activation runs as compiled C# inside the hidden session worker. Updates come from this repository's releases, verify the asset's SHA-256, wait for a safe idle state, and replace the app using a hidden helper. The helper keeps a backup until the updated app confirms it opened successfully. Same-version asset replacements are supported, and older assets cannot downgrade newer local builds.

The source includes the prebuilt x64 startup proxy at `src/AtelierModLoader/native/version.dll`. To rebuild it, run `native/Build.py` with Windows Python and WSL containing `clang`, `lld-link`, and `llvm-dlltool-21`. Then run `Build.ps1` again. The native build also creates a small game fixture used for startup testing.

The existing import/recovery checks can be run with:

```powershell
Start-Process outputs/Atelier-Mod-Loader/AtelierModLoader.exe -ArgumentList '--self-test' -Wait
Get-Content outputs/Atelier-Mod-Loader/self-test-result.txt
```

The self-test uses a separate temporary directory. Optional further arguments are the compatible Character Menu ZIP, a managed test-game EXE, the native test-game EXE, and an updater-parent fixture EXE. These exercise package compatibility, normal game process lifecycles, and hidden EXE replacement with health confirmation. No installed game is needed for fixture checks.

Bundled runtime license notices are embedded in the EXE and available by right-clicking **View log**, or in [ThirdPartyNotices.txt](../src/AtelierModLoader/ThirdPartyNotices.txt).
