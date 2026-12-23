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

# Frames, travel per cycle and the share of it each foot spends on the ground.
# Then lift, bob, and the moment each foot lands.
FEET = ("Toe.L", "Digit.L", "Toe.R", "Digit.R")
GAITS = {"Walk": (96, 1.56, .68, .13, .014, (0, .24, .5, .74)),
         "Trot": (44, 1.98, .54, .17, .022, (0, .54, .5, .04)),
         "Charge": (34, 2.96, .34, .22, .050, (0, .42, .11, .53)),
         "Push": (108, 1.26, .74, .12, .010, (0, .24, .5, .74))}
SIDES = ((".L", 1), (".R", -1))
JOINTS = ("Pelvis", "Spine", "Chest", "Neck", "Skull", "Jaw", "Tongue", "Tail1", "Tail2", "Tail3", "Tail4")
LIMB = {"Arm": ("Forearm", "Hand", "Digit"), "Thigh": ("Shin", "Foot", "Toe")}


def pulse(t, at, width):
    return sin(pi * np.clip((t - at) / width, 0, 1))


def body():
    """Trunk and limb vertices of the finished mesh, with their weights."""
    mesh = bpy.data.objects["Folio"]
    v = np.array([p.co[:] for p in mesh.data.vertices])
    names = [g.name for g in mesh.vertex_groups]
    w = np.zeros((len(v), len(names)))
    for i, p in enumerate(mesh.data.vertices):
        for g in p.groups:
            w[i, g.group] = g.weight
    core = [n in ("Pelvis", "Spine", "Chest", "Tail1", "Tail2") for n in names]
    limb = [n[:-2] in ("Arm", "Forearm", "Hand", "Digit", "Thigh", "Shin", "Foot", "Toe") for n in names]
    return [(v[k], w[k], names) for k in (w[:, part].sum(1) > share for part, share in ((core, .4), (limb, .6)))]


def lowest(s, p, v, w, names):
    R, P = s.solve(p)
    return sum(w[:, i] * ((v / s.scale - s.head[n]) @ R[n][2] + P[n][2]) for i, n in enumerate(names)).min()


def track(keys):
    """Pass smoothly through (time, pose) keys without overshooting any of them."""
    x = A(*[k for k, _ in keys])
    def slopes(y):
        d = np.diff(y, axis=0) / np.diff(x)[:, None]
        m = np.zeros_like(y)
        same = d[:-1] * d[1:] > 0
        m[1:-1][same] = (2 * d[:-1] * d[1:] / np.where(same, d[:-1] + d[1:], 1))[same]
        return m
    Y = {n: np.stack([p[n] for _, p in keys]) for n in keys[0][1]}
    M = {n: slopes(y) for n, y in Y.items()}
    def at(t):
        i = int(np.clip(np.searchsorted(x, t, "right") - 1, 0, len(x) - 2))
        w = x[i + 1] - x[i]
        u = float(np.clip((t - x[i]) / w, 0, 1))
        a, b = u * u * (3 - 2 * u), u * (1 - u)
        return {n: y[i] * (1 - a) + y[i + 1] * a + w * b * ((1 - u) * M[n][i] - u * M[n][i + 1]) for n, y in Y.items()}
    return at


