# Atelier Mod Loader

**Experimental Windows mod loader. Currently supports Atelier Resleriana: The Red Alchemist & the White Guardian (PC).**

Import mod ZIPs, enable the mods you want, and launch the game normally. The loader does not need to stay open.

## Get started

1. Download **AtelierModLoader.exe** from [Releases](https://github.com/tanner02/atelier-mod-loader/releases).
2. Open it and choose your game folder.
3. Drop a supported mod ZIP into the window, or select **Add ZIP**.
4. Select a mod and use **Enable** or **Disable**.
5. Select **Install loader**, then launch through your usual game shortcut, launcher, or Steam.

The optional **Resleriana-PC-Character-Menu.zip** is available in the first release. It contains only mod assets and loader metadataâ€”import it directly into this loader. After loading your save, press **Right Stick** (controller) or **X** (keyboard) to choose a free-roam character.

Dungeon smashes use the selected character's own equipment where supported, including Lara's umbrella and Wilbell's broom.

ZIPs are extracted once during import. Each launch uses the extracted files. Dark mode is the default; light mode is also available.

Nexus Mods pages: [Atelier Mod Loader](https://www.nexusmods.com/atelierreslerianatheredalchemistthewhiteguardian/mods/6) · [Character Menu](https://www.nexusmods.com/atelierreslerianatheredalchemistthewhiteguardian/mods/5).

## Removing or updating

**Uninstall loader** removes automatic startup and keeps your imported mods.

In the regular GitHub edition, updates are checked automatically when you open the app and every six hours while it stays open. New builds download in the background, verify their checksum, and install themselves when the game is closed and the loader is idle. The app replaces its EXE, reopens, and refreshes the installed loader copy. You can also use **Check updates**.

The Nexus edition has no in-app updater. To update it, close the game and loader, download the new Nexus ZIP, and replace the old EXE. Reopen the loader to refresh the installed worker; your imported mods stay in the library. See [Nexus build instructions](docs/Building.md#nexus-edition).

## Things to know

- Mods load through file redirection. The game reads replacements directly from the extracted mod library; original assets stay untouched, with no copying or restoration on each launch. The original game EXE and GameAssembly.dll are not changed on disk.
- Keep the extracted library available while playing. You can delete the source ZIP after import. Disabling a mod takes effect on the next launch.
- When upgrading from an older file-swap build, the loader can recover any unfinished old session with the game closed.
- Only supported PC asset ZIPs and the compatible Character Menu package work. PS5 packages and unrelated mod-loader formats are unsupported.
- An existing `version.dll` from another loader will cause a conflict. Mods replacing the same file cannot be enabled together.

This is an early experimental release. Please [report issues](https://github.com/tanner02/atelier-mod-loader/issues) with your game version and what happened. **View log** opens the loader log.

[Build from source](docs/Building.md) Â· [Mod package format](docs/Package-Format.txt)
