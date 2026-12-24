# Development

Valley Exchange is a SMAPI mod for Stardew Valley 1.6 (SMAPI 4.5 or later), written in C# for .NET 6.

## Setup

The scripts are written for macOS. `env.sh` expects the .NET 6 SDK in `~/.local/share/dotnet` and keeps the CLI and NuGet caches under `~/Library/Caches`; adjust it if yours differ.

Create `local.env` next to `build.sh` (git ignores it) and name the folder that holds `Stardew Valley.dll`:

```bash
export STARDEW_PATH="/path/to/Stardew Valley/Contents/MacOS"
```

The in-game tests need it. The build can also find a standard Steam or GOG folder by itself.

## Commands

| Command | What it does |
| --- | --- |
| `./build.sh` | builds the mod (Release) |
| `./build.sh --install` | builds it and copies it into the game's Mods folder |
| `tests/run.sh [goods.json] [parts]` | core tests and bot farmers |
| `PARTS="economy ui" tests/ingame/run.sh [folder]` | tests in the live game |

## Core tests

They need no game. Independent parts run in parallel: `market trade bots plants diner club saga sagabots family familybots tax taxbots partners partnerbots`. Name no parts to run them all (about two minutes). `goods.json` is a list of goods taken from the game; without it a short built-in list is used.

After changing balance numbers, run the tests with a `goods.json` from an in-game run. The numbers are in the `*Catalog.cs` files, `TaxModel.cs` and the top of `Market.cs`.

## Tests in the live game

The script builds the mod and a test harness, starts real game instances, plays them and takes screenshots. The harness cuts Steam off (`CutSteam`), because it hands the farmer millions of gold that would otherwise unlock achievements on your account; the script also checks afterwards that the Steam statistics file didn't change. It needs `timeout` (GNU coreutils).

The games run in the background with sound off: **no windows open**. Set `WATCH=1` to see them.

| Variable | Meaning |
| --- | --- |
| `PARTS` | which parts to play (default `economy ui`); a part is a method name in `tests/ingame/*Part.cs`. Join parts with `+` to run them as one network game, such as `HostTrade+GuestTrade`. `Host…`/`Guest…` pairs live in `CoopTradePart.cs`, `CoopRaidsPart.cs` and `CoopFightsPart.cs`; the `Cover…` parts take the README pictures |
| `GAMES` | how many games at once (default 5) |
| `FAST=1` | don't rebuild |
| `LIMIT` | seconds allowed per game (default 175) |
| `EXTRA` | other mods to load, for compatibility checks |

Saves, settings, logs and screenshots of each run go to a new folder under `~/temp/stardew-market`, or under the folder given as the first argument.

## Layout

| Folder | Contents |
| --- | --- |
| `src/Core` | the economy, story, taxes and family, with no references to the game |
| `src/Game` | the connection to the game |
| `src/Game/Net` | multiplayer: messages, the guests' copy of the market, the deal ledger |
| `src/UI` | screens |

Design notes: [economy](economy.md), [story](story.md), [taxes](taxes.md), [family](family.md), [multiplayer](multiplayer.md).

## Art scripts

| Folder | Draws |
| --- | --- |
| `tools/art` | bosses and the inspector |
| `tools/raids` | raid sprites |
| `tools/yard` | the yard and room maps; `tools/yard/dump` exports the game sheets they need |

`tools/merge_i18n.py` merges batches of text into the two i18n files.
