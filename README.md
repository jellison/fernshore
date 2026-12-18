# Fernshore · The timber run

**P3 · Equipment and hauling**  |  18 December 2026  |  Desktop prototype 0.4.0

Lead one animal north past the meadow. Each fallen trunk yields 6 timber. Can you get all four loads through your gate and into camp in one return? The 96 kg haul needs four comfortable returns on foot. A single harnessed Parasaur can carry it all.

![Ochre wearing a loaded pack harness in camp](Results/P3/timber.png)

Open **B** to craft an axe and harness. **X** opens gear and cargo for an animal in reach. Look at a tame to select it by name. **F** leads or stops it. Use **E** on the logs, then **X → Load all** each time. Bring the animal beside the camp stockpile, then **X → Unload**. Fit a saddle to ride with **E**. The saddle also counts your satchel, so check the riding load before you set out.

Read [the player guide](PLAY.txt) for both taming routes and the complete trip. [Hosting](HOSTING.txt) covers trusted LAN play, upgrading P1 or P2 saves, backups and moving a world. Use P3 on every client and host. The first P3 save retains the older save under its original name with an added .p1 or .p2 extension.

![Cargo view at camp](Results/P3/cargo.png)

## Current scope

The [test record](Results/P3/P3.md) distinguishes the routes played from empty hands, staged checks and platform inspections. The pack and riding mechanics share one authority in solo, player-hosted and dedicated modes. This build uses the previous Coastal Light study. The gear, timber bundles and stockpile make the new interactions visible.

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

The fixed simulation step keeps the route repeatable. Measure rendering speed during normal play with no fixed step. See [the P3 test record](Results/P3/P3.md) for the results and limits.

The process tests run in fresh temporary directories and use loopback connections. Run from Game with GODOT exported as above. Use Python 3.10+ with its standard library. With FERN_EXE set to an absolute path, the same tests launch a packaged game.

```sh
python3 -B ../Tools/session_test.py
python3 -B ../Tools/lan_test.py
python3 -B ../Tools/acquisition_test.py
python3 -B ../Tools/herd_lan_test.py
python3 -B ../Tools/haul_test.py
python3 -B ../Tools/cargo_lan_test.py
python3 -B ../Tools/build_stock_test.py
```

For upgrade checks, set `FERN_P1` and `FERN_P2` to the prior standalone executables, and `FERN_EXE` to P3. Run `python3 -B ../Tools/upgrade_test.py`. With no FERN_EXE, the P3 tests use the editor. Keep old executables outside the source tree.

The acquisition and hauling checks play two routes from copies of the same fresh world. The source adds the optional --windfall-only capture and an axe prompt assertion to the screenshot tests after the desktop exports. The cargo races start from staged positions. Reproduce the cargo and crafting screenshots with the command below. The staged capture also checks the mouse controls. The script uses 1600 × 900 pixels with a 1440 × 810 logical canvas.

```sh
FERNSHORE_SHOTS="$PWD/../Builds/Frames" "$GODOT" --resolution 1600x900 --fixed-fps 15 -- --shoot --haul-only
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
| Game/UI/CargoPanel.cs and Satchel.cs | Equipment changes, item transfers, recipes and field notes |
| Game/World | Shared terrain samples and collision, seeded coast, rocks, forest, water, lighting and brush marker |
| Game/Build | Placement, snap lattice, support checks, refunds, gate collision and procedural timber meshes |
| Game/Art | Original articulated low-poly models and procedural gait animation |
| Game/UI and Game/Audio | Field guide, compass, tool hints and environmental and action sounds |
| Game/FieldCheck.cs | Reproducible physics, gameplay and input checks, plus frame captures |
| Tools | Optional asset generators. The two Python model scripts use NumPy. Audio synthesis also uses SciPy. Running them replaces the corresponding source assets. |
| docs | Original design 0.39, art studies, initial implementation brief and blank expedition log |
| Notices | Engine, runtime and font notices |

## Continuing the project

The [original brief](docs/START-HERE.md) predates this implementation. Use [design sections 11–13](docs/Dinosaur-Survival-Design.md#11-first-playable) for the complete expedition. The first build tests a small part of that scope. Keep the full expedition log blank until those features exist.

**Next is P4, danger and rescue.** Start with a naturally patrolling Utahraptor whose warning gives a loaded player time to decide whether to turn back. Compare passing unnoticed, diverting it and returning to an injured animal. Include timed dodging, stabilization, player death caches and irreversible loss. Keep the P3 haul available as the baseline. Check the remaining shelter and first-run requirements before marking the full expedition complete.

Pause after the complete expedition to review what worked and refine the core mechanics. Keep further art changes, other species and large systems deferred. Fix regressions, data loss and blockers as they arise.
