# Mod packages and settings

Import a ZIP containing `atelier-mod.json` and a `files` directory. A single wrapper directory is allowed. Files are unpacked and verified once when imported; launches use the extracted library, not the original ZIP.

The loader supports Resleriana RW PC StreamingAssets replacements. Runtime code in an imported package is never executed. Character Menu uses the loader's bundled, verified runtime.

## Manifest

```json
{
  "name": "Example recolor",
  "version": "1.0",
  "game": "resleriana-rw-pc",
  "options": [
    {
      "key": "color",
      "label": "Color",
      "type": "choice",
      "defaultValue": "Blue",
      "choices": ["Blue", "Red"]
    }
  ],
  "files": [
    {
      "path": "AtelierReslerianaRW_Data/StreamingAssets/example.bundle",
      "source": "variants/blue.bundle",
      "sha256": "REPLACE_WITH_THE_64_CHARACTER_SHA256_OF_BLUE_BUNDLE",
      "when": { "color": "Blue" }
    },
    {
      "path": "AtelierReslerianaRW_Data/StreamingAssets/example.bundle",
      "source": "variants/red.bundle",
      "sha256": "REPLACE_WITH_THE_64_CHARACTER_SHA256_OF_RED_BUNDLE",
      "when": { "color": "Red" }
    }
  ]
}
```

Put the source files at `files/variants/blue.bundle` and `files/variants/red.bundle`. The example names and checksum placeholders must be replaced with actual assets and hashes. `path` is the game-relative replacement target; `source` is relative to the package's `files` directory. Omit `source` to use the target path inside `files`, as in earlier manifests.

`when` is optional. Every condition in it must match the saved setting value, or the option's default when no value is saved. Multiple variants for the same target must be mutually exclusive: at least one shared condition key must differ between every pair. A setting combination with no selected variant leaves that target unmodified. Unknown keys, invalid choices, overlapping variants, unsafe paths and missing or incorrect checksums are rejected on import.

Changing a setting selects a different extracted source on the next game launch. It does not rewrite, merge, or patch the contents of an asset. All variants are verified on import; selected contributors are verified again at launch.

Setting types:

| Type | Declaration | Saved value |
| --- | --- | --- |
| `bool` | `defaultValue`: `"true"` or `"false"` | `"true"` or `"false"` |
| `choice` | `choices`: nonempty string choices, valid `defaultValue` | One listed choice |
| `number` | Optional finite `min` and `max`; valid `defaultValue` | Invariant decimal string; finite and within bounds |
| `text` | String `defaultValue` | Text up to 4096 characters |

Settings keys are unique and case sensitive. Manifests may declare up to 128 options. Package-provided user settings, enabled status and priority are not imported; each import starts with defaults and a neutral priority.

The verified legacy Character Menu package can declare its version and the same `options` array in `mod/mod-options.json`. Character Menu 2.2 includes `mod/combat/` manifests and assets, requires loader 0.5.1 or later, and installs that data into its own library folder. Its `combat-follow-r3` boolean enables the combat appearance feature; the package sets its default to `"true"`. The loader renders this through its generic settings controls. Saved `"false"` disables combat replacement while keeping field selection. Changes apply on the next launch and are included in profiles. Packages cannot supply executable runtime code.

## Compatibility

An optional `compatibility` object can restrict supported game builds:

```json
{
  "compatibility": {
    "native_sha256": ["REPLACE_WITH_ACTUAL_GAMEASSEMBLY_DLL_SHA256"],
    "metadata_sha256": ["REPLACE_WITH_ACTUAL_GLOBAL_METADATA_DAT_SHA256"],
    "game_version": "EXACT_EXE_FILE_VERSION"
  }
}
```

Omit any unused field. Each provided hash array accepts one to 32 actual SHA-256 values. Native hashes check `GameAssembly.dll`; metadata hashes check `AtelierReslerianaRW_Data/il2cpp_data/Metadata/global-metadata.dat`. `game_version` checks the executable's Windows file version exactly. Mismatches block launch rather than guessing compatibility. An asset mod with no declaration is reported as unverified, not known incompatible. Individual file entries may also specify `original_sha256` to require an exact original asset.

Character Menu's bundled native and metadata checks remain mandatory regardless of package declarations.

## Conflicts and priority

The highest-priority mod is shown first in the library and wins overlapping replacement files. Equal priorities have a deterministic name/ID tie break. Matching bytes at the same target are combined automatically. Different replacements require the user to review and accept the current conflict list before launch. The approval includes the overlapping paths, contributor IDs, order and replacement hashes. Changing any of these requires approval again. Selecting variants can therefore change the conflict list.

All selected contributors are checksum- and baseline-validated, including lower-priority files that will be shadowed. Priority chooses entire replacement files; it cannot merge two mods' changes within an asset bundle or catalog.

## Profiles

A saved profile stores mod IDs, enabled status, priorities and deep copies of settings. It also retains conflict approval when the current conflict set was approved. Applying a profile disables mods added since the snapshot. If an enabled mod has been removed from the library, application stops without changing the current selection. The built-in Vanilla profile disables all mods without uninstalling them or deleting settings.

Profiles and settings live in the local loader library. Switching profiles and changing options apply to the next normal game launch. They do not alter an already running session.
