# Making a Fernshore asset

Start with the [Alderfall art guide](ART-DIRECTION.md). Use **Blender 4.3.2** for the editable model, **Godot 4.8 stable .NET** and **.NET SDK 10** for the game. For a creature that is only a concept, see the [creature playbook](CREATURE-PLAYBOOK.md). Run shell commands from the repository root unless a step changes folders. The Blender commands run Python inside Blender. The GLB check uses ordinary Python 3.10+ with its standard library.

**The reviewed file in `Models/` is the source of truth.** A generator produces a first pass under `Builds/`. Edit that study by hand and preserve the reviewed version in `Models/`. For subsequent revisions start with the reviewed file. Generation and export can both replace files under `Builds/`, so save your working copy somewhere safe before repeating either step.

## 1. Decide what the player must see

Write down where it appears, how large it should be in metres, its pivot, the nearest and farthest useful camera views and every state the game can show. Name the silhouette cue that survives at a distance. Give each interactive state a shape cue as well as a color.

For example, an ordinary dropped stack is a half-metre drawstring pouch. A casualty cache carries a 1.82 m staff and a split pennant. Both use a leaf tab. A player crossing tall grass can find the cache without reading a label. A wounded Parasaur needs different marks before and after treatment, even when seen from the opposite side.

Pick a comparable in-game asset and a frame on seed **11209** for side-by-side review. Record the original triangle count and number of surfaces. A small prop should earn its cost at normal viewing distance. The triangle counts in the art guide are reference points.

## 2. Script the first pass

For a working example, generate the recovery set in a scratch checkout. Save any earlier edits under `Builds/Recovery/` first.

```sh
blender -b --factory-startup --python-exit-code 1 -P Tools/MakeRecovery.py
```

Open `Builds/Recovery/Recovery.blend` interactively. The script also writes a provisional GLB. The shipped version has an additional hand pass. All three prop scripts check the command before changing a scene. If a source file is open, include `-- --export`. To create a fresh study, omit the filename and use `--factory-startup`. Launch them as background jobs so the interactive scene remains safe.

- Start a new family with a generator and a separate export function like [MakeRecovery.py](../Tools/MakeRecovery.py). Give it a unique staging folder. The `--export` path must read the open source, select only named game objects and leave the saved scene alone. Use a clean background process for each command.
- In [MakeTrailGear.py](../Tools/MakeTrailGear.py), `Mesh.face` and `Mesh.grid` connect ordered cross sections. Match vertex counts and winding between rings. Use more rings at changes of direction, joint folds and transitions in width. Build shoulders and thighs into the trunk before rigging. Keep a clean break for a strap, claw or overlapping feather.
- For these helpers, use metres, +Y up and −Z forward. `to_blender` converts to Blender Z up. A fitted part follows the imported rig's local axes. Pip faces +Z in rest space and turns in the runtime wrapper. Check a real attachment before mirroring anything.
- `Mesh.done` welds coincident points and writes a byte color attribute called **Pigment** on face corners. This keeps sharp color changes on a continuous mesh. Use sections of warm light, local color and cool shadow. Put the bright accent where the hand, fastening or cutting edge belongs. Use the actor atlas workflow below for characters.
- For an animal fitting, import the current body in its rest pose. In `aid()`, rays intersect the neck, then each surface point inherits the three hit vertices' weights by barycentric interpolation. Keep up to four influences and normalize them. Offset along the ray for cloth thickness. A rigid grip, saddle tree or buckle that moves with a single socket can use local coordinates instead.
- Keep display translations separate from working geometry. The prop exporters reset rigid object transforms in memory. A correction made only by moving the object in Object Mode can vanish on export.

For a new family, register filenames and mesh names in [check_art.py](../Tools/check_art.py). Add the matching runtime loader, item or state mapping and a way to exercise it in the game. If an existing rig changes, review every dependent fitting before promoting the body.

## 3. Refine in Blender by hand

1. Use **File → Save As** for a working copy. On an established asset duplicate the reviewed source first. Keep a separate comparison copy. Enable Overlays, then choose Solid shading with **Color → Attribute** for Pigment. Use Material Preview for the packed actor texture.
2. Frame the selection. Check front, side, rear, a high shoulder angle and a low three-quarter view. Zoom out to play size. Hide details long enough to judge weight, balance and the negative spaces between limbs. Avoid symmetry that makes cloth look rigid.
3. Use Edit Mode for silhouette changes. In vertex mode use X-Ray when the selection must cross the whole fold. Select through a ring, constrain the move or scale, then turn X-Ray off and inspect the far side. Use proportional editing with **Connected Only** for soft bends. Keep sockets, soles, grip origins and seat height fixed.
4. Inspect Face Orientation, concave corners, winding, seams, loose vertices and the back of thin cloth. Check for doubled faces and z-fighting. Open hems and single-sided sheets can be intentional on double-sided materials. Keep sharp color boundaries when welding. Check the active color layer after any topology change.
5. Scrub joint extremes in Pose Mode for skinned work. Use Weight Paint to fix pinching, normalize and check four influences again. Look for gaps at the shoulder, collapsing elbows, sliding toes, clipping cloth, rider clearance and a crest crossing the hood. Restore the intended rest or neutral export pose and the approved sculpt mix. Save and reopen the file to confirm the edit persisted.

