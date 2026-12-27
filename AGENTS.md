# Fernshore developer handoff

The latest imported build is **P4.12**. The playable game already exists. Check the current branch, local changes and [README](README.md) before starting. The [original design](docs/Dinosaur-Survival-Design.md) explains the intent and long-term ideas. The [initial brief](docs/START-HERE.md) predates the prototype. Resolve differences against the current code and the current request.

Use the [Alderfall art direction](docs/ART-DIRECTION.md) for new work. Keep the Finch ranger, lean Firecrest Utahraptor and Reedcrest Parasaur. Follow the [Blender workflow](docs/ASSET-WORKFLOW.md) for scripted studies, manual refinement and export from the reviewed source. For a new creature concept, start with the [creature playbook](docs/CREATURE-PLAYBOOK.md). Run `python3 -B Tools/check_art.py` before import. Review changes in motion on woodland seed 11209 and check coast seed 417 for shared world changes.

## What matters in play

- Prioritize the core survival loop, solo and cooperative PvE. Dinosaurs do the heavy work. Avoid adding unrelated features while refining movement, taming, building and transport.
- Wild animals roam from their current position and never return to a spawn point. Continents are split into 512 m regions that hold 30, 60 or 90 animals and refill only when they run low. Everything within 128 m of a player wakes in the same update. The odds are in `Wildlife.cs`, the loop in `Population.cs`. Only land whose biome has a row with animals counts toward a region, and mountains have none. No species is capped and the starting area has no special rules. Wild animals cannot die yet, so taming is the only thing that makes room.
- All eight hotbar slots are assignable. Q stows the tool, J toggles a follower, Shift + J calls or stops the group. A hammer opens the build menu with right click. The hoe levels terrain. [PLAY.txt](PLAY.txt) has controls and field instructions.
- All worlds use save format 14. Classic coasts from formats 11 to 13 still open. Older continents are retired: they stay on disk and in the list but never open. Other older saves are not converted. Named worlds start near shore in woodland on streamed continents. `Biomes.cs` holds the one table of biome weights, woodland 50 and mountains 50. Each world saves its own copy, so a change reaches new worlds only. Mountains rise to 100 m or more, some above 400 m, and carry conifers up to the top, with an open green there for building. One that ends up lower turns back into woodland, and a land's only mountain may take in some woodland to get there, so ask `Land.BiomeAt` and never the weights. Check shares, borders and starts with `--verify --biomes-only`. `Trees.cs` holds the one rule for where a tree stands, near or far, and its spot in the tile is its number in a save. `Blend.cs` says how much a place is mountain, for everything that changes across a border. The classic coast remains for practice and regression checks with four Parasaurs and one Utahraptor. Use `--verify --continents-only` for streaming and coastal checks and `--verify --wildlife-only` for populations.
- Continents rise in levels with faces nobody can climb. Ramps along the faces are few and planned for a whole land at once. Every ledge of 400 m² or more must stay reachable on foot and with a ground dinosaur, and nothing solid may stand on the ramps. `Relief.cs`, `Heights.cs` and `Highlands.cs` shape the ground, `Ramps.cs` plans the ramps, and `--verify --ramps-only` and `--verify --terrain-only` check them. A land takes seconds to plan, so ask `Land.Ready` before asking for ground far from a player. `Coast.Waits` must stay 0. Followers, hunters and wild animals coming to feed find the way round with `Footing.cs`. Check them with `--verify --faces-only`.
- The player sees 6 km of land, on foot and in flight. `FarLand.cs` draws it from the same ground and tree rules as the detailed tiles, and `Heath.gdshaderinc` paints both, so change neither for one of them alone. Check it with `--verify --far-only`.
- Characters and saves belong to a world. Check existing saves and guest behavior when changing persistence, gear or simulation. [HOSTING.txt](HOSTING.txt) describes LAN play and recovery.
- F3 toggles live solo player flight and lands at the destination. Every build has it for now. The switch is `FlightForEveryone` in `DebugFlight.cs`. Check it with `--verify --flight-only`.
- F2 toggles the FPS counter. Use the [1440p playtest](README.md#checking-performance) to check the 100 FPS goal on native Windows hardware.

## Before handoff or merge

Start from the player's goal. Identify what should change, what should stay true and how to verify both. Follow the effects across the project, including places the request did not name. Update the [player wiki](wiki/README.md#update-in-the-same-change-as-the-game) in the same change whenever players would see, do or learn something different.

Do a separate review from the original request and the full diff. Look for missing work, especially in places the diff left untouched. Exercise the result as a player would, check it against the guidance a player would find, and fix discrepancies before reporting completion. Say what you verified, on which build, and what remains uncertain.

## Working on a new machine

Use Godot 4.8 stable .NET and .NET SDK 10. The source lives under `Game/`. From that directory, with `GODOT` set to the editor executable, a clean check is

```sh
dotnet build Fernshore.sln
"$GODOT" --headless --import
"$GODOT" --headless --fixed-fps 60 -- --verify --roaming-only
"$GODOT" --headless --fixed-fps 60 -- --verify
```

Run `python3 build.py` from the repository root for the full [desktop release build](README.md#build-a-release) used by GitHub Actions.

Use [release.py](docs/REPOSITORY.md#desktop-releases) to keep version tags, game labels and desktop versions synchronized.

The everyday suite has 768 gameplay checks, including 11 on roaming, 11 on trees, 12 on the distance, 25 on biomes, 41 on wild populations, 7 on lands that are not ready, 15 on ramps, 25 on terrain, 14 on animals at rock faces and 17 on squeezed bodies. It looks at one whole land and tries only a sample of the walking and hunting around rock faces. After changing terrain, rocks or animal movement, run `--ramps-only`, `--trees-only`, `--far-only`, `--terrain-only` and `--faces-only` for all of it. `--verify --many-worlds` is the long suite that release builds run. The [README](README.md#reproduce-the-checks) includes additional Python scenarios. Use disposable worlds for destructive test branches. Separate headless results from what was observed in a running desktop build. The development machine is Apple silicon. The primary game target is Windows x64 at 1440p and at least 60 fps. Native performance is still a playtest question.

For assets, release names and historical snapshots see [repository notes](docs/REPOSITORY.md). Keep this handoff short and update it when a new milestone changes the controls, build process or agreed design.
