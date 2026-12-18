# Fernshore · The meadow herd

**P2 · Gathering and taming**  |  18 December 2026  |  Desktop prototype 0.3.0

Walk north through the gate to meet Ochre, Tide, Birch and Sorrel. Look for what the group grazes on. Stop at the edge of the herd and let the animal decide whether to come closer, or make a reed pipe and prepare to watch over a sleeping Parasaur. Both methods work from an empty satchel on foot.

![The meadow herd on the coastal trail](Results/P2/herd.png)

In Explore, press **E** to gather or offer food. **B** opens the satchel and the two field notes. **F** asks a tame in view to follow or wait. Bracken still has the starter saddle. **F5** saves. **H → Tab** opens World & co-op.

Read [the player guide](PLAY.txt) for both routes. See [the hosting guide](HOSTING.txt) for trusted LAN play, upgrading P1 saves, backups, dedicated servers and moving a world. Use P2 on every client and host. [Test record](Results/P2/P2.md)

![Material discovery and crafting](Results/P2/satchel.png)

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

The fixed simulation step keeps the route repeatable. Measure rendering speed during normal play with no fixed step. See [the P2 test record](Results/P2/P2.md) for the results and limits.

The process tests run in fresh temporary directories and use loopback connections. Run from Game with GODOT exported as above. Use Python 3.10+ with its standard library. With FERN_EXE set to an absolute path, the same tests launch a packaged game.

```sh
python3 -B ../Tools/session_test.py
python3 -B ../Tools/lan_test.py
python3 -B ../Tools/acquisition_test.py
python3 -B ../Tools/herd_lan_test.py
```

With both executables available, set `FERN_P1` to the P1 executable and `FERN_EXE` to P2. Run `python3 -B ../Tools/upgrade_test.py` to rehearse an upgrade and check the original backup byte for byte.

The acquisition script copies a fresh save for each method, plays via the game controls, then reopens the result in a new process. The two-client race deliberately starts from staged positions and an already guarded sleeper to isolate the final transaction. To capture three in-engine frames of the herd and satchel, append `--meadow-only` to the screenshot command.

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

**The next milestone is P3.** Earn a harness and saddle on foot. Prove that the animal saves a trip by hauling a meaningful load through the enclosure. Keep Bracken's crossing and both acquisition routes as regression tests. The Utahraptor and rescue run belong to P4. The current tests use prototype pacing, a four-member herd and a finite headland.
