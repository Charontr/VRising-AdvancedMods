# AdvancedBosses

Tiered V Blood scaling, roaming mini-bosses and Nemesis encounters.

**Version:** `1.3.0`  
**Target:** V Rising · BepInEx 6 IL2CPP · .NET 6

Adds configurable V Blood scaling, patrol mini-boss promotions and a Nemesis system for creatures that defeat players.

## Installation and setup

See the repository's [installation, language and build guide](../README.md). Download only the modules you intend to use. Back up saves and configuration before updating.

The gameplay/recording engine runs on the server. Client-side components support local-server integration and, where implemented, UI or feedback.

## English and Turkish

Set `[Localization] Language` to `auto`, `en` or `tr` in this mod's BepInEx configuration. Restart the relevant process to apply the change.

## Building this project

The project file is `AdvancedBosses.csproj`. Supply local BepInEx core and game interop reference directories as described in the root build guide. These dependencies are intentionally not redistributed here.

## Reporting problems

Include the mod version, game/BepInEx versions, client/server setup, reproduction steps and sanitized logs. Never attach credentials, full telemetry exports or unredacted player data.
