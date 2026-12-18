# Fernshore · The timber run

**P3.1 · Inventory and crafting**  |  18 December 2026  |  Desktop prototype 0.4.1

Press **Tab** to check your inventory while walking or riding. Your satchel appears in the upper left. The mouse moves over the grid and **WASD** keeps you moving. Hover briefly over an item for details. **Tab** or **Esc** closes the panels and restores mouse look. The world keeps running, even in solo play.

![Your satchel on the left and a tame's pack on the right](Results/P31/packs.png)

| To do this | Use |
| --- | --- |
| Open a pack on the right | **F** while facing a nearby tame or riding your mount |
| Transfer as much as fits in either direction | Drag between grids or hover over a stack and press **T** |
| Transfer one item | **Shift-drag** or **Shift-T** |
| Cancel a drag | Right-click |
| Fit or remove gear on foot | Click **Harness**, **Saddle** or **Remove** below the pack. You can also drag gear onto its matching button. |
| Move timber at camp on foot | Press **Tab** beside the stockpile. Click **Store** or **Take** for all, or Shift-click for one. With a loaded tame beside you, use **F** and click **Unload** to send its timber straight to camp. |

Only the rider can transfer items while mounted. The saddle counts everything in both bags. Walking out of reach of a tame closes its pack.

## Craft and haul

Press **C** or click **Crafting** to see the recipes your group has discovered. Hover for requirements. On foot, double-click a recipe or press its number (**1–6**) to craft from your own supplies. Click **Inventory** to switch back.

![Crafting tab with known recipes and material requirements](Results/P31/craft.png)

Try crafting an axe and harness. Fit the harness, close the panels and press **Q** in Explore to lead your tame. Follow the trail north past the meadow. Harvest each fallen trunk with **E**, then load the timber into the pack. Four trunks yield 24 timber weighing 96 kg. A harnessed Parasaur can carry it all in one trip.

**Q** also tells your follower to wait. **V** changes the camera. **T** fires a sleep dart with the panels closed. Press **H**, then **J** for field notes on taming and hauling. See [the player guide](PLAY.txt) for the complete trip and both taming routes.

## Saves, co-op and checks

Use P3.1 on every client and host. P3 worlds open directly. The first save of a P1 or P2 world preserves the original with a .p1 or .p2 extension. [Hosting](HOSTING.txt) covers trusted LAN play, backups and moving a world.

See [the P3.1 checks](Results/P31/Checks.md) for this release. The [P3 test record](Results/P3/P3.md) covers the original hauling routes, staged checks and platform inspections. The [loaded harness](Results/P3/timber.png) and [earlier cargo screen](Results/P3/cargo.png) are preserved from P3. This build retains the Coastal Light study.

## Run from source

Use **Godot 4.8 stable .NET** and **.NET SDK 10** for this project. The tested Linux toolchain used Godot build 6b1d9928d, matching 4.8 stable .NET export templates, Godot.NET.Sdk 4.8.0 and the .NET 10.0.405 SDK. The standalone packages contain the 10.0.16 runtime. The source package includes the finished models, fonts and sound assets. Python is optional.

On the development Mac, install the Apple silicon .NET SDK and the .NET edition of Godot. Import `Game/project.godot` in the editor, let it finish importing and press the Build button, then Play. The C# project and solution live together in Game. Keep the solution there for export. Allow network access on the first package restore if the Godot SDK packages are not already cached.

The following commands start in the extracted project folder. Set **GODOT** to the full executable path of the .NET editor. For example, if the app was installed under this name, use the following on the Mac.

```sh
export GODOT="/Applications/Godot_mono.app/Contents/MacOS/Godot"
cd Game
dotnet build Fernshore.sln
"$GODOT" --headless --import
"$GODOT" --path .
```

### Reproduce the checks

From Game, run these separately. The first runs automated assertions with an exit status. The second renders in a window on a machine with graphics support. It saves six actual frames to the specified folder. The last opens a different seed for manual play.

```sh
"$GODOT" --headless --fixed-fps 60 -- --verify
FERNSHORE_SHOTS="$PWD/../Builds/Frames" "$GODOT" --resolution 1440x810 --fixed-fps 60 -- --shoot
"$GODOT" -- --seed=932
```

The fixed simulation step keeps the route repeatable. Measure rendering speed during normal play with no fixed step. See [the P3.1 checks](Results/P31/Checks.md) for results and limits.

The process tests run in fresh temporary directories and use loopback connections. Run from Game with GODOT exported as above. Use Python 3.10+ with its standard library. With FERN_EXE set to an absolute path, the same tests launch a packaged game.

```sh
python3 -B ../Tools/session_test.py
python3 -B ../Tools/lan_test.py
python3 -B ../Tools/acquisition_test.py
python3 -B ../Tools/herd_lan_test.py
python3 -B ../Tools/haul_test.py
python3 -B ../Tools/cargo_lan_test.py
python3 -B ../Tools/mounted_transfer_test.py
python3 -B ../Tools/build_stock_test.py
```

For upgrade checks, set `FERN_P1` and `FERN_P2` to the prior standalone executables, and `FERN_EXE` to P3.1. Run `python3 -B ../Tools/upgrade_test.py`. With no FERN_EXE, the P3.1 tests use the editor. For a P3 save, set `FERN_P3` to the previous executable and run `python3 -B ../Tools/p3_save_test.py`. This starts a timber haul in P3 and completes the delivery in P3.1. Keep old executables outside the source tree.

The acquisition and hauling checks play two routes from copies of the same fresh world. The shared cargo and mounted transfer tests use staged positions. Capture the inventory and crafting panels with the command below. To check the axe prompt separately, use `--windfall-only` in place of `--inventory-only`.

```sh
FERNSHORE_SHOTS="$PWD/../Builds/Frames" "$GODOT" --resolution 1600x900 --fixed-fps 15 -- --shoot --inventory-only
```

### Export desktop builds

Install the matching Godot .NET export templates. From Game, use the presets below. Each Windows and Linux export needs its launcher, PCK and complete data directory. Keep the macOS bundle intact. Include PLAY.txt, HOSTING.txt and the Notices directory alongside each build.

```sh
mkdir -p ../Builds/Windows ../Builds/macOS ../Builds/Linux
"$GODOT" --headless --export-release Windows ../Builds/Windows/Fernshore.exe
"$GODOT" --headless --export-release macOS ../Builds/macOS/Fernshore.zip
"$GODOT" --headless --export-release Linux ../Builds/Linux/Fernshore.x86_64
```

## Where to work

| Folder or file | Responsibility |
| --- | --- |
| Game/Expedition.cs and Cape.tscn | Scene setup, movement, sight lines, follow steering, camera, interaction and gate crossing |
| Game/Session | World records, saves, command receipts, player and server simulation, network transport, guest interpolation and test scenarios |
| Game/Session/CoastKit.cs | Recipe quantities, names, interaction ranges, durations, recovery rates and save validation |
| Game/Session/Meadow.cs, Herd.cs and FieldInteraction.cs | Resource sites, discovery, individual persistence, behavior and interaction prompts |
| Game/Session/Cargo.cs and Hauling.cs | Mass, carrying capacity, individual pack transactions, construction debits and refunds |
| Game/Art/HaulArt.cs | Shared meshes for gear, loads, windfalls and the stockpile |
| Game/UI/CargoPanel.cs and Satchel.cs | Inventory grids, item transfers, equipment, stockpile and crafting controls |
| Game/UI/Items, ItemDetails.cs and FieldNotes.cs | Item icons, hover details and journal instructions |
| Game/World | Shared terrain samples and collision, seeded coast, rocks, forest, water, lighting and brush marker |
| Game/Build | Placement, snap lattice, support checks, refunds, gate collision and procedural timber meshes |
| Game/Art | Original articulated low-poly models and procedural gait animation |
| Game/UI and Game/Audio | Field guide, compass, tool hints and environmental and action sounds |
| Game/FieldCheck.cs and Game/Session/GridChecks.cs | Reproducible physics, gameplay and input checks, plus frame captures |
| Tools | Optional asset generators. The two Python model scripts use NumPy. Audio synthesis also uses SciPy. Running them replaces the corresponding source assets. |
| docs | Original design 0.39, art studies, initial implementation brief and blank expedition log |
| Notices | Engine, runtime and font notices |

## Continuing the project

The [original brief](docs/START-HERE.md) predates this implementation. Use [design sections 11–13](docs/Dinosaur-Survival-Design.md#11-first-playable) for the complete expedition. The first build tests a small part of that scope. Keep the full expedition log blank until those features exist.

**Next is P4, danger and rescue.** Start with a naturally patrolling Utahraptor whose warning gives a loaded player time to decide whether to turn back. Compare passing unnoticed, diverting it and returning to an injured animal. Include timed dodging, stabilization, player death caches and irreversible loss. Keep the P3 haul available as the baseline. Check the remaining shelter and first-run requirements before marking the full expedition complete.

Pause after the complete expedition to review what worked and refine the core mechanics. Keep further art changes, other species and large systems deferred. Fix regressions, data loss and blockers as they arise.
