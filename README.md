# Atelier Mod Loader

**Experimental Windows mod loader. Currently supports Atelier Resleriana: The Red Alchemist & the White Guardian (PC).**

Import mod ZIPs, enable the mods you want, and launch the game normally. The loader does not need to stay open.

## Get started

1. Download **AtelierModLoader.exe** from [Releases](https://github.com/tanner02/atelier-mod-loader/releases).
2. Open it and choose your game folder.
3. Drop a supported mod ZIP into the window, or select **Add ZIP**.
4. Select a mod and use **Enable** or **Disable**.
5. Select **Install loader**, then launch through your usual game shortcut, launcher, or Steam.

The optional **Resleriana-PC-Character-Menu.zip** is available in the first release. It contains only mod assets and loader metadata—import it directly into this loader. After loading your save, press **R3** to choose a free-roam character.

ZIPs are extracted once during import. Each launch uses the extracted files. Dark mode is the default; light mode is also available.

## Removing or updating

**Uninstall loader** removes automatic startup and keeps your imported mods.

Updates are checked automatically when you open the app and every six hours while it stays open. New builds download in the background, verify their checksum, and install themselves when the game is closed and the loader is idle. The app replaces its EXE, reopens, and refreshes the installed loader copy. You can also use **Check updates**.

If you are upgrading from a build without in-app updates, download the new EXE once and select **Install loader**.

## Things to know

- Requires Windows 10/11 x64. .NET is bundled in the EXE; no separate .NET or PowerShell installation is needed. Activation and updates run without terminal windows.
- Original assets are backed up temporarily and restored after the game exits. The original game EXE and GameAssembly.dll are not changed on disk.
- After a power loss or interrupted session, reopen the loader with the game closed so it can recover the original files.
- Only supported PC asset ZIPs and the compatible Character Menu package work. PS5 packages and unrelated mod-loader formats are unsupported.
- An existing `version.dll` from another loader will cause a conflict. Mods replacing the same file cannot be enabled together.
- If you used the old Character Menu installer, run its `Restore.cmd` before switching to this loader.

This is an early experimental release. Please [report issues](https://github.com/tanner02/atelier-mod-loader/issues) with your game version and what happened. **View log** opens the loader log.

[Build from source](docs/Building.md) · [Mod package format](docs/Package-Format.txt)
