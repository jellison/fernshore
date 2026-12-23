"""Bake the Quillcrest actions. Imported by MakeQuillcrest.py.

A pose is a dictionary of controls. Joints take degrees (pitch, yaw, roll)
about the rest axes. Positive pitch lowers the head and raises the tail and
the quills. `Toe` is the ball of the foot in rest space, `heel` lifts the
ankle around it and `Lid` runs from open 0 to shut 1. `tip` then rolls the
finished pose over the ground. Distances are before SCALE.
"""
from math import sin, cos, pi, tau, sqrt
import bpy
import numpy as np
from MosscrestMotion import A, rot, frame, smooth, mix

GAITS = {"Walk": (44, .84, .62), "Run": (20, 2.50, .30)}
SIDES = ((".L", 1), (".R", -1))
JOINTS = ("Pelvis", "Chest", "Neck", "Skull", "Jaw", "Tail1", "Tail2", "Tail3", "Tail4", "Quill1", "Quill2", "Quill3")


def steps(t, keys, quick=.035):
    """Hold a value, then snap to the next, the way a bird looks about."""
    out = keys[0][1]
    for at, value in keys[1:]:
        out = out + (value - out) * smooth((t - at) / quick)
    return out


def pulse(t, at, width):
    return sin(pi * np.clip((t - at) / width, 0, 1))


class Solver:
    def __init__(self, head, parent, names):
        self.head, self.parent, self.names, self.miss = head, parent, names, 0

    def rest(self):
        p = {n: A(0, 0, 0) for n in JOINTS}
        p.update(root=A(0, 0, 0), tip=A(0, 0, 0, 0))
        for s, m in SIDES:
            p.update({"Arm" + s: A(0, 0, 0), "Forearm" + s: A(0, 0, 0), "Hand" + s: A(0, 0, 0), "Lid" + s: A(0),
                      "Toe" + s: self.head["Toe" + s].copy(), "heel" + s: A(0, 0, 0), "toes" + s: A(0, 0, 0), "knee" + s: A(.25 * m, -1, 0)})
        return p

    def solve(self, p):
        h, R, P = self.head, {}, {}
        for n in self.names:
            base, s, up = n.split(".")[0], n[-2:], self.parent[n]
            if up is None:
                R[n], P[n] = rot(*p[n]), h[n] + p["root"]
            elif base == "Thigh":
                P[n] = P[up] + R[up] @ (h[n] - h[up])
                mid, end, toe = "Shin" + s, "Foot" + s, "Toe" + s
                R[end], R[toe], P[toe] = rot(*p["heel" + s]), rot(*p["toes" + s]), p[toe]
                P[end] = P[toe] + R[end] @ (h[end] - h[toe])
                a, b = np.linalg.norm(h[mid] - h[n]), np.linalg.norm(h[end] - h[mid])
                reach = P[end] - P[n]
                full = np.linalg.norm(reach)
                size = np.clip(full, abs(a - b) + .02, (a + b) * .998)
                self.miss = max(self.miss, abs(full - size))
                axis = reach / full
                pole = p["knee" + s] - (p["knee" + s] @ axis) * axis
                pole /= np.linalg.norm(pole)
                along = (a * a - b * b + size * size) / (2 * size)
                P[mid] = P[n] + axis * along + pole * sqrt(max(0, a * a - along * along))
                turned, turn = np.cross(P[mid] - P[n], axis), np.cross(h[mid] - h[n], h[end] - h[n])
                R[n] = frame(P[mid] - P[n], turned) @ frame(h[mid] - h[n], turn).T
                R[mid] = frame(P[end] - P[mid], turned) @ frame(h[end] - h[mid], turn).T
            elif base == "Lid":
                R[n] = R[up]
                out = A(.135 if s == ".L" else -.135, -.02, .02)
                P[n] = P[up] + R[up] @ (h[n] - h[up] + out * p[n][0])
            elif base not in ("Shin", "Foot", "Toe"):
                P[n], R[n] = P[up] + R[up] @ (h[n] - h[up]), R[up] @ rot(*p[n])
        angle, side, high, along = p["tip"]
        if angle or high:                       # keel over about a line beside the feet
            T, c = rot(0, 0, angle), A(side, 0, 0)
            for n in P:
                P[n], R[n] = c + A(0, along, high) + T @ (P[n] - c), T @ R[n]
        return R, P


