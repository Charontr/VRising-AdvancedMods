# V Rising Advanced Mods

A modular collection of V Rising mods for BepInEx 6 IL2CPP, with English and Turkish support.

[Download the latest release](https://github.com/Charontr/VRising-AdvancedMods/releases/latest) · [Browse the source](https://github.com/Charontr/VRising-AdvancedMods) · [Report an issue](https://github.com/Charontr/VRising-AdvancedMods/issues)

Each mod lives in its own project folder and builds into its own DLL. This repository is dedicated to V Rising; unrelated projects do not belong here.

## Mods

| Project | Version | Purpose |
| --- | --- | --- |
| [AdvancedAssist](AdvancedAssist/README.md) | `1.3.0` | Automatic event recording and prefab catalog exports for mod development. |
| [AdvancedBosses](AdvancedBosses/README.md) | `1.3.0` | Tiered V Blood scaling, roaming mini-bosses and Nemesis encounters. |
| [AdvancedFollowers](AdvancedFollowers/README.md) | [1.7.2](https://github.com/Charontr/VRising-AdvancedMods/releases/tag/advancedfollowers-v1.7.2) | Capture spirits, equip companions and manage persistent per-spirit duty bags. |
| [AdvancedLevelHUD](AdvancedLevelHUD/README.md) | `1.7.0` | A client-side mastery codex and configurable progression HUD. |
| [AdvancedLevelSystem](AdvancedLevelSystem/README.md) | `1.10.0` | Gathering, crafting, combat and form mastery across 40 branches. |
| [AdvancedLoot](AdvancedLoot/README.md) | `1.3.0` | Region-aware world chest balancing and contextual loot rewards. |

## Requirements

- V Rising with a compatible BepInEx 6 IL2CPP installation.
- For building from source: the .NET 6 SDK and locally generated BepInEx/game interop references.
- Client and server mod versions should match when both sides are installed.

The current sources target `net6.0`. Game and BepInEx updates can change interop APIs; compatibility with every game build is not guaranteed.

## Installation

1. Back up your saves and existing mod configuration.
2. Download the desired mod ZIP from this repository's Releases section when a release is available.
3. Close the game/server before replacing installed DLLs.
4. Extract the ZIP into the appropriate V Rising installation root, preserving its folder structure.
5. Start the game/server to create or load configuration files.

`AdvancedLevelHUD` is client-only and displays data produced by `AdvancedLevelSystem`. Gameplay logic in the other mods runs on the server; a solo/local game also has a server process. Their client components provide UI, feedback or local-server integration. For dedicated-server deployment, install the gameplay mods on the server and the required UI/feedback components on the client separately. Do not install the HUD on a dedicated server.

Packages use `BepInEx/plugins` for client components and, where applicable, `BepInEx_Server/plugins` for this collection's local-server setup. A standalone dedicated server normally uses its own `BepInEx/plugins` folder instead.

The projects have no required cross-mod DLL dependencies. To use the mastery HUD meaningfully, also run AdvancedLevelSystem. Optional integrations do not make the whole collection mandatory.

## Language

Each mod's BepInEx configuration includes:

```ini
[Localization]
Language = auto
```

Supported values:

| Value | Behavior |
| --- | --- |
| `auto` | Uses English for an English system UI locale; otherwise falls back to Turkish. |
| `en` | English. |
| `tr` | Turkish. |

AdvancedLevelHUD and AdvancedFollowers also include a language selector in their settings UI. Restart the relevant process after changing a language setting. Server-generated chat uses the server's selected language. AdvancedFollowers re-localizes its generated snapshot UI text for the client.

Existing configuration identifiers, saved progression keys, internal UI commands and custom names remain unchanged. Native game names and saved custom names are not globally rewritten.

## Commands

- Mastery: `!level`, `!level lumberjack`, `!level cavalry`. Existing `!seviye`, `!lvl` and `!als` aliases remain available; `.` prefixes are also supported.
- Spirits: `.spirit`, `.spirit summon 1`, `.spirit dismiss`, `.spirit filter vblood`, `.spirit filter reset`. Existing `.ruh` and `.af` aliases remain available; `!` prefixes are also supported.

Module configuration files contain the gameplay and recording settings for each mod.

## Build from source

Game binaries and generated interop assemblies are not included in the source repository. Use references generated from your own compatible installation; do not upload proprietary game assemblies.

From PowerShell in the repository root:

```powershell
.\Build.ps1 -GameRoot "C:\Path\To\VRising"
```

The script builds all six projects, creates installation ZIPs in `Artifacts`, and writes SHA-256 checksums. It does not install mods, launch applications or restart the game/server. Generated build outputs and local dependencies are excluded from version control.

To build one module directly:

```powershell
dotnet build .\AdvancedLevelSystem\AdvancedLevelSystem.csproj -c Release `
  -p:BepInExCoreDir="C:\Path\To\VRising\BepInEx\core" `
  -p:InteropDir="C:\Path\To\VRising\BepInEx\interop"
```

## Validation and limitations

All six current Release builds completed with zero compiler warnings and zero errors against the local reference set. Localization/configuration tests and catalog, command-query, number-formatting and snapshot checks passed. Some checks use game-boundary doubles. These results are not in-game or multiplayer validation, and no gameplay compatibility guarantee is implied.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Keep changes scoped to the relevant mod and include both English and Turkish user-facing text. Do not include credentials, bridge connection details, telemetry, saves, player identifiers or proprietary dependencies in commits or issue attachments.

V Rising is a game by Stunlock Studios. This is an independent mod collection, not an official Stunlock Studios product.
