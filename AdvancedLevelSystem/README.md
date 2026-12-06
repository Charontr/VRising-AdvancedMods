# AdvancedLevelSystem

Gathering, crafting, combat and form mastery across 40 branches.

**Version:** `1.10.0`  
**Target:** V Rising · BepInEx 6 IL2CPP · .NET 6

Implements server-side progression for gathering, crafting stations, weapon mastery, spell schools, transformations and cavalry. Supports focus, redistribution and floating feedback. AdvancedLevelHUD is optional.

## Installation and setup

See the repository's [installation, language and build guide](../README.md). Download only the modules you intend to use. Back up saves and configuration before updating.

The gameplay/recording engine runs on the server. Client-side components support local-server integration and, where implemented, UI or feedback.

## English and Turkish

Set `[Localization] Language` to `auto`, `en` or `tr` in this mod's BepInEx configuration. Restart the relevant process to apply the change.

## Building this project

The project file is `AdvancedLevelSystem.csproj`. Supply local BepInEx core and game interop reference directories as described in the root build guide. These dependencies are intentionally not redistributed here.

## Reporting problems

Include the mod version, game/BepInEx versions, client/server setup, reproduction steps and sanitized logs. Never attach credentials, full telemetry exports or unredacted player data.
