"""Bake the Mosscrest actions. Imported by MakeMosscrest.py.

A pose is a dictionary of controls. The trunk uses joint angles in degrees
(pitch, yaw, roll) about the rest axes. Positive pitch lowers the head and
raises the tail. Hands and feet are targets in rest space, solved with two
bones, so a planted sole stays where it is put. Distances are before SCALE.
"""
from math import cos, sin, pi, tau, radians, sqrt
import bpy
import numpy as np

A = lambda *v: np.array(v, float)
LIMB = {"Hand": ("Arm", "Forearm", "Claw"), "Foot": ("Thigh", "Shin", "Toe")}
# Travel over one cycle, for matching playback to ground speed (after SCALE).
# Digit length and drop from the joint, and the height its point must keep.
TIP = {"Claw": ((.46, -.13), .035), "Toe": ((.32, -.075), .025)}
GAITS = {"Walk": (96, 1.50, .66), "Trot": (44, 2.45, .42), "Run": (36, 3.55, .30)}


def rot(pitch=0, yaw=0, roll=0):
    x, y, z = radians(pitch), radians(roll), radians(yaw)
    X = np.array([[1, 0, 0], [0, cos(x), -sin(x)], [0, sin(x), cos(x)]])
    Y = np.array([[cos(y), 0, sin(y)], [0, 1, 0], [-sin(y), 0, cos(y)]])
    Z = np.array([[cos(z), -sin(z), 0], [sin(z), cos(z), 0], [0, 0, 1]])
    return Z @ X @ Y


def frame(d, side):
    d = d / np.linalg.norm(d)
    s = side - (side @ d) * d
    s /= np.linalg.norm(s)
    return np.stack([d, s, np.cross(d, s)], 1)


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return {k: a[k] * (1 - t) + b[k] * t for k in a if k in b}


class Solver:
    def __init__(self, head, parent, names):
        self.head, self.parent, self.names = head, parent, names
        self.miss = 0

    def rest(self):
        p = {n: A(0, 0, 0) for n in self.names if "." not in n}
        p["root"] = A(0, 0, 0)
        for s, m in ((".L", 1), (".R", -1)):
            for k in LIMB:
                p[k + s] = self.head[k + s].copy()       # wrist or ankle position
                p[k + s + "turn"] = A(0, 0, 0)
                p[LIMB[k][2] + s] = A(0, 0, 0)            # extra curl of claws or toes
                p[k + s + "pole"] = A(.55 * m, 1, 0) if k == "Hand" else A(.30 * m, -1, .1)
        return p

    def clear(self, n, at, up, turn):
        """Lift the digits just enough to keep their points out of the ground."""
        reach, floor = TIP[n[:-2]]
        def low(k):
            return at[2] + (up @ rot(turn[0] - k, turn[1], turn[2]) @ A(0, -reach[0], reach[1]))[2] - floor
        if low(0) >= 0:
            return rot(*turn)
        a, b = 0., 100.
        for _ in range(18):
            c = (a + b) / 2
            a, b = (a, c) if low(c) > 0 else (c, b)
        return rot(turn[0] - b, turn[1], turn[2])

    def solve(self, p):
        R, P = {}, {}
        h = self.head
        for n in self.names:
            base = n.split(".")[0]
            if base in ("Forearm", "Hand", "Shin", "Foot"):
                continue
            up = self.parent[n]
            if up is None:
                R[n], P[n] = rot(*p[n]), h[n] + p["root"]
                continue
            P[n] = P[up] + R[up] @ (h[n] - h[up])
            if base in ("Arm", "Thigh"):
                side = n[-2:]
                end = "Hand" if base == "Arm" else "Foot"
                mid = LIMB[end][1] + side
                end += side
                a, b = np.linalg.norm(h[mid] - h[n]), np.linalg.norm(h[end] - h[mid])
                reach = p[end] - P[n]
                full = np.linalg.norm(reach)
                size = min(full, (a + b) * .9995)
                self.miss = max(self.miss, full - size)
                axis = reach / full
                pole = p[end + "pole"] - (p[end + "pole"] @ axis) * axis
                pole /= np.linalg.norm(pole)
                along = (a * a - b * b + size * size) / (2 * size)
                joint = P[n] + axis * along + pole * sqrt(max(0, a * a - along * along))
                tip = P[n] + axis * size
                rest_axis = h[end] - h[n]
                rest_pole = h[mid] - h[n]
                turn = np.cross(rest_pole, rest_axis)
                turned = np.cross(joint - P[n], axis)
                R[n] = frame(joint - P[n], turned) @ frame(h[mid] - h[n], turn).T
                R[mid] = frame(tip - joint, turned) @ frame(h[end] - h[mid], turn).T
                P[mid], P[end] = joint, tip
                R[end] = rot(*p[end + "turn"])
            elif base in TIP:
                R[n] = R[up] @ self.clear(n, P[n], R[up], p[n])
            else:
                R[n] = R[up] @ rot(*p[n])
        P["Tongue1"] = P["Tongue1"] + R["Jaw"] @ A(0, -p["Tongue1"][2] * .01, 0)
        R["Tongue1"] = R["Jaw"] @ rot(p["Tongue1"][0], p["Tongue1"][1])
        P["Tongue2"] = P["Tongue1"] + R["Tongue1"] @ (h["Tongue2"] - h["Tongue1"]) + R["Tongue1"] @ A(0, -p["Tongue1"][2] * .01, 0)
        R["Tongue2"] = R["Tongue1"] @ rot(p["Tongue2"][0], p["Tongue2"][1])
        if "flip" in p:                                  # turn the finished pose about its middle
            angle, high = p["flip"]
            T, c = rot(angle), A(0, .30, 1.85)
            for n in P:
                P[n], R[n] = c + A(0, 0, high) + T @ (P[n] - c), T @ R[n]
        return R, P


