# Fernshore art direction

**Alderfall** is the visual baseline for the woodland, mountains, coast, characters, equipment and interface. The ranger is Wren with the Finch face. Use the lean Firecrest Utahraptor and the Reedcrest Parasaur from Willowbank. These names identify the designs. The player and individual animals keep their in-game names.

![Finch in play, face study, Reedcrest and lean Firecrest in the valley](Alderfall.jpg)

Seed **11209**, Windows export. The upper left is the ordinary third-person camera. The other three are posed views of the same assets. The older [concept sheet](Art-Direction.png) documents early exploration.

For a new asset, follow the [scripted blockout and manual Blender workflow](ASSET-WORKFLOW.md). Use this guide to decide how the finished asset should look and move.

## What to keep

- **Read the silhouette first.** A low, narrow ribcage, swept mantle, sickle toe and level tail distinguish the hunter. The high arcing crest, tapered bill, deep flank and long tail distinguish a Parasaur. Keep dinosaur eyes small. Check from the rear as well as the side.
- **Show weight in motion.** Join the shoulder and thigh to the trunk through continuous skin. Watch that transition in turns, lunges, grazing and the fastest gait. Use separate geometry where an edge belongs, such as the jaw, flight feathers and claws.
- **Let the ranger be expressive.** Keep the large amber eyes, simple lids, freckles and small nose shadow. Keep the hood, scarf and gold leaf on the cape legible from the shoulder camera.
- **Reserve dark lines for the actors.** Taper the contour across the face and limbs. Painted color blocks should describe the form at distance. Keep small marks near focal features. Distinguish the four persistent Parasaur patterns even after taming.
- **Make sunlight selective.** Cool teal shade, moss greens, broken ochre soil and warm edges carry the scene. Layer tree roots, branches, canopy skirts, ferns and grass around usable space. Check the clarity of flint, harvestable wood and flowers in both shade and sun.

## Asset handoff

![Previous and revised Firecrest at the same point in the walk](Firecrest.jpg)

**Firecrest stance.** Match the right-hand view on seed 11209. The skull is about 23% narrower and the chest about 25% narrower than in the Canopy build. Preserve the taper into the muzzle and the original side profile. During foot recovery, let the raised claw unfold slightly to clear the shin. The leg should swing forward under the hip. Avoid widening the knee arc to make room for the claw.

The level-ground check compares each knee and hock with its own foot through idle, gait changes and sprints. The widest distance between foot pivots fell from 47.9 to 36.9 cm. The largest sideways offset of a knee or hock from its foot fell from 27.1 to 6.4 cm. Check both figures in the Godot rig after editing the skin or any action.

The 0.1.13 sprint uses a 4.4 m stride. Rook’s 60-frame Run action lowers the head, brings the wings in, lifts the recovering foot and extends the planted sweep. Keep the toe rotation and the 39-bone Firecrest rig when editing this action. Check the actual rig at 6.65 and 10 m/s in `StrideCheck.tscn` after export.

| Design | Blender source | Runtime GLB | Base triangles | Actions |
| --- | --- | --- | ---: | ---: |
| Wren · Finch | Models/Traveler.blend | Game/Art/Traveler.glb | 11,088 | 9 |
| Rook · Lean Firecrest | Models/Hunter.blend | Game/Art/Hunter.glb | 12,668 | 8 |
| Pip · Reedcrest | Models/Bracken.blend | Game/Art/Bracken.glb | 10,206 | 8 |

Each file has one skinned surface, a packed paint atlas and a second UV layer for line width. Preserve the rig names, clip names, grips and seat. The base counts exclude engine LODs, additional passes and equipment. Use Blender 4.3.2 from the project root to reproduce the GLBs in the ignored staging folder.

```sh
blender -b --factory-startup --python-exit-code 1 -P Tools/ExportActors.py
```

The exporter bakes the active sculpt, removes the preview outline, restores the atlas as albedo and samples actions at 60 Hz in memory. It leaves the Blender files untouched. Inspect the staged output under `Builds/Actors/`, then copy the revised GLB into `Game/Art/`. Keep the Blender file, GLB, Godot-extracted PNG and its import metadata together. After importing, check that the extracted texture matches the changed paint.

`Game/Art/Inkwood.cs` binds the paint and outline shaders. `Paint.gdshader` applies the saved coat index on each grazer. `Ink.gdshader` scales the second pass using UV2. Judge the result in Godot with fog, motion and gear.