**Worked example.** In the recovery study, the `TrailMarker` tips originally ended in a uniform fork. In Edit Mode with X-Ray, the upper tip moved +0.12 m on X and +0.05 m on Z. The lower tip moved +0.06 m and +0.02 m. Eighteen vertices changed. The `Pouch` lip was widened 15% on X and tilted six degrees in the working view, keeping the drawstring anchored. The source preserves that flare and the uneven pennant. Compare the generated file against [Recovery.blend](../Models/Recovery.blend) to see what the hand pass contributes.

![Recovery pack and dressing in the engine](Recovery.jpg)

Once satisfied, save the reviewed file under `Models/`. Keep generated backups and alternate studies out of the game directory.

## 4. Export the edited source

Run the applicable line. The three prop commands deliberately open a specific file and pass `--export` after Blender's argument separator.

```sh
blender -b Models/Recovery.blend --python-exit-code 1 -P Tools/MakeRecovery.py -- --export
blender -b Models/Equipment.blend --python-exit-code 1 -P Tools/MakeTrailGear.py -- --export
blender -b Models/Forage.blend --python-exit-code 1 -P Tools/MakeForage.py -- --export
blender -b --factory-startup --python-exit-code 1 -P Tools/ExportActors.py
```

| Source | Staging folder under Builds | Destination |
| --- | --- | --- |
| Recovery.blend | Recovery | Game/Art/Recovery.glb |
| Equipment.blend | Equipment | Game/Art/FieldKit.glb, Reed.glb and TrailGear.glb |
| Forage.blend | Forage | Game/World/Forage.glb |
| Traveler.blend, Hunter.blend, Bracken.blend | Actors | Corresponding GLBs in Game/Art |

**Actor specifics.** The actor script opens the three existing hand-finished sources itself. Keep one skinned mesh named `Folio`, the **Paint** and **Line width** UV layers in that order, one packed atlas, original bone and action names, and 60 Hz sampling. The second UV layer controls the outline via its X component. Check the iris, bill, snout and toe tips in close-up. The exporter bakes the active sculpt, removes the studio outline and rebuilds the albedo material in memory. Preserve the rig, source actions and studio materials in the saved file. For a new actor, add it to the exporter and give it an explicit initial clip list before the first GLB exists.

## 5. Check, import and review

Compare staged candidates against the rest of the installed library before copying. This example promotes the reviewed recovery set. Pass multiple paths together when revising Bracken and its gear.

```sh
python3 -B Tools/check_art.py Builds/Recovery/Recovery.glb
cp Builds/Recovery/Recovery.glb Game/Art/
python3 -B Tools/check_art.py
cd Game
dotnet build Fernshore.sln
"$GODOT" --headless --import
"$GODOT" --headless res://Art/StrideCheck.tscn
"$GODOT" --headless --fixed-fps 60 -- --verify --many-worlds
```

Set `GODOT` to the .NET editor executable as in [Run from source](../README.md#run-from-source). The library check counts base triangles and checks mesh names, one indexed triangle surface per part, UV or color attributes, actor actions and matching Parasaur inverse bind matrices. It cannot judge a silhouette, a UV seam or a clipping strap.

Inspect the import log and the generated `.import` settings. Keep named skins and generated LODs. Confirm the extracted PNG matches the new packed atlas after a paint change. Inspect the result with game shaders and the real camera. A Godot reimport can leave an older extracted PNG on disk.

With a display, still in `Game/`, use fresh output directories for an art review and a motion check.

```sh
export FERNSHORE_SHOTS="$PWD/../Builds/Review"
"$GODOT" --resolution 1600x900 --fixed-fps 30 --disable-vsync --audio-driver Dummy -- --shoot --forage --alderfall --save-dir="$FERNSHORE_SHOTS/save"
export FERNSHORE_SHOTS="$PWD/../Builds/RecoveryMotion"
"$GODOT" --resolution 1280x720 --fixed-fps 30 --disable-vsync --audio-driver Dummy -- --shoot --forage --aid-motion --save-dir="$FERNSHORE_SHOTS/save"
ffmpeg -framerate 30 -i "$FERNSHORE_SHOTS/Aid%03d.jpg" -c:v libx264 -pix_fmt yuv420p -movflags +faststart "$FERNSHORE_SHOTS/Aid.mp4"
```

The stills use a stocked test bag, a staged casualty and coast seed 417. The movie uses the real pose driver with accelerated treatment timing and a review camera. See [other camera and movement checks](ART-DIRECTION.md#review-in-the-game) for actors, tools, houses and gathering. For gameplay changes, run the [project checks](../README.md#reproduce-the-checks) and try the action in a disposable save. Test both first and third person, a returning player and a guest if the state is shared.

## 6. Hand off the revision

Commit the generator or exporter changes, reviewed `.blend`, promoted GLB, changed atlas, Godot metadata, runtime hookup and matching icon together. Include a close view, gameplay view and motion sample for anything that deforms. Record the seed, camera, state, measured costs and any remaining uncertainty. Keep generated captures, test profiles, Blender backups and `.godot/` out of the commit. Use small selected examples in `docs/` when the visual standard changes.

Measure normal play on the target Windows machine at 1440p. Sample a clearing, a dense grove, the camp and the moving herd with the same camera path before and after. Record frame times, low-percentile performance, rendered primitives and draw calls. Include the outline pass, skinning and shadows in the comparison. Fixed-step captures document appearance and timing only.
