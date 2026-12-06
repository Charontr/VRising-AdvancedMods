# AdvancedAssist

Automatic event recording and prefab catalog exports for mod development.

**Version:** `1.3.0`  
**Target:** V Rising · BepInEx 6 IL2CPP · .NET 6

A development-oriented recorder for player-related combat, gathering, inventory and blood events. Recording options are configurable. Event files can contain player identifiers; review them before sharing.

## Installation and setup

See the repository's [installation, language and build guide](../README.md). Download only the modules you intend to use. Back up saves and configuration before updating.

The gameplay/recording engine runs on the server. Client-side components support local-server integration and, where implemented, UI or feedback.

## English and Turkish

Set `[Localization] Language` to `auto`, `en` or `tr` in this mod's BepInEx configuration. Restart the relevant process to apply the change.

## Building this project

The project file is `AdvancedAssist.csproj`. Supply local BepInEx core and game interop reference directories as described in the root build guide. These dependencies are intentionally not redistributed here.

## Reporting problems

Include the mod version, game/BepInEx versions, client/server setup, reproduction steps and sanitized logs. Never attach credentials, full telemetry exports or unredacted player data.