def animate(rig, head, parent, names, scale):
    s = Solver(head, parent, names)
    base = s.rest()
    # An easy stance, a little lower than the bind pose so every leg can reach.
    base["root"] = A(0, 0, -.035)
    for side, m in ((".L", 1), (".R", -1)):
        base["Hand" + side] += A(0, .04, 0)
    bob = lambda t, k=1, o=0.: sin(tau * (t * k + o))

    def idle(t):
        p = {k: v.copy() for k, v in base.items()}
        b = bob(t)
        p["root"] += A(.012 * bob(t, 1, .2), 0, .010 * b)
        p["Chest"] += A(-.8 * b, 0, 0)
        p["Neck"] += A(1.5 * b + 1, 3 * bob(t, 1, .1), 0)
        p["Nape"] += A(1.0 * bob(t, 1, .1), 3 * bob(t, 1, .05), 0)
        p["Skull"] += A(1.5 * bob(t, 2, .1) - 2, 2 * bob(t), 2.5 * bob(t, 1, .3))
        p["Jaw"] += A(1.5 + 1.5 * bob(t, 2, .3), 0, 0)
        for i in range(1, 5):
            p[f"Tail{i}"] += A(1.0 * bob(t, 1, -.08 * i), 3.2 * bob(t, 1, -.1 * i), 0)
        return p

    def gait(name):
        frames, stride, duty = GAITS[name]
        sweep = stride * duty / 2
        # Phase at which each limb lands. The walk is a lateral sequence, the
        # trot pairs diagonals and the run is a heavy, uneven bound.
        start = {"Walk": {"Foot.L": 0, "Hand.L": .22, "Foot.R": .5, "Hand.R": .72},
                 "Trot": {"Foot.L": 0, "Hand.R": .04, "Foot.R": .5, "Hand.L": .54},
                 "Run": {"Foot.L": 0, "Foot.R": .12, "Hand.L": .48, "Hand.R": .62}}[name]
        lift = {"Walk": .15, "Trot": .24, "Run": .34}[name]
        def pose(t):
            p = {k: v.copy() for k, v in base.items()}
            if name == "Run":
                p["root"] += A(0, .02 * bob(t, 1, .1), -.075 + .075 * bob(t, 1, -.02))
                p["Pelvis"] += A(5.5 * bob(t, 1, .30), 0, 1.5 * bob(t))
                p["Spine"] += A(-5 * bob(t, 1, .22) + 1, 0, 0)
                p["Chest"] += A(-5.5 * bob(t, 1, .18) + 1, 0, -2 * bob(t))
                p["Neck"] += A(5 * bob(t, 1, .12) + 5, 0, 0)
                p["Nape"] += A(4 * bob(t, 1, .05) + 1, 0, 0)
                p["Skull"] += A(3 * bob(t, 1, -.02) - 6, 0, 0)
                p["Jaw"] += A(5 + 3 * bob(t, 1, .2), 0, 0)
                wave, swing, k = 6, 2, 1
            else:
                deep = 1 if name == "Walk" else 1.5
                p["root"] += A(.045 * bob(t, 1, -.08) * (1 if name == "Walk" else .5), 0, -.045 + .018 * deep * bob(t, 2, .02))
                p["Pelvis"] += A(1.2 * bob(t, 2, .1), 3.5 * bob(t, 1, .25), 3.2 * bob(t, 1, -.1))
                p["Spine"] += A(0, -3 * bob(t, 1, .22), -2 * bob(t, 1, -.1))
                p["Chest"] += A(-1 * deep * bob(t, 2, .15), -3.5 * bob(t, 1, .1), -3 * bob(t, 1, .1))
                p["Neck"] += A(2.5 * deep * bob(t, 2, .0) + (3 if name == "Trot" else 5), 3 * bob(t, 1, .08), 0)
                p["Nape"] += A(1.5 * deep * bob(t, 2, -.05), 2 * bob(t, 1, .05), 0)
                p["Skull"] += A(-2.5 * deep * bob(t, 2, -.06) - 4, -1.5 * bob(t, 1, .1), 2 * bob(t, 1, .1))
                p["Jaw"] += A(1.5, 0, 0)
                wave, swing, k = 1.6 * deep, 5, 1
            for i in range(1, 5):
                p[f"Tail{i}"] += A((wave * bob(t, 1 if name == "Run" else 2, .2 - .09 * i)) + (7.5 if name == "Run" else 2.5 if name == "Trot" else 0) * (i < 3),
                                   swing * bob(t, k, .1 - .1 * i), 0)
            for limb, at in start.items():
                u = (t - at) % 1
                q = p[limb]
                hand = limb.startswith("Hand")
                tail = LIMB[limb[:4]][2] + limb[-2:]
                m = 1 if limb.endswith("L") else -1
                q[0] -= m * (.05 if name == "Walk" else .10)
                if u < duty:
                    k_ = u / duty
                    q[1] += -sweep + 2 * sweep * k_
                    roll = smooth((k_ - .74) / .26)      # peel off the knuckles
                    # Pivot about the digits, not the ankle.
                    ang = radians((26 if hand else 30) * roll)
                    arm = (.26 if hand else .46)
                    high = .19 if hand else .14
                    q[1] += -arm * (1 - cos(ang)) - high * sin(ang) * .6
                    q[2] += arm * sin(ang)
                    p[limb + "turn"] += A(np.degrees(ang), 0, 0)
                    p[tail] += A(-np.degrees(ang) * .92, 0, 0)
                else:
                    k_ = (u - duty) / (1 - duty)
                    e = smooth(k_)
                    end = radians(26 if hand else 30)
                    arm, high = (.26, .19) if hand else (.46, .14)
                    y0 = sweep - arm * (1 - cos(end)) - high * sin(end) * .6
                    z0 = arm * sin(end)
                    q[1] += y0 + (-sweep - y0) * (.35 * k_ + .65 * e)
                    q[2] += z0 * (1 - smooth(k_ * 1.5)) + lift * sin(pi * k_ ** .85)
                    fold = np.degrees(end) * (1 - smooth(k_ * 1.1)) + (34 if hand else 20) * sin(pi * k_) ** 1.0
                    p[limb + "turn"] += A(fold - 10 * sin(pi * k_ ** 2.2), 0, -m * 6 * sin(pi * k_))
                    p[tail] += A(-27 * (1 - smooth(k_ * 2.2)) + (26 if hand else 8) * sin(pi * k_), 0, 0)
            return p
        return pose

    # ------------------------------------------------ upright on the tail
    tall = {k: v.copy() for k, v in base.items()}
    tall["root"] = A(0, .10, -.10)
    tall["Pelvis"] = A(-52, 0, 0)
    tall["Spine"] = A(-10, 0, 0)
    tall["Chest"] = A(-2, 0, 0)
    tall["Neck"] = A(14, 0, 0)
    tall["Nape"] = A(22, 0, 0)
    tall["Skull"] = A(24, 0, 0)
    tall["Jaw"] = A(3, 0, 0)
    for i, v in enumerate((41, 27, 7, -10), 1):
        tall[f"Tail{i}"] = A(v, 0, 0)
    for side, m in ((".L", 1), (".R", -1)):
        tall["Foot" + side] = head["Foot" + side] + A(.06 * m, -.06, 0)
        tall["Foot" + side + "turn"] = A(0, 8 * m, 0)
        tall["Foot" + side + "pole"] = A(.55 * m, -1, .1)
        tall["Hand" + side] = A(.50 * m, -1.02, 2.02)
        tall["Hand" + side + "turn"] = A(18, -14 * m, 0)
        tall["Hand" + side + "pole"] = A(.8 * m, .5, -1)
        tall["Claw" + side] = A(24, 0, 0)

    def stand(t):
        p = {k: v.copy() for k, v in tall.items()}
        b = bob(t)
        p["root"] += A(.02 * bob(t, 1, .2), 0, .012 * b)
        p["Chest"] += A(-1.5 * b, 2 * bob(t, 1, .15), 0)
        p["Neck"] += A(1 * b, 9 * bob(t, 1, .05), 0)
        p["Nape"] += A(0, 8 * bob(t), 0)
        p["Skull"] += A(3 * bob(t, 2, .1), 7 * bob(t, 1, -.03), 4 * bob(t, 1, .2))
        for side, m in ((".L", 1), (".R", -1)):
            p["Hand" + side] += A(0, .02 * bob(t, 1, .1 * m), .03 * bob(t, 1, .1 * m))
            p["Claw" + side] += A(5 * bob(t, 2, .15 * m), 0, 0)
        for i in range(1, 5):
            p[f"Tail{i}"] += A(0, 1.5 * bob(t, 1, -.1 * i), 0)
        return p

    crouch = {k: v.copy() for k, v in base.items()}
    crouch["root"] = A(0, .10, -.17)
    crouch["Pelvis"], crouch["Chest"] = A(3, 0, 0), A(5, 0, 0)
    crouch["Neck"], crouch["Skull"] = A(8, 0, 0), A(-6, 0, 0)

    def rise(t):
        a = mix(idle(0), crouch, smooth(t / .22))
        g = (t - .20) / .62
        w = float(smooth(g))
        p = mix(a, stand(0), w)
        # Push off, overshoot, then settle onto the tail.
        over = sin(pi * np.clip((t - .62) / .38, 0, 1)) * (1 - t) * 2.2
        p["Pelvis"] += A(-5 * over, 0, 0)
        p["Neck"] += A(-8 * sin(pi * np.clip(g, 0, 1)), 0, 0)
        for i in (1, 2):
            p[f"Tail{i}"] += A(6 * sin(pi * np.clip(g, 0, 1)), 0, 0)
        for side, m in ((".L", 1), (".R", -1)):
            k = float(smooth((t - .24 - (.05 if m < 0 else 0)) / .50))
            arc = sin(pi * k)
            q = mix({"a": a["Hand" + side]}, {"a": tall["Hand" + side]}, k)["a"]
            p["Hand" + side] = q + A(.10 * m * arc, -.26 * arc, .06 * arc)
            p["Claw" + side] += A(18 * arc, 0, 0)
        return p

    # ------------------------------------------------ opening a mound
    def forage(t):
        """Two slow rakes with the left hand, then the tongue goes to work."""
        p = {k: v.copy() for k, v in base.items()}
        work = float(smooth(t / .08) * (1 - smooth((t - .46) / .10)))
        eat = float(smooth((t - .46) / .10) * (1 - smooth((t - .92) / .08)))
        p["root"] += A(-.05 * work, .03, -.05)
        p["Chest"] += A(5 + 3 * eat, -5 * work, -3 * work)
        p["Spine"] += A(3, 0, 0)
        p["Neck"] += A(15 + 6 * eat, -5 * work, 0)
        p["Nape"] += A(8 + 4 * eat, -4 * work, 0)
        p["Skull"] += A(-3 + 5 * eat + 2 * bob(t, 6) * eat, -3 * work, 7 * work)
        p["Jaw"] += A(2 + 5 * eat + 2.0 * bob(t, 12) * eat, 0, 0)
        lick = eat * max(0, sin(tau * t * 12)) ** .7
        p["Tongue1"] += A(6 * lick, 5 * bob(t, 5) * lick, 26 * lick)
        p["Tongue2"] += A(10 * lick, 8 * bob(t, 5) * lick, 0)
        r = np.clip((t - .06) / .40, 0, 1) * 2
        k = r - np.floor(min(r, 1.999))
        up, drag = float(smooth(k / .42)), float(smooth((k - .46) / .34))
        back = float(smooth((k - .84) / .16)) if r > 1 else 0
        if 0 < r:
            ready, high, low = base["Hand.L"], A(.34, -1.80, 1.04), A(.40, -1.50, .44)
            begin = ready if r <= 1 else low
            q = begin + (high - begin) * up + A(.12, .06, .10) * sin(pi * up)
            if k > .46:
                q = high + (low - high) * drag + A(0, -.10, 0) * sin(pi * drag)
            if back:
                q = low + (ready - low) * back + A(0, 0, .08) * sin(pi * back)
            on = min(1, up * 1.0) if r <= 1 else 1 - back
            p["Hand.L"] = q
            p["Hand.Lpole"] = A(.75, .9, -.25)
            p["Hand.Lturn"] = A((-30 * (1 - drag) + 22 * drag) * on if k > .46 else (-30 * up + (22 * (1 - up) if r > 1 else 0)), -10 * on, 0)
            p["Claw.L"] = A((6 + 34 * drag) * on if k > .46 else (6 * up + (40 * (1 - up) if r > 1 else 0)), 0, 0)
            p["Chest"] += A(-4 * up * (1 - drag) * on + 3 * drag * on, 0, 0)
        for i in range(1, 5):
            p[f"Tail{i}"] += A(1.5 * bob(t, 2, -.1 * i), 5 * bob(t, 2, -.1 * i), 0)
        return p

    def alert(t):
        p = {k: v.copy() for k, v in base.items()}
        p["root"] += A(0, .03, .02)
        p["Pelvis"] += A(-3, 0, 0)
        p["Chest"] += A(-5 - .6 * bob(t), 0, 0)
        p["Neck"] += A(-15, 10 * bob(t), 0)
        p["Nape"] += A(-6, 8 * bob(t, 1, -.03), 0)
        p["Skull"] += A(20 + 2 * bob(t, 4) * max(0, bob(t, 1, .2)), 8 * bob(t, 1, -.06), 3 * bob(t, 1, .2))
        for i in range(1, 5):
            p[f"Tail{i}"] += A(3, 2 * bob(t, 1, -.1 * i), 0)
        return p

    def reach(t):
        """Offer the nose to an open hand and test it with the tongue."""
        p = {k: v.copy() for k, v in base.items()}
        b = bob(t)
        p["root"] += A(0, -.06 - .015 * b, -.05)
        p["Chest"] += A(3, 0, 0)
        p["Neck"] += A(14 + 1.5 * b, 0, 0)
        p["Nape"] += A(1, 0, 0)
        p["Skull"] += A(-9 + 2 * bob(t, 4), 0, 5 + 3 * bob(t, 1, .2))
        lick = max(0, sin(tau * (t * 3))) ** .8 * float(smooth((t - .3) / .1) * (1 - smooth((t - .75) / .1)))
        p["Jaw"] += A(3 + 5 * lick, 0, 0)
        p["Tongue1"] += A(4 * lick, 0, 18 * lick)
        p["Tongue2"] += A(-14 * lick, 0, 0)
        for i in range(1, 5):
            p[f"Tail{i}"] += A(0, 6 * bob(t, 2, -.1 * i), 0)
        return p

    # Sits back like a sloth in a branch fork, hands folded on the belly.
    sit = {k: v.copy() for k, v in tall.items()}
    sit["root"] = A(0, .34, -.50)
    sit["Pelvis"] = A(-48, 0, 0)
    sit["Spine"], sit["Chest"] = A(6, 0, 0), A(12, 0, 0)
    sit["Neck"], sit["Nape"], sit["Skull"] = A(16, 0, 0), A(20, 0, 0), A(18, 0, 0)
    for i, v in enumerate((62, 8, -4, -10), 1):
        sit[f"Tail{i}"] = A(v, 7, 0)
    for side, m in ((".L", 1), (".R", -1)):
        sit["Foot" + side] = A(.66 * m, -.22, .24)
        sit["Foot" + side + "turn"] = A(-34, 16 * m, 0)
        sit["Foot" + side + "pole"] = A(.9 * m, -.5, 1)
        sit["Hand" + side] = A(.47 * m, -.62, 1.00)
        sit["Hand" + side + "turn"] = A(14, -38 * m, 0)
        sit["Hand" + side + "pole"] = A(1. * m, .5, -.5)
        sit["Claw" + side] = A(14, 0, 0)

    def rest(t):
        p = {k: v.copy() for k, v in sit.items()}
        b = bob(t)
        p["Spine"] += A(-1.2 * b, 0, 0)
        p["Chest"] += A(-1.6 * b, 0, 0)
        p["Neck"] += A(2 * b, 2 * bob(t, 1, .1), 0)
        p["Skull"] += A(2 * bob(t, 1, -.1), 0, 5 + 2 * bob(t, 1, .1))
        for side in (".L", ".R"):
            p["Hand" + side] += A(0, -.018 * b, .012 * b)
        return p

    # ------------------------------------------------ for joy
    def upright(root, body, tail, feet, hands, claw=0):
        """A variation on the standing pose. Limbs are given for the left."""
        p = {k: v.copy() for k, v in tall.items()}
        p["root"] = A(*root)
        for n, v in zip(("Pelvis", "Spine", "Chest", "Neck", "Nape", "Skull", "Jaw"), body):
            p[n] = A(v, 0, 0)
        for i, v in enumerate(tail, 1):
            p[f"Tail{i}"] = A(v, 0, 0)
        for side, m in ((".L", 1), (".R", -1)):
            (x, y, z), turn = feet
            p["Foot" + side] = head["Foot" + side] + A(x * m, y, z)
            p["Foot" + side + "turn"] = A(turn, 8 * m, 0)
            (x, y, z), turn = hands
            p["Hand" + side] = A(x * m, y, z)
            p["Hand" + side + "turn"] = A(turn, -14 * m, 0)
            p["Claw" + side] = A(claw, 0, 0)
        return p

    still = ((.06, -.06, 0), 0)
    squat = upright((0, .16, -.42), (-34, -4, 8, 12, 16, 10, 2), (42, 22, 2, -6), still, ((.86, -.42, 1.05), 40), 10)
    spring = upright((0, .04, .02), (-60, -12, -6, 4, 6, 6, 8), (58, 26, 8, 0), ((.06, -.02, .18), 26), ((.66, -.62, 3.40), -75))
    tuck = upright((0, .10, -.10), (-50, 10, 18, 24, 26, 20, 4), (66, 34, 22, 14), ((.02, -.62, .86), 10), ((.52, -1.00, 1.42), 20), 30)
    spot = upright((0, .06, -.06), (-46, -6, 2, 14, 20, 26, 6), (52, 28, 10, 0), still, ((1.10, -.70, 2.20), -10))
    proud = upright((0, .10, -.08), (-55, -12, -6, 6, 12, 14, 9), (44, 27, 7, -10), still, ((1.24, -.52, 3.20), -80), -10)

    def backflip(t):
        """Squat, spring, one tucked turn and a proud landing. Starts and ends in Stand."""
        f = t * 240
        if f < 44:
            return mix(stand(0), squat, smooth(f / 34))
        if f < 54:
            return mix(squat, spring, ((f - 44) / 10) ** 1.6)
        if f <= 144:
            u = (f - 54) / 90
            p = mix(spring, tuck, smooth(u / .32)) if u < .6 else mix(tuck, spot, smooth((u - .6) / .34))
            p["flip"] = A(-360 * (.22 * u + .78 * smooth(u)), 9.6 * u * (1 - u))
            return p
        if f < 160:
            return mix(spot, squat, 1 - (1 - (f - 144) / 16) ** 2.4)
        if f < 216:
            p = mix(squat, proud, smooth((f - 160) / 24))
            p["Skull"] += A(0, 0, 8 * sin(pi * np.clip((f - 180) / 36, 0, 1)))
            return p
        return mix(proud, stand(0), smooth((f - 216) / 24))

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
        rows = {n: [] for n in names}
        last = {}
        for f in range(frames + 1):
            t = (f % frames) / frames if loop else f / frames
            R, P = s.solve(pose(t))
            M = {}
            for n in names:
                m = np.eye(4)
                m[:3, :3] = R[n] @ B[n][:3, :3]
                m[:3, 3] = P[n] * scale
                M[n] = m
            for n in names:
                k = np.linalg.inv(local[n]) @ (np.linalg.inv(M[parent[n]]) @ M[n] if parent[n] else M[n])
                loc, q, _ = Matrix(k).decompose()
                if n in last and last[n].dot(q) < 0:
                    q.negate()
                last[n] = q
                rows[n].append((*loc, *q))
        for n in names:
            data = np.array(rows[n])
            moving = np.abs(data[:, :3]).max() > 1e-5
            for path, cols in (("location", range(3)), ("rotation_quaternion", range(3, 7))):
                if path == "location" and not moving and n != "Pelvis":
                    continue
                for i, c in enumerate(cols):
                    curve = action.fcurves.new(f'pose.bones["{n}"].{path}', index=i, action_group=n)
                    curve.keyframe_points.add(frames + 1)
                    co = np.stack([np.arange(frames + 1), data[:, c]], 1)
                    curve.keyframe_points.foreach_set("co", co.ravel())
                    for k in curve.keyframe_points:
                        k.interpolation = "LINEAR"
                    curve.update()
        print(f"clip {name:7} {frames:4} frames   overreach {s.miss * 1000 * scale:5.1f} mm")

    bake("Idle", 216, idle)
    for g in GAITS:
        bake(g, GAITS[g][0], gait(g))
        print(f"     {g} covers {GAITS[g][1] * scale:.3f} m, {GAITS[g][1] * scale * 60 / GAITS[g][0]:.2f} m/s")
    bake("Alert", 210, alert)
    bake("Forage", 420, forage)
    bake("Reach", 180, reach)
    bake("Rest", 240, rest)
    bake("Rise", 110, rise, False)
    bake("Stand", 240, stand)
    bake("Backflip", 240, backflip, False)
    rig.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.scene.frame_start, bpy.context.scene.frame_end = 0, 216
    bpy.context.scene.frame_set(0)
