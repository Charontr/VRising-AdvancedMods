# Contributing

## Scope

This repository contains only the six V Rising Advanced Mods. Keep unrelated projects in separate repositories. Use a focused branch and pull request for each change.

## Development

1. Install a compatible .NET SDK and generate BepInEx interop references from your own game installation.
2. Run the root `Build.ps1` script, or build a single project with explicit `BepInExCoreDir` and `InteropDir` properties.
3. Verify the affected module and report exactly what was tested. Compiler success is not a gameplay test.

## Localization

Keep English and Turkish text consistent. Preserve composite-format placeholder indices and format specifiers, rich-text tags, configuration keys, saved identifiers and command protocols. English translations are embedded from each project's `English.json`; Turkish source strings provide the fallback.

Language selection takes effect after process restart. Avoid initializing translated static catalogs before language configuration is loaded.

## Safety

Do not commit credentials, bridge URLs/tokens, local agent instructions, telemetry, saves, player identifiers, generated assemblies or proprietary game references. Sanitize logs and screenshots before attaching them to issues.

Do not silently change progression behavior as part of a translation or UI-only change. Include a migration strategy whenever persisted data must change.
