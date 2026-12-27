# Fernshore · Wilderness

**Desktop prototype 0.1.16**  |  Solo and private LAN co-op

Unpack the complete archive and launch **Fernshore.exe** on Windows or **Fernshore.app** on Apple silicon. Choose **New world**, give it a name, and press **Start game**. Use the suggested seed, roll another or type a signed 32-bit integer. A blank seed picks one for you. Every new world starts near the sea. [PLAY.txt](PLAY.txt) lists the controls.

[Player wiki](https://jellison.github.io/fernshore/) · [Run from source](#run-from-source) · [Build a release](#build-a-release) · [Repository and releases](docs/REPOSITORY.md) · [Recovered milestones](docs/MILESTONES.md) · [Developer handoff](AGENTS.md)

## Player wiki

Look up items, recipes, creatures, building pieces and survival guides in the [Fernshore Wiki](https://jellison.github.io/fernshore/). Use the **player-wiki** artifact in Actions to review a development build or preview the site before the first deployment. See [Maintaining the wiki](wiki/README.md) for local generation, screenshots and the release checks.

## Alderfall art preview

This working build brings the [approved art direction](docs/ART-DIRECTION.md) into the main game on the 0.1.13 gameplay baseline. In a woodland, press **V** on foot to see Wren with the Finch face. Watch the Reedcrest herd near the start of seed **11209**. The lean Firecrest Utahraptor still roams and hunts.

![The updated woodland, ranger and dinosaurs](docs/Alderfall.jpg)

The same direction extends to the [coast, menus and field guide](docs/ART-DIRECTION.md#coast-and-interface) and [dropped gear and first aid](docs/ART-DIRECTION.md#field-gear-and-first-aid). Press **Tab** to inspect the inventory, **C** for recipes and **H** for the guide. The crest, sunlit edges, jade cloth and brass trim repeat across the world and interface.

For new assets, start with the [Blender authoring workflow](docs/ASSET-WORKFLOW.md). It covers scripted construction, manual shape and weight refinement, safe re-export and in-game review. Run `python3 -B Tools/check_art.py` from the repository root to validate the Blender exports without starting the game.

The [Alderfall building set](docs/ART-DIRECTION.md#building-set) applies to existing structures as well as new ones. In the Windows lodge preview, extract the complete ZIP and run **Visit-Lodge.cmd** for a 42-piece camp with separate saves. Press **F** at the porch chest and use **T** on the hammer. The 36 timber can stay in the chest while you build nearby. Launch **Fernshore.exe** for your usual worlds.

In the Windows [Trail Kit preview](docs/ART-DIRECTION.md#trail-kit), launch **Ride-Out.cmd** to visit the same lodge with two tamed Parasaurs. Tide wears a riding saddle and Ochre carries 24 timber on a pack harness. The porch chest holds the tools, a reed pipe, darts and flowers. Try **V** with an axe in hand. Open the wide gate before riding out. The outfitted camp saves in its own `Outfit` folder.

The [Understory preview](docs/ART-DIRECTION.md#understory) adds **Gather.cmd**. It opens a separate copy of seed **11209** with a short foraging trail. Open the chest on your right with **F**. Hover over the axe and spear and press **T** on each. Assign them to number keys in the satchel. Hold left click with the axe to fell a tree in four swings. Left-click with the spear for a close jab. Gather Duskbells and other ground resources with **E**. Sample progress stays in the `Grove` folder. Older saves carrying a flint knife load with the spear in its place.

The Windows Firecrest preview includes **Meet-Rook.cmd**. This separate woodland save starts about six metres from the [revised Utahraptor](docs/ART-DIRECTION.md#asset-handoff). On the first visit he is distracted for 30 seconds. Walk around him to check his stance, then give him space. Normal hunting resumes when the timer ends. The preview saves progress in `Rook`.

## Checking performance

Press **F2** to toggle the upper-left counter. It measures rendered frames over about a second and shows the average frame time, pixel dimensions and game VSync setting. Green means at least **100 FPS** (10 ms per frame or less on average). Amber means below 100. **F1** hides the rest of the interface independently.

In the Windows FPS preview, **Test-1440p.cmd** starts a separate copy of the outfitted lodge in `FrameTest` with the game's FPS limit and VSync off for that session. Check for **2560×1440** in the overlay. Larger screens use a centered borderless window. Smaller screens use their current fullscreen resolution. Let the scene settle, then ride into the woods and turn back toward the lodge. A driver-level frame limit can still cap the result.

In the Firecrest preview **Test-Native.cmd** starts the same lodge scene in fullscreen at the desktop resolution with its own save in `Native`. Both test launchers disable the game frame cap and VSync for the session. Check the displayed dimensions before comparing a 3440×1440 ultrawide with 2560×1440.

For a regular build, launch with `-- --fps` to show the counter immediately, `--disable-vsync --max-fps 0 -- --fps-1440p` for the 2560×1440 test or `--fullscreen --disable-vsync --max-fps 0 -- --fps` for the native test in your own worlds.

## Roaming wildlife

Wild animals keep their identities as they travel. A chase can move the Utahraptor and a wild Parasaur into another clearing. When the chase ends each animal chooses its next walk from where it stopped. A whistle can draw the hunter away from camp. It can still wander back.

### Where animals live

Continents are divided into 512 m regions. The seed makes each one quiet, normal or busy, with room for **30, 60 or 90** wild animals of any kind. Only woodland counts. Nothing lives in the mountains yet, so a region that is partly mountain or sea holds proportionally fewer. You will not see the borders. Animals cross them freely and always count toward the region they came from. Walking inland through woodland you usually have a herd or a hunter within 100 m. Quiet stretches still happen, mostly near the coast and the mountains.

A region fills just before you first arrive. After that, wildlife returns only when a region runs low: below 20, 40 or 60 animals. Once per minute of play the game checks each species that can live there in random order until one appears. In woodland that is a **4%** chance of three to five Parasaurs and a **2%** chance of a lone Utahraptor. Most minutes bring nothing. A group arrives about every 17 minutes on average until the region is full, which takes two to three hours of play. New animals appear at least 120 m from every player and 40 m from any building.

Taming is currently the only way an animal leaves the wild. Walking away, waiting and reloading never replace a healthy population. Wildlife holds still while no player is within about 160 m.

An unarmed traveler has 100 health. A bite costs 55. The Utahraptor chases at 10 m/s, faster than your 7.5 m/s sprint. Get behind a solid barrier, turn out of sight or dodge sideways when its head drops. Its warning lasts 0.5 seconds and the crouch before a leap lasts 0.28 seconds.

Wild hunts scatter Parasaurs and can displace a whole group. Injuries and death still apply to tames and players only. The normal HUD shows **H Guide** in the upper right. Open the hammer menu to see available timber.

## Your first tools

All eight hotbar slots start empty. **Q** puts the equipped item away and leaves your hands free to explore. **J** tells a tame to follow or wait. **Shift + J** controls the group.

1. Gather **2 Driftwood and 2 Flint** with **E**. Press **C**, then **7** for a Stone hammer and **8** for a Flint hoe. Each tool costs one of each material.
2. Click the **Inventory** tab. Drag each tool to your preferred slot, or hover over an item and press **1–8**. Close with **Tab**. Press the assigned number on foot to equip the item.
3. **Equip the hoe.** Hold the left mouse button and drag to level the ground to the height of the first spot.
4. **Equip the hammer.** Right-click to open the [build menu](#build-your-first-storehouse). Choose a piece, rotate with **R** and left-click to place it. Right-click again to change pieces. **Q** stows the hammer.

## Continents

Choose **New world** to play on a continent. The seed fixes the coastline first. Woodland and mountains then share the land about equally, and most continents have both. You start in woodland, at least 300 m from the nearest mountain, with a level clearing and supplies. Exploration brings mountains, more woodland, supplies and [wildlife](#where-animals-live). Wildlife around your start follows the same rules as anywhere else, so the first herd may be a short walk away or over the next ridge.

The playtest targets landmasses roughly 2–4 km across. You start facing the water in a level clearing about **30 m from shore**. Walk straight ahead to reach the shallows. Turn around to explore inland. You can see land up to about 6 km away, on foot and in flight. You can wade about half a meter deep. Deeper water stops walkers and mounts until water travel is available.

Inland, the woodland rises and falls in levels of about six meters. The faces between them are too steep to climb on foot or on a mount, and you cannot jump up them. Ramps run up along the faces, cut into the rock. There are few of them. A small ledge has one, and a very large one has a second on another side if there is room 300 m away from the first. Every ledge worth standing on has a ramp, so there is always a way round, but it can be long. Follow the foot of the face. Trees, boulders and supplies stay off the ramps. Between 31 and 56% of the inland tiles we measured near three starts have no face, so there is open ground for a camp. Animals use the same ramps. A follower finds its own way round to you, up to about 170 m. If the ramp is farther than that, lead it or ride it. The Utahraptor runs round a face if that takes it about seven seconds or less. Otherwise it paces and leaves. A wild Parasaur turns down food that it can't walk to.

Mountains follow the same rules on a larger scale. Their cliffs are 8 to 33 m tall with grassy ledges between them, and ramps lead all the way to an open green at the top with at least 30 by 30 m of level ground. You can build there. The tops lie at 100 m or more, some above 400 m. Conifers grow up to the top but get fewer. No animals spawn there, so lead or ride your own up. A tame left below with no ramp near waits and shows **No way round** until you come back for it.

Terrain, vegetation and supplies load in 32 m squares as you move. On returning, you should find the same trees, buildings, leveled ground and harvest timers. To test this, build near shore, walk several hundred meters inland, then retrace your steps. Try saving and continuing while away from the starting clearing.

### Solo debug flight

For now every build has flight. In solo play, press **F3** on foot to take off. The world keeps running. Use the mouse to look, **WASD** to move horizontally and **Space / Ctrl** to climb or descend. Normal speed is 24 m/s. Hold **Shift** for 96 m/s or **Alt** for 5 m/s. **F1** hides the overlay.

Press **F3** again to land and continue on foot. If there is no clear ground below you, stay airborne and try again over land. A save made in flight puts you on foot on the last clear ground you flew over.

On continents, fly up to 600 m above sea level and cross open water. Normal tiles stream around your character. Beyond them you see the same distance as on foot, with its real mountains and trees but without plants, supplies and animals, so descend to look for those. Older maps retain their boundaries.

Animals appear only within about 128 m of the point below you, at any height. Stay low and slow to look for herds. Tree cover hides many of them from above.

Hosting, visiting a friend and practice always block flight. To take it out of release builds later, set `FlightForEveryone` to `false` in `Game/Session/DebugFlight.cs`. The editor would keep it, and so would exports with the custom feature `debug_flight` and runs with `-- --debug-flight`.

## Your worlds

- **Continue** resumes the latest local save. **Load world** lists Continent saves and classic Survival coasts in order of last save. Click a world to open it. Continents from before there were mountains come last. They can't be opened, and their files are kept. The wheel or paging buttons show more saves.
- **Esc** closes an open panel or puts away a tool first. In Explore it opens the game menu. **Save game** and **F5** update the current world. It also saves on creation, after edits, about every 30 seconds during play and on normal exit.
- A new name gives you a separate world, even if the seed is identical. Characters, inventories, buildings, terrain edits and tames stay with that world. Pick **New world** to start over. Old worlds remain in the list.
- Sandbox has been retired. Old `coast-*.json` files stay on disk and do not appear in the menus.

## The classic timber run

Open a classic Survival world (or launch with `-- --survival --seed=417`). On the coast the optional goal is to bring home **24 timber in one trip**.

Build a chest and leave at least 9.6 kg of space in it. Tame a Parasaur and equip a harness. Press **H** then **J** to check for an axe and the two items you need to save a companion. Carry a spare Fiber and Sunbloom in your own bag. Nearby storage can supply construction and crafting. Treatment comes out of your bag.

| In Survival | What happens |
| --- | --- |
| **Hold left click** at a tree trunk | Equip the axe and chop for 4 timber per hit at shore sites or 6 elsewhere. Four hits fell the tree. |
| **T** facing your tame | Stow as much loose timber as fits. The prompt shows the quantity. **F** still opens the full pack. Inside a pack, **T** acts on the hovered stack. |
| **N** in Explore | Set a personal bearing toward storage or resume the run. Face a particular chest to select it. A delivery or reload clears the bearing. |
| **Z** on foot | Divert the Utahraptor. When its head dips, hold a movement key and tap **Ctrl**. Stay ready for its second lunge. |
| **T** back at camp | With no loose timber, dismount and face the loaded animal. You and the animal must both be within 16 m of storage. The entire delivery has to fit, even if it spans multiple chests. |

The arrow points toward the next supply, animal or chest. Pick a safe route yourself. Each of the four green sections is six timber in a single pack. At 24 the guide points home. If the pack lacks room for another bundle, it suggests returning early. Your best delivery lives in the shared world. The goal is optional.

## Leading the herd

On foot in Explore, face a tame and press **J** to have it follow or wait. Use **Shift + J** on foot or in the saddle for the group. The result depends on whether you already have followers.

| Before you press Shift + J | What happens |
| --- | --- |
| Nobody follows you | Call waiting tames within 18 m. The call works around corners. It skips wild, ridden and downed animals and any tame following a friend. |
| One or more tames follow you | Stop all your followers where they are, including any that fell behind. To add just one tame instead, face it on foot and press **J**. |

1. **Try the gate.** Build a narrow gate and have a tame wait behind it. Open the narrow gate with **E**, walk through and continue about 7 m. Press **J** to call your tame. When he gets stuck, equip the hammer, face the gate and press **R** before choosing a piece. Back away to give him room. Press **Q** to stow the hammer.
2. **Turn a corner.** Equip the hammer, right-click and press **6** to select a shelter. Left-click on clear ground with room on both sides and press **Q**. Lead your tame around the shelter, stop and turn the camera. Watch the path he takes and where he settles.
3. **Travel together.** Tame a second Parasaur. Bring both animals close, have them wait, then use **Shift + J**. Walk down the trail and through the wide gate. Leave a few strides free on the far side. Use **J** to park one animal or **Shift + J** to stop everyone following you.
4. **Watch the meadow.** Look north from the far side of the herd toward the inland timber. If the Utahraptor comes into view, watch for wild Parasaurs turning toward it and calling. They may scatter as it closes. Wait for heads to lower before offering another Sunbloom. A hunter interrupting an offer costs no flower, trust or quality.

## From empty hands to a riding saddle

1. **Make an axe and hammer.** Gather 2 Driftwood, 2 Flint and blue reeds with **E**. Press **C**, then **6** for the axe and **7** for the hammer. Click Inventory, assign your hammer to a slot and close with **Tab**. Discovering a material unlocks plans for the whole group.
2. **Start with a chest.** Assign the axe to a hotbar slot and equip it. Aim at a trunk and hold left click to keep chopping. Each hit at a shore site gives **4 timber**. Timber weighs **0.4 kg** each, so you can carry 75 in an otherwise empty bag at full speed. Equip the hammer, right-click, press **0** for a chest and left-click to build. Press **Q** to stow the hammer.
3. **Raise a shelter.** Chop again, face the chest, press **F** and hover over your timber. Press **T** to store it. Close with **Tab**. Carry the third bundle to a dry spot within 16 m of the chest. Equip the hammer, right-click and press **6** for an 8-timber shelter. Left-click to place it and press **Q**. Keep the fourth bundle for a saddle.
4. **Earn a companion.** Find the herd. Stop 4–6 m from a grazing Parasaur and offer a yellow Sunbloom with **E**. Hold still until it eats. Back up and repeat for three accepted offerings. A Contented tame regains stamina faster. For faster recovery from exhaustion, use a sleep dart, guard the sleeper and feed it to earn the Resilient trait.
5. **Choose gear.** A pack harness costs 3 Fiber and carries the full inland haul. To ride, craft a saddle for 2 driftwood, 6 Fiber and 2 timber. Open the tame’s pack with **F** on foot and fit the gear. Keep a spare Fiber and Sunbloom for field treatment.

Trees at the original shore supply sites return after 15 minutes of active play. Inland supply sites and other resources recover after 150 seconds. Trees felled elsewhere in the forest stay cleared. **H**, then **J** opens field notes.

## Build your first storehouse

On foot, level a patch with the Flint hoe if needed. Equip the Stone hammer and right-click. Click an icon or press its number while the menu is open. **R** rotates the preview. Left-click when the outline turns green. Keep placing the same piece, right-click to choose another, or press **Q** to put the hammer away.

For an existing gate, equip the hammer, face the gate and press **R** before selecting a piece. Widening costs 4 timber and narrowing refunds 4. If a preview is active, press **Q** and re-equip the hammer first. **E** opens and closes the gate.

| Key in menu | Selection | Timber | Where it fits |
| --- | --- | ---: | --- |
| 1 | Foundation | 3 | A 2 m square on level ground |
| 3 | Wall | 4 | Follows a cell edge and gains siding beside a roof |
| 4 | Gate | 8 / 12 | Spans two edges. **G** changes the opening width while placing |
| 5 | Salvage | Full refund | Empty chests and protect the last supporting wall |
| 6 | Shelter | 8 | The original quick 4 m hut |
| 7 | Floor | 2 | On dry level land or a foundation |
| 8 | Door | 4 | Occupies one wall span. **E** opens or closes it |
| 9 | Roof | 3 | Requires a wall, a door or a connected supported roof |
| 0 | Chest | 4 | One shared 300 kg chest per ground or deck cell |

A foundation, floor, three walls, door, roof and a chest next door cost **28 timber**. Reuse your first chest and the rest of the house costs exactly one 24-timber delivery. Build outward on a single storey. Each connected roof needs at least one wall or door along its edge.

## Use nearby chests

On foot, open **Tab → Nearby chests** to see one combined inventory for all chests within 16 m of you. Drag items across or hover and press **T** for a stack or **Shift + T** for one. Transfers use the closest chest first and can span several chests.

**Quick stash** puts gathered materials into nearby chests that already hold the same material. It skips items on your hotbar, crafted gear and full stacks. Unmatched supplies stay in your bag. Tame cargo stays separate from all proximity actions.

Aim at a chest on foot and press **F**. In Explore, **E** also works. Drag a stack, use **T** for a quick transfer, or **Shift + T** for one. The right panel closes when the chest is out of reach. Hover a recipe under **C** for an ingredient breakdown.

- Crafting looks within 16 m of the player. It spends the satchel first and then uses the closest chests.
- Building and salvage use chests within 16 m of you, then your satchel. Empty a chest before removing it and leave a support for each roof.
- In Survival, unload a tame on foot with **F** and **Unload**. Only chests within 16 m of both you and your tame count. The whole timber load must fit. The nearest chests to the animal fill first. Crafting and construction leave packed cargo alone.

## Travel on foot

Press **V** to see your character on foot. Hold **W** and change pace with **Alt** (**Option** on Mac) for a walk, no modifier for a run and **Shift** for a sprint. Jump with **Space**. When a trunk or a rock is behind your shoulder, the view slides to the other side. Aim the reed pipe and strafe to see how the shoulders and feet turn independently. The same traveler rides every saddled Parasaur.

The Utahraptor lifts its head to warn, lowers it before a strike and lands in a recovery pose. Watch its head when deciding when to dodge. Wild Parasaurs come in four coats and each one keeps its own name and markings. Look for the head dip that invites a feeding attempt. Walk in too close and the animal lifts its crest.

Breaking line of sight briefly pauses a warning. Stay hidden for more than 0.35 seconds and the warning ends. Once the chase begins, duck behind a wall or a large rock and change direction. The hunter searches near the last place it saw you or heard your whistle. Stay out of sight for more than 2.2 seconds to end the chase. This does not count while the hunter is on its way round a rock face. A solid obstacle can stop a lunge.

## Ride a Parasaur

Approach a saddled Parasaur and press **E**. Keep **W** down. Hold **Alt** (**Option** on Mac) to walk, release it to trot, then hold **Shift** to sprint. Release Shift to settle back onto four feet. **V** looks behind. **E** dismounts.

## Put the reed pipe to work

1. Collect driftwood and blue reeds. Craft a reed pipe with **C**, **2**. Close with **Tab**. Gather purple Duskbells by hand north of the clearing with **E**, then craft sleep darts with **C**, **3**. Keep a Sunbloom for the sleeping animal.
2. On the Inventory tab, drag the pipe onto slot **7**. You can also hover over it and press **7**. The item and its weight stay in your satchel. Every player has separate bindings.
3. Close with **Tab**. Press **7** to equip. Approach a wild Parasaur to within 5–14 m. Aim at the body. Hold the right mouse button to focus, then left-click to fire. A green reticle indicates a clear shot. Missing costs ammunition. Press **Q** to put the pipe away.
4. Stay within 4 m for eight seconds. Offer a Sunbloom with **E** before the animal wakes up.

### Inventory and hotbar

- Craft a flint spear with **C**, **1** using 1 flint, 1 driftwood and 1 fiber. Equip it and left-click to jab at close range. Hits scatter wild grazers and repeated hits drive off the Utahraptor.
- Assign the hammer, hoe, reed pipe, flint axe, spear, Sunbloom, harness or saddle to any of the eight slots. Left-click uses the selected item. **E** handles contextual actions. Darts load from the satchel.
- In Inventory, drag a bound item to another slot to move or swap it. Right-click a slot to clear it. Empty slots have no action and the wheel skips them.
- In Crafting, **1–8** make a spear, reed pipe, sleep dart, pack harness, saddle, axe, hammer or hoe respectively. A reed pipe takes 2 fiber and 1 driftwood. These shortcuts leave your hotbar unchanged.
- On foot, drag a stack to **Drop here** or hover and press **X**. Shift drops one item. Aim at the pouch and press **E** to collect it. Pouches persist in this world and friends can recover them. Sending the last item elsewhere clears its binding. An accidental drag over the landscape cancels safely.
- Press **V** on foot for third person. Walk, sprint and turn to see the revised running motion. A riding Parasaur shifts from a four-legged trot to a rear-leg sprint. The Utahraptor plants its toes and shifts its weight before lunging.

## Try a rescue on a classic coast

In solo play, press **H**, then **P**. Practice starts on a temporary coast with a loaded Parasaur, a nearby hunter and treatment supplies. Repeat **H**, then **P** to return to your saved coast. Practice changes stay on the temporary island. To try first aid, let the hunter bring down the Parasaur before you whistle.

1. **Divert the hunter.** On foot within 24 m, press **Z** before it commits to a strike. Lead it away from your animal. In a regular co-op game, a friend can give aid while you lead the chase.
2. **Make it miss twice.** Face it with the mouse. When its head dips, hold **A** or **D** and tap **Ctrl**. It has committed to a straight lunge. Dodge the second attack too. After two misses, the hunter pauses to recover and stays distracted for 12 seconds. Break line of sight or circle back to the animal.
3. **Stop the bleeding.** A downed tame has up to 150 seconds. Each further hit costs 35 seconds. Keep the hunter at least 8 m away from the animal. On foot in Explore, get within 3.5 m of the tame, press **E** once and stay close for 2 seconds. Successful treatment consumes **1 Fiber and 1 Sunbloom** from your satchel.
4. **Guard the recovery.** The animal rests for 9 seconds, then can follow slowly for 45 seconds before it can be ridden again. Another bite during recovery is fatal. Press **J** to lead it home.

Bleeding continues out of sight while the world runs. The solo guide pauses the clock. Co-op stays live until the last player leaves. A dead animal is permanently lost. Anyone can recover its gear and cargo at the marked bag with **E** on foot. If you die, you return to the starting area and your supplies stay in a separate marked bag.

Each tame has one saddle slot. On foot, open its pack with **F**. Drag a harness or riding saddle into the slot, or double-click the gear in your bag. Swapping returns the previous gear to your bag if the new gear can hold the cargo. Empty the pack to use **Remove**.

## Take the classic trail

- Fit a harness and use **J** in Explore to lead your Parasaur north. For a narrow gate, equip the hammer, face the gate and press **R** before choosing a piece. Stow the hammer with **Q** and open the gate with **E**. Follow the west side of the last bend and watch the trees to your right. Back away when the hunter warns.
- Equip your axe. Hold left click for four swings at an inland tree for 24 timber. Face your tame, press **F**, hover over the timber in your bag and press **T** to load. A harnessed Parasaur can carry all four bundles, **9.6 kg**, in one trip.
- Lead your tame south to your chest and unload. Spend the timber on a storehouse or keep it for a larger build. **F5** saves your coast.

## Saves and co-op

Use the same build on the host and guests. Open **Esc → World & co-op → Host this world**. Friends select **Join LAN game** on the title and type your local address. Solo pauses in the menu. A co-op session continues while players are connected. The host saves everyone's shared progress. Keep TCP 27417 private. [HOSTING.txt](HOSTING.txt) covers dedicated servers, backups, transfers and recovery.

**Continents from builds before save format 14 do not open.** The ground has changed under them, so their buildings would hang in the air or be buried. Load world lists them, says why, and neither changes nor deletes their files. A dedicated server started with `--world=<id>` for one prints the same reason and stops.

Classic coasts in save formats 11 to 13 open in this version and take format 14 with their next save. Older builds cannot open them after that, so back up your saves before upgrading. Classic coasts from before format 11 do not open. The Load world list counts them as unreadable and leaves their files alone.

Named worlds have a stable ID under `user://coasts/worlds/`. Every world uses format 14. A continent also stores how much of its land is woodland and mountain, so a later change to those shares never moves the ground of an existing world, and guests get them from the host. The host and guests need the same format. Keep your private profile on your own machine when sharing worlds. From a terminal the arguments below go **after** the Godot `--` separator. A dedicated server uses `user://server` by default.

| Purpose | Example | Save path relative to the chosen folder |
| --- | --- | --- |
| Create a fresh continent | `"--new-world=Aspen Vale" --seed=11209` | `worlds/<id>.json` |
| Reopen that continent | `--world=<id>` using the 32-character filename stem | `worlds/<id>.json` |
| Classic Survival | `--survival --seed=417` | `survival-417.json` |

The first command creates a new world on every invocation. Reuse the ID to continue it. A bare `--seed` opens classic Survival.

## Run from source

Use **Godot 4.8 stable .NET** and **.NET SDK 10** for this project. The tested Linux toolchain used Godot build 6b1d9928d, matching 4.8 stable .NET export templates, Godot.NET.Sdk 4.8.0 and the .NET 10.0.405 SDK. The standalone packages contain the 10.0.16 runtime. The source package includes the finished models, fonts and sound assets. Python is optional.

On the development Mac, install the Apple silicon .NET SDK and the .NET edition of Godot. Import `Game/project.godot` in the editor, let it finish importing and press the Build button, then Play. The C# project and solution live together in Game. Keep the solution there for export. Allow network access on the first package restore if the Godot SDK packages are not already cached.

The following commands start at the repository root. Set **GODOT** to the full executable path of the .NET editor. For example, if the app was installed under this name, use the following on the Mac.

```sh
export GODOT="/Applications/Godot_mono.app/Contents/MacOS/Godot"
cd Game
dotnet build Fernshore.sln
"$GODOT" --headless --import
"$GODOT" --path .
```

### Check world creation and saving

From `Game`, run the following to check streaming, sample 42 seeds, exercise the graphical menu in a fresh disposable save directory, and test dedicated creation and a returning LAN guest. The menu test requires a graphical display. `--rocks-only` checks rock placement, IDs, density, passages, collision, building over loose stone and the unchanged practice coast. `--trees-only` checks every tree of four whole lands: that near and distant trees agree, that animals fit between them, how many grow at each height, that the greens on the tops stay open, and that a felled tree stays down after streaming, saving and for guests. `--biomes-only` checks how much land each biome covers over 120 seeds, how high the mountains are, the borders, the starts, worlds with a single biome, saves that keep their shares and the height limit. `--wildlife-only` checks spawn odds, region limits, mountains and borders, refills, waking whole groups, saved animals, reloads and several hunters at once. `--lands-only` checks what players, visitors, tames, wildlife and hoe strokes do on a land that is not ready yet.

```sh
"$GODOT" --headless --fixed-fps 60 -- --verify --continents-only
"$GODOT" --headless --fixed-fps 60 -- --verify --biomes-only
"$GODOT" --headless --fixed-fps 60 -- --verify --terrain-only
"$GODOT" --headless --fixed-fps 60 -- --verify --ramps-only
"$GODOT" --headless --fixed-fps 60 -- --verify --faces-only
"$GODOT" --headless --fixed-fps 60 -- --verify --pinch-only
"$GODOT" --headless --fixed-fps 60 -- --verify --rocks-only
"$GODOT" --headless --fixed-fps 60 -- --verify --trees-only
"$GODOT" --headless --fixed-fps 60 -- --verify --far-only
"$GODOT" --headless --fixed-fps 60 -- --verify --wildlife-only
"$GODOT" --headless --fixed-fps 60 -- --verify --lands-only
"$GODOT" --headless --fixed-fps 60 -- --verify --flight-only
"$GODOT" --headless --fixed-fps 60 -- --verify --wild-only --many-worlds
folder=$(mktemp -d)
FERNSHORE_MENU_SHOTS="$folder/images" "$GODOT" --resolution 1440x810 --fixed-fps 60 -- --loopback --save-dir="$folder/save" --menu-test
python3 -B ../Tools/worlds_test.py
python3 -B ../Tools/summit_lan_test.py
```

### Reproduce the checks

Run from `Game` after building. The first two commands check foraging, the tools and the hotbar. The third runs the everyday suite in about ten minutes, including dodge timing, rescue and shelter. It tries players and animals at rock faces on a sample only. The long suite adds `--many-worlds`. It checks the ramps of twelve whole lands, tries the animals on three worlds and the climbs at 12 faces, samples 42 seeds, and every release build runs it. After changing terrain, rocks or animal movement, also run `--verify --ramps-only`, `--verify --trees-only`, `--verify --far-only`, `--verify --terrain-only` and `--verify --faces-only`, which always do the full set. The fourth captures staged in-game views and requires a graphics display. Use normal play without a fixed timestep to evaluate performance.

```sh
"$GODOT" --headless --fixed-fps 60 -- --verify --forage-only
"$GODOT" --headless --fixed-fps 60 -- --verify --tools-only
"$GODOT" --headless --fixed-fps 60 -- --verify
FERNSHORE_SHOTS="$PWD/../Builds/Frames" "$GODOT" --resolution 1600x900 --fixed-fps 15 -- --shoot --build-only
```

The following tests use Python 3.10+, temporary saves and loopback networking. Export `GODOT` as above or set `FERN_EXE` to the absolute path of the current standalone executable.

```sh
python3 -B ../Tools/trail_test.py
python3 -B ../Tools/trail_lan_test.py
python3 -B ../Tools/follow_lan_test.py
python3 -B ../Tools/survival_test.py
python3 -B ../Tools/survival_haul_test.py
python3 -B ../Tools/modes_test.py
python3 -B ../Tools/survival_lan_test.py
python3 -B ../Tools/joinery_lan_test.py
python3 -B ../Tools/belt_lan_test.py
python3 -B ../Tools/drop_lan_test.py
python3 -B ../Tools/expedition_test.py
python3 -B ../Tools/rescue_test.py
python3 -B ../Tools/danger_lan_test.py
python3 -B ../Tools/session_test.py
python3 -B ../Tools/lan_test.py
python3 -B ../Tools/acquisition_test.py
python3 -B ../Tools/herd_lan_test.py
python3 -B ../Tools/haul_test.py
python3 -B ../Tools/cargo_lan_test.py
python3 -B ../Tools/mounted_transfer_test.py
python3 -B ../Tools/build_stock_test.py
```

The follower test stages two tames at the starter gate in a disposable test world. Two guests then exercise individual and group orders, blocked movement and recovery under server control.

The survival checks play through both taming routes, save and reload an earned mount and exercise shared storage with two guests. The trail test stages a 65-second rest at the initial spawn so the loaded animal can reach the hunter. Sighting, whistle, attacks, dodges and delivery use the normal simulation. The modes test connects a Survival player to a Survival server and checks both worlds on disconnect.

The expedition test carries the full haul on seed 417 with wildlife active from the start. A free-roaming hunter may miss the caravan entirely. The rescue test branches one downed animal into separate recovery and loss saves. The LAN test stages a casualty for two clients. The hauling benchmark disables the predator to preserve the P3 comparison.

### Record the P4.9 Survival route

Use a fresh temporary save directory and a graphical display. The scripted player gathers supplies and handles all threats in the normal simulation. The optional `--trail-film` switch records every other rendered simulation step during the encounter. Leave it off to capture only the stills.

```sh
"$GODOT" --headless --fixed-fps 60 -- --verify --trail-only
folder=$(mktemp -d)
FERNSHORE_TRAIL_SHOTS="$folder/frames" "$GODOT" --resolution 1280x720 --fixed-fps 60 -- \
  --loopback --survival --seed=417 --save-dir="$folder/save" --probe=survival-trail --trail-film
ffmpeg -framerate 30 -i "$folder/frames/run%03d.jpg" -c:v libx264 -pix_fmt yuv420p -movflags +faststart "$folder/encounter.mp4"
```

### Record the P4.8 crossing and chase

These staged shots run the normal steering logic. The first command checks the new behavior without a display. The second records 349 frames. Add `--stills` at the end for the blocked follower and controls, or `--sample` for selected frames.

```sh
"$GODOT" --headless --fixed-fps 60 -- --verify --behavior-only
mkdir -p ../Builds/Herd
FERNSHORE_SHOTS="$PWD/../Builds/Herd" "$GODOT" --resolution 1280x720 --fixed-fps 30 -- --shoot --behavior-only
for pass in 1 2; do
  ffmpeg -y -framerate 30 -i ../Builds/Herd/take%03d.jpg -an -c:v libx264 -profile:v high -level:v 3.1 \
    -vf 'scale=in_range=full:out_range=tv:in_color_matrix=bt601:out_color_matrix=bt709,format=yuv420p' \
    -color_range tv -colorspace bt709 -color_primaries bt709 -color_trc bt709 -preset slow -b:v 4500k \
    -pass "$pass" -passlogfile ../Builds/Herd/encode -movflags +faststart -tag:v avc1 ../Builds/Herd.mp4
done
```

### Record a field review

These commands run the same temporary scenario on seed 417. The first exercises movement and encounter timing headlessly. The second records the traveler, a dodge, an approach to the herd and a ride on Tide. Each shot lasts 135 frames at 30 fps. The camera, initial positions and gear are staged. Actor movement and combat use the live simulation. The preview hides the HUD, cuts distant foliage and limits shadows. Use an empty directory and unset `FERN_TRACK` to capture the full sequence.

```sh
"$GODOT" --headless --fixed-fps 30 -- --trail-test
export FERNSHORE_SHOTS="$PWD/../Builds/Field"
"$GODOT" --resolution 960x540 --fixed-fps 30 --audio-driver Dummy --disable-vsync -- --trail-take
ffmpeg -framerate 30 -i "$FERNSHORE_SHOTS/field%03d.jpg" -c:v libx264 -pix_fmt yuv420p -crf 17 -movflags +faststart ../Builds/Field.mp4
```

### Record the mounted transition

Run these commands from Game. The checks use temporary worlds and leave your saved coast alone. The recording uses an empty output folder, with frames 000–119 from the side and 120–239 from the live chase camera. For the video only, the capture mode hides the HUD, reduces distant foliage and shadow range, and disables multisampling. The player controls, collision, saddle and animations run in the normal game simulation.

```sh
"$GODOT" --headless --fixed-fps 30 -- --ride-test
export FERNSHORE_SHOTS="$PWD/../Builds/Mounted"
"$GODOT" --resolution 960x540 --fixed-fps 30 --audio-driver Dummy --disable-vsync -- --ride-take
ffmpeg -framerate 30 -i "$FERNSHORE_SHOTS/frame%03d.jpg" -vf "scale=in_range=full:out_range=limited:out_color_matrix=bt709,format=yuv420p" -c:v libx264 -profile:v baseline -crf 17 -movflags +faststart ../Builds/Ride.mp4
```

### Review the running animations

From Game, use the following to check foot support and skin deformation, then capture a nine-second study of Bracken on a level shore. Use an empty output directory for each take. The scene warms up the gait, captures two 3D samples per video frame and writes individual JPEGs. FFmpeg takes the second image of each pair for 60 fps playback with no temporal blending.

```sh
"$GODOT" --headless --audio-driver Dummy res://Art/StrideCheck.tscn
export FERNSHORE_SHOTS="$PWD/../Builds/Bracken"
"$GODOT" --resolution 960x540 --fixed-fps 120 --audio-driver Dummy --disable-vsync res://Art/CoastStudy.tscn
ffmpeg -framerate 120 -i "$FERNSHORE_SHOTS/view-%04d.jpg" -vf "select='mod(n,2)',setpts=N/(60*TB),fps=60,scale=in_range=full:out_range=limited:out_color_matrix=bt709,format=yuv420p" -c:v libx264 -crf 15 -preset fast -colorspace bt709 -color_trc bt709 -color_primaries bt709 -movflags +faststart ../Builds/Bracken.mp4
```

Set `FERN_TRACK` to 0 for the full Parasaur stride, 1 for the closer study, 2 for the player or 3 for the Utahraptor. By default the first two play in sequence. For a faster capture use `FERN_SHARP=1` and encode at 60 fps without selecting every second frame. The older `StrideStudy.tscn` scene remains available for comparisons. Both scenes are independent of player saves.

## Build a release

Install Python 3.10+, the .NET 10 SDK, Godot 4.8 stable .NET and its matching .NET export templates. Set `GODOT` to the editor executable if it isn't on your PATH as `godot`. Allow local loopback connections for multiplayer checks. From the repository root, run

```sh
python3 build.py
```

This is the same script used by [GitHub Actions](.github/workflows/release.yml). It compiles the solution, imports assets, checks roaming and the full gameplay suite across 42 world seeds, checks riding, the trail and animation, and runs the current Python scenarios in `Tools/`. It tests the project even if `FERN_EXE` is set. A failed check stops the build before export.

The build reads the GitHub tag or a local version tag on the current commit. Untagged builds use the Godot project version. For example, `v0.1.13` produces both ZIPs and `SHA256SUMS.txt` under `Builds/v0.1.13/`. Each ZIP contains `VERSION.txt`. The optional `--version v0.1.13` asserts the expected version. A mismatch fails the build before compilation. Use the [release script](docs/REPOSITORY.md#desktop-releases) to update the game and create the matching Git tag.

Add `--menu-test` to exercise the graphical menu on a display using a disposable save.

### Export desktop builds

Install the matching Godot .NET export templates. From Game, use the presets below. Each Windows and Linux export needs its launcher, PCK and complete data directory. Keep the macOS bundle intact. Include PLAY.txt, HOSTING.txt and the Notices directory alongside each build.

```sh
mkdir -p ../Builds/Windows ../Builds/macOS ../Builds/Linux
"$GODOT" --headless --export-release Windows ../Builds/Windows/Fernshore.exe
"$GODOT" --headless --export-release macOS ../Builds/macOS/Fernshore.zip
"$GODOT" --headless --export-release Linux ../Builds/Linux/Fernshore.x86_64
```

## Where to work

The starting point is `Game/UI/WorldMenu.cs`. Transitions and save ownership are in `Game/Session/WorldSessions.cs`, `WorldStore.cs` and `WorldCatalog.cs`. See `Continents.cs` for the land mask and the choice of the start, `Biomes.cs` for how much land each biome gets and where it lies (`Weights` holds one number per biome, and a change reaches new worlds only), `WorldTiles.cs` for terrain and edits, and `Game/Session/Streaming.cs` for tile lifetime. The opening supplies come from `Habitat.cs`. The bounded valley in `Game/World/Wilderness.cs` now only frames art studies. Outside the starting area, `WoodlandTiles.cs` and `WoodlandForage.cs` use independent tile seeds and natural heights. Raise `RecordFormat.Version` when a change to generation would move the ground under a saved world. Raise `OldestContinent` with it to retire the continents this affects, and `Oldest` when older worlds can no longer be read at all.

`Relief.cs` and `Heights.cs` give continents their levels. The points of a skewed 88 m lattice each wish for a height, and the slope between them breaks into ledges and faces, about 6 m high in woodland and 8 to 33 m in the mountains. `Wish` in `Heights.cs` is the one place that decides how high a land wants to be, and `Mass` in `Highlands.cs` is what a mountain adds to it. Every mountain gets one top with a level square of 30 m, and it has to reach 100 m. A small one rises more steeply to get there. If a land has no other, one cell of woodland beside it may join it. What stays lower turns back into woodland. `BiomeAt` therefore needs the heights of a land, which take a small part of a second. Nothing at this point says whether a ledge can be reached. That takes a look at the whole land at once.

`Ledges.cs` surveys the land at one square per meter and finds the ledges a body 2.32 m wide can walk without a ramp. `Cliffs.cs` follows every face once. `Shelves.cs` fits ramps into them, and `Ramps.cs` chooses among all that fit, outward from the largest ledge of each dry piece of land, so islets are planned too. It walks every ramp on the cut ground before it counts. All ledges of 400 m² or more must be reached.

Planning a land takes about a second in a release build and two or three times that in a debug build. `Landforms.cs` keeps this out of the way. `Prepare` starts it in the background, `Ready` asks whether it is done, and `Await` stays until it is, for loading a world. Whoever asks for the ground too early gets the right answer but stops the game, and `Coast.Waits` counts that. It must stay 0, and every run of the checks ends by testing it. `Game/Session/Lands.cs` holds the rest of the rules: lands are prepared 1,500 m ahead of a player and around every tame, bodies stay still, regions are not filled and hoe strokes from the host wait until the land is there, and a host lets a visitor in only then.

Tiles are prepared on worker threads in `WorldTiles.cs` and `WoodlandTiles.cs`. Only meshes, colliders and bodies are made on the main thread. `Crew.cs` runs these threads for tiles and the distance, tiles first, and leaves two processors free while somebody plays. `Maps.cs` keeps the large maps of one planned land for the next. Code that needs the ground should ask `Coast` for `Steep`, `NearFace` or `NearPath` instead of comparing two heights. `FaceRocks.cs` sets rocks into the faces and keeps them off the ramps and the walls beside them.

On continents one can see 6 km. `FarLand.cs` keeps squares of ground around the player at 4 to 64 m spacing, on foot and in flight, and builds them on worker threads, meshes and trees included. Ticks that load a tile leave the distance alone. A world opens as soon as every square has its outline and the first 300 m are complete. A square bends into the shape of the coarser one before that takes over. It is first drawn from the bare heights and once more with ramps and trees when its land is planned. `FarWoods.cs` asks the same rule as the detailed tiles where trees stand, up to 2 km away. Beyond that the ground has the color of the crowns. Hoe work and felled trees show up too. `FarEdge.cs` hides the distance below the detailed tiles, swaps detailed trees for simple ones about 110 m away and closes the step between the two grounds with a skirt. `Heath.gdshaderinc` paints the ground near and far, and `Haze.gdshaderinc` holds the haze that ground, trees and sky share. Buildings are drawn up to 400 m away. A headless run builds no distance unless a check sets `Watched`. `--verify --far-only` compares it with what a visitor finds, looks for gaps on a walk, beside a land that is planned meanwhile and in a flight at 96 m/s, and says how long the distance kept the main thread. Classic coasts keep `CoastHorizon.cs`.

A host and its guests each work out the land from the seed, often on different platforms. Whatever decides the ground or a solid object on a continent must therefore use `Steady.cs` for angles and powers instead of `MathF`, whose results can differ in the last bit. `--verify --rocks-only` compares three seeds with recorded bits, once with woodland alone and once with mountains. Run it on every platform you release for. The classic coast predates this rule and still relies on `MathF`.

`Game/Session/Footing.cs` finds the way round for followers, hunters and wild animals coming to feed. It measures the room at every half metre of the loaded ground as it is now, with trunks, rocks, buildings and hoe work, and knows nothing about how the ways were made. The classic coast uses it too. Searches count steps instead of time, so a world plays the same on any machine, and all of them together get a fixed number of steps per tick. Those that have taken the fewest steps go first, so a short way never waits for long ones. `TrailRoute.cs` still handles gates, neighbors and short detours.

`Game/Session/Wildlife.cs` holds the spawn table and region sizes. A new species or biome starts with a row there. A biome with an empty row has no wildlife and takes no share of a region. `Population.cs` runs the loop, picks gathering places and gives animals a body near players. Spawn rolls depend on the world seed, the region and a saved counter, so a reload cannot reroll one. Scenarios that need a fixed cast call `StageWildlife` in `Staging.cs`.

The player view covers four tiles in each direction. One more ring is retained on reversal. The host also keeps collision near other players and every animal that has a body. Ordinary movement loads one pending tile per physics tick, nearest first. A tile three or more away lets others go first while a thread still works on it. If none is ready for three ticks, the game waits for one. Arrival and reload fill the immediate view synchronously. Only changed heights are stored, keyed by the two signed 32-bit vertex coordinates packed into a 64-bit integer. The exploration distance does not increase the saved terrain size. Every discovered animal is saved, at about 110 bytes each while nobody has touched it (see `WildRow` in `Records.cs`). Over woodland alone, an hour of fast flight in a straight line finds about 28,000 animals and saves in 3 MB. The limits are 512 MB and two million animals.

`--verify --ramps-only` looks at twelve whole lands on the ground that players get and knows only from the plan where the ramps should be. Every ledge of 400 m² or more must be reached, on islets too. No two ledges may join without a ramp, each must have one, second ramps lead to large ledges only and lie 300 m of walking or more from the first, no ramp may stick out of its cliff or be too steep, and nothing solid may stand on one or hang beside it. It also plans a land twice in another order and on fewer threads. A dinosaur must also get from the shore to the green on every mountain top, and across the border between biomes. The everyday suite does this for seed 16, which has a mountain and a large islet.

`--verify --terrain-only` maps 33 hectares around the landing on three seeds with every trunk and rock in place, and one whole land. It checks that a dinosaur can reach all of it and that nothing stands on the ramps. It also checks that the chase camera moves aside for a trunk behind the player. A player and a ridden Parasaur then go up and down 12 of these ways and run at 12 faces.

`--verify --faces-only` tries followers, hunters, food and grazers at faces on the same three seeds. The faces are picked by a fixed die, so a failure names the spot and does not call for a better one. It also leads a tame that is out of breath over 300 m or more in each world without stopping. It must stay within 20 m of the player. Another tame follows a player from the landing to the top of a mountain, or up the last cliffs only in the everyday suite.

`Game/Session/Pinch.cs` eases a player or a ridden animal out of a crack narrower than its body, where the physics stops every move and even a jump. It acts after 0.4 s without progress, only on an overlap with land or rock or a body held from all sides, and never passes through buildings or animals. It never ends higher than a jump from the last footing would. Only the host or solo game does this. `--verify --pinch-only` builds its cracks from plain blocks, so moving rocks does not change it.

World sampling is procedural in every direction. The scene uses single-precision coordinates with a safety limit of ±8,388,608 m per axis. Precision degrades well before this limit. Long-range sailing would need a floating origin or equivalent coordinate handling.

`--verify --continents-only` walks across a negative tile boundary and into the shallows, samples other landmasses and checks a distant build, harvest, unload and reload. Set `FERNSHORE_CONTINENT_SHOTS` to a directory for a seed 11209 overview at 12 m per pixel. Run without `--headless` for shoreline captures. `Tools/worlds_test.py` also checks a shared terrain edit with two separated guests.

| Folder or file | Responsibility |
| --- | --- |
| Game/Expedition.cs and Cape.tscn | Scene setup, movement, sight lines, camera, interaction and gate crossing |
| Game/Session/HerdOrders.cs and WildAlarm.cs | Which tames answer a group call, how wild grazers spot danger and where they flee |
| Game/Session/Hotbar.cs, Pipe.cs and Drop.cs | Item bindings, authority checks, aiming and loose items |
| Game/UI/Belt.cs and Game/Art/HandGear.cs | Slots, pointer controls, reticle and first-person equipment |
| Game/Session | World records, saves, command receipts, player and server simulation, network transport, guest interpolation and test scenarios |
| Game/Session/WorldStore.cs and Continuity.cs | Per-seed files and backup |
| Game/Session/Chests.cs | Shared crafting, building supplies, salvage and pack unloading |
| Game/Session/CoastKit.cs | Recipe quantities, names, interaction ranges, durations, recovery rates and save validation |
| Game/Session/Meadow.cs, Herd.cs and FieldInteraction.cs | Resource sites, discovery, individual persistence, behavior and interaction prompts |
| Game/Session/Cargo.cs and Hauling.cs | Mass, carrying capacity, individual pack transactions, construction debits and refunds |
| Game/Session/Lands.cs | Who prepares a land and who waits for one |
| Game/World/FarLand.cs, FarGround.cs, FarWoods.cs and FarEdge.cs | The distance: squares, ground, trees and the seam to the detailed tiles |
| Game/Session/Wildlife.cs and Population.cs | Spawn table, regions, refills and waking distant animals |
| Game/Session/Hunt.cs, Rescue.cs and DangerState.cs | Roaming, pursuit, committed lunges, aid, injury deadlines and gear caches |
| Game/Session/Drill.cs and Game/UI/DangerHud.cs | Practice island, threat cues and casualty markers |
| Game/Art/RaptorVisual.cs and Game/Audio/CoastAudio.cs | Hunter animation and positional sound |
| Game/World/ForageArt.cs and Cuttings.cs | Gatherable plants, stone and timber, clipped sites and material effects |
| Models/Forage.blend and Tools/MakeForage.py | Three paired variants per resource form and GLB export |
| Game/Art/HaulArt.cs | Timber store and tool chest |
| Models/Recovery.blend, Tools/MakeRecovery.py, Game/Art/RecoveryArt.cs | Dropped items, recovery markers and fitted first aid |
| Game/UI/Inlay.cs and WorldMenu.cs | Shared panel painting and world selector |
| Game/UI/CargoPanel.cs and Satchel.cs | Inventory grids, item transfers, equipment, stockpile and crafting controls |
| Game/UI/Items, ItemDetails.cs and FieldNotes.cs | Item icons, hover details and journal instructions |
| Game/World/Rocks.cs, Rockery.cs and RockShape.cs | Rock identity and placement rule, streamed placement and batches, and generated shapes with collision |
| Game/World/Trees.cs, FaceRocks.cs, Rubble.cs and Blend.cs | Where trees stand, the rocks and plants on and below cliffs, and how one biome fades into the next |
| Game/World/Relief.cs, Heights.cs, Highlands.cs, Landform.cs, Ledges.cs, Cliffs.cs, Shelves.cs, Ramps.cs and Landforms.cs | Levels and faces, the plan of the ramps and when a land is ready |
| Game/World | Shared terrain samples and collision, seeded coast, rocks, forest, water, lighting and brush marker |
| Game/Build | Placement, snap lattice, support checks, refunds, gate collision and procedural timber meshes |
| Models/Bracken.blend, Hunter.blend, Traveler.blend | Editable Blender 4.3.2 models, rigs and actions |
| Tools/ExportActors.py | Export the three Blender models into Builds/Actors for review |
| Game/Art/Inkwood.cs, Paint.gdshader and Ink.gdshader | Atlas paint, persistent coat colors and tapered actor outlines |
| Game/Art/MotionClip.cs | Shared 60 Hz action sampling for looping motion and timed strikes |
| Game/Art/BrackenVisual.cs, ParasaurVisual.cs, ParasaurFeet.cs | Gait blending, feeding, alert, recovery, calls and contact with the ground |
| Game/Art/BrackenTack.cs and Tools/MakeTrailGear.py | Fitted saddle, fabric, pack harness and cargo |
| Game/Art/TravelerRig.cs, WalkerVisual.cs, MountedTraveler.cs | Boots, cape, hips, upper-body aiming, hands and saddle posture |
| Game/Art/RideTake.cs and TrailTake.cs | Repeatable movement scenarios and recording |
| Game/Art/LiveLens.cs and LivePose.cs | Camera and skeleton interpolation for interactive play |
| Game/Art/StrideCheck.cs, AlderfallStudy.cs, CoastStudy.cs and Studio.cs | Movement checks, the review camera and the test shore |
| Game/Art | Original models, pose curves, terrain contact, materials and gear |
| Game/UI and Game/Audio | Field guide, compass, tool hints and environmental and action sounds |
| Game/FieldCheck.cs and Game/Session/GridChecks.cs | Reproducible physics, gameplay and input checks, plus frame captures |
| Tools | Asset checks, Blender exporters, gameplay tests and sound builders. Blender provides the Python modules for model authoring. Some audio scripts use NumPy and SciPy. |
| docs | Original design 0.42, art studies, initial implementation brief and blank expedition log |
| Notices | Engine, runtime and font notices |

## Continuing the project

Use the [historical brief](docs/START-HERE.md) and [design sections 11–13](docs/Dinosaur-Survival-Design.md#11-first-playable) to review the expedition. Compare avoiding the hunter, drawing it away and returning for a wounded companion. Record solo and co-op outcomes separately. Refine the core loop before adding species or beginning transport experiments.
