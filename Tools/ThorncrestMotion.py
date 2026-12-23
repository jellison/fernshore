"""Bake the Thorncrest actions. Imported by MakeThorncrest.py.

A pose is a dictionary of controls. Joints take degrees (pitch, yaw, roll)
about the rest axes. Positive pitch lowers the head and raises the tail.
`Digit` and `Toe` are the balls of the feet in rest space, `heel` lifts the
wrist or ankle around them and `Lid` runs from open 0 to shut 1. `tip` then
rolls the finished pose over, about a line along the body. Distances are
before SCALE.
"""
from math import sin, pi, tau, sqrt
import bpy
import numpy as np
from MosscrestMotion import A, rot, frame, smooth, mix

GAITS = {"Walk": (96, 1.56, .68)}       # frames, travel per cycle, share of it on the ground
SIDES = ((".L", 1), (".R", -1))
JOINTS = ("Pelvis", "Spine", "Chest", "Neck", "Skull", "Jaw", "Tongue", "Tail1", "Tail2", "Tail3", "Tail4")
LIMB = {"Arm": ("Forearm", "Hand", "Digit"), "Thigh": ("Shin", "Foot", "Toe")}


def pulse(t, at, width):
    return sin(pi * np.clip((t - at) / width, 0, 1))


class Solver:
    def __init__(self, head, parent, names):
        self.head, self.parent, self.names, self.miss = head, parent, names, 0

    def rest(self):
        p = {n: A(0, 0, 0) for n in JOINTS}
        p.update(root=A(0, 0, 0), loll=A(0, 0, 0), tip=A(0, 0, 0))
        for s, m in SIDES:
            p["Lid" + s] = A(0)
            for foot, bend in (("Digit", 1), ("Toe", -1)):
                p.update({foot + s: self.head[foot + s].copy(), foot + "heel" + s: A(0, 0, 0), foot + "turn" + s: A(0, 0, 0),
                          foot + "pole" + s: A((.45 if bend > 0 else .30) * m, bend, 0)})
        return p

    def solve(self, p):
        h, R, P = self.head, {}, {}
        for n in self.names:
            base, s, up = n.split(".")[0], n[-2:], self.parent[n]
            if up is None:
                R[n], P[n] = rot(*p[n]), h[n] + p["root"]
            elif base in LIMB:
                P[n] = P[up] + R[up] @ (h[n] - h[up])
                mid, end, toe = (k + s for k in LIMB[base])
                kind = LIMB[base][2]
                R[end], R[toe] = rot(*p[kind + "heel" + s]), rot(*p[kind + "turn" + s])
                P[end] = p[toe] + R[end] @ (h[end] - h[toe])
                a, b = np.linalg.norm(h[mid] - h[n]), np.linalg.norm(h[end] - h[mid])
                reach = P[end] - P[n]
                full = np.linalg.norm(reach)
                size = np.clip(full, abs(a - b) + .02, (a + b) * .998)
                self.miss = max(self.miss, abs(full - size))
                axis = reach / full
                P[end] = P[n] + axis * size
                P[toe] = P[end] - R[end] @ (h[end] - h[toe])
                pole = p[kind + "pole" + s] - (p[kind + "pole" + s] @ axis) * axis
                pole /= np.linalg.norm(pole)
                along = (a * a - b * b + size * size) / (2 * size)
                P[mid] = P[n] + axis * along + pole * sqrt(max(0, a * a - along * along))
                turned, turn = np.cross(P[mid] - P[n], axis), np.cross(h[mid] - h[n], h[end] - h[n])
                R[n] = frame(P[mid] - P[n], turned) @ frame(h[mid] - h[n], turn).T
                R[mid] = frame(P[end] - P[mid], turned) @ frame(h[end] - h[mid], turn).T
            elif base == "Lid":
                R[n] = R[up]
                P[n] = P[up] + R[up] @ (h[n] - h[up] + A(.142 if s == ".L" else -.142, -.02, .015) * p[n][0])
            elif base == "Tongue":
                R[n] = R[up] @ rot(*p[n])
                P[n] = P[up] + R[up] @ (h[n] - h[up] + p["loll"])
            elif base not in ("Forearm", "Hand", "Digit", "Shin", "Foot", "Toe"):
                P[n], R[n] = P[up] + R[up] @ (h[n] - h[up]), R[up] @ rot(*p[n])
        angle, side, high = p["tip"]
        if angle or high:                       # roll about the middle of the barrel
            T, c = rot(0, 0, angle), A(0, 0, 1.30)
            for n in P:
                P[n], R[n] = c + A(side, 0, high) + T @ (P[n] - c), T @ R[n]
        return R, P


