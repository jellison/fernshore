"""Player advice. [ids] link to entries, backticks mark keys. Numbers come from WikiCapture."""


def items(f):
    # Every inventory entry needs identification and interaction notes.
    return {
        "wood": ("Material", "Look for loose, crossed branches in the starting glade. Pick them up by hand. "
                 "Chopping standing trees gives [timber], a separate building material."),
        "stone": ("Material", "Look for angular blue-grey rocks on the ground. Search higher ground in mixed groves. "
                  "The tan boulders and stones all over the woodland are not Flint and cannot be picked up. "
                  "Pair Flint with [wood] for a set of basic tools."),
        "reed": ("Material", "Gather the blue reed heads. They often grow in dips. Save at least one Fiber in your own "
                 "bag with a [bloom] for [rescue]. Quick stash can put your spare Fiber in a chest."),
        "bloom": ("Material", "Look for clusters of bright yellow flowers near your starting clearing and across the woodland. "
                  "Face a calm [parasaur] and press `E`, or equip a flower and left-click. Keep another in your bag "
                  "with [reed] for [rescue]."),
        "poppy": ("Material", "Pick the purple, bell-shaped flowers by hand. Each [dart] also needs [reed]. "
                  "Bring a [pipe] and a [bloom] if you plan to tame a [parasaur]."),
        "timber": ("Material", f"Equip a [axe] and hold left click on the trunk. Each hit pays out immediately. "
                   f"Light trees around the start give {f.lightTimber} per hit. The fourth hit fells the tree. "
                   f"Light supply trees grow back in {6*f.Regrow/60:g} minutes. Ordinary supply sites take "
                   f"{f.Regrow} seconds. Other forest trees stay felled. See [hauling] to move a large load."),
        "axe": ("Tool", f"Aim at a standing trunk within {f.Reach} m and hold left click. Each swing takes "
                f"{f.ChopDuration} seconds. Keep the axe equipped through impact. Four hits fell a tree. "
                "Collect [wood] separately from loose branches."),
        "hammer": ("Tool", "Equip the hammer on foot and right-click. Select a piece from [building], rotate with "
                   "`R` and left-click when the outline turns green. Choose Salvage to recover the timber. "
                   "For a gate refit, face the gate and press `R` before selecting any piece. See [storehouse]."),
        "hoe": ("Tool", f"On foot, aim at dry ground and hold left click. Drag from a level spot to carry its "
                f"height across the slope. The brush radius is {f.BrushRadius} m. Prepare a patch before placing a "
                "[Foundation] or [Floor]. Stow the hoe with `Q`."),
        "spear": ("Weapon", f"Left-click to jab within {f.JabReach} m. Each thrust takes {f.JabDuration} seconds. "
                  f"A hit deals {f.jabDamage} damage to a wild animal. Aim at the [utahraptor] to interrupt it, "
                  "then get clear. A jab scatters wild Parasaurs. Sleeping animals and tames are safe from the spear."),
        "pipe": ("Weapon", f"Equip the pipe with [dart] ammunition in your satchel. Hold right click to zoom. "
                 f"On foot, aim at a wild [parasaur] from {f.ShotMin}–{f.ShotMax} m. When the reticle turns green, "
                 "left-click to shoot. A miss spends a dart. The pipe cannot tame a [utahraptor]."),
        "dart": ("Ammo", f"Keep darts in your bag. The [pipe] loads them automatically. Hit a wild [parasaur] "
                 f"before feeding starts. Stay within {f.WatchDistance} m for {f.WatchSeconds} seconds on foot, "
                 f"then use `E` to give one [bloom] before the {f.Rest}-second sleep ends."),
        "harness": ("Gear", f"Fit to a tame [parasaur] for {f.harness} kg plus 1 kg per point of carrying power. "
                    "Open the pack with `F` and double-click the harness. You can also equip it and left-click the "
                    "animal. A harness occupies the same slot as a [saddle]. See [hauling]."),
        "saddle": ("Gear", f"Open a tame [parasaur]’s pack with `F` and double-click the saddle, or equip it and "
                   f"left-click the tame. Close the panel and press `E` to ride. The limit is {f.saddle} kg plus "
                   "1 kg per point of carrying power, including your bag and the pack. Swap to a [harness] for [hauling]."),
    }