`Game/World/Flora.cs` owns seeded placement and batching. Keep variations inside `FloraShape.cs` independent of the placement random stream. `Woodland.gdshaderinc` coordinates the light pattern across terrain, plants and stone. Heath and CoastGround share strata and canopy lighting. The coast adds its own trail, shore and wetness masks. Characters, vegetation and daylight are shared.

**Concepts, not in the game.** [Mosscrest](../Concepts/Mosscrest/README.md) is a large ground sloth in the Alderfall style. [Quillcrest](../Concepts/Quillcrest/README.md) is a small, defenseless Psittacosaurus. [Thorncrest](../Concepts/Thorncrest/README.md) is a large, rideable Triceratops that guards others. Their notes cover the name, model, actions and what remains before import.

## Building set

![Alderfall lodge, layered shingles, narrow gate and porch chest](Lodge.jpg)

Use warm cedar for structure and blue-green for weatherproof surfaces. Let brass pulls stand out on dark doors. The small gold leaf is borrowed from the cape. Save it for gables, gateposts and chests. Keep the bands on logs and the lighter edge on each roof course legible from the shoulder camera.

- `Game/Build/Carpentry.cs` makes the shared grain atlas, clipped shingles and leaf inlay. `Carpentry.gdshader` uses the same canopy light as the surrounding trees. Use vertex color for variation within a piece and keep trim in its existing surface.
- `Timber.cs` builds the palisade, gates and one-piece shelter. `Joinery.cs` builds the modular pieces and chest. Preserve the 2 m grid and door clearance. Check the wall as fencing, under a roof as siding and again after salvage. Keep the icons in `Game/UI/Build/` in sync with the meshes.
- `Game/Art/HaulArt.cs` keeps this finish on the timber store.

The 42-piece test camp uses 66,887 base triangles for its structures, down from 108,558 with the earlier kit. Each modular roof rose from 1,432 to 1,926 triangles for overlapping shingles. Most of the savings came from simplifying the posts, gates and shelter. The count excludes the world, characters, shadows and other render passes.

## Trail kit

![Tools in hand and the fitted riding and hauling equipment in Fernshore](Trail-Kit.jpg)

Warm ash handles, flaked blue-grey stone, jade binding and leather echo the building set. Keep bright edges near the cutting face and clasp. The repeated leaf joins the bags to Finch's cape. Read the timber rack against the sky on a pack animal. Keep saddle cargo behind the rider's legs.

**Source and export.** `Models/Equipment.blend` contains the editable tools, gloves, pipe, tack and a reference copy of the current Reedcrest rig. The Harness, Full load, Light load, Saddle cargo and Saddle supplies collections are hidden on open. Toggle the corresponding collection to inspect a variant. The tools are laid out beside the animal. Edit mesh data in local coordinates to preserve the sockets. From the project root in Blender 4.3.2, choose one of the following.

```sh
# Export edits from Equipment.blend
blender -b Models/Equipment.blend --python-exit-code 1 -P Tools/MakeTrailGear.py -- --export

# Alternatively, rebuild from the procedural designs and current Bracken.glb
blender -b --factory-startup --python-exit-code 1 -P Tools/MakeTrailGear.py
```

Both paths stage `FieldKit.glb`, `Reed.glb` and `TrailGear.glb` under `Builds/Equipment/`. The second also generates a new Blender source there. Review the staged files before copying the GLBs to `Game/Art/`. Keep the edited source in `Models/`. The equipment shader uses the Pigment corner colors. Each rigid part and the weighted mantle use one surface each.

- `FieldKit.cs` shares meshes between first-person `HandGear` and the on-foot `WalkerVisual`. The grip anchors the tool at its origin. The pipe origin sits at the mouth and the hands lie 145 and 399 mm forward. The red bands indicate available sleep darts.
- The axe and spear use the separate Grip and Sleeve meshes. The grip rotates with the tool and the sleeve spans from the wrist to the lower edge of the view. The 560 ms chop reaches the trunk at 280 ms. The 600 ms jab reaches full extension at 240 ms. Keep the flint point 1.38 m forward of the grip. First person and the on-foot rig share the timing curves in `HandGear.cs`.
- `MakeTrailGear.py` casts outward from the ribcage and transfers barycentric skin weights to the cloth. `BrackenTack.cs` keeps the rigid fittings and rider on one raised socket. Keep its 168 mm lift synchronized with the seat transform in Blender. When mounted, the neck tips forward to clear Finch’s hood. Review the crest through the full gait cycle if the rider or rig changes.
- Check all three pack states on each rig. No timber hides the load, 1–12 shows a small load and 13 or more shows a larger one. The saddle, cloth and bags together use 6,890 base triangles before cargo, down from 22,116. The harness, cloth and bags use 5,432 before cargo. Run `StrideCheck.tscn` after reimporting to check the moving hand, reed, load variants, gait changes and rider.

