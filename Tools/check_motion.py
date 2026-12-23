"""Measure an animated creature before spending time on renders.

    blender -b Models/Mosscrest.blend --python-exit-code 1 -P Tools/check_motion.py -- --gait Walk=1.740 --gait Trot=2.842 --gait Run=4.118 --feet Toe Claw
    python Tools/check_motion.py Models/Mosscrest.blend --sheet Builds/Backflip.png --clip Backflip

The second form needs the bpy module. --sheet also needs Pillow.

--gait NAME=METRES  Travel in one cycle. Reports how far each planted digit slides.
                    Expects a gait authored in place with the head on -Y.
--feet BONE ...     Bones whose heads stay put while the sole is flat, without .L or .R.
--clip NAME ...     Limit the ground check and sheet to these actions.
--sheet FILE        Draw side views, one row of --columns frames per action.

Every action also gets its lowest skin height and the bone that carries it.
Below zero is under level ground. Nothing is saved to the Blender file.
"""
import argparse
import sys
import bpy
import numpy as np


def options():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("blend", nargs="?")
    parser.add_argument("--mesh", default="Folio")
    parser.add_argument("--gait", action="append", default=[])
    parser.add_argument("--feet", nargs="+", default=["Toe"])
    parser.add_argument("--clip", nargs="+")
    parser.add_argument("--every", type=int, default=3, help="Frames between ground samples")
    parser.add_argument("--sheet")
    parser.add_argument("--columns", type=int, default=8)
    return parser.parse_args(argv)


def slide(rig, action, stride, bones):
    """Travel of each digit against the ground while it is down."""
    scene, frames = bpy.context.scene, round(action.frame_range[1])
    rig.animation_data.action = action
    path = {b: [] for b in bones}
    for f in range(frames):
        scene.frame_set(f)
        for b in bones:
            path[b].append((rig.matrix_world @ rig.pose.bones[b].head)[:])
    for b in bones:
        p = np.array(path[b])
        ground = p[:, 1] - np.arange(frames) * stride / frames      # still, if planted
        # Stance is the longest stretch at one height, across the loop. A swinging
        # digit can pass lower than that, so the lowest frame is no guide.
        best, start = [], 0
        for f in range(frames * 2):
            while np.ptp([p[k % frames, 2] for k in range(start, f + 1)]) > .0005:
                start += 1
            if len(best) < f + 1 - start <= frames:
                best = list(range(start, f + 1))
        flat = best[1:-1]                                           # drop the landing and lift
        if len(flat) < 3:
            print(f"{action.name:9} {b:8} has no level stance to measure")
            continue
        moved = np.ptp([ground[f % frames] - f // frames * stride for f in flat]) * 1000
        print(f"{action.name:9} {b:8} slides {moved:4.0f} mm over {len(flat):3} flat frames")


def skin(mesh):
    shape = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
    data = shape.to_mesh()
    v = np.empty(len(data.vertices) * 3)
    data.vertices.foreach_get("co", v)
    data.calc_loop_triangles()
    t = np.empty(len(data.loop_triangles) * 3, int)
    data.loop_triangles.foreach_get("vertices", t)
    world = np.array(mesh.matrix_world)
    shape.to_mesh_clear()
    return v.reshape(-1, 3) @ world[:3, :3].T + world[:3, 3], t.reshape(-1, 3)


def ground(rig, mesh, action, every):
    rig.animation_data.action = action
    end, low = round(action.frame_range[1]), []
    for f in sorted({*range(0, end + 1, every), end}):
        bpy.context.scene.frame_set(f)
        v, _ = skin(mesh)
        i = int(v[:, 2].argmin())
        # A modifier such as an outline shell can add vertices past the base mesh.
        groups = mesh.data.vertices[i].groups if i < len(mesh.data.vertices) else ()
        bone = mesh.vertex_groups[max(groups, key=lambda g: g.weight).group].name if groups else "?"
        low.append((v[i, 2], f, bone))
    z, f, bone = min(low)
    print(f"{action.name:9} lowest skin {z:+.3f} m at frame {f:3} ({bone}), highest low point {max(low)[0]:+.3f} m")


def sheet(rig, mesh, actions, columns, path):
    from PIL import Image, ImageDraw
    w, h = 300, 260
    shots = []
    for action in actions:
        rig.animation_data.action = action
        for f in np.linspace(0, action.frame_range[1], columns).round().astype(int):
            bpy.context.scene.frame_set(int(f))
            shots.append((f"{action.name} {f}", *skin(mesh)))
    every = np.concatenate([v for _, v, _ in shots])
    low, high = every.min(0), every.max(0)
    k = min((w - 20) / (high[1] - low[1]), (h - 40) / (high[2] - min(low[2], 0)))
    base = h - 12 + min(low[2], 0) * k
    image = Image.new("RGB", (w * columns, h * len(actions)), "white")
    for i, (label, v, t) in enumerate(shots):
        # Seen from +X, the creature's left, with its head to the left.
        cell = Image.new("RGB", (w, h), "white")
        draw = ImageDraw.Draw(cell)
        x, y = 10 + (v[:, 1] - low[1]) * k, base - v[:, 2] * k
        n = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
        n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-12
        for q in np.argsort(v[t].mean(1)[:, 0]):
            if n[q, 0] > 0:
                c = int(70 + 150 * max(0, n[q] @ [.6, -.2, .75]))
                draw.polygon([(x[j], y[j]) for j in t[q]], fill=(c, c, c - 20))
        draw.line((0, base, w, base), fill="red")
        draw.text((6, 4), f"{label}  low {v[:, 2].min():+.2f}", fill="black")
        image.paste(cell, (i % columns * w, i // columns * h))
    image.save(path)
    print(path, image.size)


def main():
    args = options()
    if args.blend:
        bpy.ops.wm.open_mainfile(filepath=args.blend)
    mesh = bpy.data.objects[args.mesh]
    rig = mesh.find_armature()
    for item in args.gait:
        name, stride = item.split("=")
        slide(rig, bpy.data.actions[name], float(stride), [f + s for f in args.feet for s in (".L", ".R")])
    actions = [a for a in bpy.data.actions if not args.clip or a.name in args.clip]
    missing = set(args.clip or []) - {a.name for a in actions}
    if missing:
        raise SystemExit(f"No action named {', '.join(sorted(missing))}")
    for action in actions:
        ground(rig, mesh, action, args.every)
    if args.sheet:
        sheet(rig, mesh, actions, args.columns, args.sheet)


if __name__ == "__main__":
    main()
