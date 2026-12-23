# Designing a new creature

What helped with [Mosscrest](../Concepts/Mosscrest/README.md), [Quillcrest](../Concepts/Quillcrest/README.md) and [Thorncrest](../Concepts/Thorncrest/README.md), and would be costly to rediscover. They are examples, not templates. Shape, style, motion, tools and shot list are the next creature's own decisions, within the [art direction](ART-DIRECTION.md). The [design sheet](#finish-with-a-design-sheet) is the one fixed format.

## Start with a short brief

Give the traits, the limits and room to design. For example

> I'd like to consider a new creature: *species*. It will be large, passive and rideable. Suggest a name. Don't add it to the game yet. Design the model and animations and make some marketing material with it.

## What carried over

- **Keep a concept out of `Game/`.** Give it a folder under `Concepts/` and render it in a disposable copy of the game. [shoot.py](../Concepts/Mosscrest/shoot.py) shows one way.
- **Judge drafts in the real game renderer, early and often.** Mosscrest's first draft read as a badger. Seeing it under the game's paint and ink shaders led to a blunter muzzle, a drooping eye stripe and hanging moss. Make drafts quick enough to repeat. Its drafts took about 20 seconds.
- **Look at the whole film before sending it.** Stills missed a ride that ended in a tree.
- **Borrow the machinery, not the animal.** Quillcrest imports sculpting, painting and layout helpers from the Mosscrest files. Its anatomy, colors, rig and motion are its own.
- **Match the ink to the size.** The outline width is in metres. Mosscrest's 0.05 swallowed a waist-high animal, which needed 0.03.
- **Key what stays still too.** Shut eyelids leaked into the next action because their constant tracks had been skipped.
- **Measure motion as well as watching it.** Claws dipped 31 cm underground during a walk whose planted feet did not slide at all.
- **Mind which way a broad surface leans.** The paint shader turns anything facing back towards the sun gold. Thorncrest's crimson frill stayed mostly crimson once its normals were set upright.
- **Let the mesh carry a roll.** Taking height and sideways travel from the body's lowest point gave the belly roll its weight and kept it on the ground.

```sh
blender -b Models/Mosscrest.blend --python-exit-code 1 -P Tools/check_motion.py -- --gait Walk=1.740 --gait Trot=2.842 --gait Run=4.118 --feet Toe Claw
```

[check_motion.py](../Tools/check_motion.py) reports foot slide and the lowest skin in each action. `--sheet` draws the poses side by side.

## A unique emote, sometimes

Some creatures, not all, get one proposed emote that shows personality. Mosscrest does a backflip. Thorncrest rolls onto its back and waits for a belly scratch. The game has no emotes yet.

## Finish with a design sheet

Every creature gets one in the same style, so they read as a set. This one is the reference.

![Quillcrest design sheet](../Concepts/Quillcrest/Design-Sheet.jpg)

- **Look.** Parchment background, serif name and a rust subtitle naming the real animal.
- **Top row.** Side, front, rear and three-quarter views on a ground line, with height and length marked.
- **Below.** The poses that show its character, each with a short label. Keep every full view at the same scale.
- **Right column.** A close-up of the face, a view beside Wren for size, named color swatches and a few short notes.
- **Rendering.** Every view uses the game's own paint and ink shaders. A small footer says it is a concept.

Choose the poses and notes to suit the creature. Start from `sheet()` in [compose.py](../Concepts/Quillcrest/compose.py).

## Cloud setup

These worked on Ubuntu 24.04 where the Blender site was blocked. Install outside the repository.

```sh
mkdir -p /opt/tools && cd /opt/tools
uv venv --python 3.11 bl
uv pip install --python bl/bin/python bpy==4.3.0 'numpy<2' pillow
apt-get update && apt-get install -y dotnet-sdk-10.0 xvfb ffmpeg
curl -fsSLO https://github.com/godotengine/godot/releases/download/4.8-stable/Godot_v4.8-stable_mono_linux_x86_64.zip
echo 'f470bda737ca82c46049b8a94886f56242652b3d65e3dae40606a34a53d60324  Godot_v4.8-stable_mono_linux_x86_64.zip' | sha256sum --check
unzip -q Godot_v4.8-stable_mono_linux_x86_64.zip
export GODOT=$PWD/Godot_v4.8-stable_mono_linux_x86_64/Godot_v4.8-stable_mono_linux.x86_64
```

Run a script with `/opt/tools/bl/bin/python -B script.py` in place of `blender -b -P script.py`. For anything that draws, prefix the command with `xvfb-run -a -s "-screen 0 1920x1080x24"`. Software rendering took roughly a second per 1080p frame. Importing in the real `Game/` can rewrite a tracked `.import` file, so check `git status` afterwards.

## What this does not cover

- The [asset workflow](ASSET-WORKFLOW.md) still expects a hand pass in Blender. Mosscrest has not had one.
- PyPI had no `bpy` 4.3.2, the version this project uses. Open and export the source once in 4.3.2 before import.
- Posed shots say nothing about turning, collision, multiplayer or Windows performance.
- A quick name search is not a trademark check.
