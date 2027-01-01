# Stat The Relics

![Stat The Relics mod image](./StatTheRelics.png)

Stat The Relics displays live and historical stat counters for relics in Slay the Spire 2. It appends usage data to relic tooltips and saves that data alongside run saves and run history.

This branch builds **1.0.13**. See [GitHub Releases](https://github.com/Lei-Tin/StatTheRelics/releases) for published packages.

[Steam Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3750161122)

## Changes in 1.0.13

- Older runs use the familiar relic tooltip layout when the saved fields fit. If a relic has changed, the tooltip shows the recorded values and leaves missing counters out.
- Gold labels show which mod or game versions differ, with arrows from the saved version to the current one.
- Older tooltips hide Flashes when more specific stats are available. New saves no longer add an extra Flashes counter to those relics.

## Changes in 1.0.12

- Tungsten Rod, The Boot and Beating Remnant count whole HP changes when damage resolves. Previews and repeated calculations do not add to the counters.
- Happy Flower and Fake Happy Flower track net energy gained on their active turn. Targeted flashes count once.
- Fiddle tracks extra draws and the number of cards in requests it blocked. Other draw blockers get no credit on Fiddle.
- Relic previews skip owner lookups on immutable models. Run History preserves recorded zeros and hides missing player entries.
- Selecting a saved run loads its stats once and clears stale data when no stats were saved. Existing history files keep their recorded totals.

## Features

- Tracks per-relic counters, including relic-specific effects that are more useful than simple activation counts.
- Keeps each player's relic counters separate in multiplayer runs.
- Appends formatted stats directly to relic tooltips during an active run.
- Restores saved stats when continuing a run or viewing run history.
- Follows the game's language automatically, with English and Simplified Chinese included.
- Stores the mod version and game build in each sidecar snapshot.
- Keeps older stats readable after a mod or game update, with a short version warning below the numbers.

## Installation

### Steam Workshop (recommended)

1. Subscribe on the [Steam Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3750161122) and wait for Steam to finish downloading it.
2. Launch Slay the Spire 2. If the game asks to load Mods or restart, accept the prompt.
3. Open the **Modding** screen from the main menu's settings (general) screen and make sure **Stat The Relics** is there.
4. Start a new run, then hover a relic to see its counters.

This Mod is standalone and has no third-party Mod dependencies.

### Manual installation

Extract the release so the game directory contains the following layout. Do not place the release zip or the repository source tree directly inside `mods`.

```text
Slay the Spire 2/
└── mods/
    └── StatTheRelics/
        ├── StatTheRelics.dll
        ├── StatTheRelics.pck
        ├── mod_manifest.json
        ├── mod_image.png
        └── localization/
            ├── eng.json
            └── zhs.json
```

Avoid installing both the Workshop and manual copies at the same time; duplicate copies can make it unclear which version the game loaded.

## Usage and compatibility

Install and enable the Mod before starting the run whose statistics you want to track. It cannot reconstruct activations that happened before it was loaded, and old run-history entries created without the Mod have no Stat The Relics snapshot.

Run-history relic tooltips display the saved snapshot for the selected run, including when browsing with Run History Plus. Relic Collection and other compendium-style views intentionally do not show run-specific stats.

Snapshots include the mod version and game build. When versions differ, tooltips use the familiar layout if the saved fields fit. Otherwise they list the saved values, leaving missing counters out. Card and relic names use the current game language. `Flashes` appears only when it is the sole statistic.

### Supported versions

| Game version | Mod version | Support status |
| --- | --- | --- |
| `v0.115.0` | `1.0.13` | Build, Harmony loading and [isolated combat, save and history checks](./Compatibility/Regression115/README.md) passed. |
| `v0.114.0` | `1.0.11` | Build, Harmony loading, and isolated combat and Run History checks passed. |
| `v0.113.1` | `1.0.10` | Build, relic coverage, and Harmony loading passed for this release. |
| `v0.110.1` | `1.0.8` | Supported by the previous release; not retested in this update. |
| `v0.107.1` | `1.0.8` | Supported by the previous release; not retested in this update. |
| Other game versions | — | Not verified; compatibility is not guaranteed. |

Mod `1.0.13` declares a minimum game version of `v0.113.1`. The regression checks for this build used `v0.115.0` in an isolated Godot environment. Earlier game builds were not retested.

Existing patch alternatives and optional hooks handle specific API differences. They do not make this DLL backward-compatible with games that lack its referenced relic types. Use the matching Mod release in the table rather than lowering the manifest's minimum version.

Reading older stats is separate from DLL compatibility. Viewing an old run leaves its saved values unchanged.

The game keeps modded and unmodded saves separately. Switching back to an unmodded launch can therefore show different progress; it does not mean that Stat The Relics deleted a save. Recent game versions copy unmodded progress when creating the modded save for the first time, as described in the official [Major Update #2 notes](https://steamcommunity.com/ogg/2868840/announcements/detail/710026912607505281).

## Troubleshooting

If no counters appear:

1. Confirm **Stat The Relics** is listed in the main menu's settings -> **Modding** screen, then restart the game.
2. Confirm Steam finished downloading the Workshop item and that no second manual copy is installed.
3. Test during an active run by hovering an owned relic; the Relic Collection screen intentionally shows no run counters.
4. The gold labels below older stats show which versions changed. Each arrow points from the saved version to the current one. A build warning can appear when the game changes without a new version number.
5. Update both the game and the Mod. A newly released game or beta update may require a matching Mod update.

## Translation

Translation files live under [localization](./localization). The Mod reads the game's current language code and switches files without requiring a restart.

See the [translation contribution guide](./localization/README.md) for every supported language code, file rules, and the contribution workflow.

## Development

Add or tweak relic-specific formatting by editing a `BaseRelicStats` subclass under [RelicStats/Generated](./RelicStats/Generated) or [RelicStats](./RelicStats).

Relic-specific behavior lives in one Harmony patch group per relic. Shared lifecycle hooks initialize zero-value counters when relics are obtained and provide the generic `Flashes` fallback for unknown or changed relic implementations.

The Mod image source is [StatTheRelics.png](./StatTheRelics.png) at the repository root. Builds stage it into the generated Godot project as `StatTheRelics/mod_image.png`, so STS2 can load `res://StatTheRelics/mod_image.png` from the exported PCK.

## Build

Create `local.props` in the project root:

```xml
<Project>
  <PropertyGroup>
    <!-- Paths -->
    <STS2GamePath>{Game Path}</STS2GamePath>
    <GodotExePath>{Godot.exe Path}</GodotExePath>

    <!-- Mod metadata -->
    <ModName>StatTheRelics</ModName>
    <ModDisplayName>Stat The Relics</ModDisplayName>
    <ModDescription>Displays stats for the various relics found in the spire</ModDescription>
    <ModAuthor>LeiT</ModAuthor>
    <MinGameVersion>0.113.1</MinGameVersion>
  </PropertyGroup>
</Project>
```

The project sets the version in `StatTheRelics.csproj`. Older `ModVersion` values in `local.props` are ignored. Run the following command to install a development build.

```powershell
dotnet build
```

The build generates the Godot project metadata, exports the PCK, copies the DLL, manifest, image, and localization files to the configured STS2 Mod folder, and creates `StatTheRelics_v{$version}.zip`.

## Game Update Checks

`tools/InspectRelics.csproj` validates Harmony targets and checks that every game relic has a generated stats definition. The versioned files under [Compatibility](./Compatibility) also fingerprint normalized relic IL, including async state machines, so implementation changes can be reviewed even when method signatures stay the same.

See the [v0.113.1 compatibility review](./Compatibility/relic-review-v0.113.1.md) for the full change list, affected shared APIs, added relic counters, and validation results.
