# VS-Dances

A [Vintage Story](https://www.vintagestory.at/) mod that adds dance emotes for players, built so new dances can be added by dropping in asset files — no recompiling the mod.

## How it works

- **`dances` `EntityBehavior`** attached to every player entity (`BehaviorDances.cs`) watches a `dances` tree on the entity's `WatchedAttributes` and starts/stops the matching client-side animation whenever that state changes. This follows the same watched-attribute sync pattern used by the game's own emote system, rather than relaying raw "play this animation" packets — the server is the source of truth, and every client (including the dancer's own) reacts to state changes the engine already replicates.
- **Server-authoritative toggling**: the client sends a small network packet (`DancePacket`, containing just a dance code) requesting a dance. The server validates it (dance exists, player isn't mounted), flips the attribute, and the attribute sync takes care of the rest.
- **Auto-stop rules**: each dance can independently opt into stopping when the player moves, takes damage, mounts a creature, or dies (`StopOnMovement` / `StopOnDamage` on `DanceDefinition`, checked server-side every tick / on damage / on death).
- **JSON-driven dance list** (`DanceDefinition`: `code`, `displayName`, `animation`, `stopOnMovement`, `stopOnDamage`): loaded at startup via `IAssetManager.GetMany<T>` from every `config/dances/*.json` file across all loaded asset packs. Adding a new dance — even from a separate, content-only mod — is just shipping a JSON file with a `code` and an `animation` id; no code changes required.

## Playing

- **Hotkey**: `Shift+K` toggles a quick default dance.
- **Chat commands**:
  - `/dance play <code>` — toggle a specific dance by code
  - `/dance list` — list all available dances
  - `/dance stop` — stop dancing

## Included dances

Ships with 9 dances out of the box (`assets/dancesmod/config/dances/base.json`): `cheer`, `wave`, `shrug`, `laugh`, `nod` (reusing the game's built-in emote animations), plus `groove`, `gangnam`, `spinaroonie`, and `hopak` — custom animations patched onto the player entity's animation set via `patches/player-dance-meta.json` and `patches/seraph-dance-animations.json`.

## Building

Requires the .NET SDK matching `TargetFramework` in `DancesMod.csproj`, and a local Vintage Story install. Point `VINTAGE_STORY` (and optionally `VINTAGE_STORY_DATA`) in the `.csproj` at your install before building.

```
dotnet build DancesMod/DancesMod.csproj
```

## Project layout

```
DancesMod/
  DancesModSystem.cs        # ModSystem: asset loading, network channel, chat commands, hotkey
  BehaviorDances.cs         # EntityBehavior: watches state, drives animations, auto-stop rules
  DanceDefinition.cs        # Dance data model (code/displayName/animation/stop rules)
  Network/DancePacket.cs    # Client -> server request packet
  assets/dancesmod/
    config/dances/          # Drop-in dance definitions
    patches/                # Entity behavior + animation patches
    lang/                   # Localization strings
```
