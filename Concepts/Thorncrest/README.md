# Thorncrest

A large, protective, rideable *Triceratops*. In play it would simply be called a Triceratops, or Trike. **This is a concept.** Nothing under `Game/` refers to it. It follows the [creature playbook](../../docs/CREATURE-PLAYBOOK.md).

![A Thorncrest with its head down in front of Wren, with the title](Key-Art.jpg)

![Side, front, rear, saddled, guarding, charging and belly-up views](Design-Sheet.jpg)

## Name

*Thorncrest* follows Firecrest, Reedcrest, Mosscrest and Quillcrest and names the ring of thorns on the frill. A quick web search found no creature or game character using it. The nearest was a tabletop game called Thornwatch. That is not a trademark check. The rig is called Bramble.

## What is real and what is not

| Trait | Basis |
| --- | --- |
| Three horns, beak, bony frill with small spikes round the rim | Known from fossils. The spikes are enlarged here |
| Fighting with the horns, the frill as a shield | [Healed wounds](https://www.ncbi.nlm.nih.gov/pmc/articles/PMC2617760/) fit horn-to-horn fights. Display is also a leading idea |
| Size | The [real animal](https://www.nhm.ac.uk/discover/dino-directory/Triceratops.html) reached about 9 m. This one is 6.7 m from beak to tail |
| The charge | One [study of the forelimbs](https://www.cambridge.org/core/product/D68C8C8D7CEAE836F5B5BE65A78ABD93) suggests a rhino-like top speed. The gallop itself is a guess |
| Storm-blue hide, crimson frill, false eyes, rolling over | Invented |
| Guarding others | A design choice. Herds are not established |

These facts came from search summaries of the linked sources, not a full reading.

## Species proposal

The [design record](../../docs/Dinosaur-Survival-Design.md) already gives Triceratops a job. The first three rows and the taming methods come from there. The rest is open for discussion.

| Topic | Proposal |
| --- | --- |
| Role | Clears a worksite, or defends a caravan from the front |
| In the wild | A protective adult faces a threat and pushes through dense brush |
| Weakness | Slow to turn and exposed on its flanks |
| Readable behavior | Lowers its head so the frill stands up and shows two more eyes. It rakes the ground before a charge and lets a retreating hunter go |
| Taming | Moderate to hard. Knockout, mutual protection or rescue |
| Riding | Needs its own saddle. Primary is a horn thrust, secondary a charge, special the guard stance. No jump |
| Emote | Rolls over and waits for a belly scratch. Unsaddled, and only for people it trusts. The game has no emotes yet |
| Open questions | Brush cannot be cleared by an animal yet. The raised frill hides part of the road ahead from a rider's own eyes, so check the camera |

## Model and motion

| Part | Detail |
| --- | --- |
| Source | `Models/Thorncrest.blend`, with the animal and tack |
| Animal | 11,698 triangles, 29 bones, one surface and one 2048 px atlas. Firecrest uses 12,668 triangles |
| Size | 7.1 m from horn tips to tail, 2.8 m wide, 3.2 m tall and 2.5 m at the back |
| Frill | Two sheets on the skull bone. The front is shaded as an upright bowl, because the game's paint adds a gold rim to anything that faces back towards the sun. Some gold still shows when it looks up, turns far to one side or lies on its back |
| Tack | Weighted blanket, girths and breast collar in `ThorncrestTack.glb`. The seat and bags are the game's existing trail kit |
| Eyelids | One sliding dome per eye on its own bone |

All actions are sampled at 60 Hz. Gaits play in place.

| Action | Frames | Notes |
| --- | ---: | --- |
| Idle | 300 | Slow breath and a long look to each side |
| Walk | 96 | 1.841 m per cycle, 1.15 m/s |
| Trot | 44 | 2.336 m per cycle, 3.19 m/s |
| Charge | 34 | 3.493 m per cycle, 6.16 m/s. Head down, back rocking |
| Push | 108 | 1.487 m per cycle, 0.83 m/s. Sweeps its frill through brush |
| Graze | 420 | Three bites, then a chew with its head up |
| Guard | 300 | The stance. Hooks once and rakes the ground twice |
| Thrust | 84 | Plays once. Tucks, then throws the horns up |
| Shake | 110 | Plays once, nose to tail |
| Flop | 330 | Plays once. Kneels, lies down, rolls onto its back |
| Belly | 240 | Paws up, one hopeful look |
| Scratch | 120 | Eyes shut, tongue out, one hind leg kicking |
| Rise | 300 | Plays once. Rocks for momentum, rolls back and stands |

Flop, Belly, Scratch and Rise make up the proposed emote. The roll carries the body 2.03 m to its right and Rise brings it back, so the owner has to leave room.

## Rebuild and photograph

Run from the project root. The first command generates a fresh study under `Builds/Thorncrest/`. The second exports edits from the kept source.

```sh
blender -b --factory-startup --python-exit-code 1 -P Tools/MakeThorncrest.py
blender -b Models/Thorncrest.blend --python-exit-code 1 -P Tools/MakeThorncrest.py -- --export
blender -b Models/Thorncrest.blend --python-exit-code 1 -P Tools/check_motion.py -- --gait Walk=1.841 --gait Trot=2.336 --gait Charge=3.493 --gait Push=1.487 --feet Toe Digit
```

`Tools/ThorncrestMotion.py` holds the poses and gaits. After an export, copy the two GLBs from `Builds/Thorncrest/` to this folder. The generator and layouts import helpers from the Mosscrest files, so check both when changing those.

`shoot.py` photographs it in a disposable copy of the game on seed 11209. Set `GODOT` to the editor first.

```sh
python3 -B Concepts/Thorncrest/shoot.py --size 3840x2160 key tall family size face graze@1.2 stand@3.6 charge@1.2 push@3.4 shake@1.7 ride@3.4 flop@3.9 scratch@2.5
python3 -B Concepts/Thorncrest/shoot.py --reuse --size 3840x2160 side front rear quarter tack wall running brow bow flat
python3 -B Concepts/Thorncrest/shoot.py --reuse --film --size 1920x1080 --out Builds/Thorncrest/film graze stand charge push shake ride flop scratch
python3 -B Concepts/Thorncrest/shoot.py --reuse --film --size 1920x1080 --out Builds/Thorncrest/film clips
python3 -B Concepts/Thorncrest/compose.py stills
python3 -B Concepts/Thorncrest/compose.py film
```

The images, trailer and animation reel land in `Builds/Thorncrest/marketing/`, which Git ignores.

## Before it goes in the game

- **Hand pass.** The model and motion are entirely scripted. The [asset workflow](../../docs/ASSET-WORKFLOW.md) expects a manual pass in Blender, and none has been done.
- **Blender version.** It was made with the 4.3.0 Python module. Open and export it once in 4.3.2.
- **Brush.** The thicket, its falling plants and the loose leaves are props in the capture code. Clearing brush needs real rules, saving and multiplayer.
- **Scratching.** Wren's pose is built in the capture code from the idle action. A real one needs its own action and a place to stand.
- **Movement.** The takes are staged by script. Turning, slopes, collision and multiplayer are untested, and it has no turn-in-place action. Its size needs checking against gates and trees.
- **Performance.** It has only been drawn by a software renderer. Measure several on screen on Windows.
- **Sound.** It has no voice. The trailer uses the game's forest ambience, footfalls and Utahraptor warning. The brush, shake and scratching are synthesized in `compose.py`.