def animate(rig, head, parent, names, scale):
    s = Solver(head, parent, names)
    base = s.rest()
    base["root"] = A(0, 0, -.03)
    bob = lambda t, k=1, o=0.: sin(tau * (t * k + o))
    copy = lambda p: {k: v.copy() for k, v in p.items()}

    def shut(p, k):
        for side, _ in SIDES:
            p["Lid" + side] += k

    def sway(p, t, k, size, lag=.1):
        for i in range(1, 5):
            p[f"Tail{i}"] += A(0, size * bob(t, k, -lag * i), 0)

    def idle(t):
        """Slow breath, a look to each side. The frill makes every glance a big one."""
        p = copy(base)
        b = bob(t, 2)
        p["root"] += A(.014 * bob(t, 1, .2), 0, .008 * b)
        p["Chest"] += A(-.6 * b, 0, .5 * bob(t))
        look = 13 * smooth((t - .10) / .14) - 24 * smooth((t - .42) / .16) + 11 * smooth((t - .80) / .14)
        p["Neck"] += A(1.2 * b + 1, look * .45, 0)
        p["Skull"] += A(1.5 * bob(t, 2, -.1) + 3 * pulse(t, .60, .18), look * .55, -.22 * look)
        p["Jaw"] += A(1.5 + 2.5 * abs(bob(t, 4)) * pulse(t, .22, .22), 0, 0)
        sway(p, t, 2, 4)
        shut(p, max(pulse(t, .12, .04), pulse(t, .47, .04), pulse(t, .84, .04)))
        return p

    def gait(name):
        frames, stride, duty = GAITS[name]
        sweep = stride * duty / 2
        start = {"Toe.L": 0, "Digit.L": .24, "Toe.R": .5, "Digit.R": .74}
        lift = .13
        def pose(t):
            p = copy(base)
            p["root"] += A(.040 * bob(t, 1, -.06), 0, -.030 + .014 * bob(t, 2, .02))
            p["Pelvis"] += A(.8 * bob(t, 2, .1), 3.0 * bob(t, 1, .25), 3.0 * bob(t, 1, -.08))
            p["Spine"] += A(0, -2.5 * bob(t, 1, .22), -2.0 * bob(t, 1, -.08))
            p["Chest"] += A(-.8 * bob(t, 2, .15), -2.5 * bob(t, 1, .1), -3.2 * bob(t, 1, .14))
            p["Neck"] += A(2.6 * bob(t, 2, .02) + 3, 2.0 * bob(t, 1, .10), 0)
            p["Skull"] += A(1.6 * bob(t, 2, -.12) - 2, 1.6 * bob(t, 1, .02), 2.4 * bob(t, 1, .16))     # a heavy head nods late
            p["Jaw"] += A(1.2, 0, 0)
            for i in range(1, 5):
                p[f"Tail{i}"] += A(1.4 * bob(t, 2, .2 - .09 * i), 5 * bob(t, 1, .1 - .1 * i), 0)
            for limb, at in start.items():
                u = (t - at) % 1
                q, foot, side = p[limb], limb[:-2], limb[-2:]
                m = 1 if side == ".L" else -1
                q[0] -= m * .05
                if u < duty:
                    k = u / duty
                    off = float(smooth((k - .74) / .26))
                    q[1] += -sweep + 2 * sweep * k
                    p[foot + "heel" + side] += A(30 * off - 5 * (1 - smooth(k / .2)), 0, 0)
                else:
                    k = (u - duty) / (1 - duty)
                    e = float(smooth(k))
                    q[1] += sweep - 2 * sweep * (.3 * k + .7 * e)
                    q[2] += lift * sin(pi * k ** .85)
                    p[foot + "heel" + side] += A(30 * (1 - smooth(k * 1.2)) + 20 * sin(pi * k ** .8) - 5 * smooth((k - .6) / .4), 0, 0)
                    p[foot + "turn" + side] += A(34 * sin(pi * k) * (1 - .5 * k), 0, 0)
            return p
        return pose

    # ------------------------------------------------ between you and the herd
    wall = copy(base)
    wall["root"] = A(0, .05, -.07)
    wall["Pelvis"], wall["Spine"], wall["Chest"] = A(4, 0, 0), A(3, 0, 0), A(4, 0, 0)
    wall["Neck"], wall["Skull"] = A(3, 0, 0), A(17, 0, 0)
    for i, v in enumerate((4, 5, 5, 4), 1):
        wall[f"Tail{i}"] = A(v, 0, 0)
    for side, m in SIDES:
        wall["Digit" + side] += A(.09 * m, -.10 if m > 0 else .10, 0)
        wall["Toe" + side] += A(.05 * m, .06, 0)

    def guard(t):
        """Head low so the frill stands up and stares. It hooks, then rakes the ground."""
        p = copy(wall)
        b = bob(t, 3)
        p["root"] += A(.025 * bob(t), -.01 * b, .010 * b)
        p["Chest"] += A(-.8 * b, 0, 1.5 * bob(t))
        hook = pulse(t, .06, .30)
        p["Neck"] += A(1.0 * b, 9 * bob(t, 1, .04), 0)
        p["Skull"] += A(-9 * hook + 1.2 * b, 6 * bob(t, 1, -.02), 7 * bob(t, 1, -.06))
        p["Jaw"] += A(3 + 5 * hook, 0, 0)
        rake = np.clip((t - .48) / .40, 0, 1) * 2       # two pulls with the right forefoot
        if 0 < rake < 2:
            k = rake % 1
            q = p["Digit.R"]
            back = .16 if rake > 1 else 0
            if k < .45:
                e = float(smooth(k / .45))
                q += A(0, back - (.18 + back) * e, .15 * sin(pi * k / .45))
                p["Digitheel.R"] += A(26 * sin(pi * k / .45), 0, 0)
                p["Digitturn.R"] += A(12 * sin(pi * k / .45), 0, 0)
            else:
                q += A(0, -.18 + (.34 if rake < 1 else .18) * float(smooth((k - .45) / .55)), 0)
            p["root"] += A(.02 * pulse(t, .46, .44), 0, 0)
        sway(p, t, 3, 7)
        shut(p, .22 + .78 * pulse(t, .42, .03))
        return p

    # ------------------------------------------------ belly up
    # The chin tucks to the chest, so the frill stands on its rim as a headrest
    # and the horns point at the sky.
    flat = copy(base)
    flat["tip"] = A(-150, 0, -.60)
    flat["Pelvis"], flat["Spine"], flat["Chest"] = A(-3, 0, 0), A(5, 0, 0), A(14, 0, 0)
    flat["Neck"], flat["Skull"], flat["Jaw"] = A(49, 0, 6), A(5, 0, 16), A(13, 0, 0)
    flat["loll"], flat["Tongue"] = A(-.13, -.16, .03), A(-8, -46, 0)
    for i, v in enumerate((29, 13, 5, 0), 1):
        flat[f"Tail{i}"] = A(v, 0, 0)
    for side, m in SIDES:
        flat["Digit" + side], flat["Digitheel" + side], flat["Digitturn" + side] = A(.50 * m, -1.02, .42), A(-62, 0, 0), A(-30, 0, 0)
        flat["Digitpole" + side] = A(1.0 * m, .5, -.2)
        flat["Toe" + side], flat["Toeheel" + side], flat["Toeturn" + side] = A(.86 * m, .16, .52), A(-38, 0, 0), A(-14, 0, 0)
        flat["Toepole" + side] = A(.9 * m, -.8, -.1)

    def belly(t):
        """Paws up and waiting. The tail beats the ground."""
        p = copy(flat)
        b = bob(t, 2)
        p["tip"] += A(3 * bob(t), 0, 0)
        p["Spine"] += A(1.0 * b, 0, 0)
        p["Neck"] += A(1.2 * b, 4 * bob(t, 1, .1), 0)
        p["Skull"] += A(0, 5 * bob(t, 1, .05), 0)
        p["Jaw"] += A(3 * bob(t, 4), 0, 0)
        for side, m in SIDES:
            p["Digit" + side] += A(0, .03 * bob(t, 2, .25 * m), .04 * bob(t, 2, .25 * m))
            p["Digitheel" + side] += A(9 * bob(t, 2, .25 * m + .1), 0, 0)
            p["Toe" + side] += A(0, 0, .03 * bob(t, 2, .1 - .25 * m))
        sway(p, t, 6, 9)
        shut(p, float(smooth((t - .45) / .03) * (1 - smooth((t - .80) / .03))))     # content, then a hopeful look
        return p

    bones = rig.data.bones
    B = {n: np.array(bones[n].matrix_local) for n in names}
    local = {n: np.linalg.inv(B[parent[n]]) @ B[n] if parent[n] else B[n] for n in names}
    from mathutils import Matrix
    rig.animation_data_create()
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"

    def bake(name, frames, pose, loop=True):
        s.miss = 0
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        rig.animation_data.action = action
        rows, last = {n: [] for n in names}, {}
        for f in range(frames + 1):
            R, P = s.solve(pose((f % frames) / frames if loop else f / frames))
            M = {}
            for n in names:
                M[n] = np.eye(4)
                M[n][:3, :3], M[n][:3, 3] = R[n] @ B[n][:3, :3], P[n] * scale
            for n in names:
                k = np.linalg.inv(local[n]) @ (np.linalg.inv(M[parent[n]]) @ M[n] if parent[n] else M[n])
                loc, q, _ = Matrix(k).decompose()
                if n in last and last[n].dot(q) < 0:
                    q.negate()
                last[n] = q
                rows[n].append((*loc, *q))
        for n in names:
            data = np.array(rows[n])
            for path, first, size in (("location", 0, 3), ("rotation_quaternion", 3, 4)):
                # Lids and tongue are always keyed, or one action leaks into the next.
                if path == "location" and np.abs(data[:, :3]).max() < 1e-5 and n[:3] not in ("Pel", "Lid", "Ton"):
                    continue
                for i in range(size):
                    curve = action.fcurves.new(f'pose.bones["{n}"].{path}', index=i, action_group=n)
                    curve.keyframe_points.add(frames + 1)
                    curve.keyframe_points.foreach_set("co", np.stack([np.arange(frames + 1), data[:, first + i]], 1).ravel())
                    for k in curve.keyframe_points:
                        k.interpolation = "LINEAR"
                    curve.update()
        print(f"clip {name:7} {frames:4} frames   overreach {s.miss * 1000 * scale:5.1f} mm")

    bake("Idle", 300, idle)
    for g, (frames, stride, _) in GAITS.items():
        bake(g, frames, gait(g))
        print(f"     {g} covers {stride * scale:.3f} m, {stride * scale * 60 / frames:.2f} m/s")
    bake("Guard", 300, guard)
    bake("Belly", 240, belly)
    rig.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.scene.frame_start, bpy.context.scene.frame_end = 0, 300
    bpy.context.scene.frame_set(0)
