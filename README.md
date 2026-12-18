# Fernshore · First crossing

**P0 · Ground and scale**  |  18 December 2026  |  Solo desktop prototype

Bracken, a saddled Parasaurolophus, waits beside a timber fence. You can walk through its open gate. Can he? Change the width, lead him onto the trail and take a ride inland. The design question is how an animal's size affects the way you build.

![Seed 417, facing the gate](Results/hero.png)

**Start playing.** See [PLAY.txt](PLAY.txt) for the short route and controls. Press H in the clearing for the guide. The session begins on seed 417. In the guide, press N twice for 932, or R twice to reset your current seed. Exiting discards the session. Fernshore and Bracken are working names.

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

From Game, run these separately. The first runs automated assertions with an exit status. The second renders in a window on a machine with graphics support. It saves five actual frames to the specified folder. The last opens a different seed for manual play.

```sh
"$GODOT" --headless --fixed-fps 60 -- --verify
FERNSHORE_SHOTS="$PWD/../Results" "$GODOT" --resolution 1440x810 --fixed-fps 60 -- --shoot
"$GODOT" -- --seed=932
```

The fixed simulation step keeps the route repeatable. Measure rendering speed during normal play with no fixed step. See [the test record](Results/P0.md) for the results and limits.

### Export desktop builds

Install the matching Godot .NET export templates. From Game, use the presets below. Each Windows and Linux export needs its launcher, PCK and complete data directory. Keep the macOS bundle intact. Include PLAY.txt and the Notices directory alongside each build.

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

**The next milestone is P1.** Start with a world ID and stable identities for Bracken, the player and the gate. Record a terrain edit and a refit, save, reload into a newly generated base and check that IDs, heights, gate state and timber agree. Use the same authoritative commands for the playing host and dedicated process. Exercise a late join, simultaneous spending of the final timber, and a repeated request. Preserve the 48 local checks. Taming, equipment progression, cargo and the Utahraptor encounter follow in P2–P4.
