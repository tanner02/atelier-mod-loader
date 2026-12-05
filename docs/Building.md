# Building

For development, install the .NET 10 SDK on Windows x64, then run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File src/AtelierModLoader/Build.ps1
```

The result is `outputs/Atelier-Mod-Loader/AtelierModLoader.exe`, a self-contained Windows GUI application. .NET, Windows Desktop support, and the Character Menu activator are included in the single EXE. End users do not need an SDK, a .NET installation, or PowerShell.

## Nexus edition

To reproduce a submitted Nexus build, check out the **exact source commit included in the ZIP's README**, rather than a release tag. The Nexus source branch contains a tracked `.nexus-edition` marker. From that checkout, run the same Windows x64 .NET 10 SDK build command above. The marker excludes the updater source and compiles out its UI and startup paths. The executable is self-contained and does not check for or download updates. Download newer Nexus builds manually.

GitHub Actions merges `main` into `nexus` without force-pushing, builds the result, and runs its self-test before publishing the branch and upload-ready ZIP. Download the `nexus-upload` artifact and extract it once; submit the ZIP inside it, not the outer Actions archive. That ZIP contains the EXE, notices, and a README with pinned source and build links. It contains no mod-package ZIP. Build timestamps mean separate builds need not have identical hashes.

## Runtime and tests

Character Menu activation runs as compiled C# inside the hidden session worker. In the regular GitHub edition only, updates come from this repository's releases, verify the asset's SHA-256, wait for a safe idle state, and replace the app using a hidden helper. The helper keeps a backup until the updated app confirms it opened successfully. Same-version asset replacements are supported, and older assets cannot downgrade newer local builds.

Normal game launches use a read-only overlay. The worker validates enabled mods and writes a per-process path map; the startup proxy installs native hooks before the game entry point. Exact mapped file opens and metadata queries resolve to extracted library files, including asynchronous and memory-mapped reads. Unmapped paths use the original filesystem. This does not merge directory listings or conflicting bundles. The older swap/recovery routines remain for legacy recovery and isolated compatibility fixtures.

Native hooks use the bundled MinHook 1.3.4 x64 release from [TsudaKageyu/minhook](https://github.com/TsudaKageyu/minhook/releases/tag/v1.3.4). The DLL is embedded in the EXE, installed privately beside the worker, and covered by the included notices. Rebuilding the startup proxy still uses WSL clang/lld; the MinHook dependency is already supplied.

The native game fixture covers case-insensitive paths, directory-handle-relative opens, file sizes, asynchronous reads, memory mapping, and mod-only files absent from the game directory. The host checks originals while the fixture is running and verifies that redirected sessions create no swap journal.

`tests/native-selector/test_pages.py` uses Python with Unicorn to exercise the actual packed character-name traversal and menu navigation. Run it at base zero and with `0x140000000` as an argument. Each run checks 2,066 selector cases and all displayed page strings, including Mu Seqstanse and subsequent characters.

`tests/native-selector/test_weapons.py` exercises the shipped weapon visibility, equipment query, attachment, and Windows calling convention in 126 cases. `test_grips.py` covers 260 field/battle, standing/running, two-hand, visibility, suppression, and grip cases. Run each without arguments for this source tree, or pass a source directory followed by `0x140000000` to test relocation. Both tests read the actual shipped payload and clobber volatile registers at native call boundaries.

The weapon hooks leave Rias, Slade, and battle actors on the original path. Guest smash props remain visible until the swing timer expires. Corneria is weaponless; Lara loads her umbrella; Wilbell's broom attaches to the standard weapon hand. The equipment pass handles skill props, embedded weapons, offhand suppression, and standing/running grip corrections. Plachta's book attaches to her body right hand via the shoulder branch, avoiding the duplicate hand skeleton inside her hidden puppet-arm weapon, and uses its own grip rotation. Izana keeps only her right-hand weapon. Native code and relocation metadata are embedded in `support/runtime/selector.bin` and `layout.json`; both framed equipment helpers include Windows unwind metadata.

The source includes the prebuilt x64 startup proxy at `src/AtelierModLoader/native/version.dll`. To rebuild it, run `native/Build.py` with Windows Python and WSL containing `clang`, `lld-link`, and `llvm-dlltool-21`. Then run `Build.ps1` again. The native build also creates a small game fixture used for startup testing.

The existing import/recovery checks can be run with:

```powershell
Start-Process outputs/Atelier-Mod-Loader/AtelierModLoader.exe -ArgumentList '--self-test' -Wait
Get-Content outputs/Atelier-Mod-Loader/self-test-result.txt
```

The self-test uses a separate temporary directory. Optional further arguments are the compatible Character Menu ZIP, a managed test-game EXE, the native test-game EXE, and an updater-parent fixture EXE. These exercise package compatibility, normal game process lifecycles, and hidden EXE replacement with health confirmation. No installed game is needed for fixture checks.

Bundled runtime license notices are embedded in the EXE and available by right-clicking **View log**, or in [ThirdPartyNotices.txt](../src/AtelierModLoader/ThirdPartyNotices.txt).
