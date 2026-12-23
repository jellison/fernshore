# Fernshore developer handoff

The latest imported build is **P4.12**. The playable game already exists. Check the current branch, local changes and [README](README.md) before starting. The [original design](docs/Dinosaur-Survival-Design.md) explains the intent and long-term ideas. The [initial brief](docs/START-HERE.md) predates the prototype. Resolve differences against the current code and the current request.

Use the [Alderfall art direction](docs/ART-DIRECTION.md) for new work. Keep the Finch ranger, lean Firecrest Utahraptor and Reedcrest Parasaur. Follow the [Blender workflow](docs/ASSET-WORKFLOW.md) for scripted studies, manual refinement and export from the reviewed source. For a new creature concept, start with the [creature playbook](docs/CREATURE-PLAYBOOK.md). Run `python3 -B Tools/check_art.py` before import. Review changes in motion on woodland seed 11209 and check coast seed 417 for shared world changes.

## What matters in play

- Prioritize the core survival loop, solo and cooperative PvE. Dinosaurs do the heavy work. Avoid adding unrelated features while refining movement, taming, building and transport.
- Wild Parasaurs and the Utahraptor roam from their current position. Seeded clearings govern initial placement. A whistle can lure the hunter away. The four free grazers can scatter without dying while population replacement remains unimplemented.
- All eight hotbar slots are assignable. Q stows the tool, J toggles a follower, Shift + J calls or stops the group. A hammer opens the build menu with right click. The hoe levels terrain. [PLAY.txt](PLAY.txt) has controls and field instructions.
- New named worlds use format 10 and start near shore on streamed woodland continents. Preserve format 9 inland starts, format 8 valleys and classic maps. Use `--verify --continents-only` for streaming and coastal checks.
- Characters and saves belong to a world. Check existing saves and guest behavior when changing persistence, gear or simulation. [HOSTING.txt](HOSTING.txt) describes LAN play and recovery.
- F3 toggles live solo player flight and lands at the destination in the editor and exports with the `debug_flight` feature. Check it with `--verify --flight-only`.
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

The P4.12 baseline had 13 focused roaming checks and 465 gameplay checks. The [README](README.md#reproduce-the-checks) includes additional Python scenarios. Use disposable worlds for destructive test branches. Separate headless results from what was observed in a running desktop build. The development machine is Apple silicon. The primary game target is Windows x64 at 1440p and at least 60 fps. Native performance is still a playtest question.

For assets, release names and historical snapshots see [repository notes](docs/REPOSITORY.md). Keep this handoff short and update it when a new milestone changes the controls, build process or agreed design.