def buildings(f, pieces):
    change = pieces["StockGate"]["cost"] - pieces["FootGate"]["cost"]
    return {
        "Foundation": "Level the ground with a [hoe] first. Stand off the tile, place the base, then aim at the "
                      "same square to lay a [Floor]. Remove the boards first when salvaging.",
        "Floor": "Lay boards on flat ground or on a [Foundation]. Stand outside the tile while placing it. "
                 "Line up a [Wall] or [Door] with the edge.",
        "Wall": "Use a row of walls as a palisade. Add a [Roof] to turn exposed stakes into solid siding. "
                "Keep a [Door] or another wall under the roof before removing the last support.",
        "Roof": "Aim at the floor inside a room. Each connected roof needs a supporting [Wall] or [Door] at an edge. "
                "Keep high gate beams clear. Remove the roof before taking away its last support.",
        "Door": "Leave one wall bay free for the frame. Use `E` to open and close it. Doors support a [Roof]. "
                "For a [parasaur] enclosure use a [StockGate].",
        "FootGate": f"Use `G` to choose the narrow preview. Open and close it with `E`. A [parasaur] cannot fit. "
                    f"Face the gate with a [hammer] before choosing a piece and press `R` to widen it for {change} more timber.",
        "StockGate": f"Use `G` to choose the wide preview, then place it. Use `E` to open it for a [parasaur]. "
                     f"Leave room beyond the gate. Refitting it to a [FootGate] returns {change} timber.",
        "Shelter": "Level a broad dry patch first and keep both entrances clear. Rest under cover to speed up "
                   "healing once danger passes. Place a [Chest] close by to supply your next build.",
        "Chest": f"On foot use `F` or `E`. A chest holds {f.chest}. Use Nearby chests in `Tab` to browse "
                 f"storage within {f.StorageReach} m. Empty the chest before salvage. See [storage] and [hauling].",
    }


