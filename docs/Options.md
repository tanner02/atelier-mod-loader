# Mod settings and profiles

Expand **Mod settings** beneath a mod. Changes save automatically and apply when you next launch the game normally with the loader installed. Profiles and file priority are available from the menus beside the profile and each mod.

## Character Menu combat

The current Character Menu package defines a **Use R3 character in battle** checkbox, enabled by default. Untick it to keep normal battle appearances while retaining field character selection. Import the updated ZIP to add this option to an existing installation; its mod ID and profiles are preserved. The choice applies on the next launch and is saved with profiles.

The selected field character carries into the next battle with matching portraits and available combat voices. Rias and Slade selections retain the normal party. Stats and skills remain those of the original party character. Combat appearances have been tested in game with multiple characters; the feature remains experimental.

## Character Menu equipment

Choose a character, then select the equipment used for dungeon smashes:

- **Character equipment (default)** preserves the tested character-specific rules, including Corneria having no weapon and Izana using only her right-hand weapon.
- **Standard rod** loads Rias's field rod instead of the selected character's weapon and hides skill props during the action.
- **No weapon** hides the character's weapon and skill props for field exploration.

Position and rotation adjustments are added to the tested grip. Positions use game units; rotations use degrees. Zero preserves the normal placement. Adjustments apply to standing and running smashes. **Reset placement** clears grip offsets for the current character, retaining its equipment and outfit choices.

Settings affect field exploration, not battle equipment or saved inventory. The game files remain unchanged. The loader prepares a separate runtime configuration for each launch.

These equipment choices have offline native emulation coverage for all 29 selectable characters, including standing/running actions, idle states, field versus battle ownership, relocated allocations, and Windows unwind handling. New custom placements still need an in-game visual check on the character you adjust.

## Character Menu outfits

Rias and Slade have a separate **Outfit** setting:

- **Original outfit** keeps the Character Menu's original model.
- **Use outfit equipped in game** follows the costume selected through the game's normal equipment menu.
- A named costume requests that specific outfit. The loader checks the game's existing ownership data at runtime; unavailable costumes fall back to the original outfit.

Outfit names come from the game's English text. Choices and equipment preferences are saved in profiles and apply on the next launch. The loader does not unlock costumes, change inventory, or edit saved outfit selections. Guest alternate outfits are not enabled yet because their separate animation controllers still need the free-roam additions used by the base models. The new outfit path has offline native and Windows unwind tests; a live visual check remains necessary.

## Built-in HUD controls

The game already lets you turn the tracked quest panel on or off under **Main Menu → Quests**, as documented in [Field Basics](https://www.gamecity.ne.jp/manual/v2QbVHQa/eng/4100.html). **L3** cycles three minimap sizes ([controller controls](https://www.gamecity.ne.jp/manual/v2QbVHQa/eng/2400.html)); the normal options also include minimap rotation.

No additional HUD toggles are included here. The examined PC options metadata does not list clock, button-hint, or global HUD visibility controls; this is a bounded static finding rather than an exhaustive live check.

## Profiles

Profiles store enabled mods, priority, and their settings together. Use **Vanilla** to disable all imported mods, or save a named profile for your preferred setup. Missing enabled mods prevent a partial profile application.

## Conflicts and compatibility

The conflict report shows which enabled mods replace the same asset. Identical replacements can coexist. For different replacements, choose their priority and approve the displayed result before launch. The loader selects complete files; it does not merge conflicting Unity bundles.

Mods can declare supported game versions or native/metadata hashes in their manifest. The Character Menu also retains its exact native build check. An unspecified compatibility declaration is shown as unknown, rather than a guarantee that a mod works.

## Building optional equipment code

The generated `CharacterOptions.Generated.cs` is checked in. Rebuilding the EXE does not need Python. To regenerate the helper, use Python with `keystone-engine` and run `tests/native-selector/build_options.py`. `equipment_template.py` contains the confirmed field helper's assembler template.

For native tests, install `unicorn` in the test Python environment. Set `ATELIER_OPTIONS_TEST_OUTPUT` to an output directory before running the loader's `--self-test`; then pass that directory to `test_options.py` and `test_options_unwind.py`. The tests use the actual C#-generated payloads and do not launch or modify the game.

`build_outfits.py` regenerates `OutfitOptionCode.cs` using `keystone-engine` and `capstone`. `test_outfits.py <export directory>` checks both exported outfit payloads at two module bases and three allocation offsets. `test_outfits_unwind.py <export directory>` checks the combined payload's actual Windows unwind table. `test_outfits_combined.py <export directory> [module base] [allocation offset]` also runs the equipment assertions against the combined outfit/rod configuration. These tests do not run the game.