## Understory

![Gathering sites, with Sunbloom, flint, blue reeds, Duskbell, loose sticks and fallen timber](Understory.jpg)

Color and shape should agree with the satchel icon. Look for a tight copper center on Sunblooms, a folded violet skirt with yellow anthers on Duskbells and tall blue heads on reeds. Use cool fractured edges on flint. Loose pale sticks cross one another. The fallen timber in the original study above remains in the Blender library. The game uses upright trees from the forest for both light and heavy timber. The russet shelves on broadleaf trees are decorative.

`Models/Forage.blend` lays out the seven forms in rows. The first three columns are intact. Columns four through six are their matching remnants. Preserve the paired origins and stem positions. From the project root, use one of the following in Blender 4.3.2.

```sh
# Export a hand edit
blender -b Models/Forage.blend --python-exit-code 1 -P Tools/MakeForage.py -- --export
# Rebuild both files from the procedural designs
blender -b --factory-startup --python-exit-code 1 -P Tools/MakeForage.py
```

Inspect the staged files under `Builds/Forage/`. Copy the GLB to `Game/World/` and keep the edited Blender source in `Models/`. The script uses the pigment and welding helpers in `MakeTrailGear.py`. Each ground resource uses a single surface. Spent plants, driftwood and flint show the corresponding remnants until regrowth. A tree stays upright through three chops. The fourth swaps it for a falling copy and removes it from targeting.

`ForageArt.cs` swaps the mesh on an existing site. Gate prompts on `Gatherable` because depleted sites remain visible. The server keeps the original deadlines, yields and tool checks. Every successful chop and live gathering edit can start a short burst within 24 m, up to eight at a time. Save restoration and join snapshots skip this effect. `Cuttings.cs` uses one MultiMesh per burst and at most 32 pieces. Recreate the six positional cues with `python3 Tools/gather_audio.py` using the Python standard library.

## Rocks

Rocks should look worth mining from a distance. Build them as **a block split by a few flat fractures**, then break the bedding away in places. Beds vary in thickness and share one slope. Slabs lose whole corners and overhang where a bed is soft. Keep the stone warm tan with cool shade so that it never competes with blue Flint. Shape and broad planes of tone carry the weathering, over faint level streaks, some iron stain and a darker damp base. Pale lichen forms a few solid, ragged patches near upper edges and leaves most of the rock bare. Avoid outlined rings, evenly spaced dots, level stacks of boxes and cones on a wide plinth.

`RockShape.cs` generates 81 shapes: 36 boulders, 18 knee-high rocks, nine flat slabs and 18 small stones. `Rockery.cs` gives each group of 3 × 3 tiles its own shapes, so one shape is at least two tiles from its next use outside its own tile. Each rock adds its own turn, proportions, stain and lichen from its ID. Collision is the convex hull of the visible vertices, so it bridges broken ledges. Rocks that block are at least 0.65 m tall. The rest are at most 0.40 m tall and can be walked through. Check changes at eye level from 2, 8 and 25 m in both sun and shade.

Faces between levels should read as **weathered natural rock**. `Heath.gdshaderinc` paints the bare ground, near and distant alike, in the colors of `Rock.gdshader` with uneven bumps, pits, stains and moss at several scales, so change both together. Some steep stretches keep their grass and others are plain cliff. Never paint or build layers, courses or joints into a face. `FaceRocks.cs` sets slabs and blocks into each face at the foot, half way up and along the rim, and lets the upper ones lean. The slope has to cover their undersides, or they look stuck on. Ways up stay grassy with rock at their sides, so that a player can pick them out from below. Judge a change from the chase camera at 5 to 15 m, at faces picked by chance on several seeds, in sun and in shade.

### Mountains

The cliffs of the mountains are up to 33 m tall and seen from far away. They are the same rock, paler and grayer, in large quiet planes. Here a few long seams may wander across a face, as long as they start and stop and never close into a net or an even row. From close by the rock shows flakes and scars. Take patterns on a wall from lumps in space, because a map laid on from two sides leaves a straight line where they meet. Set no slabs into the middle of a tall face, where nothing seems to carry them. Rubble, ferns and a line of small stones gather along the foot, also beside a ramp. The ledges are green and carry groves of conifers with open ground between them. Some spots are bare, but never a whole ledge. The turf wears thin into soil and gravel there and a smooth back of rock shows in the middle. Give these spots a ragged edge and no outlines, or they look like paving. The trees get fewer and smaller toward the top, and the green there stays free of trunks and boulders. `Blend.cs` fades one biome into the other over 140 m, so that no line shows between them.

