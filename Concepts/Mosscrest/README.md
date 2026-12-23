# Mosscrest

A large, passive ground sloth based on *Megatherium americanum*. It eats insects and can be tamed and ridden. **This is a concept.** Nothing under `Game/` refers to it, and it stays out until there is a biome for it. The [creature playbook](../../docs/CREATURE-PLAYBOOK.md) covers what carries over to the next one.

![Mosscrest standing beside Wren, with the title](Key-Art.jpg)

![Side, front, rear, saddled, standing and resting views](Design-Sheet.jpg)

## Name

*Mosscrest* is the working name. It follows Firecrest and Reedcrest and describes the mantle.

| Option | For | Against |
| --- | --- | --- |
| **Mosscrest** | Fits the family. No creature or game turned up under it in a quick search | None of its real relatives share the name |
| Megathere | A real common name. Shortens the way Parasaur does | Invites comparison with the Megatherium in ARK, which is also tameable, rideable and fond of insects |
| Giant ground sloth | The usual plain name | Long, and covers several species |
| Mossback, Moundbreaker | Plain and descriptive | Mossback is already a common word for an old turtle or a stubborn person |

The search was brief and is not a trademark check. The rig is called Bunting.

Megatherium was a mammal, not a dinosaur, and the evidence points to a plant eater. The insect diet, moss mantle and face markings are invented. An invented name leaves room for that.

## Species proposal

The traits in the first three rows come from the request. The rest is open for discussion against the [design record](../../docs/Dinosaur-Survival-Design.md).

| Topic | Proposal |
| --- | --- |
| Temperament | Passive. It never starts a fight |
| Diet | Insects, mainly from termite mounds |
| Use | Tameable and rideable |
| Habitat | Undecided. Warm, open woodland with termite mounds would suit it |
| Readable behavior | Rakes a mound and feeds with its tongue. Stands on its hind legs and tail to look around. Sits down to rest |
| Taming, alone | **Conditioning.** Open mounds along its feeding route over several visits, and keep still while it feeds |
| Taming, prepared | **Passive feeding.** Offer termite comb while it is resting. Approaching while it stands ends the attempt |
| What it adds | Breaks open mounds and hard ground that hand tools cannot. Its standing height could reach high forage |
| Cost of choosing it | Slow to turn, large to house, and a poor escape from a Firecrest |

## Model and motion

| Part | Detail |
| --- | --- |
| Source | `Models/Mosscrest.blend`, with the animal, blanket and termite mound |
| Animal | 15,820 triangles, 29 bones, one surface and one 2048 px atlas. Firecrest uses 12,668 triangles |
| Tack | Weighted blanket and girths in `MosscrestTack.glb`. The seat and bags are the game's existing trail kit |
| Mound | `Mound.glb`, a prop for the feeding take |

All actions are sampled at 60 Hz. Gaits play in place.

| Action | Frames | Notes |
| --- | ---: | --- |
| Idle | 216 | Breathing and small weight shifts |
| Walk | 96 | 1.740 m per cycle, 1.09 m/s |
| Trot | 44 | 2.842 m per cycle, 3.88 m/s |
| Run | 36 | 4.118 m per cycle, 6.86 m/s |
| Alert | 210 | Head up, listening |
| Reach | 180 | Leans in and sniffs, tongue flicking |
| Forage | 420 | Two rakes with the left claws, then the tongue |
| Rise | 110 | Plays once, from all fours to standing |
| Stand | 240 | Upright, braced on the tail |
| Rest | 240 | Sits back on its haunches |
| Backflip | 240 | Plays once, starting and ending in Stand. Its proposed unique emote. The game has no emotes yet |

## Rebuild and photograph

Run from the project root. The first command generates a fresh study under `Builds/Mosscrest/`. The second exports edits from the kept source.

```sh
blender -b --factory-startup --python-exit-code 1 -P Tools/MakeMosscrest.py
blender -b Models/Mosscrest.blend --python-exit-code 1 -P Tools/MakeMosscrest.py -- --export
```

`Tools/MosscrestMotion.py` holds the poses and gaits. After an export, copy the three GLBs from `Builds/Mosscrest/` to this folder.

`shoot.py` copies `Game/` into `Builds/`, adds this folder to the copy and photographs it there on seed 11209 with the game's shaders, light, terrain and actors. Set `GODOT` to the editor first.

```sh
python3 -B Concepts/Mosscrest/shoot.py key face family meet rest ride@2.4 forage@4.81 rise@4 walk
python3 -B Concepts/Mosscrest/shoot.py --reuse --size 1440x1728 tall
python3 -B Concepts/Mosscrest/shoot.py --reuse --size 3000x2000 side front rear quarter upright upfront tack sit
python3 -B Concepts/Mosscrest/shoot.py --reuse --film --size 1920x1080 --out Builds/Mosscrest/film walk forage rise meet ride rest flip
python3 -B Concepts/Mosscrest/shoot.py --reuse --film --size 1280x720 --out Builds/Mosscrest/film clips
python3 -B Concepts/Mosscrest/compose.py stills
python3 -B Concepts/Mosscrest/compose.py film
```

The images, trailer, backflip and animation reel land in `Builds/Mosscrest/marketing/`, which Git ignores.

## Before it goes in the game

- **Hand pass.** The model and motion are entirely scripted. The [asset workflow](../../docs/ASSET-WORKFLOW.md) expects a manual pass in Blender, and none has been done.
- **Blender version.** It was made with the 4.3.0 Python module. Open and export it once in 4.3.2.
- **Movement.** The takes are posed by script. Turning, slopes, collision, gait changes under player control and multiplayer are untested. Its size needs checking against gates and trees.
- **Performance.** It has only been drawn by a software renderer. Measure several on screen on Windows.
- **Sound.** It has no voice. The trailer uses the game's forest ambience and footfalls.