def animate(rig, head, parent, names, scale):
    s = Solver(head, parent, names)
    base = s.rest()
    base["root"] = A(0, 0, -.02)
    for i, v in enumerate((3, 3, 4), 1):
        base[f"Quill{i}"] = A(-v, 0, 0)
    bob = lambda t, k=1, o=0.: sin(tau * (t * k + o))
    copy = lambda p: {k: v.copy() for k, v in p.items()}

    def fan(p, lift, shake=0., t=0.):
        """Raise or flatten the quills. The front ones swing furthest, so the fan opens."""
        for i in range(1, 4):
            p[f"Quill{i}"] += A(lift * (1.5 - .35 * i) + 5 * shake * bob(t, 1, .2 * i), 0, 9 * shake * bob(t, 1, .23 * i))

    def shut(p, k):
        for side, _ in SIDES:
            p["Lid" + side] += k

    def wag(p, t, k, size, lag=.1):
        for i in range(1, 5):
            p[f"Tail{i}"] += A(0, size * bob(t, k, -lag * i), 0)

    def idle(t):
        p = copy(base)
        b = bob(t, 2)
        p["root"] += A(.012 * bob(t), 0, .008 * b)
        p["Chest"] += A(-1.0 * b, 0, 0)
        look = steps(t, [(0, 0), (.16, 26), (.36, 26), (.44, -30), (.70, -8), (.90, 0)])
        tilt = steps(t, [(0, 0), (.18, -4), (.48, 22), (.68, 0)])
        nod = steps(t, [(0, 0), (.30, -7), (.44, 0), (.76, 8), (.92, 0)])
        p["Neck"] += A(1.5 * b + nod * .4, look * .35, 0)
        p["Skull"] += A(nod, look * .75, tilt)
        for side, m in SIDES:
            p["Arm" + side] += A(4 * bob(t, 2, .1), 0, 0)
            p["Hand" + side] += A(12 * pulse(t, .55, .06) + 12 * pulse(t, .62, .06), 0, 0)
        wag(p, t, 1, 5)
        fan(p, 3 * bob(t) + 14 * pulse(t, .42, .16), .5 * pulse(t, .44, .12), t * 14)
        shut(p, max(pulse(t, .155, .035), pulse(t, .43, .035), pulse(t, .80, .035), pulse(t, .85, .035)))
        return p

    def gait(name):
        frames, stride, duty = GAITS[name]
        sweep, run = stride * duty / 2, name == "Run"
        def pose(t):
            p = copy(base)
            if run:
                p["root"] += A(0, 0, -.055 + .075 * bob(t, 2, .42))
                p["Pelvis"] += A(9 + 2.5 * bob(t, 2, .2), 5 * bob(t, 1, .25), 4 * bob(t, 1, .02))
                p["Chest"] += A(-6 - 2 * bob(t, 2, .1), -5 * bob(t, 1, .25), -3 * bob(t))
                p["Neck"] += A(15 + 4 * bob(t, 2, .05), 0, 0)
                p["Skull"] += A(-20 - 4 * bob(t, 2, 0), 0, 4 * bob(t))
                p["Jaw"] += A(15 + 6 * bob(t, 2, .3), 0, 0)
                for side, m in SIDES:           # tiny arms, no help at all
                    p["Arm" + side] += A(-52 + 34 * bob(t, 2, .25 * m), 0, 34 * m)
                    p["Forearm" + side] += A(-28 + 22 * bob(t, 2, .1), 0, 0)
                    p["Hand" + side] += A(-14 * bob(t, 2, .3), 0, 0)
                for i in range(1, 5):
                    p[f"Tail{i}"] += A(3 + 3 * bob(t, 2, .1 - .08 * i), 7 * bob(t, 1, .2 - .1 * i), 0)
                fan(p, -20, .25, t * 2)
            else:
                p["root"] += A(.045 * bob(t, 1, .06), 0, -.012 + .020 * bob(t, 2, .40))
                p["Pelvis"] += A(1.5 * bob(t, 2, .1), 5 * bob(t, 1, .25), 6 * bob(t, 1, .06))
                p["Chest"] += A(-1.5 * bob(t, 2, .1), -5 * bob(t, 1, .25), -5 * bob(t, 1, .06))
                thrust = 2 * ((t * 2 + .1) % 1)                        # the head waits, then catches up
                k = 1 - thrust / 1.36 if thrust < 1.36 else float(smooth((thrust - 1.36) / .64))
                p["Neck"] += A(26 * k - 12, 0, 0)
                p["Skull"] += A(-24 * k + 11, 0, 0)
                for side, m in SIDES:
                    p["Arm" + side] += A(10 * bob(t, 1, .25 * m), 0, 0)
                wag(p, t, 1, 7)
                fan(p, 3 * bob(t, 2), .12, t * 2)
            for side, m in SIDES:
                u = (t - (0 if m > 0 else .5)) % 1
                q = p["Toe" + side]
                q[0] -= m * (.09 if run else .05)
                if u < duty:
                    k = u / duty
                    off = float(smooth((k - .62) / .38))
                    q[1] += -sweep + 2 * sweep * k
                    p["heel" + side] += A(34 * off - 14 * (1 - smooth(k / .3)), 0, 0)
                else:
                    k = (u - duty) / (1 - duty)
                    e = float(smooth(k))
                    q[1] += sweep - 2 * sweep * (.25 * k + .75 * e)
                    q[2] += (.34 if run else .15) * sin(pi * k ** .8)
                    p["heel" + side] += A(34 * (1 - smooth(k * 1.3)) + (40 if run else 26) * sin(pi * k ** .8) - 14 * smooth((k - .6) / .4), 0, 0)
                    p["toes" + side] += A((56 if run else 34) * sin(pi * k) * (1 - .4 * k), 0, 0)
            return p
        return pose

    def peck(t):
        """Three quick jabs, a suspicious pause, one more."""
        p = copy(base)
        down = float(smooth((t - .02) / .10) * (1 - smooth((t - .50) / .05)) + smooth((t - .68) / .07) * (1 - smooth((t - .92) / .07)))
        jab = sum(pulse(t, a, .055) for a in (.15, .23, .31, .41, .78, .86))
        p["root"] += A(0, .06 * down, -.03 * down)
        p["Pelvis"] += A(17 * down, 0, 0)
        p["Chest"] += A(13 * down + 3 * jab * down, 0, 0)
        p["Neck"] += A(20 * down + 7 * jab * down, 0, 0)
        p["Skull"] += A(-4 * down + 7 * jab * down, steps(t, [(0, 0), (.56, 34), (.62, -30), (.67, 0)], .02), 8 * down * bob(t, 3))
        p["Jaw"] += A(12 * abs(bob(t, 9)) * down + 7 * abs(bob(t, 8)) * float(smooth((t - .5) / .03) * (1 - smooth((t - .68) / .03))), 0, 0)
        for i in range(1, 4):
            p[f"Tail{i}"] += A(-3 * down, 0, 0)
        for side, m in SIDES:
            p["Arm" + side] += A(-10 * down, 0, 0)
        wag(p, t, 3, 5)
        fan(p, 6 * down, .2 * jab, t * 20)
        shut(p, max(pulse(t, .555, .02), pulse(t, .615, .02)))
        return p

    def alert(t):
        """Bolt upright and perfectly still. It is sure that you cannot see it."""
        p = copy(base)
        p["root"] += A(0, .03, .045)
        p["Pelvis"] += A(-17, 0, 0)
        p["Chest"] += A(-10, 0, 0)
        p["Neck"] += A(-12, 0, 0)
        p["Skull"] += A(32, steps(t, [(0, 0), (.55, 14), (.74, 0)], .02), 0)
        for i in range(1, 5):
            p[f"Tail{i}"] += A((6, 5, 4, 3)[i - 1], .5 * bob(t, 20, .1 * i), 0)
        for side, m in SIDES:
            p["Arm" + side] += A(24, 0, -8 * m)
            p["Forearm" + side] += A(-40, 0, 0)
        fan(p, 17, .10, t * 24)
        shut(p, max(pulse(t, .33, .035), pulse(t, .80, .03), pulse(t, .85, .03)))
        return p

    def rattle(t):
        """Rump up, fan high, and shake everything."""
        p = copy(base)
        k = .75 + .25 * bob(t, 2)
        p["root"] += A(.018 * bob(t, 8), .03, -.05 + .012 * bob(t, 2))
        p["Pelvis"] += A(13, 3 * bob(t, 8, .1), 4 * bob(t, 8))
        p["Chest"] += A(2, -3 * bob(t, 8, .1), -3 * bob(t, 8))
        p["Neck"] += A(-6, 0, 0)
        p["Skull"] += A(-4, 0, 5 * bob(t, 2))
        p["Jaw"] += A(8 + 6 * bob(t, 4), 0, 0)
        for i in range(1, 5):
            p[f"Tail{i}"] += A((7, 7, 6, 5)[i - 1], 4 * bob(t, 8, -.12 * i), 0)
        for side, m in SIDES:
            p["Arm" + side] += A(-24 + 8 * bob(t, 8, .2 * m), 0, 26 * m)
        fan(p, 30, 1.25 * k, t * 16)
        return p

    def hop(t):
        """A startle. Straight up, with every quill on end."""
        p = copy(base)
        f = t * 54
        dip = float(smooth(f / 7) * (1 - smooth((f - 7) / 4)) + smooth((f - 34) / 3) * (1 - smooth((f - 37) / 13)))
        air = np.clip((f - 10) / 24, 0, 1)
        up, fly = 2.5 * air * (1 - air), sin(pi * air) ** .6 if 0 < air < 1 else 0
        p["root"] += A(0, .02 * dip, -.17 * dip + up)
        p["Pelvis"] += A(6 * dip - 8 * fly, 0, 0)
        p["Neck"] += A(12 * dip - 16 * fly, 0, 0)
        p["Skull"] += A(-10 * dip + 10 * fly, 0, 0)
        p["Jaw"] += A(22 * fly, 0, 0)
        for i in range(1, 5):
            p[f"Tail{i}"] += A(-6 * dip + 9 * fly, 0, 0)
        for side, m in SIDES:
            p["Toe" + side] += A(.03 * m * fly, 0, up - .02 * fly)
            p["heel" + side] += A(26 * fly, 0, 0)
            p["toes" + side] += A(38 * fly, 0, 0)
            p["Arm" + side] += A(-30 * fly, 0, 58 * m * fly)
            p["Forearm" + side] += A(-20 * fly, 0, 0)
        late = float(smooth((f - 8) / 4) * (1 - smooth((f - 40) / 14)))
        fan(p, 26 * late, .6 * late, t * 12)
        shut(p, pulse(f, 35, 6))
        return p

    loaf = copy(base)
    loaf["root"] = A(0, .04, -.45)
    loaf["Pelvis"], loaf["Chest"], loaf["Neck"], loaf["Skull"] = A(-3, 0, 0), A(6, 0, 0), A(34, 10, 0), A(-14, 16, 10)
    for i, v in enumerate((-2, 3, 5, 4), 1):
        loaf[f"Tail{i}"] = A(v, 11, 0)
    for side, m in SIDES:
        loaf["Toe" + side] = head["Toe" + side] + A(.10 * m, -.10, 0)
        loaf["heel" + side] = A(-22, 0, 0)
        loaf["knee" + side] = A(.6 * m, -1, .5)
        loaf["Arm" + side], loaf["Forearm" + side], loaf["Hand" + side] = A(48, 0, 0), A(-62, 0, 0), A(6, 0, 0)
        loaf["Lid" + side] = A(1.)
    fan(loaf, -20)

    def sleep(t):
        p = copy(loaf)
        b = bob(t)
        p["root"] += A(0, 0, .010 * b)
        p["Chest"] += A(-1.8 * b, 0, 0)
        p["Neck"] += A(2.4 * b, 0, 0)
        p["Jaw"] += A(3 + 3 * b, 0, 0)
        twitch = pulse(t, .60, .03) + pulse(t, .66, .03)
        p["Tail4"] += A(0, 22 * twitch, 0)
        fan(p, 3 * b + 5 * twitch)
        return p

    down = copy(base)
    down["Neck"], down["Skull"], down["Jaw"] = A(-10, 0, 12), A(4, 0, 34), A(14, 0, 0)
    for side, m in SIDES:                       # legs straight out, toes curled
        down["Toe" + side] += A(-.02 * m, -.10, .02)
        down["heel" + side], down["toes" + side] = A(20, 0, 0), A(-24, 0, 0)
        down["Arm" + side], down["Forearm" + side] = A(-46, 0, 8 * m), A(20, 0, 0)
        down["Lid" + side] = A(1.)
    fan(down, -8)
    FALL = A(-84, -.36, .055, 0)

    def flop(t):
        """Goes rigid, tips like a felled tree and bounces once."""
        f = t * 110
        p = mix(base, down, smooth(f / 9))
        shut(p, -float(p["Lid.L"][0]) + float(smooth((f - 48) / 6)))
        fan(p, 22 * float(smooth(f / 6) * (1 - smooth((f - 44) / 10))))
        k = np.clip((f - 14) / 30, 0, 1)
        angle = k ** 2.6 + .07 * pulse(f, 44, 12) * -1 - .02 * pulse(f, 56, 8)
        p["tip"] = FALL * A(angle, 1, smooth(k * 1.2), 1)
        kick = pulse(f, 66, 8) + .7 * pulse(f, 78, 7)
        for side, m in SIDES:
            p["Toe" + side] += A(0, -.05 * kick * (m > 0), .05 * kick * (m > 0))
        p["Tail3"] += A(0, 8 * pulse(f, 46, 12), 0)
        return p

    def peek(t):
        """Playing dead, badly. The upper eye opens to see whether you have gone."""
        p = copy(down)
        p["tip"] = FALL.copy()
        spy = float(smooth((t - .30) / .03) * (1 - smooth((t - .74) / .02)))
        p["Lid.L"] -= spy
        p["Skull"] += A(steps(t, [(0, 0), (.40, -10), (.54, 8), (.72, 0)], .03), 0, 7 * spy)
        p["Jaw"] -= A(10 * spy, 0, 0)
        p["Chest"] += A(-.8 * bob(t, 2), 0, 0)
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
                # Lids are always keyed, or a shut eye leaks into the next action.
                if path == "location" and np.abs(data[:, :3]).max() < 1e-5 and n[:3] not in ("Pel", "Lid"):
                    continue
                for i in range(size):
                    curve = action.fcurves.new(f'pose.bones["{n}"].{path}', index=i, action_group=n)
                    curve.keyframe_points.add(frames + 1)
                    curve.keyframe_points.foreach_set("co", np.stack([np.arange(frames + 1), data[:, first + i]], 1).ravel())
                    for k in curve.keyframe_points:
                        k.interpolation = "LINEAR"
                    curve.update()
        print(f"clip {name:7} {frames:4} frames   overreach {s.miss * 1000 * scale:5.1f} mm")

    bake("Idle", 240, idle)
    for g, (frames, stride, _) in GAITS.items():
        bake(g, frames, gait(g))
        print(f"     {g} covers {stride * scale:.3f} m, {stride * scale * 60 / frames:.2f} m/s")
    bake("Peck", 240, peck)
    bake("Alert", 180, alert)
    bake("Rattle", 120, rattle)
    bake("Hop", 54, hop, False)
    bake("Sleep", 240, sleep)
    bake("Flop", 110, flop, False)
    bake("Peek", 210, peek)
    rig.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.scene.frame_start, bpy.context.scene.frame_end = 0, 240
    bpy.context.scene.frame_set(0)