## Field gear and first aid

![Dropped pouch and recovery kit beside a Parasaur with a fitted neck dressing](Recovery.jpg)

Make the **shape describe the state**. A dropped stack sits low with a flared leather mouth, gold cord and leaf tab. Lost gear uses a tall pack with a bedroll and a forked red pennant. The cream diamond carries a dark green cross. Both props can be recognized from either side. The pennant should clear the grass and the kit should sit firmly on uneven ground.

| In play | Mesh in Recovery.glb | Base triangles | Review cue |
| --- | --- | ---: | --- |
| Loose items | Pouch | 1,322 | Narrow drawstring and broad base |
| Gear cache | TrailMarker | 3,118 | Split flag above the roll |
| Critical | Wound and occasional Drop | 624 + 52 | Three tapered slashes on each side |
| Stabilized or recovering | Dressing | 1,132 | Overlapping linen, a jade strap and brass clasp |
| Recovered | No treatment mesh visible | 0 visible | Clean original coat |

`RecoveryArt.cs` shares the mesh resources. `BrackenVisual.cs` fits the soft pieces directly to the living skeleton when first needed. Inspect the lowered neck, upward stretch and mobile pose. The wrap should read against every coat and stay clear of the jaw and saddle. If the cut moves, update the drop origin in the same rest space. The [Blender walkthrough](ASSET-WORKFLOW.md) explains the fitted projection, the hand pass and re-export.

## Coast and interface

![Alderfall inventory, building preview, old coastal trail and the western sound](Canopy.jpg)

The upper row uses the player camera in a stocked woodland test. The lower row shows coast seed **417** from the trail and a raised review camera. These captures use game lighting and materials.

- **Land and sky.** Use cool receding ridges and sparse warm facets facing the sun. Keep the brightest sky near the sun. In the valley, keep the landing and harvest sites easy to read against broken light. On the coast, preserve the swept ochre trail, dark wet sand and moss above the waterline. `CoastWater.gdshader` stretches the shared Strata texture into glints. The seabed controls surf around stacks and terrain edits.
- **Field guide.** Borrow the clasp and clipped corners of the kit. Use the Reedcrest profile on the title, guide and animal panel. Keep Lora for titles, DM Sans for labels and numerals. Preserve the open center of the play view. Use short marks around the compass and a diamond on the equipped slot.
- **Icons.** Use a 128 × 128 SVG with broad facets, a dark blue-brown silhouette and one bright working edge. Check at 32 and 47 pixels on the actual slot background. Match the item's orientation, stone, grip and binding to its held model. Show the usable part clearly. Sunbloom has two rings of pointed petals, Duskbell has a hanging violet bell, and driftwood crosses at the stems.
- **Placement.** Use a translucent rendering of the actual building mesh with warm corner marks. Keep terrain brush marks inside the exact radius. Mint means available and coral means blocked. Preserve the written reason and check the footprint on sloped ground. Keep the previews out of collision and shadow passes.

| Use | Reference colors |
| --- | --- |
| HUD field, panel, edge | `#091919`, `#102825`, `#345850` |
| Body text, focus, available, blocked | `#fff6dd`, `#ffce7a`, `#adedd1`, `#ffa581` |
| Tool edge shadow, knapped flint, glint | `#172122`, `#426379`, `#fff1cb` |
| Straps, leather, stitching | `#143944`, `#844d33`, `#efa94b` |

Use these values for painted references. Check final color after lighting, fog and interface transparency. Keep the strongest contrast on an eye, tool edge or interaction cue. Avoid a black stroke around every leaf, stone and roof plank.

## Review in the game

