# Quillcrest

A small, round, defenseless plant eater based on *Psittacosaurus*, for the first hours of the game. In play it would simply be called a Psitta. **This is a concept.** Nothing under `Game/` refers to it. It follows the [creature playbook](../../docs/CREATURE-PLAYBOOK.md).

![A Quillcrest standing in a clearing with others behind it, with the title](Key-Art.jpg)

![Side, front, rear, action and size views](Design-Sheet.jpg)

## Name

*Quillcrest* follows Firecrest, Reedcrest and Mosscrest and names the first thing you notice. A quick web search found no creature or game character using it. That is not a trademark check. The rig is called Siskin.

## What is real and what is not

| Trait | Basis |
| --- | --- |
| Parrot beak, cheek horns, two-legged adults, tail bristles | Known from fossils. What the bristles were for is a guess |
| Dark above and pale below | From [preserved pigment](https://pmc.ncbi.nlm.nih.gov/articles/PMC5049543) in one specimen. Pushed further here so it reads at a distance |
| Size | The [real animal](https://www.nhm.ac.uk/discover/dino-directory/psittacosaurus.html) reached about 2 m. This one is shorter and rounder |
| Plum hide, coral eye patch, golden quills, rattling, playing dead | Invented |
| Small groups | A design choice. Adult herds are not established |

These facts came from search summaries of the linked sources, not a full reading.

## Species proposal

Open for discussion against the [design record](../../docs/Dinosaur-Survival-Design.md).

| Topic | Proposal |
| --- | --- |
| Role | Early food and materials. It cannot hurt anything |
| Group | Three to six, pecking about in clearings |
| Readable behavior | Freezes when it notices you, turns its tail and rattles, then hops and scatters |
| Hunting | One or two hits. It tips over stiff, with no blood |
| Drops | A little meat, and quills for early crafting. Neither item exists yet |
| Kept alive | Sheds quills now and then, and its rattle warns a camp of a Firecrest. Not rideable |
| Open questions | Wild animals cannot die yet, and hunting needs that. Regions already refill, but every species shares one count, so decide how groups of these would share it with Parasaurs and the hunter. Taming it would need the same lasting use and two methods as every other tame |

## Model and motion

| Part | Detail |
| --- | --- |
| Source | `Models/Quillcrest.blend` |
| Animal | 7,542 triangles, 28 bones, one surface and one 2048 px atlas. Firecrest uses 12,668 triangles |
| Quills | 32 in the fan on three bones that raise, flatten and shake it, and three at the tip of the tail |
| Eyelids | One sliding dome per eye on its own bone |

All actions are sampled at 60 Hz. Gaits play in place.

| Action | Frames | Notes |
| --- | ---: | --- |
| Idle | 240 | Quick bird-like looks, head tilt, blinks |
| Walk | 44 | 0.420 m per cycle, 0.57 m/s. The head bobs like a pigeon's |
| Run | 20 | 1.250 m per cycle, 3.75 m/s. Quills flat, arms no help |
| Peck | 240 | Jabs, a suspicious pause, one more |
| Alert | 180 | Bolt upright and still |
| Rattle | 120 | Rump up, fan open, everything shaking |
| Hop | 54 | Plays once. The startle before a scatter |
| Sleep | 240 | Sits like a loaf |
| Flop | 110 | Plays once. Tips over stiff. This is the death |
| Peek | 210 | Follows Flop. One eye opens to check. A joke for the trailer, not a proposed ability |

## Rebuild and photograph

Run from the project root. The first command generates a fresh study under `Builds/Quillcrest/`. The second exports edits from the kept source.

```sh
blender -b --factory-startup --python-exit-code 1 -P Tools/MakeQuillcrest.py
blender -b Models/Quillcrest.blend --python-exit-code 1 -P Tools/MakeQuillcrest.py -- --export
blender -b Models/Quillcrest.blend --python-exit-code 1 -P Tools/check_motion.py -- --gait Walk=0.420 --gait Run=1.250
```

`Tools/QuillcrestMotion.py` holds the poses and gaits. After an export, copy `Quillcrest.glb` from `Builds/Quillcrest/` to this folder. The generator and layouts import helpers from the Mosscrest files, so check both when changing those.

`shoot.py` photographs it in a disposable copy of the game on seed 11209. Set `GODOT` to the editor first.

```sh
python3 -B Concepts/Quillcrest/shoot.py --size 3840x2160 key tall family size face@.5 graze@2 hush@2.6 rattle@1.9 scatter@2.1 dash@3.6 sleep flop@6
python3 -B Concepts/Quillcrest/shoot.py --reuse --size 3840x2160 side front rear quarter still nibble back running asleep flat
python3 -B Concepts/Quillcrest/shoot.py --reuse --film --size 1920x1080 --out Builds/Quillcrest/film graze face hush rattle scatter dash sleep flop
python3 -B Concepts/Quillcrest/shoot.py --reuse --film --size 1920x1080 --out Builds/Quillcrest/film clips
python3 -B Concepts/Quillcrest/compose.py stills
python3 -B Concepts/Quillcrest/compose.py film
```

The images, trailer and animation reel land in `Builds/Quillcrest/marketing/`, which Git ignores.

## Before it goes in the game

- **Hand pass.** The model and motion are entirely scripted. The [asset workflow](../../docs/ASSET-WORKFLOW.md) expects a manual pass in Blender, and none has been done.
- **Blender version.** It was made with the 4.3.0 Python module. Open and export it once in 4.3.2.
- **Movement.** The takes are staged by script. Fleeing, turning, slopes, collision and multiplayer are untested.
- **Grass.** It is about waist high to Wren, so tall grass covers its legs. Check that players can find it at normal camera distance.
- **Performance.** It has only been drawn by a software renderer. Groups are the point, so measure several groups on Windows.
- **Sound.** It has no voice. The trailer uses the game's forest ambience, footsteps and thud. Its quill rattle is synthesized in `compose.py`.