class Solver:
    def __init__(self, head, parent, names, scale):
        self.head, self.parent, self.names, self.scale, self.miss = head, parent, names, scale, 0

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
    s = Solver(head, parent, names, scale)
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
        frames, stride, duty, lift, hop, land = GAITS[name]
        sweep, start = stride * duty / 2, dict(zip(FEET, land))
        fast, run, push = name in ("Trot", "Charge"), name == "Charge", name == "Push"
        def pose(t):
            p = copy(base)
            sideways = {"Walk": 1, "Trot": .35, "Charge": .15, "Push": 1.1}[name]
            p["root"] += A(.040 * sideways * bob(t, 1, -.06), 0, -.030 - .02 * fast)
            p["Pelvis"] += A(0, 3.0 * sideways * bob(t, 1, .25), 3.0 * sideways * bob(t, 1, -.08))
            p["Spine"] += A(0, -2.5 * sideways * bob(t, 1, .22), -2.0 * sideways * bob(t, 1, -.08))
            p["Chest"] += A(0, -2.5 * sideways * bob(t, 1, .1), -3.2 * sideways * bob(t, 1, .14))
            p["Jaw"] += A(1.2, 0, 0)
            if run:                         # the back rocks over its shoulders like a rhino's
                p["root"] += A(0, 0, hop * bob(t, 1, .02))
                p["Pelvis"] += A(4.5 * bob(t, 1, .36), 0, 0)
                p["Spine"] += A(-2.5 * bob(t, 1, .30), 0, 0)
                p["Chest"] += A(-1.5 * bob(t, 1, .26) + 2, 0, 0)
                p["Neck"] += A(5 - 2.5 * bob(t, 1, .26), 0, 0)
                p["Skull"] += A(11 - 2.0 * bob(t, 1, .16), 0, 0)
                p["Jaw"] += A(5 + 2 * bob(t, 1), 0, 0)
                shut(p, .20)
            else:
                p["root"] += A(0, 0, hop * bob(t, 2, .02 if not fast else -.10))
                p["Pelvis"] += A(.8 * bob(t, 2, .1), 0, 0)
                p["Chest"] += A(-.8 * bob(t, 2, .15), 0, 0)
                nod = .75 if fast else 1    # a heavy head nods late
                p["Neck"] += A(2.6 * nod * bob(t, 2, .02) + 3, 2.0 * sideways * bob(t, 1, .10), 0)
                p["Skull"] += A(1.6 * nod * bob(t, 2, -.12) - 2, 1.6 * sideways * bob(t, 1, .02), 2.4 * sideways * bob(t, 1, .16))
            if push:                        # brow down, sweeping the frill from side to side
                p["root"] += A(0, -.05 - .035 * bob(t, 2, .1), -.05)
                p["Pelvis"] += A(3, 0, 0)
                p["Chest"] += A(4, 0, 0)
                p["Neck"] += A(5, 9 * bob(t, 1, .02), 0)
                p["Skull"] += A(13 - 5 * bob(t, 2, .10), 7 * bob(t, 1, -.05), -9 * bob(t, 1, -.08))
                shut(p, .45)
            for i in range(1, 5):
                p[f"Tail{i}"] += A((3 if run else 0) + (2.6 if fast else 1.4) * bob(t, 1 if run else 2, .2 - .09 * i), (2 if run else 5) * bob(t, 1, .1 - .1 * i), 0)
            for limb, at in start.items():
                u = (t - at) % 1
                q, foot, side = p[limb], limb[:-2], limb[-2:]
                m = 1 if side == ".L" else -1
                q[0] -= m * (.09 if fast else .02 if push else .05)
                off = 40 if fast else 30
                if u < duty:
                    k = u / duty
                    q[1] += -sweep + 2 * sweep * k
                    p[foot + "heel" + side] += A(off * float(smooth((k - .74) / .26)) - 5 * (1 - smooth(k / .2)), 0, 0)
                else:
                    k = (u - duty) / (1 - duty)
                    e = float(smooth(k))
                    q[1] += sweep - 2 * sweep * (.3 * k + .7 * e)
                    q[2] += lift * sin(pi * k ** .85)
                    p[foot + "heel" + side] += A(off * (1 - smooth(k * 1.2)) + (34 if fast else 20) * sin(pi * k ** .8) - 5 * smooth((k - .6) / .4), 0, 0)
                    p[foot + "turn" + side] += A((44 if fast else 34) * sin(pi * k) * (1 - .5 * k), 0, 0)
            return p
        return pose

    def graze(t):
        """Three bites with the beak, then a chew with the head half up."""
        p = copy(base)
        up = float(smooth((t - .60) / .10) * (1 - smooth((t - .90) / .10)))
        bite = sum(pulse(t, a, .13) for a in (.06, .24, .42))
        tug = sum(pulse(t, a + .10, .06) for a in (.06, .24, .42))
        chew = float(smooth((t - .66) / .04) * (1 - smooth((t - .88) / .04)))
        down = 1 - up
        p["root"] += A(.02 * bob(t), -.05 * down, -.07 * down)
        p["Pelvis"] += A(5 * down, 0, 0)
        p["Chest"] += A(5 * down - .6 * bob(t, 2), 0, 0)
        p["Neck"] += A(10 * down + 3 + 2 * bite, 8 * bob(t, 1, .1), 0)
        p["Skull"] += A(8 * down - 2 * bite - 5 * tug, 6 * bob(t, 1, .1), 5 * tug - 4 * up)
        p["Jaw"] += A(9 * bite * (1 - tug) + chew * (3 + 3 * bob(t, 14)), 0, 0)
        sway(p, t, 2, 6)
        shut(p, max(.35 * down, pulse(t, .72, .04)))
        return p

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

    def vary(p, **controls):
        """Copy a pose with some controls replaced. `Digit=` sets both sides, mirrored."""
        q = copy(p)
        for n, v in controls.items():
            if n in q:
                q[n] = A(*v) if np.ndim(v) else A(v, 0, 0)
            else:
                for side, m in SIDES:
                    q[n + side] = A(v[0] * m, *v[1:]) if np.ndim(v) else A(v) if n == "Lid" else A(v, 0, 0)
        return q

    # Tuck, drive off the hind legs, throw the horns up, settle.
    thrust = track([(0, base), (.26, vary(wall, root=(0, .17, -.12), Neck=4, Skull=13, Jaw=2, Lid=.5)),
                    (.36, vary(wall, root=(0, .15, -.13), Neck=4, Skull=14, Jaw=2, Lid=.5)),
                    (.50, vary(wall, root=(0, -.26, -.03), Pelvis=-3, Chest=-4, Neck=-7, Skull=-7, Jaw=13, Lid=.3)),
                    (.60, vary(wall, root=(0, -.24, -.03), Pelvis=-3, Chest=-4, Neck=-7, Skull=-8, Jaw=11, Lid=.2)), (1, base)])

    def shake(t):
        """Wrings itself out from the nose to the tail."""
        p = copy(base)
        for n, lag, size in (("Skull", 0, 15), ("Neck", .02, 8), ("Chest", .10, 4.5), ("Spine", .15, 3), ("Tail1", .24, 0), ("Tail2", .28, 0), ("Tail3", .32, 0), ("Tail4", .36, 0)):
            k = np.clip((t - .14 - lag) / .50, 0, 1)
            wave = sin(tau * 5 * k) * sin(pi * k) ** .8
            p[n] += A(0, 10 * wave, 0) if n[0] == "T" else A(0, size * .35 * wave, size * wave)
        dip = pulse(t, .02, .76)
        p["root"] += A(0, 0, -.05 * dip)
        p["Neck"] += A(5 * dip, 0, 0)
        p["Jaw"] += A(6 * dip, 0, 0)
        shut(p, float(smooth((t - .06) / .06) * (1 - smooth((t - .66) / .08))))
        return p

    # ------------------------------------------------ belly up
    # The chin tucks to the chest, so the frill stands on its rim as a headrest
    # and the horns point at the sky.
    flat = copy(base)
    flat["tip"] = A(-150, 0, 0)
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

    trunk, limbs = body()
    def rest_on(p, sink):
        """Lower or raise a pose until the trunk lies this deep in the grass, or on its legs."""
        p["tip"][2] = 0
        p["tip"][2] = max(-sink - lowest(s, p, *trunk), -.09 - lowest(s, p, *limbs))
        return p

    # Lying like a dog on its elbows. The root drops until the brisket touches.
    prone = vary(base, Pelvis=2, Spine=1, Chest=-3, Neck=-3, Skull=-3, Digit=(.70, -1.36, .11), Digitheel=-40, Digitpole=(.9, .6, .8),
                 Toe=(.84, .20, .11), Toeheel=-34, Toepole=(1, -.7, .9), Tail1=6, Tail2=9, Tail3=9, Tail4=6)
    prone["root"][2] = -.04 - lowest(s, vary(prone, root=(0, 0, 0)), *trunk)
    bow = vary(base, root=(0, .06, -.26), Pelvis=13, Spine=3, Chest=0, Neck=-13, Skull=-11, Jaw=6, Tail1=-6, Tail2=-6, Tail3=-5,
               Digit=(.62, -1.16, .09), Digitheel=-16)
    # On its flank. The upper legs hang, the head trails so the frill clears the ground.
    flank = vary(mix(prone, flat, .5), tip=(-78, 0, 0), Pelvis=(0, 0, -4), Spine=(3, 4, 0), Chest=(5, 8, 7), Neck=(12, 14, 11), Skull=(2, 9, 21), Jaw=6,
                 Digit=(.52, -1.22, .52), Digitheel=-42, Digitpole=(.9, .6, 0), Toe=(.70, .20, .42), Toeheel=-30, Toepole=(.9, -.8, 0), Lid=.6)
    flank.update({"Digit.R": A(-.12, -1.20, .60), "Digitpole.R": A(.1, 1, .1), "Toe.R": A(-.18, .14, .46), "Toepole.R": A(.1, -1, .1)})

    # The legs it is about to lie on fold away first.
    lean = vary(prone, tip=(6, 0, 0), Neck=(-6, 0, -4), Skull=(-4, 0, -9))
    lean.update({"Digit.R": A(-.38, -1.30, .16), "Digitpole.R": A(-.3, 1, .6), "Toe.R": A(-.45, .16, .16), "Toepole.R": A(-.4, -1, .6)})
    tilt = vary(mix(lean, flank, .4), tip=(-28, 0, 0))
    tilt.update({"Digit.R": A(-.22, -1.24, .34), "Digitpole.R": A(0, 1, .3), "Toe.R": A(-.28, .15, .32), "Toepole.R": A(0, -1, .3)})

    def roll(keys, sinks, frames):
        """Bake the contact with the ground. The trunk rolls on its own outline, so
        height and sideways travel come from the mesh. Returns a pose function."""
        at = track(keys)
        rows = [at(i / frames) for i in range(frames + 1)]
        xs, depth = A(*[k for k, _ in sinks]), A(*[k for _, k in sinks])
        side = 0
        for i, p in enumerate(rows):
            angle = p["tip"][0]
            if abs(angle) > 1e-6 or p["root"][2] < prone["root"][2] + 1e-6:
                rest_on(p, float(np.interp(i / frames, xs, depth)))
            if i:
                side += np.radians(angle - rows[i - 1]["tip"][0]) * (1.30 + p["tip"][2]) * .8
            p["tip"][1] = side
        return rows

    over = lambda angle, **k: vary(flat, tip=(angle, 0, 0), **k)
    flop = roll([(0, base), (.07, vary(base, root=(0, .04, .0), Neck=-6, Skull=-5, Jaw=5)), (.20, bow), (.27, bow),
                 (.37, prone), (.42, prone), (.485, lean), (.55, tilt),
                 (.61, flank), (.735, over(-163, Digit=(.44, -.92, .30), Toe=(.74, .02, .44), Tail1=34)),
                 (.84, over(-144, Digit=(.52, -1.06, .48), Toe=(.90, .22, .58), Neck=(47, 0, 3))), (.92, over(-152)), (1, flat)],
                [(0, .04), (.37, .04), (.385, .08), (.44, .05), (.60, .05), (.64, .10), (.70, .08), (1, .09)], 330)
    REACH = flop[-1]["tip"][1]
    flat = flop[-1]
    # Rocks away once for a run at it, then lets the weight carry it over.
    rise = roll([(0, dict(copy(flat), tip=A(-150, 0, 0))), (.12, over(-165, Digit=(.46, -.94, .32), Toe=(.76, .04, .46), Lid=.4)), (.34, vary(flank, Lid=.3)),
                 (.405, tilt), (.47, vary(lean, Lid=.7)), (.53, prone), (.58, prone),
                 (.72, vary(base, root=(0, .10, -.52), Pelvis=-11, Spine=-3, Chest=-2, Neck=4, Skull=8, Toe=(.62, .36, .09), Toeheel=-8, Toepole=(.6, -1, .1), Tail1=12, Tail2=9)),
                 (.88, vary(base, root=(0, 0, .015), Neck=3, Skull=5)), (1, base)],
                [(0, .09), (.40, .05), (.46, .05), (.48, .08), (.54, .04), (1, .04)], 300)
    gone = rise[-1]["tip"][1]               # both rolls cover the same ground
    for p in rise:
        p["tip"][1] = (p["tip"][1] - gone) * (REACH / -gone)
    baked = lambda rows: lambda t: copy(rows[int(round(t * (len(rows) - 1)))])

    def rock(p, angle):
        """Rock on its back without sliding."""
        p["tip"] += A(angle, np.radians(angle) * (1.30 + flat["tip"][2]), 0)
        return rest_on(p, .09)

    def belly(t):
        """Paws up and waiting. The tail beats the ground."""
        p = copy(flat)
        b = bob(t, 2)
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
        return rock(p, 3 * bob(t))

    def scratch(t):
        """Found the spot. One hind leg runs on its own."""
        p = copy(flat)
        b, k = bob(t, 2), bob(t, 7)
        p["Neck"] += A(3 * b - 2, 5 * bob(t, 1, .1), 0)
        p["Skull"] += A(2 * b, 7 * bob(t, 1, .05), 5 * b)
        p["Jaw"] += A(9 + 2 * k, 0, 0)
        p["loll"] += A(0, -.03, 0)
        for side, m in SIDES:
            p["Digit" + side] += A(0, .02 * bob(t, 2, .25 * m), .05 + .03 * bob(t, 2, .25 * m))
            p["Digitheel" + side] += A(-8 + 7 * bob(t, 2, .25 * m + .1), 0, 0)
        p["Toe.L"] += A(0, .02 - .21 * k, .06 + .16 * bob(t, 7, .22))
        p["Toeheel.L"] += A(22 * bob(t, 7, .15), 0, 0)
        p["Toeturn.L"] += A(-14 * bob(t, 7, .05), 0, 0)
        sway(p, t, 5, 11)
        shut(p, 1)
        return rock(p, 2.5 * b + .5 * k)

    actions = [("Idle", 300, idle, True), *((g, v[0], gait(g), True) for g, v in GAITS.items()), ("Graze", 420, graze, True),
               ("Guard", 300, guard, True), ("Thrust", 84, thrust, False), ("Shake", 110, shake, False),
               ("Flop", 330, baked(flop), False), ("Belly", 240, belly, True), ("Scratch", 120, scratch, True), ("Rise", 300, baked(rise), False)]
    if rig is None:                         # for checks that want the poses alone
        return actions, s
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

    for action in actions:
        bake(*action)
        if action[0] in GAITS:
            frames, stride = GAITS[action[0]][:2]
            print(f"     {action[0]} covers {stride * scale:.3f} m, {stride * scale * 60 / frames:.2f} m/s")
    print(f"     The roll carries it {REACH * scale:.2f} m sideways")
    rig.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.scene.frame_start, bpy.context.scene.frame_end = 0, 300
    bpy.context.scene.frame_set(0)