Run `python3 -B Tools/check_art.py` from the repository root for the eight GLBs. Use the [recovery and interface review](ASSET-WORKFLOW.md#5-check-import-and-review) for the additional `--forage --alderfall` and `--forage --aid-motion` captures.

After the [normal build and import](../README.md#run-from-source), run these commands from Game with a display for captures.

```sh
"$GODOT" --headless res://Art/StrideCheck.tscn
export FERNSHORE_SHOTS="$PWD/../Builds/ArtCheck"
"$GODOT" --resolution 1600x900 --fixed-fps 30 --disable-vsync --audio-driver Dummy -- --shoot --woodland-art
```

Use an empty output folder. Landing and Explorer use the spawn and normal controls. Finch, Reedcrest, Firecrest, Herd and Wood0–3 use review cameras. Add `--walk-in` for 180 frames of third-person play from spawn.

The game menu uses a static render in `Game/UI/Glade.jpg`. The [wiki builder](../wiki/README.md#update-in-the-same-change-as-the-game) renders the same camera on every build. After changing Reedcrest's model, markings or shader, refresh the menu image from the imported assets. The cover capture uses the original woodland clearing on seed 932 to keep the animal clear of the menu.

```sh
"$GODOT" --resolution 1920x1080 --fixed-fps 30 --disable-vsync --audio-driver Dummy -- --shoot --landscapes --cover --plate=7
```

Review `$FERNSHORE_SHOTS/Glade07.jpg` at full size, especially the transition from the cheek to the neck. Copy the approved render to `UI/Glade.jpg` from the Game directory, reimport, then check the exported title screen and the generated wiki homepage.

The woodland, lodge and forage studies use the original bounded valley on seed 11209 so the cameras and building grid stay aligned. Add `--photos=Finch,Reedcrest` to the woodland command to render just those frames. The wiki uses the same option for its named stills. Check new world starts separately with `--verify --continents-only`.

For the lodge, use a fresh output folder and a disposable save location. The following creates a named woodland with no player profile in `Sample/worlds/` under the capture folder.

```sh
export FERNSHORE_SHOTS="$PWD/../Builds/LodgeCheck"
"$GODOT" --resolution 1920x1080 --fixed-fps 30 --disable-vsync --audio-driver Dummy -- --shoot --timber-yard --sample-world --save-dir="$FERNSHORE_SHOTS/Test"
```

Arrival and Courtyard show the first- and third-person views. The other views use review cameras and the last two stage a Parasaur near the shelter. The playable world keeps the wild herd at its ordinary starting positions. Replace `--sample-world` with `--lodge-walk` to record 180 frames of walking onto the porch, opening the door and stepping inside. The check fails if the player cannot enter.

To play, use `"$GODOT" -- --save-dir="$FERNSHORE_SHOTS/Sample" --world=<id>` with the printed world ID in place of `<id>`. For the Windows preview, copy only the fresh world JSON into `Lodge/worlds/` beside the executable. The launcher runs `"%~dp0Fernshore.exe" %* -- "--save-dir=%~dp0Lodge" --world=<id>` from the game directory. Keep profiles, locks and other saves out of the archive.

For the **outfitted camp**, add `--trail-kit` after `--timber-yard` in the command above. Use a new folder. It saves Tide and Ochre with their equipment before any camera staging or test items go into the bag. Package this separate sample under `Outfit/worlds/` and point `Ride-Out.cmd` at its folder and ID. The ordinary game starts with wild animals.

Replace `--sample-world` with `--kit-ride` while keeping `--timber-yard --trail-kit` to capture 216 frames at 30 Hz. The first take cycles through the axe, hammer and pipe. The second stages the mount outside the gate, follows the loaded saddle with a side camera and switches to the normal chase camera for the sprint. Add `--sample-take` for a quick check. The stills after Shoulder use posed views.

For **Understory**, run from `Game/` after importing. The test moves example sites and adds a tool chest only to its own world.

```sh
"$GODOT" --headless --fixed-fps 60 -- --verify --forage-only
export FERNSHORE_SHOTS="$PWD/../Builds/UnderstoryCheck"
"$GODOT" --resolution 1920x1080 --fixed-fps 30 --disable-vsync --audio-driver Dummy -- --shoot --forage --sample-world --save-dir="$FERNSHORE_SHOTS/Test"
```

Arrival uses the player camera. The close views and Wren holding the flower are staged after writing the world. Copy the unclaimed world into `Grove/worlds/` for the Windows launcher. Replace `--sample-world` with `--gather-walk` to record six short approaches in first person. Each take moves the player to a starting mark, walks to the patch, triggers normal input and checks the yield. Add `--sample-take` to draw four frames per approach.

Replace `--sample-world` with `--tool-motion` for a 190-frame review at 30 Hz. The sequence switches between the player view and a side camera. It stages the player's starting marks and two encounters with the hunter. Normal inputs and game timers drive all four axe contacts and both spear hits. Use `--sample-take` for selected frames.

Test normal play at 1440p on Windows with a frame-time overlay. Compare a clear valley, a dense grove, the herd and a mounted sprint. The stretch goal of 100 fps allows 10 ms per frame. A fixed-step capture cannot measure this. Check for grass disappearing in the middle distance and the sun shadow cutoff, currently 52 m for detail batches and 57 m for directional shadows.