def creatures(f):
    return {
        "parasaur": {
            "actor": "Bracken", "name": "Parasaur", "image": "coat1.webp", "scene": "grazer.jpg",
            "use": "A wary grazer you can tame, ride and equip for hauling.",
            "stats": {"Temperament": "Skittish", "Taming": "Feeding or sleep dart",
                      "Riding": "[saddle]", "Freight": "[harness]"},
            "sections": [
                ("Finding the herd",
                 f"Parasaurs live across the woodland in groups of {f.herdLeast} to {f.herdMost}. Head inland "
                 "and you will usually have a herd or a hunter within 100 m. The coast is quieter and nothing lives in the [mountains] yet. "
                 "Search clearings and listen for calls. A raised crest signals alarm. Stop running and "
                 "give them room until their heads lower. "
                 "They roam from wherever a chase ends. Look for the name and markings to find the same animal again."),
                ("When herds return",
                 f"Each area of about {f.Region} m supports {f.quiet}, {f.normal} or {f.busy} animals, fewer beside the sea or the mountains. A tame leaves room behind. When "
                 "more than a third of the animals are gone, new ones start to move in, away from players and buildings. "
                 f"That is slow: about {f.refill} minutes for each new group on average. Waiting, leaving or "
                 "reloading never swaps out a healthy population. Travel to find different animals."),
                ("Gentle feeding · Contented",
                 f"Bring three [bloom] flowers. Walk up on foot, stop {f.OfferMin}–{f.OfferMax} m away and press `E`. "
                 "Stand still while the Parasaur approaches. A flower leaves your bag only when the animal eats it. "
                 "Step back into range and repeat until it accepts three. Friends can take turns. "
                 f"Contented restores {100*f.fastRest:g}% stamina per second at rest instead of {100*f.normalRest:g}%."),
                ("Sleep dart · Resilient",
                 f"Equip a [pipe] and shoot a [dart] from {f.ShotMin}–{f.ShotMax} m. You have {f.Rest} seconds. "
                 f"Stand on foot within {f.WatchDistance} m in clear sight for {f.WatchSeconds} seconds and feed one "
                 "[bloom] with `E`. If everyone steps away, watch progress pauses while the wake timer keeps running. "
                 f"Resilient cuts exhaustion from {f.fatigue} to {f.resilient} seconds."),
                ("Near a rock face",
                 "A wild animal only accepts food it can walk to. If you stand above or below it, the offer is turned down "
                 "and you keep the flower. Meet it on its own level."),
                ("Trust and quality",
                 "To switch from feeding to darts, face the animal and press `G` to end feeding. This clears trust "
                 "and leaves spent flowers and lost quality behind. Moving during an offer or letting a sleeper wake "
                 "can cost quality. A hunter interrupting an offer preserves trust, quality and the unspent flower. "
                 f"At full quality either method awards {f.bonus} bonus levels split randomly across vitality, stamina and carrying power."),
                ("After taming",
                 "Press `J` to lead your new companion home. Fit a [saddle] to ride or a [harness] for cargo. "
                 "See [hauling] for group commands. Keep supplies for [rescue] in your own bag."),
            ],
        },
        "utahraptor": {
            "actor": "Hunter", "name": "Utahraptor", "image": "utahraptor.webp", "scene": "hunter.jpg",
            "use": "A roaming hunter that can outrun you and bring down a loaded tame.",
            "stats": {"Temperament": "Aggressive", "Taming": "Cannot be tamed",
                      "Saddle": "None", "Chase speed": f"{f.ChaseSpeed} m/s"},
            "sections": [
                ("Spotting danger",
                 "Watch for scattering Parasaurs and listen for a warning call. The hunter needs a clear view. "
                 "Sprinting and carrying a heavy load make you easier to detect. It favors tames, especially loaded ones. "
                 "A wild chase can move the hunter and herd far from where you first saw them."),
                ("More than one",
                 "Hunters live alone, but the woodland has many. Away from the coast there is often one within 100 m and "
                 "you may meet two at once. None live in the [mountains], but one that is chasing you can follow you in. Each one hunts for "
                 "itself. A whistle draws every hunter within range that has not started its leap. They cannot be "
                 "tamed and never leave for good, so an area where you tame many Parasaurs can fill with hunters."),
                ("Rock faces",
                 "A hunter cannot climb a face, but it knows the way round. If that takes it only a few seconds, it runs there "
                 "and comes at you on your own level. If the way is long, it paces for a moment and leaves. "
                 "A ledge buys time to see where the ramp is. It is not a safe place on its own."),
                ("Surviving a lunge",
                 f"A warning lasts {f.Warning} seconds. When its head drops you have a {f.Windup}-second windup before "
                 f"a straight {f.Leap}-second leap. Hold `A` or `D` and tap `Ctrl` to dodge sideways. On a mount, steer "
                 "clear. Each bite costs 55 of your 100 health. Two missed lunges give you a 12-second opening."),
                ("Drawing it away",
                 "On foot within 24 m, press `Z` to whistle before the hunter commits to a leap. Run away from camp, "
                 "break sight behind solid cover and turn out of view. Wait at least three seconds before circling "
                 "back for [rescue]. A diversion buys time, but the hunter can wander back."),
                ("Driving it off",
                 f"Jab with a [spear] at close range. Each hit takes {f.jabDamage} health and a surviving hunter turns "
                 "on you. At zero health it retreats. Wild animals recover after ten seconds without another hit. "
                 "They remain part of the world. Save your [dart] ammunition for a [parasaur]."),
            ],
        },
    }


