# Coastal expedition • Playtest record

**Template · Design 0.39 · No runs recorded**

Copy this record for each build. Use the same seed for comparison. Keep separate save copies for the two taming outcomes and the failed rescue. Replace each “Unrun” cell with Pass, Fail or Blocked and append the observation that supports it. If a step applies only to co-op, mark that part inapplicable during solo play.

| Run detail | Record |
| --- | --- |
| Build revision, engine and save version | |
| World seed and route | |
| Date and testers | |
| Hardware, resolution and settings | |
| Host, guest and dedicated build IDs | |
| Start saves and evidence location | |

## Results

| Test | Solo | Host and guest | Dedicated server | Evidence or defect |
| --- | --- | --- | --- | --- |
| E01 · Landfall | Unrun | Unrun | Unrun | |
| E02 · Taming choice | Unrun | Unrun | Unrun | |
| E03 · Haul | Unrun | Unrun | Unrun | |
| E04 · Diversion and rescue | Unrun | Unrun | Unrun | |
| E05 · Gate and refunds | Unrun | Unrun | Unrun | |
| E06 · Return to world | Unrun | Unrun | Unrun | |

## Run instructions

### E01

Generate a shore from a fresh seed with empty hands. Gather, craft, level a site and build shelter. Repeat on another seed.

**Expected.** Early tools, first tame, harness, saddle and treatment have reachable starting materials. No debug grant, boat or existing tame is necessary.

### E02

Record a Parasaur's markings and identity. On separate copies of the same save, use two viable taming methods. Rejoin after each.

**Expected.** Each route preserves the individual and awards one matching trait. A friend can use the tame. One failed approach does not reroll the animal.

### E03

Compare a timber run on foot with the same route and load using a harnessed Parasaur. Try to ride, then equip a compatible saddle and ride.

**Expected.** The harness enables cargo and following. Only the saddle enables riding. The animal reduces the number of trips. Total timber is conserved through equipment changes.

### E04

On a prepared save, evade or divert a Utahraptor. Repeat with a critical tame, once treating it in time and once letting the timer expire.

**Expected.** A solo rescue is possible with preparation. The predator persists after a diversion. Stabilization preserves the tame. Death persists on reload. Leaving view range during play never extends the rescue window.

### E05

Return to camp. Unload, expand the enclosure and move a post to widen the gate. Have two players attempt to use the last material.

**Expected.** The animal can enter. The inventory balances across terrain edits, one valid placement, one refund and one rebuild. Both clients see the same structure.

### E06

Save and close after the return. Reopen, rejoin as a guest and compare the expedition record. Repeat on a dedicated server.

**Expected.** Terrain, shelter, animal, trait, health, rider state, equipment, cargo and shared discoveries persist exactly once. The same route can be completed solo.

## What made a difference?

| Measurement | First run | Comparison |
| --- | --- | --- |
| Minutes to first tame and first ride | | |
| Animal identity, markings and trait | | |
| Timber weight, trips and travel time on foot versus with a Parasaur | | |
| Blocks or stuck followers on the same route | | |
| Seconds to divert the attacker, return and stabilize | | |
| Initial stock, costs, refunds, final stock and cargo | | |
| Server and guest state after restart | | |
| Frame times and visible hitches during travel and saving | | |

- What did the player change about their route or home because of the animal?
- Could the player recognize the threat and choose a response?
- Where did the player wait or repeat work without making a decision?
- Which failure should be fixed before adding a third species?

## Defect record

Duplicate this block for each failure. Include a starting save or reproducible seed, instructions, expected and actual outcomes, whether the host and guest agreed, and a retest result.

**Test and revision**

**Steps to reproduce**

**Expected and observed results**

**Evidence and retest**

These six checks cover the first expedition. Record large settlements, all ten active players and the 1440p target separately when those workloads are available.
