> **Historical brief.** This was written before P0. For the working game, start with the [current handoff](../AGENTS.md) and [README](../README.md).

# First playable • Start here

**Dinosaur survival · Codex handoff · Design 0.39 · December 18, 2026**

A player has just hauled timber home when a Utahraptor appears by the unfinished gate. The Parasaur is carrying the load. Can the player pull the predator off the animal, save it and finish the enclosure? When a friend rejoins tomorrow, does that same animal still live there?

This is an implementation brief. The game project, executable and test results are still to come.

## Give Codex this first task

> Read START-HERE.md and sections 00 and 11 of Dinosaur-Survival-Design.md. Inspect the repository and its instructions. Implement P0 in Godot .NET with C#. If P0 already exists, verify it and continue from the first incomplete step of P0–P4. Keep the project runnable, preserve existing work, and run the available checks. Give me the launch steps, seed, controls, actual test results and a short route I can try. Flag unverified platforms and open decisions. Stay within the two-species expedition.

## Files to use

- [Dinosaur-Survival-Design.md](Dinosaur-Survival-Design.md) records decisions. Section 11 sets scope. Use section 10 for controls, art, hardware and hosting. Section 12 covers persistent state. Begin section 13 with E01–E06.
- [Art-Direction.png](Art-Direction.png) contains three studies. **Use the middle panel B** for shapes, color, texture and lighting. The horned creature illustrates the style. Parasaurolophus and Utahraptor are the entire first roster.
- [Playtest-Log.md](Playtest-Log.md) is a blank record for the first expedition. Copy it per build. Keep the design checklist separate from results.

## First session · Ground and scale

**Proposed work order.** Begin on the M4 Pro Mac. Target a standalone Windows build using the same source. Record the actual Godot .NET, matching export template and .NET SDK versions used. Use the repository's existing build conventions when present.

1. Boot a small 3D scene directly into a generated coastal clearing. Expose the seed, a reset action and a second seed. Include dry ground, a shoreline, an inland path and a shallow slope.
2. Add mouse look and walking. Let the player level part of the slope, preview a timber wall, snap a second piece and place a gate. Give immediate feedback for unsupported or obstructed placement. Use a small test stockpile for this step.
3. Provide an animal-sized collision body with a readable crest, a ground contact point and a simple way to lead it through a gate. A temporary control is fine. Verify the first-person eye line and mounted camera clearance. A placeholder crossing demonstrates scale only.
4. Run a repeatable check. Regenerate seed A twice and compare spawn and ground samples. Switch to seed B and check that terrain varies. Build a narrow opening, widen it, move the animal through and dismantle the pieces. Compare material totals. Keep a failing seed for reproduction.
5. Leave the session launchable. Include controls, a screenshot or short recording if supported, commands run, what failed, and the next change needed. A headless check cannot establish how a camera or snap preview feels.

## Build forward

| Step | Evidence worth keeping |
| --- | --- |
| P0 · Ground and scale | Two seeds, a reachable campsite and a gate that reliably fits a full-size Parasaur after widening. |
| P1 · Shared world | Stable identities after save, reconnect and host change. Verify one resource cost when two players build together. |
| P2 · Taming | Same individual, two deliberate routes, one trait per outcome. Neither path needs a prior mount. |
| P3 · Useful work | Same timber load, fewer trips. A harness carries. Only an equipped saddle enables riding. |
| P4 · Risk and return | Solo and co-op runs, a credible diversion, one successful rescue, one permanent loss on a separate save, and a persistent enclosure. |

Treat equipment recipes, precise taming methods and numerical balance as adjustable. The first playable ends with a verified return home. Keep the moving-deck trial separate. Triceratops comes after this expedition. Leave fast travel and endgame open for later design work.
