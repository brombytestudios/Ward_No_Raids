# Ward No Raids

BepInEx plugin for Valheim: raids (random events) do not start on players who stand inside a ward's radius.

## Features

- Only the server picks raids. A Harmony postfix on `RandEventSystem.GetValidEventPoints` removes every player position inside a ward's radius from the possible event points.
- If no position is left, the raid counts as not possible and does not start. This also covers stand-alone events.
- Wards are read from the server's ZDOs, because a dedicated server has not loaded player bases as objects.
- By default every piece with a ward function counts (`PrivateArea`, vanilla: `guard_stone`); a list of ward prefabs can be set instead.
- The protection radius can be set; 0 uses the ward's own radius (vanilla ward: 32 m).
- Only switched-on wards protect by default; switched-off wards can be included.
- Optional log line whenever a ward prevents a raid.

## Requirements

- Valheim with BepInEx.

## Installation

Put the DLL into `BepInEx/plugins/Ward_No_Raids/`.

Server only (or the host of a hosted game).

## Configuration

`BepInEx/config/senfdeckel.wardnoraids.cfg` (descriptions in the file are in German):

| Section | Setting | Default | Meaning |
|---|---|---|---|
| Raids | Enabled | true | Raids do not start near wards |
| Raids | Wards | (empty) | Ward prefab names, comma separated; empty = all pieces with a ward function |
| Raids | Radius | 0 | Protection radius in metres; 0 = the ward's own radius (0 to 500) |
| Raids | Only active wards | true | Only switched-on wards protect |
| Raids | Log | true | Log a line when a ward prevents a raid |

## Building

C# 5, compiled with `csc` from .NET Framework 4 via `Build-WardNoRaids.ps1`. The script expects a local Valheim dedicated server with BepInEx next to the Tools folder; adjust the paths to build elsewhere.

## License

All rights reserved. The source is published for reading and reference; no permission is granted to copy, modify or redistribute it.
