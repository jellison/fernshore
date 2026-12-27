# Dinosaur survival • Game design and Codex handoff

**Untitled project** · Design record 0.42 · December 27, 2026 · Single-player and cooperative PvE · 1–10 players

You can see the mountain from your first camp. Reaching it is one problem. Getting a heavy mining dinosaur there alive, keeping it safe, and bringing the ore home are three more. By the time you solve them, you may have built a road, a fortified quarry and a ship. The next time you see that mountain, you know what it cost to make it yours.

**The premise.** Explore a dangerous procedural wilderness, domesticate individual dinosaurs, and build the settlements and transport routes that let you live farther afield. The player grows more capable, yet a well-equipped veteran caught on foot still has good reason to run.

**First playable approved.** Start with [section 11](#11-first-playable). Tame a Parasaur on a generated coast, bring a load back past a Utahraptor, build an enclosure and return to the same animal after a restart. The [first expedition tests](#first-expedition) cover solo and cooperative play. The larger world described here is the long-term design.

**How to use this file.** This is the editable design record and Codex handoff. Use the decision map to separate agreed scope from proposals. For a specific change, read the relevant system, its open questions and the associated playtests. The game has no official title yet. Windows is the primary play target. The Mac is the preferred development machine. Use Godot .NET and C# for the prototype. Additional release platforms and the production schedule are undecided. This revision describes design work only.

## 00. Decision map

A check means the design direction has been discussed and accepted. Implementation, balance and verification are tracked separately. An open detail inside an agreed section stays open.

| Label | Meaning for the designer and implementer |
| --- | --- |
| **Agreed** | Preserve this player-facing behavior unless the design changes. |
| **Proposed** | A candidate rule, control, implementation or test. Evaluate it before treating it as a requirement. |
| **Example** | A concrete illustration. Species, recipes, values and names remain adjustable. |
| **Open** | A decision still needs design work. Keep the alternatives available. |
| **Deferred** | Leave out of the current scope. Future inclusion remains undecided. |

### Direction established

- [x] [01 • Identity, modes and the expedition loop](#01-identity-and-play)
- [x] [02 • World generation, natural danger and settlements](#02-world-generation-and-settlements)
- [x] [03 • Terrain, building, sailing and life aboard](#03-terrain-construction-and-ships)
- [x] [04 • Persistent wildlife, populations and culling](#04-wildlife-and-population)
- [x] [05 • Taming methods, traits, leveling and scouting](#05-taming-training-and-scouting)
- [x] [06 • Cameras, riding, flight and simple commands](#06-travel-and-control)
- [x] [07 • Death, rescue and recovery](#07-loss-and-recovery)
- [x] [08 • Character attributes, food, climate and farming](#08-characters-survival-and-farming)
- [x] [09 • Technology, shared recipes, equipment and saddles](#09-progression-crafting-and-equipment)

### Design sessions and progress

Work down this list one topic at a time. Record the outcome in the relevant system chapter, update its open questions, and check the item here. [Session briefs](#10-design-sessions) give the starting point for each conversation.

- [x] **A · Art direction** — [Concept B](#a--art-direction--selected), with natural proportions, stylized forms and hand-painted textures.
- [x] **B · World atmosphere** — direction agreed. Seasons deferred indefinitely. Specific exposure warnings remain open for playtesting.
  - [x] [Night visibility, danger and discovery](#night-visibility-danger-and-discovery)
  - [x] [Weather and expedition continuity](#weather-and-expedition-continuity)
  - [x] [Sound and wildlife cues](#sound-and-wildlife-cues)
  - [x] [Day length, moonlight and shared sleep](#day-length-moonlight-and-shared-sleep)
  - [x] [Regional climate without seasons](#regional-climate-without-seasons)
- [x] **C · Combat** — direction agreed. Species-specific effects and balance remain open for playtesting.
  - [x] [Combat on foot and evasion](#combat-on-foot-and-evasion)
  - [x] [Mounted matchups and pack tactics](#mounted-matchups-and-pack-tactics)
  - [x] [Rider controls and species-specific attacks](#rider-controls-and-species-specific-attacks)
  - [x] [Wild retreat and pack behavior](#wild-retreat-and-pack-behavior)
  - [x] [Pursuit and tame responses](#pursuit-and-tame-responses)
  - [x] [Herd controls during taming](#herd-controls-during-taming)
  - [x] [Hit detection, armor and damage](#hit-detection-armor-and-damage)
- [x] **D · Creature roster** — Parasaurolophus and Utahraptor selected for the first playable. The wider opening roster follows in stages.
  - [x] [Recognizable wildlife and plausible additions](#recognizable-wildlife-and-plausible-additions)
  - [x] [Natural wildlife distribution](#natural-wildlife-distribution)
  - [x] Include a ground scout in the opening roster in place of the mining specialist
  - [x] [Opening lineup and first ride pacing](#opening-lineup-and-first-ride-pacing)
  - [x] [Require a compatible saddle for every ride](#saddles-and-rider-actions)
- [x] **E · Inventory and storage** — direction agreed. Keep expedition preparation manual. Details of the controls and settlement boundary remain open.
  - [x] [Animal cargo and pack harnesses](#animal-cargo-and-pack-harnesses)
  - [x] [Weight and stacking](#weight-and-stacking)
  - [x] [Manual expedition preparation](#manual-expedition-preparation) and long-term deferral of saved loadouts
  - [ ] Test equipment, hotbar and quick-transfer controls
  - [x] [Unified local storage and one-click deposits](#unified-local-storage-and-one-click-deposits)
  - [ ] Evaluate [settlement storage boundaries](#settlement-storage-boundaries) and mobile access
- [ ] **F · Technical architecture** — in progress. Hosting, world saves and time rules agreed. Synchronization, recovery and performance testing remain open.
  - [x] [Development and play platforms](#development-and-play-platforms)
  - [x] [Reference machines and frame pacing](#reference-machines-and-frame-pacing)
  - [x] [Mouse and keyboard for the first playable build](#initial-controls)
  - [x] [Co-op size and hosting modes](#co-op-size-and-hosting-modes)
  - [x] [Godot .NET and C# for the prototype](#engine-and-language-evaluation)
  - [x] [Travel times for the first major mining outpost](#outpost-travel-time)
  - [x] [Large home base with 30–50 resident dinosaurs](#home-base-scale)
  - [x] [World-bound characters with optional appearance reuse](#characters-and-world-saves)
  - [x] [Host keeps the world save and can transfer it manually](#save-ownership-and-host-changes)
  - [ ] Specify multiplayer synchronization and region simulation
  - [ ] Test editable terrain, navigation, moving ships and performance at the intended scale

### Decisions to return to

- [ ] **R1 · Fast travel** — compare options once the same supply route has been traveled repeatedly.
- [ ] **R2 · Objectives and endgame** — return before committing to the final progression structure.
- [x] **R3 · Unattended settlements and injury clocks** — direction agreed. Test sleep, combat and timekeeping together.
  - [x] [Protect unattended outposts from new attacks](#protection-and-absence)
  - [x] [Freeze combat left behind when the last player leaves](#combat-already-underway)
  - [x] [Keep encounters live within any player’s view range](#returning-to-a-fight)
  - [x] [Keep critical injury timers running beyond view range during play](#time-and-fairness)
  - [x] [Only planted crops grow while everyone is offline](#when-everyone-is-offline)
  - [x] [Advance to dawn only when everyone sleeps and no qualifying attack is underway](#day-length-moonlight-and-shared-sleep)
- [x] **R4 · First playable scope** — [two-species coastal expedition](#the-proof-of-play) approved. Implementation and playtests are pending.

### Codex navigation

[11 • Approved first playable](#11-first-playable) · [12 • Persistent state and co-op](#12-state-and-cooperation) · [13 • Acceptance scenarios](#13-playtest-catalogue) · [14 • Scope and revision record](#14-scope-and-revisions)

## 01. Identity and play

### What the game promises

**Agreed.** Build an original survival sandbox. The reference points are the danger, useful rideable creatures and individual tame quality the group enjoys in ARK, alongside the stylized atmosphere, precise building, procedural exploration and approachable crafting they enjoy in Valheim. The selected visual direction is the middle panel of the concept sheet in section 10. Give recognizable wildlife original designs, animations, sounds and behavior. Create original artwork, interfaces, assets, world rules and presentation. The descriptions below are sufficient to discuss the game without knowing either reference.

| Principle | A practical design test |
| --- | --- |
| The wilderness remains dangerous | Does a veteran who loses their mount still have to read the terrain and avoid predators? |
| Dinosaurs dominate progression | Can a new species open a route, resource or strategy that a few character levels could never substitute for? |
| Discoveries change plans | Would an exceptional wild animal or a sheltered valley interrupt the trip the player had planned? |
| Travel creates decisions | Does the choice between a scout, a caravan and a ship depend on the job? |
| The world remembers | Can someone return to find a familiar predator and recognize what they built to live alongside it? |
| Construction is a primary activity | Can the group's builder prototype a design, change it and get every material back? |
| Consequences feel earned | Would someone risk taking their best animal because they trust its movement, controls and save state? |

**Agreed.** Favor a smaller, reliable game over rapid growth in features or species. A creature lost because of a bad expedition decision can become a story. A creature lost through a deck, duplicated during load or dragged into a ravine by its follow logic is a defect.

### Who plays together

**Agreed.** Support solo and cooperative PvE. A solo player must be able to perform the core tasks, including piloting, taming, construction and rescue. Friends can specialize through equipment, attribute choices and the work they enjoy. Exclude competitive PvP, hostile player tribes and scheduled attacks on settlements. The player's main opposition comes from animals, terrain and conditions.

**Agreed.** Target 1–10 concurrent players in a world. Support both player-hosted co-op and a dedicated server. A group can arrange to play together at set times or keep a shared world available while the owner is offline.

**Agreed.** Co-op players share the world and its tames. No individual player owns a tame or outpost. The person who tamed an animal or built a gate has no special role in keeping the area active. Any player can use the shared animals and facilities. A saddle, an available seat and other ordinary requirements still apply. Individual characters and their progress remain bound to the world.

**Agreed.** Use one save format for solo, player-hosted and dedicated play. The machine running the world keeps the active save. A group can [move the complete save manually](#save-ownership-and-host-changes) and resume with the same characters, settlements, animals and discoveries. Only a character's appearance can be reused in an unrelated world. When the last player leaves, [only planted crops advance](#when-everyone-is-offline). Server admission remains open.

### A possible first expedition

**Long-term example.** This journey illustrates the broader game across several stages of progression. For the first build, follow the shorter [coastal expedition](#the-proof-of-play).

1. **Survive the shore.** Gather wood, fiber and stone, cook a meal, plant something useful and observe which animals flee before a predator appears. A stone tool is enough to begin farming.
2. **Make a first home.** Build a lean-to or a small raft. Load a bed, storage and a work surface. The raft lets someone search for a permanent site while their possessions still fit on deck.
3. **Earn a tame.** Learn a species' behavior, choose a viable method and accept the corresponding trait. Use its capability immediately. A small scout can be valuable long before a large rideable animal is attainable.
4. **See a better site.** Find a sheltered river mouth below dangerous highlands. Mark a crossing and a herd. A flier can find the route but cannot deliver the equipment.
5. **Commit resources.** Move a mining animal overland or by ship. Grade a path and build a gate, an enclosure and a workshop. Decide whether to transport refined materials or keep manufacturing local.
6. **Face a setback.** An apex predator follows prey toward the worksite. Distract it, let companions cover a rescue, or leave gear behind and lead it away alone.
7. **Change the map through play.** Later trips use the bridge, harbor and shelter built on the first trip. The mining animal stays at the outpost. The player has made a difficult place useful.

### When systems conflict

**Proposed.** First rule out irreversible losses caused by ambiguous commands, physics or missing save data. Then check solo viability, animal usefulness and geography. Preserve the consequence of a deliberate risk. Simplify repetitive handling once the underlying decision is clear. A convenient supply transfer across a worksite is consistent with this goal. A supply transfer across the entire world would settle an open travel decision.

## 02. World generation and settlements

### Geography and danger

**Agreed.** Generate a persistent world with a relatively hospitable starting area. Outside that immediate area, any biome can occur at any distance. Distance from spawn changes the odds of encountering dangerous terrain. A volcanic region near home should be as threatening as one across the ocean. A sheltered meadow far from spawn can be exceptionally valuable because of what surrounds it. Keep individual wild level rolls independent of distance.

**Example.** These weights illustrate the direction discussed. They apply to land. The biome list, numbers and distance scale remain adjustable.

| Biome | Near | Middle | Far |
| --- | ---: | ---: | ---: |
| Meadows | 45% | 20% | 10% |
| Forest | 30% | 25% | 10% |
| Highlands | 12% | 20% | 15% |
| Swamp | 8% | 15% | 20% |
| Mountains | 4% | 12% | 20% |
| Volcanic | 1% | 8% | 25% |

**Proposed.** Interpolate the weights over distance. Select geographically coherent regions, then shape boundaries around elevation, water and adjoining terrain. Measure actual land coverage across many seeds. Large mountain regions and tiny meadows can distort the distribution even if the selection weights are correct. Preserve surprises in individual worlds.

**Agreed.** Mountains are the second biome, beside woodland. Each covers about half of the land over many continents, whatever the distance from the start. The table above stays the long-term idea. A new world starts in woodland. Mountains rise in cliffs with ramps along the faces, up to an open green with room for a base. The tops lie at 100 m or more, some above 400 m. No animals spawn there yet.

- **Biomes.** One plan of ramps covers the whole continent. A biome sets only its heights, rocks, plants and colors, so every ledge of 400 m² or more stays reachable across a border.
- **Existing worlds.** Each world keeps the shares it was made with. Continents from before the mountains are retired. They stay listed and on disk but do not open. Classic coasts still open.

**Open.** Two questions remain for later biomes.

- **Points of interest.** Each one needs a way to reserve level ground with a path to it. Only the landing does this today.
- **Animals.** `Footing.cs` reads finished ground, so it carries over. It handles animals up to about 3 m wide, one climbing limit for all of them and one ground height at each point. Caves, bridges and upper floors would need more.

**Proposed.** Give large landmasses substantial interiors. Mix them with islands, broad channels, navigable rivers, lakes, mountain passes and sheltered bays. Let boats bypass a dangerous shoreline while leaving meaningful inland journeys. A river landing at the foot of a range can become a transfer point between vessels and pack animals.

### A playable starting area

**Proposed.** Validate a generated starting location through what an unequipped player can reach on foot. Include accessible food, wood, stone, fiber, plantable seeds, a plausible early tame and space to build. When water travel is added, give the player a practical way to launch a simple raft. Check slopes, water access and paths around cliffs. Resources on an inaccessible bluff cannot satisfy the starting requirements.

Keep the initial refuge small enough that scouting still matters. A new player can glimpse danger early, take a risk for rare materials and escape with a meaningful reward. Avoid a permanent safety field around starter structures. Wild predators may eventually wander into familiar country.

**Agreed.** Use the [first major mining outpost](#outpost-travel-time) to set the scale of an ordinary overland expedition. A loaded caravan should take 10–15 real minutes each way on an established trail. Allow closer discoveries and journeys that take several in-game days in remote country.

**Open.** Measure actual travel on foot, by mount, with a caravan and by water before setting map dimensions. World limits, land-to-water ratio, river depth, generation order and exact safety checks remain undecided. Fast travel is an independent open decision.

### Why settlements multiply

**Agreed.** Let the player choose a home and establish specialized outposts. A slow, high-value utility animal costs real time and risk to relocate. Once it reaches a rich deposit, it makes sense to build shelter and defenses there, leave it on site and move cargo between settlements. Animals can remain at an outpost indefinitely without feeding runs.

**Example.** A scout spots an iron-rich ridge inland from a quiet bay. The first expedition escorts a mining tame over a dangerous pass. The player builds a walled stable and forge, grades a route down to a dock and ships processed materials home. Later trips start with the mining animal already on site. The road, shelter and ship each remove a specific hardship from the original journey. A solo player can complete every step.

**Proposed.** Preserve the economic life of a settlement. One candidate is gradual replenishment of harvested deposits away from structures, roads and deliberate terrain edits. Another is a durable supply distributed across the region. Test what happens after repeated visits. A quarry should remain worth defending after its first haul.

**Agreed.** Harvested rocks grow back in the same place, at the same size. They return slowly, much slower than dinosaurs repopulate a region. A rock never reappears while any player is near enough to see it happen. It never returns while player-built objects are nearby, so a base keeps the ground it cleared. Rocks are scenery until harvesting is built.

**Open.** Decide how much slower than wildlife rocks should return, and how far away players and buildings must be. Decide resource renewal, depletion, placement exclusions and how a player recognizes exhausted sites. Decide separately whether vegetation may regrow across cleared land. Record persistent changes so regeneration cannot bury buildings or undo excavation.

### Protection and absence

**Agreed.** Threats come from wildlife. Exclude scheduled raids and attacks triggered by wealth, base size or progression. A predator that follows prey into a valley may threaten the animals living there. Walls, gates, natural barriers, guard animals and a risky diversion by the player should all matter. A predator successfully lured away continues living where the chase took it.

**Agreed.** Unattended outposts are safe from new wildlife attacks. An outpost is unattended once it is outside every player’s view range. A predator cannot start an attack on the animals or structures left there while it remains unattended. This holds while the group plays elsewhere and while nobody is online. Returning to the site must never trigger damage for an attack that would have occurred during the absence.

**Example.** The group leaves a healthy mining dinosaur at the quarry and spends several days building at the harbor. A predator in the valley remains a potential threat. The mining dinosaur and the gate are safe from new attacks during the group's absence. The moment the quarry comes within a passing scout’s view range, an open gate can become a real problem.

**Proposed.** During initial loading, restore controls before counting a connecting player as active. If another player is already in range, the ongoing encounter continues. Preloading terrain beyond view range or reading a save for maintenance leaves unattended protection intact.

**Open.** Tune the distance using a remote stable, an inhabited port and a moored ship. The rate of crop growth and the rules for resource replenishment during play remain open. An existing critical injury follows the [rescue timer rule](#time-and-fairness).

#### Combat already underway

**Agreed.** When the last player leaves view range, freeze the fight. Preserve positions, targets, aggression and progress through each attack. Neither side can land another hit, regenerate health or lose interest during the absence. While anyone is playing, an animal that was already bleeding out can still die from its wound. When someone returns, resume the fight with the surviving participants.

**Example.** Two raptors attack a mining dinosaur at the quarry. The last player draws one over the ridge and beyond view range of the quarry. The raptor chasing the player keeps running and can still catch them. Back at the quarry the other raptor and the mining dinosaur freeze mid-fight. If the player returns with friends, they face the same threat with the same damage already done.

**Agreed.** Leaving view range buys time to gather help for a healthy animal under attack. During play, the [rescue window](#time-and-fairness) keeps closing for a critical animal until someone stabilizes it or time expires.

#### Returning to a fight

**Agreed.** If a player can see an encounter, it must already be live. Match the activation radius to view range around each player. Anyone in range keeps the encounter running, even if they are passing through, unaware of the fight or unable to intervene. A direct interaction from farther away activates the encounter before the action resolves.

**Example.** A scout flies over the quarry. As soon as the quarry fight comes into view range, the raptor resumes its attack. Turning the camera away leaves it active. If a friend on the ridge is still in range when the scout flies away, the fight continues without interruption. Only when the last player leaves range does it freeze again.

**Proposed implementation.** Use a common gameplay view distance for the world. Cover the full range at which a player can see live animals. Measure proximity in every direction, including height for a flier. A change in camera direction, fog, a wall or a lower graphics setting should never pause a fight. Check overlapping ranges together so the same encounter advances once per simulation step. Test the distance on fast approaches and with ten players spread across the map. The exact radius and rendering budget remain open.

## 03. Terrain, construction and ships

### Shaping land by hand or mounted

**Agreed.** Allow surface excavation, filling and leveling. The player reshapes the exposed ground surface. Build roads, terraces, trenches and open foundations with these tools. Defer player-dug tunnels, overhangs and underground excavation. Naturally generated caves remain possible as a separate design choice.

**Proposed.** Make a selected reference height persistent across strokes, even as the player moves. Preview the footprint, final surface and resource changes. Let a hand tool finish the edge of a foundation and a directly controlled utility animal clear a broad swath. Both should respect the same target elevation.

| Tool candidate | Builder action | Expected result |
| --- | --- | --- |
| Level | Sample ground or a foundation and lock the height | Match adjoining sections without accumulating steps |
| Excavate or fill | Select a brush size and adjust the surface | Remove or place terrain material inside the preview |
| Grade | Select two endpoints and a width | Create a continuous slope wide enough for a chosen tame |
| Smooth or surface | Blend an edge or apply a finish | Connect the graded area to surrounding land or mark a route |

**Open.** Decide soil and stone costs, excavation limits, shoreline behavior, slope limits and how to handle terrain edits beneath occupied structures. Test edits across terrain boundaries and after reloading. Surface editing alone makes no promise of flowing water or filled artificial lakes.

### Precise, forgiving construction

**Agreed.** Support immediate piece-by-piece construction. Tight snapping, nearby storage access and full material recovery on dismantling are core to experimentation. Use simple support checks. Anchor land buildings to the ground and provide vertical support for roofs. Avoid cascading color grades or hidden strength budgets. Weather causes no structural damage. Shelter and comfort matter. Smoke simulation, ventilation and reusable construction plans can wait.

**Proposed.** Give floors, walls, posts and beams explicit connection points. Recognize a beam spanning supported posts as a valid roof support so a barn can have a wide, unobstructed center. Show which support is missing before the player commits. Preview affected pieces before removing a post. Swapping a wooden post for a stone one in place should preserve valid attachments throughout the operation.

| Builder task | Proposed control or feedback |
| --- | --- |
| Hit a crowded corner | Cycle nearby snap points and highlight the selected pair |
| Match an existing wing | Copy piece type and orientation, then adjust rotation or height precisely |
| Place decoration | Temporarily disable snapping |
| Revise a wall | Replace compatible pieces directly and show the net resource change |
| Build from a stockpile | Show usable nearby materials and explain any shortage |

**Proposed.** Let a parked hauler opt into supplying a build. Consume materials only after validation succeeds. If two players attempt to use the last stack, one valid operation succeeds and the other keeps its preview. Return the original construction cost once on deliberate dismantling. Preserve refunds even if receiving the materials puts the builder over the weight threshold.

**Open.** Specify snap increments, permissible spans and cantilevers, unsupported-piece handling, overlapping storage ranges, refund destinations, container contents and the boundary between dismantling and destruction. Test two players dismantling the same piece simultaneously. The refund should occur exactly once.

### Boats as moving settlements

**Agreed.** Sailing offers a slower, generally safer way to move substantial cargo and large animals. A chosen heading must remain usable regardless of wind direction. Let players build their own ships piece by piece, using familiar construction tools. A settled life afloat is valid. Early on, a small raft can carry belongings while the group searches for a home.

**Proposed.** Let a connected hull anchor construction afloat. Add a helm, propulsion, anchoring and ramps. Reuse ordinary floors, storage, beds, workshops and enclosures where practical. Support steering and docking alone. A cargo deck should be as easy to align as a land foundation. Communicate carrying limits before departure. Explore shallow drafts for small river craft and deeper drafts for large ships.

**Example.** Build a raft from shoreline materials, add a bed and chest, then explore several bays. Later, build a wide ferry with a ramp, lead a mining animal aboard, cross the channel and disembark at a new outpost. A player who prefers a floating workshop can expand the vessel instead of founding a land settlement.

### Safe passage for valuable animals

**Proposed.** Offer an explicit secure and release action while an animal stands on deck. Keep it physically visible and attached to the moving deck until released. Check that the space fits the animal. A secured tame should never pursue a target overboard, drift off during a turn or remain at the departure coordinates. Prevent removal of its supporting deck until it can stand safely elsewhere.

**Proposed.** Test a fully loaded ship through a tight turn, a region boundary, a save and reload, a client reconnect and a docking maneuver. Check rider position, secured status, deck location, storage contents and unique animal identity after each transition. Test a solo crossing and a co-op crossing with another player walking on deck.

**Open.** Resolve vessel damage, grounding, sinking, disconnected passengers, unmoored persistence, deck modification underway, speed and capacity calculations, and how sleeping or respawning on a moving home works. A player who loses a vessel should be able to tell what caused the loss.

## 04. Wildlife and population

### A world of recognizable individuals

**Agreed.** Dinosaurs dominate the wildlife. Most species can be tamed and many can be ridden. Every wild individual persists from its first spawn until death or domestication. Taming preserves that individual's identity. Walking out of range, unloading a region, reconnecting, sleeping or restarting a server must never reroll a creature. A distinctive predator across the river can become a familiar neighbor, an obstacle to settlement and eventually a prized tame.

**Proposed.** Store an enduring identity, species, origin population, appearance, wild stat allocation, current position, health, injuries, and enough behavioral state to resume coherently. Preserve progress through a taming encounter according to its rules. Keep a scout's record of a sighting distinct from the living animal's current position. Knowing where a predator was yesterday need not reveal where it is today.

### Natural wildlife distribution

**Agreed.** Vary encounter density within a biome. Animals congregate in suitable places, leaving quiet stretches between busy areas. Finding a large herd in a valley should feel like a discovery. The number of animals a region can support and their distribution within it are separate design choices.

**Proposed.** Give local groups several plausible places to gather, such as grazing clearings, water access, nesting grounds and cover. Choose a suitable area for a herd, then place its members with room to move. Give solitary animals and packs their own spacing. Allow movement and pursuit to change the distribution over time. Keep an empty stretch empty when the population is healthy elsewhere in the region.

**Example.** A scout crosses a quiet wooded slope and finds a herd gathered along a bend in the river. On the return trip the tracks are still there, but the animals have moved onto higher ground. A pack at the forest edge may be following them. The same individuals remain in the world.

### Local replenishment

**Agreed.** Each species spawns in suitable habitat. Wild populations replenish when their numbers run low. Players can deliberately hunt undesirable individuals to create opportunities for better rolls. A tame leaves the wild population. Travel and time alone never replace a healthy population simply because its stats disappoint the player.

**Agreed.** Divide each continent into 512 m regions. The seed makes each one quiet, normal or busy, with a capacity of 30, 60 or 90 wild animals. All species share that count. Refilling starts when a region falls below 20, 40 or 60 and continues to capacity. A region that is partly sea or mountain holds a share that matches its woodland.

1. Count every wild individual that spawned in the region, wherever it is now and whether or not it is being simulated. Taming removes it from the count.
2. While a region is refilling, run one spawn loop per minute of play. Go through the species that can live in that biome in random order. Roll each one's own chance until one hits and spawns, or until all have missed. The chances do not need to add up to 100%. A loop with no spawn is normal and the next one tries again.
3. On a hit, place the group at a gathering place away from players and structures, trimmed to the space left. If every site is blocked, wait for the next loop.
4. Roll a new individual's identity, appearance and wild stats. No specific level or improvement is guaranteed.
5. The first visit runs the same loop back to back until the region is full, before it can come into view. The starting area has no special rules. A group always comes into view together.

| Biome | Species | Chance per loop | Group |
| --- | --- | --- | --- |
| Woodland | Parasaur | 4% | 3–5 |
| Woodland | Utahraptor | 2% | 1 |
| Mountains | None yet | | |

There are no caps per species. If the rolls fill a region with raptors, that is what lives there.

**Example.** A normal woodland region holds sixty animals. Taming twenty leaves forty, which is still healthy. Taming one more starts the refill. At these odds a group arrives about every 17 minutes of play, so the region needs about two hours to hold sixty again. The newcomers could have less desirable stats than the ones just tamed.

**Open.** The capacities were raised six times after the first playtest found the woodland almost empty. Watch whether hunters are now too frequent and whether a refill of two to three hours feels right. Wild animals cannot die or leave yet, so only taming makes room. Raptors cannot be tamed, which means a region where players keep taming Parasaurs slowly collects raptors. Settle this along with wild deaths. Test whether long migrations leave the original region too empty. Also decide which ecological events advance outside active play. Persistence does not require simulating every fight across the map.

### Organic danger and readable behavior

**Agreed.** Night travel in the wild is an intentional risk even for experienced players. Keep rare nighttime opportunities compatible with persistent individuals. See [night visibility, danger and discovery](#night-visibility-danger-and-discovery) for the design target and candidate encounters.

**Agreed.** No scheduled raids. Encounters at home come from nearby wildlife. A player can deliberately draw danger away from a settlement at the risk of their own life. Teach creature abilities through behavior in the wild. A useful alarm call should already warn an attentive traveler before the caller has been tamed.

**Proposed.** Give species distinct reactions to proximity, injury, threats to a herd, vulnerable prey and competing targets. A territorial animal may break pursuit at its boundary. A roving predator can follow prey into new ground. Let creatures search the last place they saw or heard a target, lose interest, then resume plausible local behavior. Avoid a universal command to walk directly back to the spawn point.

**Example.** The player leaves valuables at home, attracts a predator's attention and runs around a ridge. The predator catches and kills the player. On respawn the homestead is safe for the moment. The animal still exists beyond the ridge and could wander back. Test this story with one player, two cooperating players and a save between the chase and the return home.

## 05. Taming, training and scouting

### Multiple ways to tame each species

**Agreed.** Offer more than one compatible approach per tamable species. Discovering those approaches is part of exploring. Keep preparation, tranquilization, preferred foods, protecting a vulnerable animal and passive interaction available where appropriate. A player should be able to select an approach based on the creature's future job, the terrain, immediate danger and supplies on hand. Breeding, inheritance and mutations are deferred.

**Proposed.** Start each species design with two viable approaches. Give each an observable clue, eligibility conditions, player actions, progress feedback, mistakes that affect effectiveness, a way to fail or disengage, and a permanent trait. One approach should be achievable alone without waiting for a rare accident. Cooperative help can make a difficult attempt safer. Sharing material discoveries does not resolve how personal observations or journal entries are shared.

**Example.** Candidate pairings and effects follow. These illustrate the design space. Species assignments, action sequences, trait names and balance are provisional.

| Method | Player action | Possible permanent trait |
|---|---|---|
| Knockout | Prepare a trap, tranquilize, protect the animal and supply preferred food | Resilient improves resistance to torpor or disabling effects |
| Passive feeding | Learn a safe approach and offer preferred food while the animal is relaxed | Contented improves natural healing at rest |
| Rescue | Stabilize an eligible wild casualty and protect it through recovery | Devoted gains strength when its current rider is hurt |
| Cooperative hunting | Help the animal pursue its chosen prey and share the kill | Pack Hunter rewards attacking an ally's target |
| Dominance | Survive a species-specific challenge and cause it to yield | Fearless improves fighting against larger creatures |
| Conditioning | Build familiarity through a repeatable behavior over several encounters | Disciplined reduces stamina costs for utility work |
| Mutual protection | Defend the animal or its herd before a casualty collapses | Guardian improves defense while protecting allies |

**Agreed.** The method confers a lasting, matching trait. Method choice and execution quality are separate. A trait can reflect a particular species' work. Food may be a taming ingredient. Domesticated animals have no hunger meter, feeding upkeep or starvation.

**Proposed.** Give every compatible method the same maximum effectiveness. Good execution can yield a perfect tame either way. If one trait always wins for a species, compare its value at an established base, on an expedition and during an emergency before changing its strength.

**Example.** For a single raptor, a rescue could yield a companion that excels when its rider is injured. Helping it hunt could produce a specialist in coordinated attacks. Both outcomes start with the same wild individual and can earn the same number of bonus levels. Different rolls can still put those levels into different attributes.

### Rescue eligibility and edge cases

**Agreed.** Rescue taming requires a naturally occurring injury. Players may search for an opportunity. They cannot create one by injuring a creature themselves or using a tame to do so.

**Proposed.** Evaluate the entire injury encounter. Keep causal responsibility for direct hits, player traps, damage over time and attacks by domesticated animals, including those acting on another player’s commands. Save this information while the encounter remains active. A different healer, a predator delivering the final blow, or a reload must never erase player involvement. An independent event after full recovery can qualify again. Permit treatment without granting a trait or taming progress when the incident is ineligible.

**Open.** Define where a fresh encounter begins and how to treat deliberately lured predators, accidental friendly fire and mixed causes. Specify when a method becomes committed, how to signal it and what happens if a condition for another method is met. A successful tame should award its method trait once even if two players complete the last action together.

### Where individual capabilities come from

**Agreed.** Keep these contributions distinguishable in saved state and in the player's understanding of an animal.

| Stage | Determines |
|---|---|
| Species | Base abilities, usable equipment, attribute scaling and available specializations |
| Wild level | Size of the randomly distributed starting allocation, independent of distance from spawn |
| Wild allocation | Potential for a particular job. A lower-level animal may have better stamina or capacity |
| Taming effectiveness | Bonus levels earned through execution, with randomized allocation |
| Taming method | Permanent trait associated with the successful approach |
| Training after taming | Experience and subsequent stat points deliberately allocated by the player |

**Proposed.** Let relevant species invest directly in skills such as scouting or harvesting efficiency. Use the existing point budget so specializing has an opportunity cost. Preserve the original allocation and bonus rolls for inspection. A reconnect or equipment swap cannot cause another roll.

**Example.** A lower-level pack animal with a favorable wild allocation can carry more than a higher-level one. A player may look for high starting capacity, choose a stamina-saving trait, invest earned points in health and later swap from a cargo saddle to an expedition saddle. The underlying wild stats and earned trait remain intact.

**Open.** Set level bounds, distributions, experience sources, advancement cost, stat caps and effectiveness curves through playtesting. The suggested wild ceiling of 150 is illustrative. Check that a starter species can remain useful in its niche and that powerful late species still justify the expedition.

### Scouting as a trainable ability

**Agreed.** Make good scouts worth finding and raising. Their wild proficiency and subsequent training determine what the rider can learn. Scouts can include terrestrial animals and small companions carried on the shoulder while riding another dinosaur. Leave room for specialists with different strengths. The spyglass supplies magnification. The animal supplies detailed assessment.

**Proposed.** Separate the reach of observation from the precision of analysis. Begin with visual identification and behavior visible to anyone. Resolve progressively richer information only when a scout can perceive a target.

| Proficiency | Candidate observations |
|---|---|
| Beginning | Species, level and basic identity |
| Developing | Health, injury severity and obvious strengths |
| Skilled | Relative weaknesses and approximate wild allocation |
| Expert | Exact wild allocation for attributes the scout can assess |
| Specialist knowledge | Preferred foods, behavior or a clue to a compatible taming method |

**Example.** An aerial scout locates a herd and helps the player plan a route. A shoulder companion turns toward a hidden predator and gives a recognizable warning. On the ground a trained scout compares two candidates at close range. A tracker can help find an injured animal before it bleeds out. None of these observations guarantees a future bonus roll.

**Proposed.** A field journal could record species, habitat, likely diet, temperament, observed abilities, natural enemies, methods discovered and known uses once tamed. A second route to taming can remain a surprise even after the first success. Decide how much a skilled scout reveals in advance, including the trait the player is pursuing.

**Open.** Decide whether affinities restrict certain species outright or improve range, accuracy or speed. Decide which observations remain available at altitude, whether a shoulder companion can accompany a flier, and which facts belong in a field journal. Test whether the player can infer a first taming method without already owning a trained scout.

## 06. Travel and control

### Three different reasons to travel

**Agreed.** Getting a flier should create more reasons to take the next ground expedition. Heavy cargo, riding out with fighting animals and relocating a utility dinosaur must remain serious logistical decisions. Give each mode a job that still matters once the others are available.

| Mode | Main use | Cost or risk | What success looks like |
| --- | --- | --- | --- |
| Overland | Fight, harvest, tame and move supplies inland | Terrain, wildlife, narrow passes and the pace of the animals | A path cut through difficult ground becomes a dependable route |
| Air | Survey a route, locate animals or spot a site | Exposure in flight, minimal equipment and hard choices about landing | The rider returns with information and a reason to assemble a caravan |
| Water | Move a household, heavy cargo or large animals | Slower travel, access to water, loading and landing sites | A solo builder can take a small home along while searching for a permanent one |

### Perspective and direct control

**Agreed.** Favor first person on foot and third person when mounted. Make switching configurable where practical. The design can accommodate different preferences in co-op. Prioritize a clear view of what the character or animal is about to do.

**Proposed.** Remember the user's choice per activity and restore it on dismount. Scale follow distance to the mount. Test entering low gates, a ramp beneath a roof, building inside a tight corner and looking backward while moving. A third-person camera that sees past a wall does not give the rider or their tool a clear path through it. Check placement and hit previews from the actual action origin.

**Agreed.** The player directly controls gathering and earthmoving. A dinosaur's specialization changes what the player can do while riding it. Defer work zones, automated resource collection, hauling orders, scheduled jobs and autonomous settlement labor. Ordinary following and combat responses remain available.

**Example.** A mining animal exposes a preview at its actual strike location. A construction animal can use a previously sampled elevation on each pass. The rider chooses every stroke and can leave the last little corner for hand tools. Avoid making a builder aim through a dinosaur's head to see the ground.

### Air travel rules

**Agreed.** Fliers carry virtually nothing and cannot pick up other dinosaurs. Flying should expose the rider to credible threats. Preserve the excitement of finding a shortcut, a herd or a rare site without allowing a bird to move a mining operation or replace the supply run.

**Agreed.** A scouting flier has a very small weight allowance. There is no separate cargo slot cap. Many light items are possible within the allowance, subject to any flight-specific equipment restrictions.

**Proposed.** Make the total permitted load explicit before takeoff. Check worn armor, equipped weapons, the hotbar, containers, saddle storage, passengers and shoulder companions as relevant. A character's Weight investment or a cargo saddle cannot silently turn a scouting bird into a freight animal. Show exactly what has to come off and provide a straightforward place to leave it.

**Example.** From a safe ridge the rider sees a herd and fresh signs of a predator near a pass. Over open ground a territorial flier calls, circles and gives pursuit. The player chooses whether to risk a closer look, turn back early or land somewhere with uncertain ground cover. The information is valuable even after a flight with an empty inventory.

**Open.** Decide whether weapons can be carried, whether any can be used in flight, the allowed kit, endurance, forced landings, threat distribution, altitude, unlock timing and shoulder companions. A passing storm must leave scouting viable. Test tiny but high-value goods as well as bulk ore. Any late-game heavy flier requires a separate decision about what happens to the game's travel economy.

### A small command vocabulary

**Agreed.** Keep the player's command set short. A follower targets the player, including while the player rides, swaps mounts or dismounts. The rider's current dinosaur never silently becomes a separate leader.

| Action | Group | Individual | Intended result |
| --- | --- | --- | --- |
| Follow me | Yes | Yes | Follow the player while keeping useful spacing |
| Stop following | Yes | Yes | End the travel order while retaining the chosen demeanor |
| Go here | Yes | — | Move to reachable space near the indicated point |
| Attack here | Yes | — | Direct the group toward the indicated threat |
| Change demeanor | Yes | — | Set a standing response such as passive, passive flee or [attack my target](#pursuit-and-tame-responses) |

**Agreed.** Any player can direct a shared tame. The game tracks its current rider, follow target and orders. The original tamer receives no command privilege.

**Open.** Define which nearby animals listen, how conflicting orders from two players are resolved, how a point or target is selected and which temporary orders restore a preceding follow order. Explicitly resolve priority between passive flee, attack, stop and a new command. A named-group editor, leader hierarchy and manual formation controls are outside the requested command set.

### How good following feels

**Agreed.** Followers arrange themselves automatically and settle when the player stops. Each animal keeps enough room to avoid repeatedly nudging the others out of position. No formation management is required.

**Proposed.** Keep a stable place for each animal that accounts for body width, turning room and stopping distance. Use the player's direction of travel independently of where the camera points. Retain the assigned place while it remains usable. A small position error is acceptable. Stop once inside a comfortable area and resume only when the leader has moved far enough.

1. In open country, leave space for the player to turn, dismount and access saddles.
2. At a gate, bridge or switchback, follow recent safe points on the traveled route. Queue in single file if needed. Reject a shortcut across water or a cliff that the species cannot safely traverse.
3. If a large animal cannot fit, let it stop safely and show which animal is blocked. Let the player widen the gate, choose a route or lead it individually.
4. Resume a loose arrangement after the bottleneck. Looking back to count the animals must leave them settled.
5. On a ship, a secured animal obeys the deck constraints first. On release, make its current movement order clear.

**Deferred.** Matching the player's speed to the slowest traveler is a convenience feature. Baseline following has to work at varying speeds without it.

## 07. Loss and recovery

### What is at stake

**Agreed.** A player death leaves a marked, recoverable cache of gear. Retain learned knowledge and invested attributes. Avoid experience loss and skill decay. Reaching the cache and helping any stranded animals are already meaningful consequences. An animal that dies permanently is gone. Recovery happens while it is still alive.

**Proposed.** Keep a separate marker and container for every unrecovered load, including repeated attempts. Permit a quick take-all operation with safe re-equipping where possible. Preserve the link to the fallen character and the equipment state. Keep unclaimed contents recoverable across saves. Offer a valid bed or world spawn. Resolve how the cache can be reached if its original position is below terrain, on a moving ship or in deep water.

**Open.** Cache lifetime, respawn rules, unclaimed gear in shared games, co-op revival of players and the behavior of surviving tames after a rider dies need explicit decisions. A following tame should never be accidentally ordered to cross the world or ocean toward a respawned player. A death cache is separate from the open fast-travel question.

### Critical injury in dinosaurs

**Agreed.** Use a rescue window to make bringing a favorite dinosaur feel worth the risk. A critical animal collapses and can die from blood loss or continued attacks. Intervening requires getting to it and creating enough safety to treat it. Support solo and co-op rescues. Apply the same basic injury state to wild animals so naturally injured candidates can qualify for rescue taming under section 05.

| State | What the player sees and can do | Candidate transition |
| --- | --- | --- |
| Active | Move, fight or work. Damage matters even when retreating | On reaching zero health, collapse if eligible |
| Critical | Down, visibly bleeding, unable to act. Protect it, draw off the attacker or give aid | Timely treatment stabilizes it. Time or further damage can kill it |
| Stabilized | Bleeding has stopped. It remains exposed and cannot instantly return to combat | Once able to stand, begin impaired recovery |
| Wounded | Slow or restricted. Guard it, escort it out, or build temporary shelter | Recover over time. A second collapse during this period may be fatal |
| Dead | Permanent end for that individual. No spirit recovery | Clear active orders, reconcile population and persist the loss once |

**Proposed.** Try a two-to-five-minute bleed window as a tuning experiment. Playtest whether one player can draw off a predator, treat the animal and arrange cover. Favor threats that respond to a player fighting back. Explain when additional damage shortens the window. Test death during the wounded period as a limit on repeated combat revives. Recovery speed, medical materials and how quickly the animal can walk are open.

**Example.** A predator downs a hauler. In co-op, one player rides a noisy loop to lead the predator away while another stabilizes the casualty. Alone, the rider diverts it around a ridge and returns by a short path. Building a crude stockade might be safer than attempting the pass before dark. Neither path should require feeding the animal.

**Proposed.** Pause ordinary regeneration during combat. Restore health gradually in safety, faster while resting and faster again in shelter. Medical supplies can speed recovery. A rescue reward cannot come from injuries inflicted by the player or their animals.

### Time and fairness

**Agreed.** A critical injury timer keeps running during play even when every player leaves view range. The encounter freezes and the wound keeps bleeding. The group cannot extend the deadline by riding away, unloading the area or crossing the boundary repeatedly. A passing scout can restart combat without affecting the rate of blood loss.

**Example.** A downed animal has 30 seconds left when the party leaves range. The attacker freezes mid-strike. After 20 seconds of play elsewhere, the animal has 10 seconds left. If the full 30 seconds elapse without treatment, the animal dies from blood loss. The frozen attack never lands. Animals that were healthy when left at a quiet outpost remain safe.

**Playtest priority.** A fast mount takes 4–6 minutes to ride from home to the first major quarry. Even the fastest round trip takes about eight minutes. With a proposed 2–5 minute window, a player cannot fetch supplies from home and return in time. Test whether a prepared solo player can divert a predator, return and stabilize the casualty using field supplies. Also try supplies kept at the outpost. Record time spent making the area safe separately from time spent treating the wound. Tune the window and treatment time together.

**Agreed.** If a friend keeps playing elsewhere, the timer continues. When the last player leaves, the timer freezes with the world. The first player back resumes with exactly the time that remained. Disconnecting never restores time already spent.

**Proposed.** Show the remaining rescue time for a critical tame and keep it visible to the group after the area unloads. Explain whether a death came from blood loss or a further hit.

**Agreed.** The rescue timer runs while the group waits for everyone to sleep. When a valid skip occurs, it preserves exactly the time remaining at that moment. A critical animal with 30 seconds left still has 30 seconds at dawn.

**Open.** Decide how an in-session solo pause affects rescue time. Resolve simultaneous treatment, damage and expiry once, with one outcome and at most one treatment cost.

## 08. Characters, survival and farming

### Character growth

**Agreed.** Players invest earned points deliberately. Each point spent on one attribute gives up a possible improvement elsewhere. Avoid separate skill tracks for individual weapons, tools and activities. A veteran left on a beach with no equipment or tames should feel more capable than a newcomer and still fear a raptor.

| Attribute | Benefit | Balance check |
|---|---|---|
| Health | Raises maximum health | A mistake is more survivable. Apex predators still threaten equipped players. |
| Stamina | Extends exertion before a rest | Sprinting, fighting and working all benefit. A mount still changes the scale of an expedition. |
| Weight | Raises carrying capacity | A builder makes fewer trips. Bulk freight still favors animals and ships. |
| Speed | Improves movement speed | Repositioning gets easier. Dangerous predators can still run down a specialist. |
| Melee | Improves close combat and manual harvesting | Hand tools remain useful for precision work. A specialist tame wins on throughput. |
| Fortitude | Improves tolerance of environmental hazards | A specialist has more freedom to mix armor pieces. Extreme climates still demand preparation. |

**Open.** Set experience sources, thresholds, point limits, attribute curves and any retraining rules through playtests. Include the combined effects of food, clothing and character investment when checking extremes. Poison and torpor are possible additional uses of Fortitude.

### Meals, climate and rest

**Agreed.** Eating supplies temporary Health, Stamina and Fortitude bonuses. A character can function without a meal. Skip mandatory human hunger and thirst upkeep. Better cooking should make a dangerous trip worth preparing for.

**Proposed.** Start with three concurrent food slots. Show each food's three bonuses and remaining duration. Give the player enough information to choose a meal for a particular expedition. Decide duplication, replacement, expiration and the effect of a shrinking health maximum before tuning recipes.

**Example.** A porter chooses stamina for the climb. An escort favors health. On a freezing ridge both may trade part of that advantage for a high-Fortitude dish.

**Agreed.** Clothing and armor carry distinct thermal properties. Picking equipment for local conditions matters alongside physical protection. Shelter offers environmental protection. Sleep can advance the world through the night. The rested benefit improves both health and stamina recovery, and comfort gives a settlement's furnishings practical value.

**Proposed.** Use lightweight clothing in heat, fur in severe cold and heavier protective equipment where temperature permits it. Give warning before exposure becomes dangerous. Let comfort increase the duration of the rested benefit. Keep resting and skipping the night separate so players can prepare for a night expedition.

**Agreed.** Sleeping through the night advances time to dawn when all active players are asleep and no hostile animal is actively attacking a player, tame or nearby structure. Crops grow through the skipped time. Wildlife, combat, injury timers and resource replenishment stay frozen. See [day length, moonlight and shared sleep](#day-length-moonlight-and-shared-sleep).

### Weight and animal upkeep

**Agreed.** The character moves at full speed through the carrying threshold and very slowly above it. Keep the threshold legible when picking up cargo. Separate rules restrict what a scout flier can lift, even for characters specialized in Weight.

**Agreed.** Tamed dinosaurs have no food meter, starvation, feeding chores or food requirement for work and recovery. A remote outpost can keep a trusted animal indefinitely without provisioning runs. Food still has a place in taming and wild behavior. Review all proposed traits and gear for obsolete feeding benefits.

### The first garden

**Agreed.** A fresh character can begin farming with local materials during the opening stage. Cultivate soil, plant with sufficient space, wait for growth, then harvest and replant. Skip irrigation networks, fertilizer and mandatory crop plots. Ordinary crops are broadly viable. Designated exotic crops strictly require their compatible biome, giving agricultural outposts a lasting purpose. Greenhouses are deferred.

**Agreed.** Planted crops keep growing [while everyone is offline](#when-everyone-is-offline), including crops at distant agricultural outposts. Mature crops wait for harvest. The player still harvests and replants each field. A long absence yields one mature planting. Wild vegetation and depleted resource nodes receive no offline growth.

**Proposed.** Make the first cultivator from wood, stone and fiber. Let nearby wild plants provide seeds. Show suitable biomes on the seed and check soil, spacing and local biome before consuming it. Let crops mature while players travel and wait safely for harvest. A healthy harvest should supply enough seed to continue production.

**Example.** The first garden supplies simple meals and taming food. A later swamp garden supplies a rare medicinal ingredient. Players can transport the harvest and prepare it anywhere with suitable equipment. The growing site remains valuable.

**Open.** Decide growth pacing, seed yield, biome boundaries within a field and whether shipboard planters support basic crops. Moving a planter must preserve the purpose of biome restrictions.

## 09. Progression, crafting and equipment

### Technology and shared discovery

**Agreed.** Begin with primitive tools and advance toward a broadly late-medieval material culture with selected mechanical engineering. Advanced science-fiction equipment, personal flight suits, sniper rifles and pocket storage of creatures fall outside the current vision. The precise ceiling for gunpowder remains open.

**Agreed.** Recipe knowledge comes from material discovery and is shared within a cooperative world. Character points stay available for character growth. If a scout brings back an unusual material early, the group can exploit that discovery as soon as it meets the equipment and ingredient requirements.

**Example.** Stone and fiber tools lead to hides, bows and timber construction. Copper and tin might lead to bronze equipment, then iron tools, reinforced gates and finally steel, mills or lifting equipment. This sequence illustrates the intended level of technology. The material tree, actual machines and precise order are open.

**Proposed.** Treat discovering, producing and improving an item as separate steps.

| Step | Player experience |
|---|---|
| Discover | A member acquires a previously unknown material. Update the world's known materials and reveal newly understood recipes. |
| Produce | Show quantities and station requirements. A known recipe can remain unavailable until the group builds the station or secures supplies. |
| Improve | Upgraded facilities and additional inputs unlock higher quality or a specialized variant. Display the exact change before committing. |

**Agreed.** A player joining an established world can use that group's shared discoveries immediately. Only discoveries made in that world count toward its recipes. See [characters and world saves](#characters-and-world-saves).

**Open.** Define what counts as discovery and whether a recipe needs every input discovered. Test discovery from two players at once and when a new player joins an established settlement. Check that every station and ingredient chain can be reached from starting resources.

### Deterministic equipment

**Agreed.** A given recipe, quality and set of materials always produce the same item statistics. Rare or difficult materials can unlock enhanced versions with known properties. Avoid randomized blueprint rolls and crafting outcomes. Repairs are free.

**Proposed.** Normal quality upgrades increase familiar properties such as durability. Specialized variants trade advantages according to the job. Worn equipment can break while remaining recoverable, then return to service at an appropriate station without consuming materials. Define wear rates and field repair access separately.

**Example.** A reinforced pick strikes harder. A lightweight pick uses less stamina. Both display their exact effects before crafting. An exceptional wild animal may supply a rare component or become a valuable tame. Let the player understand that choice before committing to the hunt.

### Saddles and rider actions

**Agreed.** Riding any dinosaur requires a compatible saddle equipped on that animal. This includes the very first ride. A saddle in the player's inventory, the animal's cargo or a nearby chest cannot enable riding. Bareback riding is excluded. A tamed animal can follow the player before it is saddled. A [pack harness](#animal-cargo-and-pack-harnesses) allows hauling while following and grants no riding permission.

**Agreed.** Species determine compatible saddles. The equipped saddle determines available mounted actions and benefits. A rider can prepare the same tame for different jobs. Saddle progression must preserve creature specializations, particularly flight restrictions.

**Example.** Candidate saddle families illustrate the design. Compatibility, costs, bonuses and final recipes remain open.

| Family | Capability |
|---|---|
| Basic | Ride and direct the animal's innate actions |
| Hunting | Use compatible bows, crossbows or thrown weapons while riding |
| Expedition | Reduce travel exertion or improve protection from exposure |
| Cargo | Carry more supplies on an appropriate ground mount |
| War | Protect rider or mount |
| Harvesting | Improve a species' existing gathering specialty |
| Construction | Use building and terrain tools from the saddle |
| Aquatic | Improve underwater performance or rider endurance |
| Scouting | Extend observation range while preserving the value of the scout's own skill |

**Proposed.** Give riders an explicit switch between controlling the animal's abilities and using a permitted weapon or tool. Display the active action set. Steering remains available in either mode. Prevent one input from both attacking and firing a weapon. On a saddle change or dismount, check eligibility again before completing a pending action. Test a single rider steering away from a pursuing target while aiming backward.

**Open.** Decide which basic tools every rider can use, where saddle swaps are allowed and what happens to excess cargo on removal. Passenger seats and modular attachments remain later possibilities.

## 10. Design sessions

The letters below match the checklist in section 00. Each session starts with what the design already fixes and ends with a concrete deliverable. Tackle one topic at a time. The recommendations here are proposals for discussion.

### A · Art direction · Selected

**Agreed.** Use concept B, the middle panel of [Art-Direction.png](Art-Direction.png), as the visual target. The player should see natural animal proportions, broad sculpted shapes, selective facets, expressive eyes and hand-painted textures. Carry the same stylization into saddles, timber buildings and the surrounding landscape. The specific species, structure, colors and time of day in the image are illustrative.

**What to look for in B.** At arm’s length, the horn has a few large planes that catch the light. Soft color changes describe the folds around the eye. At a distance, large ochre shapes against the dark frill still distinguish this individual. The worn edge of the leather and the buckle make the pack legible even with the sky and stable in view. Keep these cues visible at ordinary gameplay distances.

| Element | Proposed direction for the first art pass |
| --- | --- |
| Animal form | Establish mass, balance and gait from a recognizable silhouette. Preserve broad planes through the face and frill, with rounder transitions around the eyes. |
| Surface detail | Paint a small number of large markings and softer secondary variations. Avoid uniform triangular patchwork and individually detailed scales across the whole body. |
| Identity and movement | Persist each animal’s markings. Emphasize gaze, breathing, foot placement, transfer of weight and a readable warning posture. |
| Equipment and architecture | Indicate function with shapes such as bags, braces and plates. Make joints and material changes legible where construction pieces meet. |
| Landscape and lighting | Group foliage into readable masses. Separate the near bank, distant trees and hills with atmospheric depth. Keep the route and nearby animal clear. |
| Player feedback | Test the framing on foot and mounted. A snap preview, warning or target cue should still read against warm firelight, dark timber and bright water. |

**Example art test.** Build or illustrate one original riverside worksite at dawn. A timber jetty, a half-built stable, a broad-backed working animal and a smaller lookout occupy the near bank. Across the water a predator interrupts the outline of a misty tree line. Leave enough clear ground to judge a ramp and the turning space of the larger animal. Reuse the scene for four views.

| View | What must be legible |
| --- | --- |
| First person beside the animal | Eye line, temperament, individual markings and a saddle attachment |
| Riding toward the stable | Animal footprint, gate clearance, ground slope and the end of a tool's reach |
| Looking across the water | Species silhouette, scale and direction of movement through foliage |
| Building at dusk | Wood against terrain, selected snap point, occupied space and a valid or blocked preview |

**Open.** Use the four views on the reference machines to set mesh and texture budgets, animation detail, lighting settings and interface styling. The concept sheet establishes artistic intent. Final models and production assets still need evaluation.

### B · World atmosphere · Direction agreed

**Known.** Night can be skipped, shelter matters, temperature changes equipment choices, weather cannot damage construction and wind cannot dictate the direction of travel.

#### Night visibility, danger and discovery

**Agreed.** Nights are naturally dark. Open ground offers enough contrast to navigate by landmarks. A dense canopy, ravine or sheltered bank can conceal movement at close range. Leaving shelter after dark should be a deliberate risk throughout the game. A veteran has more ways to prepare and react, yet even a familiar route demands attention. Some rare encounters or opportunities give players a reason to choose that risk.

**Proposed.** Give the player a useful decision at dusk. A hunter going out deliberately might travel light, take a scout with good hearing and mark a clearing as a fallback. A loaded caravan on the same trail might divert to a stable. Let a well-lit settlement reward the effort of securing it. Preserve the existing protection against scripted raids. Danger does not require a guaranteed attack every night.

| Place | Readable in the dark | What changes the decision |
| --- | --- | --- |
| Open riverside meadow | The water reflects the sky. The far ridge, path and lit jetty stay recognizable. | A direct return across exposed grass is easier to navigate. Movement along the edge of the trees is harder to judge. |
| Forest near the same river | Nearby trunks and gaps catch patches of light. An animal may be heard before its outline is clear. | A hunter may pursue a rare call. A caravan may follow the longer shoreline trail or camp until dawn. |

**Example.** A player scouts a distinctive predator resting on a rocky shelf by day. At dusk the same individual begins hunting along the river. Following its call creates a chance to assist in a hunt and earn a corresponding taming trait. The player may still pursue another method during the day. Sunrise changes what the animal does and where it travels, while its identity, markings, injuries and wild allocation persist.

**Proposed.** Use animal schedules, sight lines and ambush opportunities to keep night travel consequential. A lamp should help people judge their footing and a scout should give earlier warning. Neither should reveal every danger. Pair a recognizable call with a readable reaction, such as a shoulder companion turning toward the brush. Test a quiet night too. Unease should survive stretches without combat.

**Open.** Decide whether any encounter, ingredient or method is strictly exclusive to nighttime. The decision to make rare things happen after dark leaves that question open. Cloud effects, predators responding to light, night-specific species and encounter rates are candidates.

#### Weather and expedition continuity

**Agreed.** Weather is primarily atmospheric. A player who prepared for the biome and time of day should have a practical way to continue when conditions change. A random storm must never make waiting for it to clear the only reasonable move. Keep meaningful temperature preparation tied to predictable regional conditions. Preserve the danger of an intentional night expedition, all-weather sailing in any direction and shelter without weather damage.

**Proposed.** Put most of the change into light, surface appearance, vegetation, distant visibility and sound. Treat even the strongest weather as playable. Let distant ridges fade into mist while keeping the next bend in the trail visible. Let thunder roll over a bay while the helmsman can still make out the pier. Keep a scout's nearby warning legible. A change in wildlife animation or activity can add flavor without resetting a tame, making the intended quarry disappear or removing the opportunity the player came for.

**Design check.** Try the busiest combination first. If rain, darkness and dense trees together hide every route or warning, adjust the weather layer first. A clear path to continue should exist for a solo player using ordinary gear for the area.

#### Sound and wildlife cues

**Agreed.** Let the wilderness, the player's actions and the voices of nearby animals carry the soundscape. Use no combat music. A predator choosing a target out of sight must never trigger a musical cue or otherwise announce itself through a change in the mix. A genuine ambush is possible. Players who learn the wildlife can hear trouble coming, and a capable scout can give the group an earlier warning.

**Example.** On a wet trail the player hears the slow, familiar tread of a pack animal behind them. Their shoulder scout gives a short alarm and turns to the right. A branch cracks. When the attack comes, an escort bellows and the pack animal gives a high, strained cry. The player can tell which side of the caravan needs help before turning around.

**Proposed.** Give each species a recognizable voice and cadence. Distinguish ordinary contact calls, alarm, exertion, injury and critical distress. Use subtle, persistent variation in pitch or rhythm so a familiar individual can become recognizable even in a group of the same species. Keep urgent calls intelligible in rain and during a fight. A group of animals reacting together should leave enough space for players to hear the one in serious trouble.

**Proposed.** Tie sounds to events in the world. Footfalls reflect animal size, gait and ground material. Nearby creatures can fall quiet when they sense danger. A hidden predator selecting a target has no such effect by itself. Directional captions and visible reactions can convey the same information as an audible event. Avoid giving away a predator's identity, direction or precise location before a player or scout has evidence for it.

#### Day length, moonlight and shared sleep

**Agreed.** Use gradual transitions at sunrise and sunset. Show visible moon phases that change the amount of natural light at night. The player should be able to plan a route by moonlight while the forest remains dangerous. Allow separate day and night duration settings per world. Keep one shared clock for all players.

**Starting preset.** Use a 60-minute cycle for initial testing. Treat the exact durations as tuning values. The first column measures real time since dawn during uninterrupted play.

| Time from dawn | Phase | Real minutes | Player experience |
| --- | --- | ---: | --- |
| 00–05 | Dawn | 5 | Visibility returns gradually. A new expedition can set out. |
| 05–40 | Daylight | 35 | The main window for construction, transport and exploration. |
| 40–45 | Dusk | 5 | Changing light gives travelers time to choose a shelter or prepare for night. |
| 45–60 | Night | 15 | A deliberate expedition can seek rare opportunities under changing moonlight. |

**Agreed.** In solo play, sleeping at night advances the world to dawn. In co-op, all active players must sleep at the same time to advance together, including players in different settlements. A player out on a hunt can finish the hunt before the others skip the night.

**Proposed.** Compare the starting preset with a 90-minute cycle if tracking, approaching and helping a nocturnal creature regularly takes longer than one night. In that test, allow 60 minutes for the day including transitions and 30 minutes for night. Record time spent searching separately from time available to act on a discovery.

**Agreed.** An active attack on a player, a tame or a nearby structure blocks the night skip for the whole group, even when players sleep at different settlements. Shelter alone cannot bypass an attack. A predator wandering past, a fight between wild animals or an encounter already frozen beyond everyone’s view range does not block sleep.

**Agreed.** On a successful skip, advance the world clock to dawn and give planted crops the growth they would have earned during the remaining night, up to maturity. Wildlife, combat, injury timers and resource replenishment stay frozen throughout the skipped interval. Resume normal play at dawn without applying any missed attacks or healing.

**Example.** One friend is in bed at the harbor. As the second settles in at the quarry, a raptor attacks the gate. The world stays at night for both players and time continues normally. Once the raptor breaks off and everyone is asleep again, the group can advance to dawn even if the raptor is still visible. If eight minutes of night remain, a young crop gains eight minutes of growth. An injured tame has exactly the same rescue time at dawn as it did when the skip began.

**Proposed feedback.** If sleep is blocked, tell everyone which settlement needs attention when the location is known. A message such as “The quarry gate is under attack” explains why the group is still awake. Keep the attacker's species and position hidden until someone has observed them.

**Open.** Define how to count idle, disconnected and joining players, how close a structure must be, how transition lengths scale with custom duration settings and how long each moon phase lasts.

#### Regional climate without seasons

**Deferred indefinitely.** Leave seasons out of the design and development schedule. Each biome retains its characteristic climate year-round. Day and night, moonlight, local weather and regional differences still matter. No resource, crop, species, route or progression milestone should depend on a seasonal calendar.

**Proposed.** Let players recognize when a temperature problem is developing, take action and see whether the action helped. Try combining a visible cue with a change in breathing. An explorer should be able to tell when stepping into shelter reduces exposure, even while a friend remains outdoors. Leave the exact cues, thresholds and penalties open for playtesting.

| Example site | Day | Night | Response to test |
| --- | --- | --- | --- |
| Meadow harbor | Clear view of the river approach and pier | Water and lamplight outline the channel. The tree line hides movement. | Dock a loaded ship alone. One player can stay ashore while a friend completes a night trip. |
| Mountain pass | Open slopes reveal a route to a cold ridge | A dim moon makes exposed rock easier to see than a wooded descent. | Test an early cold warning, changing into fur and retreating to a shelter. Compare solo and shared sleep at the outpost. |

### C · Combat · Direction agreed

#### Combat on foot and evasion

**Agreed.** Personal weapons have their greatest combat role early. As the player progresses, dinosaurs should carry nearly all direct fighting. Keep on-foot attacks responsive and natural for the times they are needed. Omit blocking and parrying. Timing a dodge should remain a viable way to survive almost any encounter, from an unarmed start to an unexpected late-game dismount.

**Design target.** A player who reads an attack well can avoid it and gain time to escape without landing a hit. The threat of a faster predator remains real. The reward for timing is the chance to reach a gate, put terrain between hunter and prey, get back to a mount or draw danger away from an injured tame.

**Proposed.** Give an attacker a recognizable windup, a moment when it commits to a direction, and recovery that reflects its momentum. Once a heavy animal commits, limit how sharply it can turn to track a sidestep. An early dodge gives it time to adjust. A late one leaves the player in reach. An accurate one should create a useful opening. Preserve the horizon in first person, even if a third-person animation includes a roll.

**Example solo escape.** The timings below illustrate the intended rhythm. Tune them against actual animations.

| Elapsed | Predator | Player |
| --- | --- | --- |
| 0–1 second | Lowers its body and fixes on the player | Notices the posture and picks an open side |
| 1–2 seconds | Commits to a lunge | Dodges across the line of attack |
| 2–3 seconds | Lands beyond the player and begins turning | Runs past a boulder, breaking the direct pursuit line |
| 3–5 seconds | Repositions to pursue again | Reaches a gate or remounts without attacking |

**Open.** Test a quick directional step against a roll. Decide stamina cost, recovery, any brief protection during the dodge, interactions with terrain, and responsiveness for a co-op guest. Tune for repeated skillful evasion. Avoid making avoidance depend on overleveling Speed or carrying a specific weapon.

#### Mounted matchups and pack tactics

**Agreed.** In a one-on-one fight to the finish, the stronger dinosaur usually wins. Rider skill can tip close contests. A severe mismatch should make escape a valuable expression of skill. A player who evades a predator and gets a valuable mount home has achieved something even if they inflicted no damage.

**Example.** A large predator has a devastating forward bite and a limited ability to reach the ground beside its legs. One small attacker may have to give up its position each time the predator turns to face it. A pack can spread out. While the predator turns on one animal, another can close on its exposed side. The outcome depends on who can bring their attacks to bear. No particular species, pack size or automatic win is implied.

**Proposed.** Let the advantage arise from reach, attack direction, turning time, recovery, clearance and how the animals occupy space. Give a large animal room to step away and regain its reach where the terrain allows. Make a missed bite match the visible path of the jaws. Distinguish a genuine blind spot from attackers overlapping inside a target or a creature stuck retrying an impossible attack.

**Open.** Decide which large species can strike nearby attackers with a foot, a shove or a tail, and which must reposition. Assign each selected move to a control when defining the species. Decide how much flanking a pack can manage under an ordinary attack command. Avoid adding a formation editor to solve a combat behavior problem.

#### Rider controls and species-specific attacks

**Agreed.** Keep a small, consistent set of rider inputs. Each mount supplies its own attacks and abilities. Species and body size influence handling. A stationary mount can pivot in place at a natural rate. A nimble hunter turns quickly, while a heavy animal takes longer to bring its head around. A large mount can turn toward a stable exit without needing a running start. Its turning speed still gives a flanking attacker a real opening.

**Agreed.** Favor stamina costs for abilities where practical. A rider deciding whether to sprint into range should consider how much stamina will be left to strike or withdraw. Let the animal finish a committed attack and recover. Turning in place must preserve the escape window described in the on-foot encounter.

**Example.** These are candidate mappings. The roster, individual moves and input bindings remain open.

| Input | Small pack hunter | Horned herbivore | Large predator |
| --- | --- | --- | --- |
| Primary | Bite | Horn thrust | Bite |
| Secondary | Pounce | Charge | Low bite |
| Special | Pack call | Defensive stance | Intimidating roar |
| Sprint | Sprint | Sprint | Sprint |
| Jump where appropriate | Leap | Unavailable | Unavailable |

**Proposed.** Animate turns with planted steps and check body clearance around nearby objects. Looking over a shoulder should leave the animal on its chosen heading. Test a turn in a stable, a tight turn in open combat and an attempted turn halfway through a charge. The controls should respond consistently while the movement reflects the animal's current action.

**Example mounted taming attempt.** On a mount with a hunting saddle, the player spends the first two seconds pulling ahead, then aims backward and fires a tranquilizer while steering. Over the next two seconds the rider releases aim, turns back toward the path and reserves stamina for the next rush. A single shot must never also trigger the mount's bite. The timing and aiming controls are provisional.

#### Wild retreat and pack behavior

**Agreed.** Self-preservation varies by species. A pack can scatter when losses cost it the advantage that made it dangerous. Keep ordinary resource hunts practical. Avoid a universal low-health rule that turns the end of every encounter into a chase.

**Proposed.** Consider who started the encounter and what each animal stands to gain by continuing. A predator looking for an easy meal may break off a costly pursuit. A defensive herbivore may stand its ground, then stop advancing once the threat withdraws. A pack may commit while enough members can surround the target and scatter once it can no longer do so. For naturally skittish prey, tracking and closing distance can be a deliberate part of the hunt.

**Example.** A horned animal stands between its herd and an attacking predator. If the wild hunter takes a hard hit and retreats, the defender lets it go. If a rider on the same species of predator keeps pressing, the defender stays engaged. The player's decision to pursue changes how the fight ends while the herd's behavior remains recognizable.

**Open.** Compare a single behavior model with modest encounter-specific tuning when players or their tames participate. Watch the transition when a rider joins an ongoing wild fight. Preserve the animal's current state unless something it can perceive changes the stakes. Avoid changing its response solely because a different player took the reins or landed the last hit.

#### Pursuit and tame responses

**Agreed.** Demeanor governs whether a tame engages or pursues. In *attack my target*, escorts assist against the player's current target. When the player switches targets, abandons the fight or loses the target, escorts must be able to stop pursuing the previous animal while it is still alive. Bound automatic pursuit so a stray enemy cannot carry the escort away indefinitely.

| Demeanor | If the player attacks an animal | When the encounter changes |
| --- | --- | --- |
| Passive | Keep the existing movement order and leave fighting to the player | No automatic pursuit |
| Passive flee | Seek safety when threatened | Avoid counterattacks. Safe regrouping behavior remains open |
| Attack my target | Engage the player's current valid target | Switch when the player deliberately selects another enemy. Disengage when the target clears |

**Example.** A rider is fighting a raptor beside the caravan. It runs into the trees. If the rider continues hunting it, the escorts can keep helping within their pursuit limit. If the rider turns to engage a second raptor attacking the hauler, the escorts leave the first one alive and switch. When the rider breaks off, the followers regroup.

**Proposed.** Keep the player's combat target separate from the object under the crosshair. Looking around, steering, reloading or briefly losing sight behind a tree should leave the target intact. A deliberate attack on another animal, a recall or a change to passive should take effect promptly. If the player disengages, use a short grace period and a distance safeguard. Resume the prior follow order or return to the assigned location as appropriate. Prevent an escort's own hits from continually renewing a chase the player abandoned.

**Open.** Define acquisition and release cues, pursuit range, the effect of an explicit *attack here* order, conflicting co-op commands and when a moving leader changes the return point.

#### Herd controls during taming

**Agreed.** Ordinary herd commands are sufficient to protect a taming attempt. The rider can put escorts on passive before firing a tranquilizer, keep them nearby with their existing follow order and restore their previous demeanor when ready. This should work with one group command even if the player brings several escorts.

**Proposed first playable.** Show whether the whole intended group received the passive order. Test this with one follower outside command range. A rider should be able to spot an escort that might still intervene before spending a rare tranquilizer.

**Optional convenience.** Tranquilizer shots can be excluded from automatic target selection. Escorts can disengage when an animal falls unconscious and avoid attacking a creature a friendly player is actively taming. A deliberate attack command can override that protection. The ordinary passive command remains available. The first playable can proceed with herd controls alone.

**Open.** If automatic safeguards are added, define how they affect an attack already in progress and when protection ends for an abandoned attempt. Account for co-op participants and incidental area damage separately.

#### Hit detection, armor and damage

**Agreed.** Reward aim and knowledge of the species with a small set of anatomical hit regions and damage modifiers. Maintain one health pool per creature. No separate limb health, fracture simulation or internal organ damage. Attacks should connect with the part of the animal the player sees. A useful shot can depend on the angle of approach.

**Example.** Use the torso as the baseline. Combine regions when they have the same gameplay effect. Give each species only the distinctions a player can see and exploit.

| Visible region | Candidate response |
| --- | --- |
| Torso | Normal baseline for comparing hits |
| Exposed head or neck | More effective on a species with a vulnerable head or neck |
| Natural armor, shield or frill | Reduced effect even when the armored area is part of the head |
| Limb or tail | Reduced effect on glancing peripheral hits |
| Exposed underside | Reward a difficult angle on a heavily armored species |

**Agreed.** Resolve the rider and mount separately. Natural protection belongs to the animal and varies by anatomy. Saddle armor can provide additional protection for the mount. A direct strike on the rider uses the rider's equipment. A well-armored saddle cannot make an exposed rider invulnerable.

**Proposed.** Give a strike on a hard plate a distinctive impact sound and visible deflection. A player should be able to infer that the flank is a better target without studying floating numbers. Use the same visible regions for tranquilizers, allowing accurate shots to save ammunition. Tune the health cost and torpor effect independently. Keep unconsciousness from torpor distinct from collapse due to critical injury.

**Proposed.** Draw from a short list of temporary effects where a species or weapon needs one. Candidates include bleeding, poison, torpor, slowing, stagger and knockback. Start with the smallest set that makes the initial roster play differently. Avoid effects that can indefinitely prevent a well-timed escape.

**Example two-person rescue.** At zero seconds a hauler collapses and cries out. Within two seconds one player moves across the predator's view and draws its attention. At four seconds that player dodges a committed lunge while a partner approaches the hauler. By eight seconds the partner can begin stabilization if the diversion held. If the predator turns back, its posture and movement should give both players a chance to react. These are illustrative timings.

**Open.** Tune region boundaries, modifiers, armor stacking, attack arcs, hit reactions, tranquilizer effects and target changes. Decide how sweeping attacks handle overlapping rider and mount shapes, allies, friendly fire and accidental area damage. Test a guest's ability to land a precise shot on a moving target.

### D · Creature roster · Direction agreed

#### Recognizable wildlife and plausible additions

**Agreed.** Dinosaurs dominate the ecosystem. Start with recognizable real species. Other prehistoric animals and familiar modern wildlife can share the world where they fit. Most species are tamable and many are rideable. Every tame needs a reason to keep it, even a small scout late in the game.

**Agreed.** Invent a species selectively when a useful behavior or ecological role is difficult to fill with a recognizable animal. Give it plausible anatomy, movement, senses, habitat and limits. Exclude fantasy creatures, magic and supernatural abilities. The concept art establishes a visual style and leaves the species list open.

**Proposed design check.** Before adding an invented species, name the missing job, consider a real candidate and explain why the new animal fits better. Show how it performs the job in the wild. For example, a scout might turn toward a sound under the brush and call to its flock. The player can learn its signal before taming one. Wind, distance and terrain can limit what the animal perceives.

#### Opening ecosystem

**Agreed.** Replace the Ankylosaurus slot with a dedicated scout in the initial group of five. Start with a land-based option. The first scouting loop must work before any flying mounts are introduced. Specialized mining and aerial reconnaissance can be revisited in later roster passes.

**Working lineup.** The wider opening ecosystem has five terrestrial species. The first playable uses only Parasaurolophus and Utahraptor. Triceratops follows as the first specialized gathering test. Compsognathus is the shoulder lookout. Gallimimus is the dedicated ground scout. The precise abilities, costs and order of prototyping are adjustable. Validate anatomy and movement references before production.

| Species | What a player observes in the wild | Reason to tame one | Limitation |
| --- | --- | --- | --- |
| Compsognathus | A small lookout turns toward movement, calls and seeks cover | Shoulder companion that alerts the rider to nearby danger | Fragile and unsuitable for fighting |
| Parasaurolophus | A herd moves between water and open grazing ground | Approachable riding and light hauling early in exploration | Poor choice for holding ground against a pack |
| Utahraptor | A hunter waits for an isolated target and can withdraw when its pack breaks | Fast escort or pursuit mount | Vulnerable if pinned against a bigger animal |
| Triceratops | A protective adult faces a threat and pushes through dense brush | Clear a worksite or defend a caravan from the front | Slow to turn and exposed on its flanks |
| Gallimimus | Pauses at a rise, lifts its head to watch a distant herd and bolts at approaching danger | Fast rideable ground scout that helps compare potential tames at a distance | Poor fighting ability and limited cargo |

**Proposed scouting test.** Use the ground scout, the hunter and the horned worker. Ride to a ridge, stop and focus on a herd, then pick a promising candidate and plan a safe approach around a predator. Use the worker to clear a settlement site after taming. Compare those roles with a shoulder lookout and an early hauler. This test can start from a prepared save. Test access to the first mount separately in a fresh world.

**Proposed scouting controls.** A mounted scout can examine an individual in clear view while the rider holds an observation input. Its Scouting skill controls how much it can reveal, following section 05. Terrain and cover obstruct observation. Repositioning to a good vantage point is part of the hunt. A shoulder lookout independently warns about a nearby threat while the rider is focused on a distant animal. It remains useful on a cargo or combat mount.

#### Opening lineup and first ride pacing

**Agreed.** Aim for an experienced player to complete a first ride in roughly an hour, including the time spent obtaining and equipping a compatible saddle. Around 30 minutes is a lucky start. A powerful combat mount takes substantially more preparation. When the roster expands, a player can acquire a shoulder companion earlier. Treat the times as pacing targets, with no minimum timer or character level.

**Proposed measurement.** Start at first control in a fresh world with default settings. Record first sighting, first tame, completed riding equipment and first mounted travel separately. If the player spends most of the hour waiting for a meter, the pacing has failed. Compare ordinary solo runs, favorable seeds, co-op starts and newcomers. Record how much variation comes from learning, travel, material availability, interference by predators and voluntary building.

| Species | Relative difficulty | Working methods |
| --- | --- | --- |
| Compsognathus | Very easy | Passive feeding, rescue |
| Parasaurolophus | Easy | Passive feeding, knockout, rescue |
| Gallimimus | Moderate | Conditioning, knockout, rescue |
| Triceratops | Moderate to hard | Knockout, mutual protection, rescue |
| Utahraptor | Hard | Knockout, cooperative hunting, rescue |

**Example.** With the default clock, the first dusk begins after 40 real minutes if the character starts at dawn. A lucky player can ride back to camp before sunset. A typical player might find a herd late in the afternoon, finish preparing supplies at camp and return after sleeping. The first ride can occur on either side of nightfall. Never require sleep, a particular hour or a scripted spawn to complete the tame.

#### Parasaurolophus · First ride proposal

**Proposed.** Use the Parasaur as a first test of the journey from walking to riding. Its job is to let a solo player travel farther, bring supplies back and move camp. The player learns to watch an individual animal in a group. A prepared player with a favorable opportunity can choose another species first.

| Detail | Candidate behavior |
| --- | --- |
| Identity | A distinct crest silhouette, individual crest markings and a recognizable contact call help the player find the same animal again. |
| Habitat | Small groups move between meadow feeding grounds and accessible water. Keep a clear way out when placing a herd near a bank. |
| Defense | An alert animal lifts its head and watches. A startled group moves away from danger. A cornered adult can shove to escape. |
| Movement | Steady walking, sustained travel, brief sprint and a deliberate stationary pivot. Test slopes, a farm gate, shallow water and a ferry ramp. |
| Utility | A pack harness lets it carry supplies as a follower. A compatible saddle opens riding. Keep a reason to use it for short supply runs after obtaining a faster scout. |
| Investment | Stamina and Weight suit long trips. Health helps a frontier hauler. Low fighting power keeps a predator escort useful. |
| Stakes | Players might hunt for hide and meat or keep an unusually strong carrier. One loss can strand a camp's supplies. The normal critical injury and rescue rules apply. |

**Example passive route.** Watch which plant a herd grazes on. Gather some nearby and offer it from the edge of the herd. When the chosen animal raises its head, give it space. If it resumes grazing, step closer. Let the animal close the final distance to take the food. Rushing the approach can cost effectiveness and cause a retreat. Test whether posture alone communicates what to do. Reward a successful passive tame with the proposed Contented trait.

**Alternative routes.** A prepared hunter can tranquilize, protect and feed the individual for Resilient. A naturally injured candidate can be stabilized and defended for Devoted. Player-caused injuries remain ineligible for rescue. If predators interrupt the feeding approach, resolve the current method and eligibility before awarding any trait.

**Proposed first saddle.** Test a basic Parasaur saddle using locally obtainable hide and fiber. Permit crafting in advance through shared material discovery. An unprepared player can lead a new tame home on foot and finish the saddle there. Show the missing equipment when the player tries to mount. Check that every ingredient and required workstation can be obtained on foot before the first ride.

**Open.** Set the Parasaur harness and saddle recipes, crafting locations and capacity differences through playtesting. Test the starting river crossing with the selected prototype species.

**Proposed record for each species.** Give every creature an observable behavior, a practical job, and a drawback. Fill out this record before investing in final art.

| Field group | Questions the record must answer |
| --- | --- |
| Identity | Working name, recognizable profile, markings, scale and life in the wild |
| Habitat | Biomes, terrain clearance, local abundance, prey, competitors, alarm signals and typical wandering |
| Behavior | Detection, approach, attack, retreat, pursuit, abandonment and reactions to injured animals |
| Anatomy and motion | Footprint, turning room, walk and run, slopes, water limits, collisions and boarding space |
| Taming | Solo route, alternative route, clues, inputs, commitment, interruptions, permanence and traits |
| Utility | What it enables, which stats matter, direct controls, saddle fit and relevant player feedback |
| Progression | Attributes, unique skill, effect of training, early value, long-term niche and counterexample to dominance |
| Stakes | Harvestable materials, reason to hunt or tame, critical state, rescue and transport constraints |

**R4 decision.** Use the [Parasaur](#parasaurolophus--first-ride-proposal) as the first tame and the Utahraptor as the wild threat. Keep final recipes, controls and trait values adjustable. The [first playable](#11-first-playable) defines the required expedition.

### E · Inventory and storage · Direction agreed

#### Animal cargo and pack harnesses

**Agreed.** A tame has no usable cargo inventory without compatible carrying equipment. An inexpensive pack harness lets a player load supplies onto a tame and lead it on foot. The harness never permits riding. A compatible equipped saddle is still required for that. The animal's Weight stat can influence the load it can carry once equipped. Flight restrictions remain in force.

| Equipment | Can carry supplies | Can be ridden | Purpose |
| --- | --- | --- | --- |
| None | No | No | Follow the player or respond to ordinary commands |
| Pack harness | Yes | No | Low-cost hauling before the first ride or alongside a caravan |
| Basic riding saddle | Yes | Yes | Ordinary travel and a general load |
| Cargo saddle | Yes | Yes | Carry more on a compatible mount |
| Specialized saddle | Within its design limits | Yes | Support a particular job while respecting species restrictions |

**Example.** A player tames a Parasaur near the river, fits a simple harness and loads it with timber for the trip home. A friend leads it to the building site while the first player continues gathering. Later, the player can ride another dinosaur and bring the same harnessed Parasaur along as a pack animal. A player who already has the saddle materials can go straight to crafting a saddle.

**Proposed.** Let the player replace a loaded harness in one action when all items fit the new equipment. Show the resulting load first. If the new equipment cannot hold the cargo, keep the original gear and contents in place and show what must be unloaded. Recheck the contents when confirming a swap in co-op so a simultaneous deposit cannot lose or duplicate an item.

**Open.** Determine eligible species, exact costs, the relative carrying limits of each equipment type, any resource-specific reductions and whether an equipped rider and their gear count against carrying capacity. Decide how to retrieve cargo when an animal dies.

#### Weight and stacking

**Agreed.** Weight is the sole measure of inventory capacity for players, equipped pack animals, saddles, ships and storage containers. Allow any number of distinct items and stacks within the available weight. A capacity check must give the same result for equal loads split across different numbers of entries. Use generous stack sizes for identical resources.

**Agreed.** Characters move at full speed up to and including their weight threshold. They can carry more at a severe movement penalty. A light but unfamiliar item cannot be refused simply because the bag already contains many kinds of goods. Existing eligibility rules still apply, including the need for cargo equipment on tames and the very low flight allowance.

**Proposed.** Let identical items merge automatically and create another stack when a stack reaches its maximum. Keep individual equipment separate where quality, wear or other properties differ. Show current load, threshold, stack weight and the expected load after a transfer. Hotbar positions can refer to carried items without adding capacity or counting their weight twice. Equipment positions describe what is worn. They never constrain the number of items in the bag.

**Example.** A builder is carrying samples of 45 different materials and has room for another 10 units of weight. Adding 10 units of timber brings them to the threshold whether it fills one stack or several. The next feather still fits, but the builder now walks very slowly.

**Proposed implementation.** Calculate weight from precise item quantities before rounding for display. Count nested contents once at every applicable carrying boundary. Moving timber from a chest on a ship to a passenger still on deck should leave the vessel's total load unchanged. Splitting a stack of light components must never reduce its weight.

**Open.** Set weight allowances, exact stack maxima and equipment weight rules. Decide how individual non-player holders respond to excess weight, including whether a transfer stops at capacity or a loaded animal slows down.

#### Unified local storage and one-click deposits

**Agreed.** Players should be able to build a warehouse, put down ordinary chests and use it without sorting anything by hand. Each physical container has its own weight allowance, location and actual contents. Opening a chest gives access to both its individual contents and a combined, searchable view of accessible nearby containers. The combined view aggregates quantities across containers. It creates no extra storage.

**Agreed.** Support optional names and item or category filters. A single action can deposit resources into matching containers from the player or a nearby loaded tame. Allow building and crafting to use nearby materials directly. Players can exclude a container from automatic consumption to preserve supplies for a trip. Keep the physical journey between settlements meaningful.

**Proposed defaults.** Open the combined view first. Show the current container as a selectable source. Let the player inspect where a material is stored, withdraw a quantity or transfer a stack. Display what is available for a recipe separately from what is reserved. An unnamed, unfiltered chest works immediately.

| Action | Proposed behavior |
| --- | --- |
| Deposit matching items | Transfer only resources already stocked in eligible nearby containers. Leave unfamiliar finds with the player. |
| Deposit resources | Use a suitable filtered chest first, then a chest containing that material, then any general chest with room. New materials need no setup. |
| Reserve supplies | Keep the contents visible to nearby players for deliberate retrieval. Automatic crafting and building skip the reserved stock. |
| Handle a partial deposit | Fill available capacity, leave the balance at the source and show what remains and why. Never drop excess on the ground. |
| Choose a source | Select a player, animal or vessel explicitly for unloading. Avoid spending supplies from visiting caravans and docked ships by default. |

**Example.** A builder parks a laden Parasaur outside a workshop and selects Deposit Resources. Timber goes to a chest that already holds wood. A new mineral goes to an unnamed spare chest. The builder starts a wall without opening either chest. A co-op partner's reserved expedition chest remains untouched. If all eligible chests fill up, the Parasaur retains the excess.

**Proposed implementation.** Check reach, source selection, filters, weight and stock at the moment of transfer. Use each physical stack once, including when several nearby workstations can reach the same chest. Recheck a moving source before committing. If a ship sails away mid-transfer, leave every item accounted for and refresh the display.

#### Settlement storage boundaries

**Proposed.** Keep local access useful from the first chest. Try an optional craftable banner for players whose workshops, warehouse and stables are spread across a larger site. Placing it names the settlement and previews the area it covers. While inside, players can use shared storage across that area for crafting, construction and transfers. A small unmarked camp still works by proximity.

**Example.** A builder stands at the far end of a new dock, well beyond normal reach of the timber shed. If both are inside the same settlement boundary, the builder can finish the dock using stock from the shed. Moving the banner changes access while the timber stays in its chest. Removing it leaves the buildings, animals and inventories intact.

**Proposed.** Keep each ship's onboard storage together and separate from shore supplies. Offer an explicit transfer at the dock from eligible cargo to settlement storage. A visiting captain can unload a shipment of ore in one action while retaining reserved repair timber and rations. Apply the same principle to a loaded pack animal passing through a worksite. A player can choose to unload it or temporarily offer its supplies for building.

**Design checks.** Compare proximity alone with the banner on a large building project. Check how often the builder has to move a chest or search for the edge of its range. A string of overlapping markers must never make distant outposts share supplies automatically. Keep the physical trips between settlements meaningful.

**Open.** Decide whether to adopt the banner, how far it reaches, how a player sees the boundary, and what happens where two local areas overlap. Consider a map label or an expanded radius only if the basic version proves useful. Define withdrawal order, mobile opt-in and safe movement or removal of occupied chests. Administrative features for residents and animals can wait.

#### Manual expedition preparation

**Agreed.** Players choose what they take, equip their gear and prepare the hotbar themselves. Keep the convenience of searching shared supplies, depositing resources in one action and building from nearby storage. A player can decide what to pack without having to organize a warehouse first.

**Deferred for the long term.** Saved loadouts, automatic withdrawal of complete kits and restoring an entire equipment and hotbar configuration can wait indefinitely. Leave them out of the initial inventory implementation. An ordinary transfer moves the selected items. It does not silently replace the player's kit.

**Proposed walkthrough.** A solo player brings a loaded pack animal aboard, unloads its cargo into the hold and sails home. At the dock, a single deposit routes the shipment to shore storage. The player builds from nearby timber and handpicks a light scouting kit. Before takeoff, the load display identifies any excess weight. On a later recovery trip, the player can compare carried equipment with the contents of a death cache before moving items.

**Open.** Decide hotbar controls, transfer shortcuts, protection for personal items and conflicts when recovering gear while wearing another kit. Playtest the walkthrough without presets and note any repeated searching or unnecessary transfers.

### F · Technical architecture · Current

#### Development and play platforms

**Agreed.** The owner prefers day-to-day development on a Mac and has a Windows gaming PC available. Windows is the primary player platform. The first audience is the owner and friends playing privately. A later Steam release is possible if the game turns out well. There is no commitment to a commercial release, Steam integration or a separate macOS release.

**Proposed development loop.** Use a single version-controlled project. Edit a Godot scene, change C# gameplay code and run a local test on the Mac. Produce a standalone Windows build from that same revision. Use the Windows PC for packaging when needed, target-platform playtests and performance measurements. Record any step that forces a machine switch during ordinary development.

**Example acceptance route.** Make a small recognizable change on the Mac, such as adjusting the width of a stable gate. Build the same revision for Windows. Launch the packaged game on the gaming PC outside the editor, lead a tame through the gate, save, quit and reload. Verify the gate, animal and contents. Include the revision in the build and logs so a friend can report exactly what they played.

**Proposed distribution boundary.** Give the group a private build that runs without installing the editor or using a store account. Keep save ownership and gameplay identity independent of the delivery channel. Revisit Steam distribution and invitations if the project reaches that stage.

#### Reference machines and frame pacing

**Agreed.** Target smooth play at 1440p with a minimum of 60 FPS on the owner's Windows gaming PC. Measure the packaged game during active play. Investigate visible hitches even if the average looks healthy. These are targets for future builds. No performance measurements exist yet.

| Machine | Confirmed hardware | Use |
| --- | --- | --- |
| Preferred development Mac | 16-inch MacBook Pro, November 2024, Apple M4 Pro, 48 GB memory | Edit content, change code, run tests and inspect the game locally |
| Primary Windows gaming PC | AMD Ryzen 9 7950X, GeForce RTX 4090, 64 GB RAM, SSD | Validate the standalone Windows build, frame delivery at 1440p and co-op hosting load |

**Proposed measurement.** At 60 FPS a new frame is due every 16.67 ms. Record individual frame times. Report median, 95th and 99th percentiles, the longest frames, the number of frames over budget and the longest consecutive stretch over budget. Tag saves, region loads, path updates, construction edits and large animal encounters. Inspect each repeatable hitch. A percentile alone can hide an occasional long stall.

**Proposed baseline.** Start with native 1440p, frame generation off, and record the actual display resolution, graphics settings, frame cap, synchronization and build revision. Run uncapped to measure headroom and repeat with the player's usual display settings to judge pacing. Record CPU work, GPU time and server simulation timing separately. The render target leaves the simulation tick rate open.

**Proposed route.** Leave the [main settlement](#home-base-scale) on a fast mount, enter previously unseen terrain, encounter a herd, return across a player-built bridge and dock a loaded ferry. Trigger an autosave during travel. Repeat from the same starting save with a warm cache and compare to the first run. Test solo, as the playing host with nine active guests, and as a client of a dedicated server. Keep the Mac iteration test separate from Windows acceptance.

**Open.** The friends' lowest intended hardware, graphics preset and any Mac-to-Windows cross-play requirement remain undecided. The reference machines do not establish minimum specifications for other players.

#### Initial controls

**Agreed.** Target mouse and keyboard for the first playable build. Controller support can be revisited later.

**Proposed.** Define actions by intent so input bindings can change without rewriting gameplay. Keep movement, camera look and interaction consistent across activities. Give each context an explicit set of actions. When the rider moves from mount control to a saddle-enabled weapon, the same click must never produce both a bite and a shot. A click that closes inventory should never trigger a world action. Test snap selection and placement near a tame where several actions are available.

#### Co-op size and hosting modes

**Agreed.** Support both hosting options from the outset. The target is 1–10 simultaneous players in a world. Ten is a design and playtest target. The prototype must be measured before making a performance claim.

| Mode | Who runs the world | What happens when the owner leaves |
| --- | --- | --- |
| Solo | The player's own machine | The player can save, quit and resume locally |
| Player-hosted co-op | A participating player, included in the ten | When the host quits normally, the game saves the world, ends the session and disconnects guests. |
| Dedicated co-op | A separate server process, with up to ten player clients | Other players can stay or join while the server is running, even with the owner offline |

**Proposed architecture.** Use the same authoritative game simulation in all three modes. Solo play can send commands directly to a local simulation. In player-hosted play the host renders its own view and also runs the simulation. A dedicated instance runs without rendering a player view. Let the simulation validate shared actions and own the save. A rider can request a turn locally. The simulation resolves whether its mount clears a gate, who occupies the saddle and which region contains that animal.

**World continuity.** Moving an existing world to a dedicated server preserves the characters of all players, including those who are offline. See [save ownership and host changes](#save-ownership-and-host-changes) for the manual transfer process.

**Proposed load test.** Compare ten players at the [main settlement](#home-base-scale) with the same ten spread across the map. Put three builders in a dense settlement, two sailors on a moving ferry, two riders hunting a pack, two farmers at a distant outpost and a solo scout entering new terrain. Regroup at the harbor and check that each player's discoveries, changes and animals agree. Run both arrangements with a playing host and on a dedicated instance. Record simulation step time, peak memory, network traffic, client frame times, save stalls and navigation work. A test with ten idle connections gives little evidence about this workload.

**Open.** Choose dedicated server operating systems and packaging, including whether to prioritize a headless Linux build and Docker. Decide how friends connect, how access is controlled and how the host recovers after an unexpected shutdown. A dedicated server remains available for connections while [the empty world is frozen except for crops](#when-everyone-is-offline).

#### Engine and language evaluation

**Decision.** Use Godot .NET with C# for the prototype. The owner approved C# and delegated the engine choice. Godot fits the Mac development workflow and supports the intended Windows and dedicated server tests. Its text scenes and command-line builds make changes easier to review and reproduce when working with Codex. No prototype performance results exist yet.

**Proposed division of work.** Keep rules that can be checked without a 3D scene in a small C# library. Let Godot own the physical world, player input, animation, sound, rendering and navigation. Start with a single gameplay action that crosses this boundary. Add structure as the game needs it.

**Example.** Two players try to take the last bundle of ore from a pack harness. Godot supplies the animal and player identities and checks physical reach. The authoritative simulation validates access and moves the bundle once. Test the two requests in both orders in C#. In a live co-op test, check that both clients see the same result after the animal boards a ferry and the world reloads. Keep the item count in one place.

**Implementation note.** When creating the project, record the exact Godot .NET build, matching export templates and .NET SDK used for the first successful Mac and Windows runs. Keep the editor launch, automated tests and Windows export reproducible from a clean checkout.

**Alternatives considered**

| Engine | Reason considered | Decision and remaining risk |
| --- | --- | --- |
| Godot .NET with C# | Native Apple silicon editor, desktop C# targets, text scenes, command-line exports and a dedicated server export path | Selected. Test navigation changes on editable terrain, moving decks and frame pacing early. |
| Unity 6 with C# | Built-in terrain height editing, runtime navigation tools and host and server entry points | Fallback if terrain or navigation becomes a demonstrated blocker. Run the same small experiment if needed. |
| Unreal Engine with C++ | Alternative with a documented multiplayer server workflow and Apple silicon support | Set aside. The project is using C# and Epic's documented dedicated server workflow adds a source build and a C++ project. |

**Proposed early Godot test · P09.** Start with a tiny shoreline scene, placeholder geometry, one full-size follower and a repeatable save. Use a Windows host and a second client, then repeat against a dedicated server. One player grades a path toward a bridge while the other leads the animal across it. Block the route and restore it. Verify that the animal can safely stop, choose a valid crossing and board a ferry. Secure the animal, turn, save mid-crossing and restart. Check the same identity, deck position, cargo and follow state on both clients. Compare frame-time spikes during the terrain edit, route change and save. Record the steps Codex can run without manual editor intervention.

**When to revisit.** First reproduce any failure in a small Godot scene. If a persistent engine limitation would require substantial custom work, document the failure and repeat the affected part in Unity before considering a switch. There is no parallel implementation planned. The small test cannot establish performance for the full world or ten concurrent players. Keep the larger tests in section 13.

**Official references for the comparison**

- Godot — [Apple silicon .NET editor](https://godotengine.org/download/macos/), [desktop C# targets](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/index.html), [scene format](https://docs.godotengine.org/en/stable/engine_details/file_formats/tscn.html), [command line](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html), [hosting](https://docs.godotengine.org/en/stable/tutorials/networking/high_level_multiplayer.html), [dedicated servers](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_dedicated_servers.html) and [runtime navigation](https://docs.godotengine.org/en/stable/tutorials/navigation/navigation_using_navigationmeshes.html).
- Unity — [editor and player requirements](https://docs.unity3d.com/6000.0/Documentation/Manual/system-requirements.html), [heightmap edits](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/TerrainData.SetHeightsDelayLOD.html), [AI Navigation](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.ai.navigation.html) and [host and server startup](https://docs.unity.cn/Packages/com.unity.netcode.gameobjects%402.5/manual/components/core/networkmanager.html).
- Epic — [macOS development](https://dev.epicgames.com/documentation/en-us/unreal-engine/macos-development-requirements-for-unreal-engine) and [dedicated server setup](https://dev.epicgames.com/documentation/en-us/unreal-engine/setting-up-dedicated-servers-in-unreal-engine).

#### Outpost travel time

**Agreed.** Use these one-way targets between home and the first major mining outpost on a familiar overland route. Count normal travel and stamina breaks. Assume loads within carrying limits. Record packing, loading, gathering, combat and detours separately. These are real minutes at normal game speed.

| Traveling party | One way | What the journey makes possible |
| --- | ---: | --- |
| Fast riding dinosaur | 4–6 min | Check the pass, locate a threat or reach a friend quickly. |
| Ordinary riding dinosaur | 6–10 min | Ride out to work at the quarry and return the same day. |
| Loaded caravan | 10–15 min | Bring home a shipment with time to spare for a delay. |
| Slow, heavy utility dinosaur | 15–25 min | Make an initial relocation worth planning and give the animal a reason to stay at the outpost. |

**Example.** At the slow end, the caravan spends 30 minutes traveling and has 10 minutes for work or trouble before dusk on the starting preset. Moving a mining dinosaur to the site in 25 minutes and riding home on an ordinary mount in 10 takes 35 minutes. Bringing that same slow animal back would take 50 minutes in total, putting the party on the trail after dark. Leaving it at the quarry changes what can be done in a single day.

**Proposed measurement.** Use the same gates, trail and direction for all four comparisons. Time the reverse route separately to expose steep climbs and difficult descents. Repeat across seeds. Let geography produce exceptions. Use the ranges to tune typical journeys without forcing every deposit into a ring around spawn. For a separate test of road improvements, take the same animal along the same route before and after construction. Leave fast travel for R1.

#### Home base scale

**Agreed.** Plan for a large, mature home base with **30–50 resident dinosaurs** and as many as ten players active together. Count working animals stationed at quarries, farms and other outposts separately. They remain part of the same persistent world. Use this range for performance planning. It sets no limit on building or taming.

**Reference settlement.** The harbor holds several custom-built ships. A road leads from the docks through a gate in a substantial perimeter wall. Inside are houses or a communal hall, dedicated workshops, warehouses, farms, stables and outdoor dinosaur enclosures. Multiple gates, roads and bridges connect the settlement to the surrounding country. Include enough detail to represent a group that enjoys building large, furnished spaces. Players remain free to choose their own layout.

**Proposed harbor test for P05 and P07.** Prepare two copies of the same settlement with 30 and 50 residents respectively. Keep the structures, ships, outpost population, time of day, weather and approach path consistent. Record the actual piece count and mix of animal sizes. List any animals returning aboard ship separately from those already home.

1. Sail the same course into port with the yard quiet. Record frame times as the harbor, buildings and pens come into view.
2. Repeat with friends building, crafting and moving tames ashore. Dock a loaded ship, unload animals and lead them through the gate while other followers pass in the opposite direction. Keep the total at ten players for the full group run.
3. Save during the arrival, reload and verify the animals, cargo and gate state. Confirm that the utility animals at the outposts still have their own identities and locations.
4. Repeat with the group split between home and distant sites. Track frame times on the reference PC, simulation time on the host, navigation updates and save stalls. Compare the quiet approach with active play at each population. The Windows goal remains smooth 1440p play at a minimum of 60 FPS. Measurements are pending.

#### Characters and world saves

**Agreed.** Characters belong to the world in which they were created. Only character appearance can be reused across worlds. A player may choose a saved look or create a different one. Each world keeps its own attributes, progression, gear, inventory, active bonuses, position, bed links, map exploration and death caches. Tames, cargo, structures, ships and discoveries stay in their original world.

**Joining a world.** A first visit starts a fresh character with that world's normal starting conditions. In an established world, the group's shared recipes are immediately available. Returning to a previously visited world resumes the character saved there. Switching worlds cannot move resources, recover gear from a death cache or unlock recipes.

**Example.** A player leaves a mountain quarry in one world carrying iron. They join a friend's coastal camp with the same face and hair. Their friend has discovered copper but has yet to find iron. The visitor can use the camp's copper recipes. The iron and the visitor's mining equipment are still at the quarry in the first world when they return.

**Proposed implementation.** Look up a returning character using the world's permanent identity and the player's stable identity. Two worlds generated from the same seed still have distinct identities. Copy only visual customization choices into a new character. Keep equipment, earned bonuses and gameplay references out of the appearance preset. A changed host or server address must still resolve to the same character for the same world.

#### Save ownership and host changes

**Agreed.** The machine running the world stores the active save. Solo worlds live on the player's computer. A player-hosted world lives on the host's computer. When the host quits normally, the game saves and closes the session for everyone. A dedicated server keeps its own save and can remain available after the owner signs off.

**Agreed.** All three modes use one world save format. After the session ends, the host can give the complete save to a friend to host or move it to a dedicated server. Players reconnect to the new host. Preserve the world identity, every character including offline players, equipment, tames, structures, terrain, ships and shared discoveries. The original host can return as a guest with the same character.

**Example.** One friend hosts on Friday. After everyone signs off, that friend sends the save to Saturday's host. On Saturday the group builds a dock. To keep the dock on Sunday, whoever hosts next needs the updated Saturday save. Playing two copies independently can create different histories.

**Proposed transfer steps.** Finish saving, close the original session, keep a backup and transfer the latest full save. Show the world name and last save time before loading. Confirm that the group can resume from the intended version. P06 tests changing hosting modes and P13 tests changing hosts.

**Deferred.** Automatic host migration and cloud synchronization can wait. Automatic merging of divergent saves is outside this workflow. Crash recovery, autosave frequency and backup retention are open.

#### Remaining architecture decisions

**Known.** Long-lived animal identities, shared material discovery, editable terrain, precise construction and buildable moving vessels must survive solo saves and co-op sessions. Godot .NET and C# are the starting point for these tests.

**Explore during implementation.** Use the accepted scope in section 11. Define recovery after an unexpected host disconnect. Validate navigation changes after construction, multiplayer boarding and save restoration in Godot. Decide how regions load and how content updates preserve previously explored land. Plan profiling and reproducible bug reports before setting numeric budgets.

**Finish with** an architecture decision record. Include test hardware, measured behavior, engine and language choice, multiplayer topology, content pipeline, save versioning, planned diagnostics, rejected options and surviving risks. Section 12 provides candidate data contracts for this discussion.

### Return sessions

| Key | Bring back | Concrete comparison |
| --- | --- | --- |
| R1 | Fast travel | Repeat a supply journey with equipment, empty-handed and with a slow animal. Compare physical travel to a restricted traveler-only option. Watch for shortcuts via death or beds. Switching worlds must leave the original cargo in place. |
| R2 | Objectives and endgame | After a second specialized settlement works, ask what motivates the next expedition. Compare pure sandbox goals, optional exceptional encounters and gated progression. |
| R3 | Unattended risk | Verify protection at a quiet outpost and a frozen fight alongside an active pursuit. Verify activation by a passing scout and continuous play across overlapping view ranges. Verify bleeding while someone remains online. Verify crops alone advance while everyone is offline. Test the active attack restriction and a successful skip at separate settlements. |
| R4 | First playable scope · agreed | Run the two-species expedition solo and in co-op. Use E01–E06 in section 13 to evaluate the return trip, rescue and persistence before adding Triceratops. |

## 11. First playable

**Agreed scope · R4.** Build one complete expedition with two species, a procedural coastline and a persistent home. A Parasaurolophus becomes a shared riding or pack animal. A wild Utahraptor makes it risky to take that animal beyond camp. Support the same journey alone and with friends. Triceratops and specialized resource gathering come after this milestone.

**The question this build should answer.** When you hear the Utahraptor, are you worried about getting the Parasaur home? A useful tame should change what you carry, which path you take and how you build your gate.

### The proof of play

1. **Make landfall.** Start on foot on a procedurally generated shore. Read the terrain, gather early resources and craft primitive tools.
2. **Make a home.** Level a patch, snap together a small shelter and set up storage. The player chooses the campsite and can recover the full cost of a misplaced piece.
3. **Choose an individual.** Find a Parasaur herd. Recognize a particular animal by its crest or markings and approach it using a viable taming method. Its individual identity persists.
4. **Earn a trait.** Choose between at least two ways to tame a Parasaur. Give each a distinct, lasting benefit tied to the method. Let the player inspect the result and use the animal immediately.
5. **Equip for a job.** Craft a pack harness to lead a loaded animal or equip a compatible saddle to ride. A bare animal can follow. A harness never enables riding. Keep cargo weight and saddle requirements visible.
6. **Head inland.** Collect a load worth bringing back. Use the Parasaur to move more than the player can comfortably carry. Make the route navigable for an animal of its size.
7. **Survive an encounter.** A Utahraptor can find the expedition through ordinary wildlife behavior. Read its warning, avoid it, dodge, divert it or attempt a rescue if the Parasaur falls. The player may get home without fighting. No attack is triggered by finishing a task.
8. **Bring the animal home.** Unload the haul, expand the shelter and fit an enclosure and usable gate around the Parasaur. The player can test the opening, reclaim materials and move a post if the animal cannot get through.
9. **Return to the same world.** Save and stop the session. Reopen it, rejoin as a guest and find the same tame, equipment, cargo, builds, terrain edits and shared discoveries. A failed rescue also persists.

### Scope boundaries

| Include in this expedition | Keep for a later build or separate experiment |
| --- | --- |
| A small generated coast, a buildable clearing, a reachable inland supply site and more than one way past danger | Full world dimensions, distant progression, multiple production outposts and fast travel |
| Parasaur herd, wild Utahraptor, individual persistence, a choice of taming methods, a rescue and equipment-based hauling or riding | Triceratops first, then broader roster work. No third species in this milestone. The Utahraptor fills the predator role here. Its full taming and riding progression can wait. |
| Direct movement, first-person and mounted views, mouse and keyboard, basic orders, useful danger cues, dodging, death cache and recovery | Large saddle catalogue, advanced herd tools, flight and automation |
| Primitive crafting, shared discovery, weight-based cargo, surface leveling, tight snapping, simple support, full refunds, shelter, gate and storage | Extensive technology tree, reusable construction plans, specialized gathering and full agriculture |
| Solo, player-hosted and dedicated play with shared world saves. Exercise joining, leaving, reloading and switching hosts. | Full moving settlements, maritime progression and the second-base economy. Keep P5 as an isolated engineering trial. |

**Interpretation.** Use a small representative selection of the agreed systems. The route above is the agreed player experience. Treat the table as a proposed implementation boundary. Long-term decisions in the other chapters still apply when those features are built. A five-species opening ecosystem, a crowded harbor, ten active players and the performance route remain targets of the broader design. Record exactly which ones have been tested.

### First-run dependencies

**Proposed defaults for implementation.** Keep these choices in editable data. The two-species scope is settled. Exact recipes, the pair of taming methods, trait tuning, route layout and key bindings are adjustable.

| Need | First pass | Failure to rule out |
| --- | --- | --- |
| First tools and shelter | Put loose wood, stone and fiber within a walk from spawn. Handcraft a primitive tool, then use it to prepare timber and a work surface. | A player needs an axe to collect the first wood that makes the axe. |
| First tame | Offer observed feeding and a prepared tranquilizing approach. Use local forage for food and ordinary early materials for the second route. See the [Parasaur proposal](#parasaurolophus--first-ride-proposal). | The second route requires a random wild casualty or a mount the player cannot yet obtain. |
| Method reward | Try Contented for faster resting recovery and Resilient for resistance to disabling effects. Verify each benefit under controlled conditions and revisit a trait if it has no useful role in this build. | The traits feel identical in play, or simultaneous claims grant two traits. |
| Carrying and riding | Try a simple fiber harness and a hide-and-fiber saddle. If hide is required, let a player on foot harvest it from another member of the herd or a naturally fallen animal. Keep a live tame candidate available. Verify every workstation prerequisite. | A saddle requires a mounted hunt, or crafting a harness consumes the only available saddle ingredient. |
| Practical haul | Put a useful stand of timber inland. Select a load that needs several comfortable trips on foot and one with a pack animal. Compare the same load and route in both runs. | The Parasaur never saves a trip or cannot clear the only crossing. |
| Field rescue | Put treatment materials on the outbound route. Let a solo player distract a predator, turn back and stabilize the original tame. Time those actions individually. | All treatment requires a trip home longer than the bleed window. Saving an existing tame must never grant a second taming trait. |
| Predator threat | Give the Utahraptor territory, perceptible cues and a plausible pursuit. Use a saved setup to repeat a close call during testing. | The starting beach is routinely lethal or an invisible trigger summons the same attack on every trip. |

**Wild rescue and tame recovery.** Saving an existing companion is part of this milestone. If rescue taming is enabled as an additional route, preserve the natural-injury requirement in section 05. A player cannot injure a wild animal and then earn a rescue trait by treating it.

### Suggested build order

**Proposed engineering sequence.** Use Godot .NET and C#. Start with the smallest runnable change and leave each step playable. Record the actual engine, SDK and export template versions in the repository. The milestone ends at P4. P5 and P6 describe separate work.

| Step | Build | Check before expanding |
| --- | --- | --- |
| P0 · Ground and scale | A repeatable seeded coast with a walkable path, mouse look, surface leveling, one snap system, a wall and a gate. Include a full-size Parasaur stand-in for clearance and camera checks. | Recreate a seed, vary it, build on uneven ground and pass a full-size animal through a wide gate. A narrow gate blocks movement cleanly. |
| P1 · Identity and cooperation | Give the world, players, animals, builds and cargo stable identities. Exercise the same state changes locally, on a playing host and through a dedicated process. Save, stop, load and reconnect. | Two clients see one shared gate and animal. A guest joins late and sees the edit. A last-stack race or repeated request creates one outcome. |
| P2 · Acquisition | Add the herd, individual markings, early tools, shared discovery, approach cues, two tame routes, one trait per success and a visible result. | Replay both methods on copies of the same starting state. Compare identity, earned trait, costs and any bonus rolls after reconnecting. |
| P3 · Useful work | Add harness, saddle, follow and stop, weight, mounted control, inland haul, nearby storage and an expandable enclosure. | Deliver the comparison load. Reject an illegal mount or equipment swap without losing cargo. Dismantle and rebuild a gate with exact refunds. |
| P4 · Danger and rescue | Add Utahraptor detection, pursuit and disengagement, dodge timing, injuries, treatment, death and recovery. Run the complete expedition. | Demonstrate avoidance, successful stabilization and irreversible loss from separate saves. Complete the [first expedition tests](#first-expedition) alone and in co-op as applicable. |
| P5 · Separate transport trial | Independently test one moving deck, one creature and a guest using P09. A small feasibility test can run alongside P1. | Record boarding, turning, save and reconnect failures separately. Keep ferry construction outside the expedition. |
| P6 · Later progression | Try a working outpost, specialized gathering and a reason for a repeat journey. | Revisit R1 and R2 after repeated trips reveal what the group wants to do next. |

### Scope discipline

**Proposed verification route.** Start fresh on a recorded seed without debug items. Repeat the expedition in solo, as a playing host with a guest, and on a dedicated server with two clients. Use copies of the same save only to branch into rare or destructive tests. Exercise a second seed for reachability. Keep a short record of the route, animal identity and materials before and after the return trip.

**What counts as evidence.** A video of riding alone cannot establish a working supply run. Record trips saved, incidents where followers get stuck, whether the rider can read a pending attack, and whether the same tame and cargo survive a restart. Check the Windows build against the 1440p and 60 FPS target when the reference hardware is available. A two-person pass leaves the ten-player target unverified.

**Stopping point.** Once the expedition is playable, playtest it before adding another species. If an animal disappears, a guest sees a conflicting outcome, a gate traps a tame or a refund duplicates materials, reproduce and fix the defect while the scene is small. If the animal feels optional, inspect the cargo weights, terrain and available routes before adding new content.

### A starting instruction for the future Codex session

> Read sections 00 and 11 of Dinosaur-Survival-Design.md and inspect the existing repository and instructions. Implement the first unfinished step in P0–P4 using Godot .NET and C#. In an empty repository, start with a runnable P0. Keep the two-species milestone intact. Use sections 10 and 12 for context and section 13 for checks. Treat proposals as editable defaults. Preserve existing work. Run the available tests and show how to reproduce the playable result. Report the seed, controls, test outcomes, outstanding risks and next unfinished step. Record actual evidence separately from the design checklist. Do not mark the whole expedition complete until the return trip and persistence checks work.

## 12. State and cooperation

**Proposed engineering notes.** These are behaviors to preserve and questions for the architecture session. The record names are descriptive. Repository conventions, networking model and storage format remain open.

### Information that has to survive

| Record | Minimum useful information | Failure it helps prevent |
| --- | --- | --- |
| World | Identity, seed, generation version, clock policy, elapsed play time, last disconnect time, day and night settings, current time, lunar phase, explored regions and shared material knowledge | An update rerolls a settled coast or removes known recipes |
| Region | Habitat boundaries, persistent terrain edits, local resource changes, population references, time last active | A road grows back into a hillside or a region replenishes twice |
| Individual animal | Stable identity, species, origin, appearance, wild allocation, location, health, critical state, rescue deadline, wild or tamed status and current activity | A familiar animal rerolls, duplicates or disappears |
| Frozen fight | Participant identities, positions, targets, aggression, attack phase, time left in that phase and hits already applied | Loading a save resets a strike, repeats damage or allows a tame to heal during the absence |
| Taming encounter | Target, participants, injury sources, method candidates, commitment, progress, effectiveness and resolution | A predator’s last hit erases evidence of player damage or a reload grants extra levels |
| Tamed animal | Same individual identity, method and trait, bonus allocation, training, equipped harness or saddle, cargo, demeanor, order and rider or deck link | A saddle swap changes intrinsic stats or a follower targets a former mount |
| Player | World and player identities, appearance, attributes, progression, gear, inventory, active bonuses, location, map exploration, bed links, current mount, command context and cache references | A join imports equipment from another world or creates a fresh character after a host change |
| Structure | Piece identity, material, transform, supporting connections, damage if applicable, inventory links and refund entitlement | A post swap destroys a valid roof or a piece pays twice |
| Vessel | Hull identity, pose, mooring state, attached structures, deck-relative positions, passengers and secured animals | A moving home saves correctly while all its occupants stay behind |
| Inventory | Item identity or stack, quantity, unit weight reference, quality, wear, location, holder and change version | Transfers double-count contents, change weight after a split or consume a stack twice |
| Death cache | Unique death event, fallen character, remaining contents, marker and recovery location | A second death overwrites the first or a partial recovery deletes the rest |
| Garden | Species planted, location, applicable biome, growth progress, offline growth already credited and harvest state | A time skip creates duplicate harvests or lets a moving plot bypass climate rules |

### Rules at boundaries

**Proposed.** Give irreversible shared changes a single place to decide the outcome. An input may arrive twice, arrive after an object changed or be interrupted by disconnect. Replaying the same completed request must return the original outcome without repeating its side effects. A save should expose a coherent state before or after a change.

| Operation | Validate before changing state | Effects that must agree |
| --- | --- | --- |
| Resolve a tame | Individual still wild and alive, method eligible, progress complete | Shared tame status, population count, effectiveness, bonus rolls and one trait |
| Kill an animal | Same living individual, actual final death | End control and rescue, clear occupancy, update counts, issue eligible drops once |
| Treat a casualty | Still eligible for treatment, supplies available, treatment in reach | Pay one treatment cost, stop bleeding, preserve cause and separate rescue eligibility |
| Mount a dinosaur | Rideable tame with a compatible saddle equipped, load permitted and seat available | Rider, animal, occupied seat, movement control and inventory limits |
| Board a ship | Valid deck or seat, clearance and load permitted | Vessel attachment and occupancy. A tame can walk aboard without a saddle |
| Place a piece | Allowed location, valid support and enough accessible material | One supporting structure, one cost and visible result for both players |
| Dismantle | Piece present, valid reach, safe handling for dependents and contents | One removal, one full refund, preserved contents and safe attached occupants |
| Change harness or saddle | Compatible equipment, legal cargo and no incompatible pending action | Stored equipment, new permissions, no invisible excess freight |
| Recover gear | Active cache, claimant eligible, destination can accept requested goods | Player gains exactly what leaves the cache. Remove marker only when appropriate |

### Time, unloading and recovery

Persistence means an individual survives as an individual when its location stops being actively simulated. The active behavior of a pack, the passage of crop time and a bleed timer can have different rules. Record the policy for each so a return trip cannot produce a hidden burst of damage or sudden mass respawn.

**Agreed for R3.** Use the [view range of every active player](#returning-to-a-fight) to determine which encounters are live. A passing player counts. Outside all players’ ranges, protect unattended outposts from new attacks and freeze existing fights. A predator pursuing a departing player stays active with that player. Preserve animal identities and never accumulate attacks to resolve later.

**Proposed.** Save the frozen encounter as a unit. If an attack already connected, resuming its animation cannot deliver the hit again. If it was still winding up, preserve the remaining windup. Leaving repeatedly cannot reset that progress. Verify the same result after reloading a save or moving the world to another host.

**Proposed implementation.** Track the rescue deadline on the animal using the world’s elapsed play time. Process deadlines even for unloaded areas. Store the time basis and pending deadlines together. On expiry, record death once and invalidate any pending strike against the dead animal. Recheck the surviving participants before resuming a frozen fight. A stale encounter record must never restore a dead animal. Stabilization cancels the pending expiry. Hold the play clock while the world is empty and through a night skip. Credit the skipped interval to crops once.

#### When everyone is offline

**Agreed.** From the moment the last player leaves until the first returns, only planted crops advance. Apply the same rule to a closed solo save, a closed player-hosted session and an empty dedicated server. The passage of real time during the absence has no other effect on gameplay.

| System | What the first player back finds |
| --- | --- |
| Planted crops | Growth credited for the absence, up to harvest readiness. No automatic harvest or replanting. |
| World clock and environment | The same time of day, moon phase and weather. Night cannot be skipped by logging out. |
| Wildlife, tames and combat | The same animals, positions, health, attacks, injuries and remaining rescue time. No movement, spawning, bleeding or healing. |
| Resources and other processes | The same depletion, vegetation, stored items, structures, ships and remaining timers. No replenishment or production during the absence. |

**Example.** Everyone leaves at dusk with a garden halfway to maturity and 30 seconds left to save a wounded tame. If enough real time passes, the first player back finds ripe crops at dusk and still has 30 seconds to act. If one friend had stayed online, the rescue clock would have kept running.

**Proposed implementation.** Record the start of the empty interval in the world save. On the first return, credit elapsed time once to planted crops and close the interval in the same save update. Cap progress at maturity. Keep the timestamp with the world when moving hosts. Test a server restart, simultaneous joins and a clock that moved backward. A retry must never grant duplicate growth or reduce progress. Start normal play when the first player has control.

**Open.** Set the crop growth rate in playtests. The treatment of a player pausing a solo game without leaving it remains separate.

#### Checking sleep across settlements

**Proposed implementation.** Immediately before advancing the shared clock, check that it is still night, all active players are sleeping and no live attack targets a player, a tame or a nearby structure. Evaluate the attack across the entire encounter, including the gaps between bites. If an attack starts as the last player goes to bed, resolve it before accepting the skip. A blocked attempt leaves normal time running and grants no extra growth. Apply a successful skip once for the whole world. Repeated requests for the same night cannot advance a second day.

#### Remaining time decisions

| Situation | Design question |
| --- | --- |
| The world sleeps through the night | How should weather and occupants aboard moving vessels behave at dawn? |
| A player pauses solo play without quitting | Do crops continue during a menu pause? |
| A loaded vessel crosses an inactive shore | How are all riders, attachments, references and interior pieces restored together? |

**Proposed diagnostics.** For development builds, inspect one animal's identity, source population, target, path, movement order, assigned space, saddle, injury cause and attached parent. Inspect a piece's snap pair, supports and construction cost. Keep a short event history for rider changes, commands, view range transitions and terminal outcomes. Make it possible to replay a problem with the same seed and starting save.

## 13. Playtest catalogue

**These scenarios have yet to be run.** The rows describe expected experiences for future development. A row marked *trial* tests a proposed solution. A row marked *decision* collects evidence for an open choice. A successful design discussion never counts as a passed game test.

### First expedition

**Proposed milestone checks.** Start here for the approved first playable. E01–E06 exercise the complete experience. The remaining catalogue includes narrower tests and future systems. Use comparisons on copies of a save to investigate a specific failure.

| ID | Set up and act | Observe |
| --- | --- | --- |
| E01 | Generate a shore from a fresh seed with empty hands. Gather, craft, level a site and build shelter. Repeat on another seed. | Early tools, first tame, harness, saddle and treatment have reachable starting materials. No debug grant, boat or existing tame is necessary. |
| E02 | Record a Parasaur's markings and identity. On separate copies of the same save, use two viable taming methods. Rejoin after each. | Each route preserves the individual and awards one matching trait. A friend can use the tame. One failed approach does not reroll the animal. |
| E03 | Compare a timber run on foot with the same route and load using a harnessed Parasaur. Try to ride, then equip a compatible saddle and ride. | The harness enables cargo and following. Only the saddle enables riding. The animal reduces the number of trips. Total timber is conserved through equipment changes. |
| E04 | On a prepared save, evade or divert a Utahraptor. Repeat with a critical tame, once treating it in time and once letting the timer expire. | A solo rescue is possible with preparation. The predator persists after a diversion. Stabilization preserves the tame. Death persists on reload. Leaving view range during play never extends the rescue window. |
| E05 | Return to camp. Unload, expand the enclosure and move a post to widen the gate. Have two players attempt to use the last material. | The animal can enter. The inventory balances across terrain edits, one valid placement, one refund and one rebuild. Both clients see the same structure. |
| E06 | Save and close after the return. Reopen, rejoin as a guest and compare the expedition record. Repeat on a dedicated server. | Terrain, shelter, animal, trait, health, rider state, equipment, cargo and shared discoveries persist exactly once. The same route can be completed solo. |

### Geography and wildlife

| ID | Set up and act | Observe |
| --- | --- | --- |
| W01 | Sample starting regions and distant land across many generated seeds | Danger becomes more likely with distance. Individual worlds include quiet distant pockets and occasional early hazards. No hard ordering of biomes. |
| W02 | Compare individuals of a shared species in near and distant suitable habitats | Both can reach the same wild quality range. A level cap cannot be inferred from distance alone. |
| W03 | Identify a distinct wild predator, unload its region, sleep, restart and return | Identity, markings and rolled attributes survive. Any state change has a world cause. |
| W04 | Reduce a population to exactly its configured boundary, then one below it. Include a successful tame | The defined comparison is consistent. Dormant individuals count. Newcomers have fresh identities and suitable habitat. |
| W05 | Lead an apex predator away from a settlement and die over a ridge | The diversion can work. The animal neither vanishes nor automatically reappears beside the gate. |
| W06 · decision | Repeat journeys from a mature quarry after multiple harvests | Record how long buildings and a resident mining animal remain useful under each resource policy. |
| W07 | Survey several routes through each populated biome. Revisit after leaving the area. | Encounters cluster around suitable habitat. Quiet stretches and concentrated groups coexist. Returning alone cannot reroll the herd or refill otherwise quiet terrain. |
| W08 · trial | Compare a herd from a ridge on a trained land scout. Repeat with a shoulder lookout as a predator approaches from behind. | The rider can select a promising animal without flight. The lookout adds a nearby warning while the rider is looking elsewhere. |
| W09 | Time the same established trail with a fast mount, an ordinary mount, a loaded caravan and a slow utility animal. Record each direction separately. | Compare typical one-way trips with the four targets in section 10. Separate travel and rests from unexpected delays. Check whether players choose to leave the mining animal at the quarry. |
| W10 | Leave a quiet quarry with a healthy tame, an open gate and a nearby predator that has yet to engage. Spend several days beyond view range, save and reload, then return. Repeat on a dedicated server with nobody online during the absence. | No new attack damages the tame or structures while the quarry is unattended. There is no delayed damage on return. The same predator can become a threat during active play. |
| W11 | Draw one raptor over a ridge while another attacks the mining tame. Cross out of view range during a strike. Save, reload and return with help. Repeat immediately after a hit. | The pursuer stays active. The quarry fight freezes without healing, damage or loss of aggression. It resumes at the saved positions and attack phase. No hit repeats or resets. |
| W12 | Fly within view range of the quarry, turn away, then leave while a friend remains in range on the ridge. Have the friend leave last. Repeat from a ship. | The fight is live by first sight and advances once while either player is in range. Camera turns never pause it. It freezes only after both leave range. |
| W13 | Use a valid ranged interaction from beyond ordinary view range in a controlled test. | The encounter activates before resolving the interaction. The attacker cannot hit a frozen target repeatedly without a response. |

### Taming and rescue

| ID | Set up and act | Observe |
| --- | --- | --- |
| T01 · trial | In two copies of a save, tame the same candidate perfectly through two compatible methods | Both can earn full effectiveness. Each awards its own lasting trait. Reloading preserves each outcome. |
| T02 | Assign earned points to scouting on one individual and stamina on another | Observation capability improves at a measurable cost. A spyglass alone cannot reproduce all trained insight. |
| T03 | Watch a predator injure a candidate. Intervene, treat it and protect it | The natural casualty can enter rescue taming. Intervention before collapse can support a distinct method if the species allows it. |
| T04 | Injure a wild animal directly or with a tame, then let a predator land the last blow | No rescue award for the player-caused incident. Repeat after a save and a change of healer. |
| T05 · trial | Two friends attempt the final treatment or taming action together | At most one conclusion, one corresponding cost, one animal and a consistent result for both friends. |
| T06 | Save a downed favorite, then repeat with a failed rescue | A saved animal remains impaired until recovery. A dead one stays dead on reload. No spiritual retrieval. |
| T07 | Leave a wounded animal outside view range. Disconnect one player while a friend keeps playing. With 30 seconds left, disconnect the last player. Let the dedicated server sit empty, then rejoin. | The timer runs while the friend plays. The world resumes with 30 seconds remaining. Reconnecting neither refills the timer nor deducts offline time. |
| T08 · trial | Start fresh with an experienced solo player across ordinary and favorable seeds. Measure first tame, saddle acquisition, equipping and first actual ride separately. | Roughly an hour is typical. A lucky start around 30 minutes remains possible. Inspect long stalls and unnecessary waiting. |
| T09 · trial | Try the passive route with no other tame, spyglass or advanced station. Spook the herd, find the same animal and try again. | The animal's behavior reveals a route to trust. The player can complete the trip with resources available on foot. |
| T10 | Leave an animal with 30 seconds left in a frozen fight. Keep playing elsewhere. Return after 20 seconds in one run and after 40 in another. Repeat with overlapping view ranges and repeated crossings, with further hits prevented. | About 10 seconds remain on the first return. The second run records exactly one death from bleeding, with no off-screen strikes. No view transition changes the rate or restores lost time. |
| T11 · trial | Attempt a solo rescue at the quarry with field supplies, supplies stored at the quarry and supplies left at home. Repeat with a second player. | Measure distraction, return and treatment time. Check that preparation gives a solo player a credible rescue opportunity. Verify stabilization cancels expiry even if everyone then leaves. |

### Movement and logistics

| ID | Set up and act | Observe |
| --- | --- | --- |
| M01 | Whistle for mixed-size followers, mount, switch mounts, dismount, turn the camera and stand still | The group follows the player. It settles with room to move and does not repeatedly swap places. |
| M02 | Cross a bridge, turn at a switchback and go through a gate too small for the largest follower | Animals use a safe route where one exists. A blocked animal stays safe and can be found. |
| M03 | Give a group order, then release one animal individually and move again | The released animal keeps its independence. Its demeanor and the remaining group's order stay legible. |
| M04 | Attempt flight with dense goods, an equipped weapon, a filled nested container and a companion | Cargo cannot bypass the intended limits. Check open weapon and companion rules separately. No dinosaur pickup. |
| M05 | Pilot a home through opposing headings, turn under load, save mid-crossing, reconnect, land and unload | Wind never removes the route. Crew, animals, pieces and goods are accounted for exactly once. |
| M06 · trial | Switch saddles or dismount while aiming, harvesting or building | Incompatible actions cannot finish after permission ends. Inventory and preview agree with the new equipment. |
| M07 | Attempt to ride a newly tamed Parasaur without a saddle, then with a saddle in storage, an incompatible saddle and finally the correct one equipped. Repeat as a guest. | The animal can follow on foot throughout. Only the compatible equipped saddle enables riding. The game explains the missing requirement. |
| M08 · trial | Have one player attempt to mount while another removes the saddle. Save, reconnect and check both players' views. | Resolve one consistent result. No bareback rider, lost saddle or duplicated equipment. |
| M09 | Tame a Parasaur, try loading it, fit a pack harness, load supplies and lead it home. Save and reload along the route. | Cargo is available only with carrying equipment. The animal retains its load, follows the player and cannot be ridden with the harness. |
| M10 · trial | Replace a loaded harness with a compatible saddle. Repeat with a load that exceeds the new limit and with a simultaneous co-op deposit. | A valid swap preserves every item exactly once. A failed swap leaves gear and goods intact and explains what needs unloading. |

### Construction and progression

| ID | Set up and act | Observe |
| --- | --- | --- |
| B01 | Build a gate, barn roof and long wall on a leveled slope. Replace a post, dismantle and repeat | Tight alignment, understandable support, no resource loss from experimentation. Rain cannot damage the build. |
| B02 · trial | Grade across a region edge, build a road, save, return and walk a tame through | The surface, slope, visual mesh, collisions, foundations and route agree after loading. |
| B03 | Discover an uncommon material as a guest while the host is elsewhere | Eligible recipes become shared. Both see the same inputs and predictable output without buying a character unlock. |
| B04 | Craft the same enhanced item twice, wear it down, repair it and compare materials | Item properties match. The repair consumes no replacement ingredients. |
| B05 · trial | Two builders try to use a last stack and then dismantle a single successful placement at the same time | One cost and one refund. Crossing the weight threshold cannot erase the refund. |
| B06 | Plant a starter garden using opening materials. Attempt an exotic crop on incompatible land, then in its own biome | Early food production is accessible, the exotic restriction holds and no irrigation or fertilizer loop is required. |
| B07 | At dusk, leave a young field, a nearly ripe crop, a depleted deposit and a wounded animal. Test a short and a long absence in solo, player-hosted and dedicated play. | Only crops advance. Growth stops at maturity. The time of day, wildlife, resource state and rescue timer are unchanged. Harvest once and verify that replanting still requires the player. |
| B08 · trial | Move a closed save with a partly grown field to another host. Restart the empty server and have two friends join together. Compare with the same elapsed interval on the original machine. | Each field receives the elapsed growth once. The host change, restart and second connection grant no extra growth. No other process advances during the absence. |

### Night expeditions, weather and sound

| ID | Set up and act | Observe |
| --- | --- | --- |
| N01 | Travel from a river landing through the forest at midday and after dark, first with basic equipment and then with a trained mount and scout | Landmarks remain useful in the open. Cover changes what the player can anticipate. Even experienced travelers can explain a precaution, detour or decision to wait until dawn. |
| N02 · trial | Identify a predator during the day. Follow its evening movement, save and reload, then observe the return of daylight | A rare opportunity can emerge from the animal's behavior. Its identity and prior state persist. Changing the time alone cannot reroll the animal. |
| N03 · trial | Repeat a dusk encounter with sound muted, then return to a well-lit settlement | A visible cue gives the player a chance to respond. Home feels safer through defenses and lighting. No attack starts solely because night fell. |
| N04 | Start a prepared night hunt, move a loaded caravan or dock a ship. Trigger the strongest local weather midway through each task. | Players can continue the intended activity without waiting out the weather. Check route visibility, warning cues, control and retained progress. |
| N05 | Compare a concealed predator silently selecting the player with the same predator remaining idle. Then have it enter brush, make a sound or be seen by a scout. | No score, warning or change of ambience reveals the hidden decision. Perceptible events can alert the player. A fight proceeds without combat music. |
| N06 · trial | During a rainy caravan encounter, put one tame in distress behind the player. Repeat with sound muted and equivalent visible cues enabled. | The player can identify the animal needing help. Feedback preserves the uncertainty about threats outside the group's awareness. |
| N07 | Play an uninterrupted default day, then change only the night duration and repeat. Save and reconnect during dusk. | The default phases total 60 real minutes. A custom night leaves the day setting intact. The world and its guests agree on the current phase and light. |
| N08 | A host beds down while a guest explores. The guest later sleeps at a distant outpost. Repeat in solo play. | The guest retains the night until both sleep. The group advances to the same dawn exactly once. A solo sleeper can advance alone. |
| N09 · trial | Follow the same river and forest trail under a bright and a dim moon. Time a night hunt on each candidate preset. | Moonlight changes the visibility of open ground. Compare usable hunting time and navigability before changing timing defaults. |
| N10 | Skip the last eight minutes of night with a young crop, a depleted resource, a frozen encounter and a critical animal with 30 seconds left. Compare with eight minutes offline. | Both runs grant eight minutes of crop growth, capped at maturity. Only sleep advances to dawn. Wildlife, combat, resources and the remaining 30 seconds of rescue time are preserved through the skip. |
| N11 | Two friends try to sleep at the harbor and quarry. As the last enters bed, have a raptor attack the quarry gate. Repeat with a player and a tame as targets. | Both settlements remain at night. No extra crop growth occurs. Time and combat continue normally while the attack is active, including between strikes. Repeat solo. |
| N12 | Repeat with a passing predator, a disengaged attacker still visible and a frozen fight at a third, unattended site. Send a duplicate sleep request. | When everyone sleeps, the world reaches dawn once, with one growth interval. A nearby predator alone cannot block sleep. The frozen encounter stays intact. |

### Combat and evasion

| ID | Set up and act | Observe |
| --- | --- | --- |
| C01 | Give an unarmed beginner a clear escape route. Trigger a lunge and try dodging early, on time and late. Repeat after a late-game player loses their mount. | A well-timed dodge enables escape without dealing damage. The outcome follows the visible timing and direction of the attack. |
| C02 · trial | Repeat a charge in first and third person, then as a guest in co-op. Review the instant the attacker commits and the first opportunity to move again. | The animal cannot pivot through an implausible angle to cancel a valid dodge. Both views preserve orientation. Host and guest agree on the hit. |
| C03 · trial | Draw a predator away from a vulnerable tame through successive attacks. Compare learned timing with repeated untimed inputs. | A skilled player can maintain the diversion without fighting. The predator remains dangerous when the player misjudges an attack. |
| C04 | Repeat a close duel and a badly mismatched duel. Vary timing and positioning, then try to disengage on the weaker mount. | Rider decisions matter most in a close contest. A clear strength advantage usually holds in a duel. Track successful escapes separately from kills. |
| C05 · trial | Face a large predator with a lone small attacker, then a spread-out pack. Repeat on open ground and in a narrow passage. | Observe bite reach, room to turn and how many animals can attack at once. A win through flanking should be distinguishable from clipping or a stalled opponent. |
| C06 | Start two differently sized mounts at rest in a space with adequate clearance. Turn each toward the same exit, then try to redirect a committed attack. | Both pivot without forward travel. Their turn rates reflect their size and agility. A committed attack cannot snap around to hit a successful dodge. |
| C07 · trial | Compare sprinting into a fight with approaching at a walk. Use the same attack and attempt to disengage. | Stamina spent on the approach affects the available options. The player can distinguish exhaustion from the visible recovery of an attack. |
| C08 | Reduce an attacking pack's local advantage and repeat a resource hunt against a defensive animal. | The pack can scatter as its odds change. A routine encounter can finish without a long chase. |
| C09 · decision | Observe a wild predator challenging a herd, then repeat with a ridden predator of the same species. Have a player join mid-fight. | Compare the animals' reactions under similar pressure. Record sudden reversals, chase duration and whether the player can explain why the animal broke off. |
| C10 | While escorting a hauler, engage one predator, switch to a second while the first is alive and then disengage. Repeat across the three demeanors. | Only the appropriate escorts attack. They switch promptly, stop pursuing a cleared target and avoid chasing survivors indefinitely. |
| C11 · trial | Look back at the hauler while reloading. Then ride away from a fleeing target while an escort can still land hits. | The glance does not clear the intended target. The eventual disengagement sticks even if the escort keeps landing hits. |
| C12 | Set several following escorts to passive with a single command, shoot a tranquilizer and complete a knockout. Restore their previous demeanor after the encounter. | All recipients retain their travel orders and leave the candidate alone. The attempt works with automatic safeguards disabled. |
| C13 · trial | If automatic safeguards are enabled, fire a tranquilizer in attack-my-target mode and have a co-op partner begin taming. Then issue an explicit attack order in a separate run. | No automatic attacks follow the shot or interrupt the friendly tame. The deliberate override behaves as documented. |
| C14 | Hit a shielded head and an exposed flank with the same weapon, then repeat against a species with an unprotected head. | Protection follows visible anatomy. A player can discover a useful angle through feedback. All hits on one animal resolve against one health pool. |
| C15 | Land separate direct hits on a rider and a mount, then repeat after changing only the saddle armor. | The saddle can change the mount's result. The rider's result for the same direct hit stays consistent. |
| C16 · trial | Use the same tranquilizer on a plate and on exposed tissue. Compare health and torpor, including a shot near the knockout threshold. | A good shot can reduce the number of darts needed. A knockout with health remaining does not start the critical injury timer. |

### Inventory weight and stacks

| ID | Set up and act | Observe |
| --- | --- | --- |
| I01 | Compare one large stack, many small stacks of that resource and a varied collection with equal total weight. Repeat with a player, harnessed animal and chest. | The same weight consumes the same capacity for each holder. No separate item count blocks the next light item. |
| I02 | Collect enough identical resources to cross the per-stack limit while below capacity. Split, merge, reload and transfer the goods. | The stack boundary never blocks a pickup. Both total quantity and weight survive all operations. |
| I03 · trial | While aboard, move cargo among a chest, a pack animal and a rider. Disembark with it and reboard. | Moving goods within the vessel preserves total load. The load changes exactly once at each crossing. |
| I04 | Place three unconfigured chests and unload a pack animal carrying common timber and a new resource. Use the combined view, then check individual containers. | One action stores the resources where capacity permits. The combined view and the physical contents agree. No names or filters are required. |
| I05 | Reserve a chest containing the last supplies of a particular kind. Attempt to craft a tool and place a building piece using that material. | Neither operation spends the reserve. The display distinguishes the shortage from the stock set aside. |
| I06 · trial | Two players unload into the last available space while one supply vessel moves out of reach. | The shared capacity holds. Every unaccepted item stays at its source. Stale views cannot withdraw remote supplies. |
| I07 · trial | Build across a site with a warehouse and a distant dock. Try proximity alone, add a banner, then remove it. | An unmarked camp works. The banner extends local reach. Removing it leaves every chest and item in place. Overlapping areas never give access to a remote supply chain. |
| I08 · trial | Dock with a shipment of ore and a reserved repair kit. Build on shore, unload the ore and depart. | Shore construction draws nothing from the ship without permission. Only the intended cargo moves. Reserved supplies sail away with the ship. |

### Survival and continuity

| ID | Set up and act | Observe |
| --- | --- | --- |
| S01 | Leave a healthy tame at a quiet outpost through many days of travel | No feeding chores, hunger damage or starvation. W10 checks protection from new wildlife attacks. |
| S02 | Compare a fed and rested character to an unprepared one in light clothing in cold weather | Food changes Health, Stamina and Fortitude. Rest improves recovery. Climate still justifies clothing choice. |
| S03 | Fill inventory to capacity, add one more unit and drop it again | Full speed at the limit, clearly reduced movement above it, normal movement on return. |
| S04 | Die on a supply trip, recover the marker and compare progression | Recoverable gear, preserved learned recipes and invested attributes, no skill decay. |
| S05 · trial | Die twice, recover only part of the first cache, restart and return | Markers remain independently accurate. No item duplicates or overwritten cache contents. |
| S06 · decision | Die while mounted near an outpost with surviving followers | Compare plausible local orders for survivors. Record unwanted pursuits, preventable losses and whether the player can organize a rescue. |

### Development and distribution

| ID | Set up and act | Observe |
| --- | --- | --- |
| P01 · trial | Edit a test scene and run it locally on the Mac. Package that revision for Windows using the chosen build machine. Launch on the gaming PC, save and reload. | The Windows build reflects the edit, locates its assets and preserves world state. Record which steps required Windows and how long the loop took. |
| P02 · trial | Give a private packaged build to a playtester through the chosen delivery channel. Test first launch and one update using a copy of a test save. | The playtester can identify the build, start without the editor and locate logs. Updating keeps the save separate from replaceable game files. |
| P03 | Start player-hosted co-op with one host and nine guests. Complete a shared build, then have the host quit normally. Restart and rejoin. | The host counts toward ten. The world saves and the session ends for all guests. Rejoining restores the build and individual progress. |
| P04 | Start a dedicated world, have the owner disconnect and invite another authorized player to join while the owner remains offline. | Gameplay continues for connected friends. The new player can join the running world independently. |
| P05 · trial | Compare the 30- and 50-resident home bases with ten players together and split as in section 10. Run both hosting modes and regroup at the harbor. | Record host and client costs separately. Check for missing, duplicated or conflicting state across region and vessel transitions. |
| P06 | Have a guest log out carrying distinctive equipment. Stop the host, move the whole save to a dedicated instance, reconnect the guest and later return the updated world to local play. | Preserve the same world, characters, inventories, positions, tames, settlements and shared discoveries through the round trip. The returning guest keeps exactly one copy of each item. Verify the backup remains usable. |
| P07 · trial | Capture the 1440p Windows route and harbor arrival at both home base populations in solo, playing-host and dedicated-client modes. Compare first and repeat runs. | Report misses of the 16.67 ms frame budget alongside long frames and visible stutters. Correlate stalls with streaming, saves, navigation updates, simulation and rendering. |
| P08 · trial | On the M4 Pro Mac, make a code change, run a local scene, run automated checks and inspect a visual result from the same revision. | Record the edit-to-play delay and any steps that need Windows or manual intervention. Keep the result as a baseline for later Godot builds. |
| P09 · trial | Run the Godot bridge and ferry experiment in section 10 with a playing host and again on a dedicated server. | Record correctness, frame-time spikes, restart behavior and any custom engineering needed for a repeatable result. |
| P10 · trial | With mouse and keyboard, switch between inventory, riding, aiming and building. Cancel actions near a creature. | Each input activates only the intended action. Closing a window cannot attack, fire or place a structure. |
| P11 | Leave world A with allocated points, a tame, iron in inventory and a marked death cache. Join a fresh world B generated from the same seed. Reuse the appearance. Switch back and forth. | B starts with the chosen look and normal starting conditions. All progress, gear, exploration, cache markers and tames stay separate. Returning to A restores its own character without duplicating iron. |
| P12 | Join a friend's established world as a new character. Each world has discovered a different material. Acquire a local item, leave and rejoin. | The visitor can use the host world's existing discoveries. No outside recipe unlocks for the group. The item stays in the host world and is present exactly once on rejoining. |
| P13 | A host closes a session and gives the full save to a guest. The guest hosts, the original host rejoins and the group builds a dock. Transfer the updated save back and reopen it. | Both people retain their own characters through both changes. The dock, each tame and its cargo exist exactly once. A player who missed the middle session can rejoin with their original gear. |
| P14 | One player tames and saddles an animal, builds a gate and logs out. A second player opens the gate, calls the tame and mounts it. | All three actions work without a transfer of ownership. Saddle and seat requirements still apply. The original player rejoins to find the same shared animal. |

**Proposed completion record.** For each future run, retain the test ID, revision, build, seed, starting save, player count, host or guest role, observed outcome and a short route to reproduce any failure. Record separate outcomes for solo and co-op when the distinction matters.

## 14. Scope and revisions

### Current exclusions and replacements

Later decisions take precedence over earlier examples. These entries prevent an old suggestion from becoming a requirement in a future handoff.

| Earlier possibility | Current position |
| --- | --- |
| Blocking and parrying on foot | Keep personal combat simple. Use timing and evasion to survive and disengage. |
| Human hunger and thirst meters | Use beneficial meals. No mandatory eating or drinking. |
| Tame starvation, troughs and food upkeep | Removed entirely. Taming food, wild feeding behavior and medical treatment are independent. |
| Food-saving trait | Retain a recovery advantage as the candidate passive-feeding benefit. |
| Character skill decay on death | Drop recoverable equipment. Preserve character investment. |
| Automatic base attacks | Danger emerges from persistent wildlife. |
| Wind-dependent sailing | Heading remains under player control. |
| Animal chains or assigned formations | Follow the player, self-organize and keep the command list small. |
| Aerial freight and dinosaur pickup | Restrict flight to scouting. Any exception requires a later decision. |
| Detailed spyglass upgrade ladder | Train scouts for better information. |
| Compounding structural stress and weather wear | Simple support rules and no weather damage. |
| Random equipment blueprints or engram purchases | Share material-based discovery and deterministic recipes. |
| Tech suits, sniper rifles or pocketed creatures | Outside the intended technology ceiling. |

### Deferred backlog

| Feature | Reason to revisit |
| --- | --- |
| Breeding, inheritance, mutations and imprinting | Reconsider once wild quality, taming traits, losses and training all feel meaningful. |
| Autonomous harvesting, work assignments and hauling | First establish satisfying direct control and reliable travel. |
| Reusable construction plans and ghost builds | Revisit after snapping, ordinary placement, refunds and co-op construction are dependable. |
| Matching caravan speed | Convenience after the group can follow reliably. |
| Automatic taming safeguards | Optional assistance once group demeanor commands work reliably. See section 10, Herd controls during taming. |
| Modular saddle attachments and passenger seats | Evaluate after the base saddle permissions and solo riding work. |
| Player injury systems and disease | Separate from the agreed critical injury loop for dinosaurs. |
| Greenhouses | A possible difficult late construction project. Preserve the value of biome-specific farms. |
| Smoke simulation and ventilation | Consider only after shelter, comfort and basic construction are proven. |
| Saved equipment loadouts | Very low priority. Manual preparation is sufficient. No milestone depends on saving or restoring kits. |
| Automatic host migration and cloud synchronization | A manual transfer after the session closes is sufficient for now. |
| Seasons | Deferred indefinitely. No milestone depends on adding them. |
| Further technology or exceptionally powerful fliers | Reopen only with a clear account of which existing animal jobs and routes they would displace. |

### Revision record

| Revision | Date | Change | Next |
| --- | --- | --- | --- |
| 0.1 | December 17, 2026 | Consolidated the design discussion through farming and deferred objectives. Added session briefs, proposed engineering notes and unrun playtests. | A · Art direction |
| 0.2 | December 17, 2026 | Selected concept B from the three-panel art study. Added the visual reference and implementation guidance. | B · World atmosphere |
| 0.3 | December 17, 2026 | Set naturally dark nights, enduring wilderness risk and rare nighttime opportunities. Added three night playtests. | B · Weather and travel |
| 0.4 | December 17, 2026 | Established mainly atmospheric weather and added a check that a storm leaves ongoing expeditions playable. | B · Sound and wildlife cues |
| 0.5 | December 17, 2026 | Selected environmental sound and animal calls for combat. Added ambush and distress-call playtests. | B · Day and night length |
| 0.6 | December 17, 2026 | Recorded configurable day and night lengths, gradual transitions, moonlight and unanimous co-op sleep. Set the 60-minute cycle as the starting preset for playtests. | B · Seasons and exposure |
| 0.7 | December 17, 2026 | Deferred seasons indefinitely. Recorded the year-round biome approach, kept exposure warnings provisional and completed the atmosphere direction. | C · Combat on foot |
| 0.8 | December 17, 2026 | Prioritized timely evasion throughout progression. Removed blocking and parrying from scope. Added a solo escape example and three playtests. | C · Mounted combat |
| 0.9 | December 17, 2026 | Established the stronger animal's usual advantage in a duel and the role of skill in escape. Added a close-range pack example and two combat scenarios. | C · Rider controls |
| 0.10 | December 17, 2026 | Recorded species-specific handling, stationary pivots and stamina-based abilities. Added sample controls, a mounted taming sequence and two playtests. | C · Dinosaur combat behavior |
| 0.11 | December 17, 2026 | Added species-dependent retreat, pack dispersal and two playtests. Left differences between wild and player encounters open. | C · Pursuit and target selection |
| 0.12 | December 17, 2026 | Tied automatic pursuit to demeanor and current player intent. Added live-target switching and disengagement tests. | C · Taming safety |
| 0.13 | December 17, 2026 | Made group commands sufficient for taming. Separated the basic herd test from optional automatic safeguards. | C · Hit detection and damage |
| 0.14 | December 17, 2026 | Completed combat direction with simple anatomical modifiers, separate rider and mount protection, a co-op rescue example and three playtests. | D · Creature roster |
| 0.15 | December 17, 2026 | Prioritized recognizable wildlife, allowed plausible inventions for specific needs and ruled out fantasy. Added five candidates for discussion. | D · Opening ecosystem |
| 0.16 | December 17, 2026 | Adopted clustered wildlife distribution and replaced the opening miner with a ground scout. Proposed Gallimimus and a terrestrial shoulder companion. | D · Scout role and starter species |
| 0.17 | December 17, 2026 | Set first-ride pacing, recorded the working lineup and drafted the Parasaur encounter. | D · First ride and saddle |
| 0.18 | December 17, 2026 | Made equipped saddles mandatory for all rides and included saddle acquisition in first-ride pacing. Added mounting and co-op tests. | E · Animal inventory |
| 0.19 | December 17, 2026 | Made cargo equipment-dependent. Added low-cost pack harnesses, a proposed loaded swap rule and two playtests. | E · Player inventory |
| 0.20 | December 17, 2026 | Adopted weight-only inventory capacity and generous stacks. Removed the proposed slot cap on fliers and added three inventory tests. | E · Settlement storage |
| 0.21 | December 17, 2026 | Established combined local storage, automatic deposit routing and protected reserves. Added three warehouse scenarios. | E · Storage boundaries |
| 0.22 | December 17, 2026 | Added an optional settlement banner proposal, a dockside transfer example and two tests. The boundary model remains open. | E · Equipment and quick transfers |
| 0.23 | December 17, 2026 | Deferred saved loadouts to the long-term backlog and kept expedition preparation manual. Added the architecture checklist. | F · Development and play platforms |
| 0.24 | December 17, 2026 | Recorded the preferred Mac development workflow, Windows-first private playtests and possible future Steam release. Added two proposed build checks. | F · Co-op size and hosting |
| 0.25 | December 17, 2026 | Confirmed player-hosted and dedicated co-op for 1–10 players. Proposed a shared simulation and save format. Added hosting and split-group tests. | F · Hardware and input |
| 0.26 | December 17, 2026 | Recorded both reference machines and the 1440p, 60 FPS minimum for Windows. Added proposed frame pacing and Mac iteration tests. | F · Controls and engine selection |
| 0.27 | December 17, 2026 | Corrected PC memory to 64 GB, recorded the Ryzen 9 7950X and confirmed mouse and keyboard. Added a provisional engine comparison and two tests. | F · Engine and language |
| 0.28 | December 17, 2026 | Confirmed C# and chose Godot .NET for the prototype. Updated the Codex handoff and proposed a travel-time test for the first mining outpost. | F · Outpost travel time |
| 0.29 | December 18, 2026 | Accepted all four travel targets for the first major mining outpost. Updated W09 and proposed a harbor arrival test for a busy home base. | F · Home base scale |
| 0.30 | December 18, 2026 | Agreed on a large home base with 30–50 resident dinosaurs, with utility animals at outposts counted separately. Updated P05 and P07. | F · Characters and world saves |
| 0.31 | December 18, 2026 | Bound characters and progression to each world. Allowed appearance reuse only. Updated P06 and added P11 and P12 for world switching and guest progression. | F · Save ownership and host changes |
| 0.32 | December 18, 2026 | Confirmed a common save format, host storage, session closure and manual transfers. Updated P03 and P06 and added P13. | R3 · Unattended outposts |
| 0.33 | December 18, 2026 | Confirmed safety from new attacks at unattended outposts. Added W10 for returning to a quiet quarry and W11 for combat already underway. | R3 · Combat already underway |
| 0.34 | December 18, 2026 | Confirmed that fights left behind freeze while active pursuit continues. Updated W11 and added W12 for a passing co-op player. | R3 · Returning to a fight |
| 0.35 | December 18, 2026 | Confirmed shared tames and outposts. Matched activation to every player's view range. Updated W12 and added W13 and P14. | R3 · Critical injury timers |
| 0.36 | December 18, 2026 | Separated frozen attacks from ongoing critical blood loss during play. Added T10 and T11 for off-screen expiry and solo rescue balance. Left empty-server and sleep rules open. | R3 · Last player disconnects |
| 0.37 | December 18, 2026 | Confirmed that only planted crops advance when everyone is offline. Updated T07 and added B07, B08 and N10 to test offline growth, host changes and sleep. | R3 · Sleeping until dawn |
| 0.38 | December 18, 2026 | Confirmed the active attack restriction, crop growth and frozen combat, injury timers, wildlife and resources during sleep. Updated N10, added N11 and N12 and proposed a two-species first expedition. | R4 · First playable scope |
| 0.39 | December 18, 2026 | Accepted the two-species coastal expedition. Marked R4 agreed, separated later species and transport work, and added E01–E06. | Codex handoff · P0 |
| 0.40 | December 23, 2026 | Agreed on 512 m spawn regions, a shared capacity, independent spawn chances once per minute and no species caps. Recorded the first woodland table. | Wild deaths and departures |
| 0.41 | December 23, 2026 | Raised region capacity from 5, 10 or 15 animals to 30, 60 or 90 after a playtest. Kept the chances, the group sizes and the two-thirds threshold. | Hunter frequency and refill time |
| 0.42 | December 27, 2026 | Added mountains as the second biome at about half of the land, with one plan of ramps for the whole continent and no animals yet. Retired older continents. | Animals for the mountains |

**Editing convention.** Retain stable section numbers and test IDs. When an answer changes the design, update the affected chapter and any examples or tests it supersedes. Record the reason here. Check the topic in section 00 only when its stated decision is clear. Carry unresolved questions forward explicitly.