def guides(f, pieces, items):
    house = sum(pieces[k]["cost"] * count for k, count in
                {"Foundation":1, "Floor":1, "Wall":3, "Door":1, "Roof":1, "Chest":1}.items())
    tools = [items[key] for key in ("axe", "hammer")]
    kit = " and ".join(f"{sum(tool['cost'][key] for tool in tools)} [{key}]" for key in ("wood", "stone"))
    return {
        "start": ("First steps", "CoastalStart.png", "Start empty-handed and build your first camp.", [
            ("Find your bearings", "Choose New world to start in a level woodland clearing facing the sea. "
             "Try seed 11209 for the beach shown here. Walk about 30 m straight ahead to reach the shallows. "
             "Turn around to explore inland. Look down near your starting spot for loose supplies."),
            ("Find the way up", "Rock faces are too steep to climb. Ramps run up along them, but there are few, and a small "
             "ledge has only one. There is always a way round, though it can be long. Follow the foot of the face."),
            ("Gather and craft", f"Press `E` to gather {kit}. Open crafting with `C`. Double-click [axe] and "
             "[hammer] to make both tools. A recipe appears when your group discovers all its ingredients. "
             "Spare materials can go toward a [hoe] for leveling."),
            ("Set your hotbar", "In Inventory drag a tool into a slot, or hover over it and press `1–8`. "
             "Close with `Tab` and press the slot number to equip it on foot. The wheel cycles through filled "
             "slots. Stow with `Q`. Right-click a slot in Inventory to clear just the binding."),
            ("Build a base", f"Hold left click with the axe at a trunk. Save "
             f"{pieces['Chest']['cost']+pieces['Shelter']['cost']} [timber] for a [Chest] and a [Shelter]. "
             "Equip the hammer, right-click and pick a piece. Rotate with `R` and left-click to place it. "
             "Gather [bloom] before you approach a [parasaur]."),
        ]),
        "storage": ("Crafting and storage", "storage.jpg", "Learn recipes, share supplies and transfer stacks.", [
            ("Discover a plan", "Gather each ingredient at least once as a group. Press `C` to see known recipes. "
             "Hover over one to check quantities. Double-click it or press its recipe number. To craft a second "
             "copy of anything except [dart], move the first out of your bag."),
            ("Use nearby supplies", f"Crafting spends your bag first and then chests within {f.StorageReach} m of "
             "you, nearest first. Building spends nearby chest timber first. Packs stay separate. On foot, press "
             "`Tab` and select Nearby chests, or face a single [Chest] and use `F`."),
            ("Move items", "`T` moves a hovered stack and `Shift + T` moves one. Quick stash adds matching materials "
             "to existing nearby stacks. It skips hotbar items, gear and materials without a match. Use `X` for "
             "a dropped stack or `Shift + X` for one item. Anyone can pick up the pouch with `E`."),
            ("Check your load", f"Above {f.satchel} you slow down. An empty chest holds {f.chest}. A hotbar binding "
             "still counts toward carried weight and clears when you remove the last item. For heavier trips use [hauling]."),
        ]),
        "storehouse": ("Build a storehouse", "lodge.jpg", f"Put up a 2 m square room and chest for {house} timber.", [
            ("Prepare the site", "Drag the [hoe] over dry ground. Stand outside the building tile. Equip a [hammer] "
             "and right-click to choose each piece. Aim, rotate with `R` and left-click when the outline turns green."),
            ("Lay the base", "Start with a [Foundation] and add a [Floor] on the same square. Lay the floor alone "
             "if your ground is already level. Place three [Wall] pieces along the edges and a [Door] on the fourth side."),
            ("Finish the roof", "Aim at the floor and place a [Roof]. Roof sections must connect to a wall or door. "
             "Place a [Chest] just outside the entrance. Open the door with `E`. Build a [StockGate] for your herd."),
            ("Change the layout", "Choose Salvage in the hammer menu and click a piece for its full timber cost. "
             "Empty chests first. Remove the roof before its last support and boards before a foundation. "
             "Refunds go to nearby storage and then your bag."),
        ]),
        "hauling": ("Riding and hauling", "load.jpg", "Lead the herd, fit gear and bring timber home.", [
            ("Fit one piece of gear", f"Stand on foot within {f.PackReach} m of a tame [parasaur] and press `F`. "
             "Drag a [saddle] or [harness] into the gear slot. Swapping returns the old gear to your bag. "
             "Unload excess cargo before switching to gear with a smaller capacity."),
            ("Ride", "With a saddle fitted, close the panel and press `E` near the animal. Hold `W` to trot, "
             "`Alt` to walk or `Shift` to sprint. Release sprint to recover. Use `V` to look back and `E` to "
             "dismount with room beside you. Your bag and the pack share the riding limit. Only the rider can move cargo."),
            ("Lead on foot", f"Face a tame and press `J` to toggle follow or wait. With no followers, `Shift + J` "
             f"calls waiting tames within {f.GroupRange} m, even around corners. It skips ridden, downed and other "
             "players’ followers. Otherwise it stops your whole group, including stragglers. Open a [StockGate] for them."),
            ("Load and unload", f"Face a tame with loose [timber] in your bag and press `T` to stow what fits. "
             f"Back home, dismount and put away any loose timber. Face the tame and press `T` again. Both of you "
             f"must be within {f.StorageReach} m of every receiving [Chest]. The entire delivery must fit across them."),
        ]),
        "rescue": ("Field rescue", "aid.jpg", "Stabilize a downed tame and recover lost gear.", [
            ("Prepare before leaving", "Keep one [reed] and one [bloom] in your own satchel. Nearby chests and packs "
             "cannot pay for treatment. Follow the marker as soon as your tame collapses."),
            ("Make an opening", f"You have up to {f.BleedTime} seconds before the animal bleeds out. Each further bite "
             "cuts 35 seconds off the timer. Use `Z` to lure the [utahraptor] at least 8 m away. Break sight and double "
             "back or have a friend treat the animal."),
            ("Stabilize", "On foot with a clear view within 3.5 m, press `E` once. Stay in reach for two seconds. "
             "Keep the hunter away. Treatment spends your supplies only on success. Guard the animal for nine seconds "
             "as it rises. For the next 45 seconds it can follow slowly with `J`, but cannot carry a rider."),
            ("Recover gear", "Another bite during recovery is fatal. A dead tame is lost permanently. Its equipment and "
             "cargo remain in a marked cache. You also leave a cache when you die and return to camp. Approach the "
             "marker and press `E` to take the contents."),
        ]),
        "mountains": ("Mountains", "Mountains.jpg", "Climb to a summit, build there and bring your tames.", [
            ("Where they are", "Mountains cover about half of the land in new worlds, and most continents have some. You start in "
             "woodland, at least 300 m away from them. From open ground or a ledge you can see them from far off."),
            ("The climb", "A mountain rises in cliffs with grassy ledges between them. The cliffs are 8 to 33 m tall and "
             "nobody can climb them. Ramps run up along the cliffs, so follow the foot of the rock until you reach one. "
             "On top, look for the next. Expect some long walks between ramps."),
            ("The summit", "Every mountain has an open green at the top, with at least 30 by 30 m of level ground. The tops lie "
             "100 m or more above the sea, some above 400 m. You can build there as anywhere else. Conifers grow all the way up "
             "but get fewer, so there is [timber] close by."),
            ("Bring your tames", "No animals live in the mountains yet, so bring your own. A [parasaur] can use every ramp. "
             "Lead it with `J` or ride it. If you leave one below a cliff and there is no ramp near, it waits and the tracker shows "
             "`No way round`. It follows again when you come back for it."),
        ]),
        "worlds": ("Worlds and co-op", "ranger.jpg", "Create a world, save progress and join friends on LAN.", [
            ("Exploring a continent", "Each seed creates continents of woodland and mountains surrounded by ocean. Most have both. "
             "You always start in woodland. You can see land up to about 6 km away, so look for high ground and see [mountains] "
             "before you climb. Terrain, trees and supplies load as you travel. Walk along the shore "
             "or head inland. You can wade in the shallows, but deeper water stops you and your mount. "
             "In third person, the view slides over the other shoulder when a trunk or a rock is in the way. "
             "Your buildings, leveled ground and felled forest trees persist when you return."),
            ("Finding a way up", "Inland, the ground rises in levels. Rock faces between them are too steep to "
             "climb or jump, on foot or on a mount. Ramps run up along the faces. Follow the foot of a face until you "
             "find one. Trees and boulders never stand on a ramp. Animals use them too. A follower "
             "finds its own way round to you, even after you drop down a face. If the way is too long or blocked, it "
             "waits and the tracker shows `No way round` or `Path blocked`. Go back and lead it, or ride it."),
            ("Solo debug flight", f"Every build has flight for now. Press `{f.flightKey}` on foot "
             "in solo play to explore the coast or cross the ocean. The world keeps running. See [controls] for "
             "movement and landing. Saves made in flight resume on foot on the last clear ground you flew over. "
             "Animals appear only within about 128 m of the ground below you, so fly low to look for herds. "
             "Land before hosting or joining a game."),
            ("Seeds and saves", "Each named world has its own character, bag, structures and tames. Reusing a seed "
             "in the same version repeats the landscape. Continue resumes your latest local save. "
             "Load world lists your continents and [classic] coasts. Continents made before there were mountains "
             "can't be opened. They stay in the list and their files are kept. Classic coasts still open, but once "
             "this version has saved one, older versions can't open it. Choose New world for a coastal start. Press `F5` to save or choose Save game in the `Esc` menu."),
            ("Host a session", "In a world open `Esc`, then World & co-op and Host this world. Friends choose Join LAN game "
             "and enter your local address. Only use a trusted private network. TCP port 27417 has no authentication "
             "or encryption. Keep it closed to the public internet."),
            ("Playing together", "The host saves the world. Everyone shares discoveries, animals and chests. Players "
             "keep separate bags. The guide pauses solo play, but time and bleeding continue while friends play. "
             "Disconnect or stop hosting before switching worlds."),
        ]),
        "classic": ("Classic timber run", "coast.jpg", "Follow a bearing on an older Survival coast.", [
            ("Check the map", "Only classic Survival saves have this route. New continents have no fixed "
             "northbound trail or delivery target. In classic solo play use `H` then `P` to practice a [rescue] "
             "on a temporary island. Repeat to return."),
            ("Set a bearing", "Build a [Chest] and fit a [harness] to a [parasaur]. Face a chest and press `N` "
             "to select it or switch back to the run. The bearing is personal. Delivery or reloading clears it."),
            ("Bring home a load", f"The optional goal is {f.Haul} [timber] from a single pack. Follow the trail north, "
             "take an [axe] and watch for the [utahraptor]. Return with the pack and unload it as described in [hauling]."),
        ]),
        "controls": ("Controls", "cache.jpg", f"Keyboard and mouse commands, including {f.flightKey} flight.", [
            ("Context matters", "Close open panels with `Tab` and stow your tool with `Q`. Number keys equip "
             "the hotbar while exploring, choose recipes during crafting and select pieces in the hammer menu."),
            ("Solo debug flight", f"In solo play, close your "
             f"panels and press `{f.flightKey}` on foot to take off. Move with `WASD` and look with the mouse. "
             "Use `Space` to climb and `Ctrl` to descend. Hold `Shift` to speed up or `Alt` to slow down. "
             f"Toggle the overlay with `F1`. Press `{f.flightKey}` again to land and keep walking. Over water or "
             "blocked ground, fly to a clear spot and try again. Flight is disabled in co-op and practice."),
        ]),
    }
