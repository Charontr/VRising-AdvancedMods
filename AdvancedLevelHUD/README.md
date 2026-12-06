# AdvancedLevelHUD

A client-side mastery codex and configurable progression HUD.

**Version:** `1.7.0`  
**Target:** V Rising · BepInEx 6 IL2CPP · .NET 6

Displays AdvancedLevelSystem progression through a mastery codex and HUD ribbons. Includes tracking, focus/reset controls and appearance settings. This mod displays progression; it does not implement the leveling system.

## Installation and setup

See the repository's [installation, language and build guide](../README.md). Download only the modules you intend to use. Back up saves and configuration before updating.

This is a client-only display module. AdvancedLevelSystem supplies the progression data. Do not install this DLL on a dedicated server.

## English and Turkish

Set `[Localization] Language` to `auto`, `en` or `tr` in this mod's BepInEx configuration. Restart the relevant process to apply the change.

## Building this project

The project file is `AdvancedLevelHUD.csproj`. Supply local BepInEx core and game interop reference directories as described in the root build guide. These dependencies are intentionally not redistributed here.

## Reporting problems

Include the mod version, game/BepInEx versions, client/server setup, reproduction steps and sanitized logs. Never attach credentials, full telemetry exports or unredacted player data.
