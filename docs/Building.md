# Building

For development, install the .NET 10 SDK on Windows x64, then run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File src/AtelierModLoader/Build.ps1
```

The result is `outputs/Atelier-Mod-Loader/AtelierModLoader.exe`, a self-contained native WinUI 3 application. .NET, the Windows App SDK UI runtime, and the Character Menu activator are included in the single EXE. End users do not need an SDK, a .NET installation, or PowerShell. The build references the WinUI component package instead of the full Windows App SDK feature set.

Character models, portraits, catalogs and other game assets belong to the separate Character Menu ZIP. None are embedded in the loader. Import extracts and verifies these assets once into that mod's library folder; normal launches read them directly. The loader contains only the activator code and its small configuration files. Existing cached character data is migrated into the installed mod without changing its ID, profiles or settings.

Build the data-only mod package separately with Python 3:

```powershell
python packages/character-menu/Build.py --field-package path/to/previous/Resleriana-PC-Character-Menu.zip --output outputs/Resleriana-PC-Character-Menu.zip
```

The field package supplies the verified field assets. Combat data is under `packages/character-menu/combat`; every asset is checked against its manifest. Character Menu 2.2 requires loader 0.5.1 or later. No package scripts or native executables are loaded.

`--ui-test-fixture` opens the Focus interface with an isolated temporary library, disables worker installation, and verifies native checkbox persistence, inline equipment settings, profile switching, themes, minimum-width layout and smooth collapse/reversal. It writes `ui-fixture-result.json` and rendered previews inside that temporary library; it never changes the real mod library or installed game.

## One shared distribution

GitHub and Nexus Mods use the same executable and ZIP. There is no updater code, update checking, downloading or self-replacement in this build. To update, close the game and loader, download the new ZIP, replace `AtelierModLoader.exe`, and reopen it. The imported mod library stays in place; the installed game-folder worker is refreshed from the local executable.

To reproduce a published build, check out the exact source commit included in its ZIP's README and run the build command above. GitHub Actions builds and verifies the main source directly, then creates the shared upload artifact with pinned source and build links. No separate Nexus branch or edition flag is used. Build timestamps mean separate builds need not have identical hashes.

## Runtime and tests

Character Menu activation runs as compiled C# inside the hidden session worker. The application does not contact an update service.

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

The self-test uses a separate temporary directory. Optional further arguments are the compatible Character Menu ZIP, a managed test-game EXE, the native test-game EXE. These exercise package compatibility, normal game process lifecycles, and the native startup/redirection lifecycle. No installed game is needed for fixture checks.

Bundled runtime license notices are embedded in the EXE and available under **Loader settings / Licenses**, or in [ThirdPartyNotices.txt](../src/AtelierModLoader/ThirdPartyNotices.txt).
