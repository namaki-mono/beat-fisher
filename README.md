# BeatFisher

A cartoony fishing minigame for Beat Saber's main menu. Every fish is a random map from [BeatSaver](https://beatsaver.com): cast your line, hook a fish, win the fight on the catch bar, and see which map you reeled in. Then play it right away, keep it in a playlist for later, or throw it back.

## Compatibility

| Beat Saber | Status |
|---|---|
| **1.40.8** | Tested, and the build target |
| **1.44.1** | Tested |
| **1.47.0** | Tested |

The same DLL runs on all of them. It's tested on 1.40.8 and newer.

## Requirements

Install these first, for example with BSManager or ModAssistant:

| Mod | Version |
|---|---|
| BSIPA | 4.3.0 or newer |
| BeatSaberMarkupLanguage (BSML) | 1.12.0 or newer |
| SiraUtil | 3.1.0 or newer |
| SongCore | 3.14.0 or newer |
| BeatSaberPlaylistsLib | *Optional*: needed only to add kept fish to a playlist |

## Installation

1. Download `BeatFisher.dll` from the latest release.
2. Put it in your Beat Saber `Plugins` folder.
3. Start the game. The pond, dock and rod appear in the main menu.

To turn the mod off without uninstalling it, use **BeatFisher Enabled** in its settings menu.

## How to play

1. **Pick up the rod** from its stand on the dock with the Grip button.
2. **Cast** by holding/releasing the Trigger button and swinging the rod like a real one: how hard and how high you swing decides where the bobber lands. A swing that's too wild can miss the lake.
3. **Wait for a bite**, then hook the fish with a quick flick of the rod, or the Trigger button.
4. **Fight** on the catch bar: keep the green zone over the fish until the meter fills. Steer the zone by tilting the rod or by holding the trigger. The fish fights back, and if the meter empties it gets away.
5. **Land it.** The catch panel shows the map: cover, song, mapper, difficulty, the fish's weight and the XP earned.
   - **Play**: open the map in the level selection.
   - **Keep**: save it to the *Caught Fish* playlist.
   - **Release**: throw it back.

## Features

### Progression
- **Angler level and XP.** Lively, dense maps earn more XP, and fast note-jump speeds shrink the catch zone, so they're worth more too. The angler level goes up to 30.
- **Unlock ladder.** Levels 2–23 unlock rods, baits, settings and cosmetics. Levels 24–30 give titles.
- **Milestones.** Some cosmetics come from your fishing log instead of your level: your first Golden fish, your first giant, 25 species and 25 escapes.
- No currency and no grind loops: the hooks are levels, the collection and unlocks.

### The fishing log
- **336 species.** Nine families of map styles, each in genre variants. Every map is one fish, filed under its rarest style and rarest genre.
- **Journal.** A species log, a Recent tab of past catches, and a details card for each fish: its map, records, and buttons to play or keep it.

### Rods
Nine rods, each with its own ratings (−3 to +3) for handling, catch-zone size, reel speed and bite speed, and some with a perk:

Twig Rod · Bamboo Rod · Magnet Rod · Carbon Rod · Heavy Rod · Twitchy Rod · Lucky Rod · Combo Rod · Glass Rod

For example, the Magnet Rod's zone drifts toward the fish, the Combo Rod pays off when you stay in the zone, and the Glass Rod lands heavier fish but snaps if you lose the fish for too long. Rods hang on the rack on the dock.

### Baits
Baits choose which maps swim in the pond, picked from the tackle box. Some examples: Classic Worm, Curated Jig, Ranked Jig, Chill Worm, Speedy Spinner, Tech Lure, Groove Fly, Snack Bites, Marathon Bait, Fresh Catch, Fossil Fly, Buffet Bait and Genre Lure. The Noodle, Vivify and Rainbow Lures look for modded maps. The Noodle and Vivify Lures gray out when you don't have the mods those maps need. The Local Grub only catches maps you already own and doesn't need an internet connection.

### Fish traits
About one fish in five has a trait that changes the fight and shows in the pond: **Teleporting**, **Dancer**, **Chonky**, **Spinny** or **Chameleon**. Rarest of all is the **Golden** fish. A fish with a trait gives extra XP.

### Weight and giants
A fish's weight comes from its map's length and note count. The difficulty setting and the rod you use scale it, and a few fish are giants.

### Cosmetics
From the journal's **Customize** panel, with a turntable preview:
- **Rod:** bobber, line, tip glow and rod color. Each is Default, your saber colors, or a custom color.
- **Dock:** tackle box skins, rod containers, and decorations for three spots (Lantern, Seagull, Trophy Plaque, Aquarium, Rubber Duck). The plaque and aquarium show your heaviest catch or a fish you choose, and clicking one opens it to play or keep.

### Settings
- **General:** turn BeatFisher on or off, Catch Difficulty (Easy to Expert, which also scales fish weight) and sound volume.
- **Comfort:** Catch Bar Control (Tilt or Trigger), Tilt Sensitivity, Hook Flick (how sharp a flick hooks a fish), Rod Stand Height and Controller Rumble.
- **UI:** Catch Bar Size and Fight Timer.
- **Pond:** the lowest rating and upvotes a map needs to swim in the pond, plus **Pond Size** (Full, Standard or Mini) and the pond's position. Mini fits small play spaces: it hides the dock pieces, and you can't swap rods there.

## Building from source

You need the [.NET SDK](https://dotnet.microsoft.com/download) and a Beat Saber 1.40.8 install with the required mods. The build uses [BeatSaberModdingTools.Tasks](https://github.com/Zingabopp/BeatSaberModdingTools.Tasks) (BSMT).

1. Copy `BeatFisher/BeatFisher.csproj.user.example` to `BeatFisher/BeatFisher.csproj.user`, and set `BeatSaberDir` to your 1.40.8 install. Optionally set `ExtraGameDir` to newer installs that should also get the DLL, separated by `;`. Instead of a `.csproj.user`, you can put the game's reference folders in a `Refs/` folder at the repo root.
2. Build:
   ```
   dotnet build BeatFisher/BeatFisher.csproj -c Release
   ```
   BSMT copies the DLL into the game's `Plugins` folder.

Always build against **1.40.8**, the oldest supported version. Newer versions are checked with the `compat` tool, not built against: a member that is a field in one version and a property in another compiles from the same source, then breaks at runtime.

### Tests and tools

```
dotnet test tests/BeatFisher.Tests
dotnet run --project tools/BeatFisher.Tools -c Release -- validate             # check the content files
dotnet run --project tools/BeatFisher.Tools -c Release -- ladder               # XP and unlocks per level
dotnet run --project tools/BeatFisher.Tools -c Release -- sim                  # simulated fights for every rod
dotnet run --project tools/BeatFisher.Tools -c Release -- compat --game "DIR"  # every API the DLL uses exists in that install
```

The tests pin balance numbers and seeded fights in `tests/BeatFisher.Tests/Golden/`. After a deliberate balance change, run them with `UPDATE_GOLDEN=1` and review the diff.

### Project layout

| Path | What's there |
|---|---|
| `BeatFisher/` | The mod |
| `BeatFisher/Content/` | Data: rods, baits, the unlock ladder, balance numbers, player text |
| `BeatFisher/Core/` | The fishing session and game rules |
| `BeatFisher/Minigame/` | The catch-bar fight, rod perks and fish traits |
| `BeatFisher/World/` | The procedural pond, dock and props |
| `BeatFisher/UI/` | BSML views |
| `tests/` | Unit tests and golden files |
| `tools/` | Command-line tools: validate, ladder, sim, compat |

## License

[MIT](LICENSE)
