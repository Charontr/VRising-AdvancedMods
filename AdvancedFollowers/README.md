# AdvancedFollowers

Capture spirits, equip companions and manage a spirit vault.

**Version:** `1.7.2`

**Target:** V Rising · BepInEx 6 IL2CPP · .NET 6

Provides a spirit vault, companion equipment, combat stances, capture filters, ascension, blood blessings, synergies and vault duties.

## Changes in 1.7.2

- Each spirit keeps persistent expedition loot in its own duty bag, including offline rewards. Loot is no longer delivered automatically to the player.
- Open the inventory's **Duty bag** view to collect individual resources or collect all. Items that do not fit stay with the spirit; equipment access remains available.
- Ending or changing an assignment preserves stored loot. Spirits with stored loot or active duties cannot be deleted or sacrificed in fusion.
- Spirits on any assignment, including castle work, cannot be summoned. A rejected summon leaves the current companion intact.
- Includes the 1.7.1 V Blood companion rescue fix.

Transfers are saved before delivery. Ambiguous interrupted transfers remain marked as pending instead of being automatically repeated; these require manual reconciliation to avoid duplicate items.

**Verification:** clean actual-reference Release build; 1,719 cargo/duty checks and 45 rescue checks passed with native game boundaries mocked. Live gameplay and native UI were not tested.

## Installation and setup

See the repository's [installation, language and build guide](../README.md). Download only the modules you intend to use. Back up saves and configuration before updating.

The gameplay/recording engine runs on the server. Client-side components support local-server integration and, where implemented, UI or feedback.

## English and Turkish

Set `[Localization] Language` to `auto`, `en` or `tr` in this mod's BepInEx configuration. Restart the relevant process to apply the change.

## Building this project

The project file is `AdvancedFollowers.csproj`. Supply local BepInEx core and game interop reference directories as described in the root build guide. These dependencies are intentionally not redistributed here.

## Reporting problems

Include the mod version, game/BepInEx versions, client/server setup, reproduction steps and sanitized logs. Never attach credentials, full telemetry exports or unredacted player data.
