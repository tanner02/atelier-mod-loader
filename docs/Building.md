# Building

On Windows x64 with .NET Framework 4.8 installed:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File src/AtelierModLoader/Build.ps1
```

The result is `outputs/Atelier-Mod-Loader/AtelierModLoader.exe`. Runtime support and DPI configuration are embedded in the EXE.

The source includes the prebuilt x64 startup proxy at `src/AtelierModLoader/native/version.dll`. To rebuild it, run `native/Build.py` with Windows Python and WSL containing `clang`, `lld-link`, and `llvm-dlltool-21`. Then run `Build.ps1` again. The native build also creates a small game fixture used for startup testing.

The existing import/recovery checks can be run with:

```powershell
Start-Process outputs/Atelier-Mod-Loader/AtelierModLoader.exe -ArgumentList '--self-test' -Wait
Get-Content outputs/Atelier-Mod-Loader/self-test-result.txt
```

The self-test uses a separate temporary directory. Optional further arguments are the compatible Character Menu ZIP, a managed test-game EXE, and the native test-game EXE; these exercise package compatibility and full process lifecycles. No installed game is needed for the fixture checks.
