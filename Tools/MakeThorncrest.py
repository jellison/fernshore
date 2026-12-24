"""Author the Thorncrest concept in Blender 4.3, or re-export the edited file.

    blender -b --factory-startup --python-exit-code 1 -P Tools/MakeThorncrest.py
    blender -b Models/Thorncrest.blend --python-exit-code 1 -P Tools/MakeThorncrest.py -- --export

Add -- --draft to the first for a quarter-size atlas while shaping the form.

Both paths stage Thorncrest.glb and ThorncrestTack.glb in Builds/Thorncrest.
Nothing here writes to Game/. Axes match MakeMosscrest.py, whose sculpting,
unwrapping, painting and export helpers are reused. The head is on -Y and the
left side is +X. The frill is its own shell with its own share of the atlas.
"""
import sys
from math import cos, sin, pi, tau, radians
from pathlib import Path
import bpy
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent))
import MakeMosscrest as kit
from MakeMosscrest import A, cone, egg, join, gradient, ramp, rgb, unit, tidy, relax, SIZE

SCALE = 1.18
RIG = "Bramble"
STRIP, ROW = .34, .10           # the atlas top holds both faces of the frill, then the horn tiles
kit.STRIP = STRIP

# ---------------------------------------------------------------- rig
SPINE = [("Pelvis", None, (0, .62, 1.48)), ("Spine", "Pelvis", (0, .10, 1.46)), ("Chest", "Spine", (0, -.45, 1.42)),
         ("Neck", "Chest", (0, -1.02, 1.42)), ("Skull", "Neck", (0, -1.46, 1.50)), ("Jaw", "Skull", (0, -1.74, 1.24)),
         ("Tongue", "Jaw", (0, -1.95, 1.15)),
         ("Tail1", "Pelvis", (0, 1.16, 1.40)), ("Tail2", "Tail1", (0, 1.66, 1.18)), ("Tail3", "Tail2", (0, 2.14, .97)),
         ("Tail4", "Tail3", (0, 2.52, .84))]
LIMBS = [("Arm", "Chest", (.46, -.74, 1.26)), ("Forearm", "Arm", (.70, -.50, .84)), ("Hand", "Forearm", (.60, -.72, .33)),
         ("Digit", "Hand", (.60, -.86, .09)),
         ("Thigh", "Pelvis", (.42, .66, 1.38)), ("Shin", "Thigh", (.60, .36, .86)), ("Foot", "Shin", (.55, .68, .36)),
         ("Toe", "Foot", (.55, .52, .09)), ("Lid", "Skull", (.26, -2.02, 1.55))]
ENDS = {"Skull": (0, -2.6, 1.2), "Jaw": (0, -2.52, 1.04), "Tongue": (0, -2.35, 1.06), "Tail4": (0, 2.95, .76), "Digit": (.60, -1.06, .05), "Toe": (.55, .28, .05),
        "Lid": (.40, -2.02, 1.55)}
NEXT = {"Pelvis": "Spine", "Spine": "Chest", "Chest": "Neck", "Neck": "Skull", "Tail1": "Tail2", "Tail2": "Tail3", "Tail3": "Tail4",
        "Arm": "Forearm", "Forearm": "Hand", "Hand": "Digit", "Thigh": "Shin", "Shin": "Foot", "Foot": "Toe"}
MIDDLE = ("Chest", "Pelvis", "Skull")
BONES = SPINE + [(n + s, p if p in MIDDLE else p + s, (h[0] * m, h[1], h[2])) for s, m in ((".L", 1), (".R", -1)) for n, p, h in LIMBS]
HEAD = {n: A(*h) for n, p, h in BONES}
PARENT = {n: p for n, p, h in BONES}
NAMES = [b[0] for b in BONES]
kit.NAMES, kit.SCALE, kit.OUT = NAMES, SCALE, kit.ROOT / "Builds" / "Thorncrest"     # skinned() and export() read these
EYE = A(-2.02, 1.55)


def tail_of(n):
    base, side = n.split(".")[0], n[-2:] if "." in n else ""
    if base in ENDS:
        return A(*ENDS[base]) * A(-1 if side == ".R" else 1, 1, 1)
    return HEAD[NEXT[base] + side]


# ---------------------------------------------------------------- sculpt
def lip(y):
    return 1.075 + .21 * (y + 2.62) + .10 * np.maximum(y + 2.1, 0)


def parts(p):
    core = egg(p, (0, .58, 1.42), (.72, .78, .70), .08)                          # high, broad hips
    core = join(core, egg(p, (0, -.10, 1.30), (.80, .92, .62)), .34)              # barrel
    core = join(core, egg(p, (0, -.70, 1.36), (.64, .56, .60), -.1), .30)         # shoulders
    core = join(core, cone(p, (0, -.95, 1.38), (0, -1.55, 1.46), .50, .36), .24)
    tail = cone(p, (0, 1.10, 1.40), (0, 1.66, 1.17), .44, .29)
    tail = join(tail, cone(p, (0, 1.66, 1.17), (0, 2.18, .95), .29, .165), .1)
    tail = join(tail, cone(p, (0, 2.18, .95), (0, 2.88, .76), .165, .04), .1)
    head = egg(p, (0, -1.72, 1.50), (.36, .44, .36), .2)
    head = join(head, cone(p, (0, -1.86, 1.47), (0, -2.42, 1.26), .33, .185), .14)       # deep, narrow muzzle
    head = join(head, cone(p, (.22, -1.80, 1.34), (.47, -1.60, 1.10), .20, .055), .12)   # flaring cheek
    head = join(head, cone(p, (0, -2.36, 1.38), (0, -2.42, 1.47), .13, .085), .10)       # nose boss
    head = join(head, cone(p, (.20, -1.86, 1.70), (.23, -1.98, 1.83), .15, .10), .09)    # horn boss
    head = join(head, egg(p, (.27, -2.03, 1.665), (.10, .17, .055), .30), .07)           # stern brow
    bill = cone(p, (0, -2.44, 1.25), (0, -2.66, 1.13), .165, .085)
    bill = join(bill, cone(p, (0, -2.66, 1.13), (0, -2.70, 1.00), .080, .022), .06)
    head = join(head, bill, .05)
    cut = lip(p[..., 1]) - p[..., 2]
    head = np.where(p[..., 1] < -1.86, np.maximum(head, np.where(p[..., 1] > -2.615, cut, -1)), head)
    arm = cone(p, (.42, -.76, 1.26), (.69, -.52, .86), .33, .20)
    fore = cone(p, (.69, -.52, .85), (.61, -.72, .36), .195, .150)
    hand = join(cone(p, (.61, -.72, .34), (.60, -.80, .14), .155, .165), cone(p, (.53, -.90, .10), (.68, -.89, .10), .115, .115), .10)
    thigh = join(egg(p, (.44, .58, 1.16), (.33, .46, .52), .25), cone(p, (.50, .50, 1.05), (.59, .38, .82), .32, .22), .16)
    shin = cone(p, (.59, .37, .84), (.55, .67, .38), .225, .155)
    foot = join(cone(p, (.55, .68, .36), (.55, .60, .14), .158, .180), cone(p, (.47, .44, .10), (.64, .45, .10), .120, .120), .10)
    return dict(core=core, tail=tail, head=head, arm=arm, fore=fore, hand=hand, thigh=thigh, shin=shin, foot=foot)


def body(p):
    p = np.concatenate([np.abs(p[..., :1]), p[..., 1:]], -1)
    d = parts(p)
    out = join(join(d["core"], d["tail"], .34), d["head"], .16)
    out = join(out, join(join(d["arm"], d["fore"], .08), d["hand"], .07), .16)
    out = join(out, join(join(d["thigh"], d["shin"], .12), d["foot"], .08), .20)
    return np.maximum(out, .012 - p[..., 2])


kit.body = body                 # hit() and relaxed() cast onto this hide


def jaw(p):
    p = np.concatenate([np.abs(p[..., :1]), p[..., 1:]], -1)
    d = join(cone(p, (0, -1.80, 1.20), (0, -2.54, 1.045), .20, .070), cone(p, (.13, -1.84, 1.20), (.05, -2.42, 1.07), .12, .065), .07)
    return np.maximum(d, p[..., 2] - (lip(p[..., 1]) - .008))


def light(f, v, seam, wide=.10, k=1.6):
    n = gradient(f, v, .006) + k * gradient(f, v, wide)
    n[seam, 0] = 0
    return unit(n)


# The frill. a runs from the crown (0) down to the cheek, r from the skull to the rim.
ROOT = A(0, -1.60, 1.60)
TILT = .56                      # radians back from vertical
UP, OUT_ = A(0, sin(TILT), cos(TILT)), A(0, -cos(TILT), sin(TILT))
SPAN, INNER, THORNS = radians(116), .20, 8


def rim(a):
    whole = np.interp(np.abs(a), [0, .5, 1.0, 1.5, SPAN], [1.16, 1.21, 1.20, 1.04, .72])
    return whole * (1 + .085 * np.abs(np.cos(np.abs(a) / SPAN * pi * (THORNS - .5))) ** .8 - .055)


def shell(a, r, side=0.):
    """A shallow dish that wraps back at the sides. side offsets along its face."""
    x, y = r * np.sin(a) * .98, r * np.cos(a)
    dish = -.17 * np.abs(x) ** 2.2 - .10 * np.maximum(y, 0) ** 2 + .05
    p = ROOT + x[..., None] * A(1, 0, 0) + y[..., None] * UP + dish[..., None] * OUT_
    return p + (side * OUT_ if np.isscalar(side) else side[..., None] * OUT_)


# ---------------------------------------------------------------- skin
KEYS = ("arm", "fore", "hand", "thigh", "shin", "foot")


def skin(p):
    left = p[:, 0] >= 0
    q = np.abs(p * A(1, 0, 0)) + p * A(0, 1, 1)
    d = parts(q)
    trunk = np.minimum(np.minimum(d["core"], d["tail"]), d["head"])
    dist = np.stack([trunk] + [d[k] for k in KEYS], -1)
    w = np.exp(-(dist - dist.min(1, keepdims=True)) / A(.075, .070, .045, .035, .085, .050, .035))
    w[:, 2] *= ramp(-q[:, 2], -1.10, -.80)
    w[:, 5] *= ramp(-q[:, 2], -1.05, -.74)
    w[:, 3] *= ramp(-q[:, 2], -.52, -.34)
    w[:, 6] *= ramp(-q[:, 2], -.54, -.36)
    w /= w.sum(1, keepdims=True)
    y = q[:, 1]
    along = kit.chain(-y, [("Tail4", 0, 0), ("Tail3", -2.52, .16), ("Tail2", -2.14, .2), ("Tail1", -1.66, .22), ("Pelvis", -1.16, .28),
                           ("Spine", -.24, .32), ("Chest", .36, .28), ("Neck", 1.02, .18), ("Skull", 1.44, .12)])
    full = np.zeros((len(p), len(NAMES)))
    for bone, v in along.items():
        full[:, NAMES.index(bone)] += v * w[:, 0]
    low = 1 - ramp(q[:, 2], .10, .20)
    digit, toe = low * ramp(-y, .82, .92), low * ramp(-y, -.56, -.46)
    split = {"Arm": w[:, 1], "Forearm": w[:, 2], "Hand": w[:, 3] * (1 - digit), "Digit": w[:, 3] * digit,
             "Thigh": w[:, 4], "Shin": w[:, 5], "Foot": w[:, 6] * (1 - toe), "Toe": w[:, 6] * toe}
    for bone, v in split.items():
        for s, m in ((".L", left), (".R", ~left)):
            full[:, NAMES.index(bone + s)] += v * m
    return full


kit.skin = skin


def only(bone):
    w = np.zeros(len(NAMES))
    w[NAMES.index(bone)] = 1
    return w


# ---------------------------------------------------------------- paint
INK, NIGHT, DUSK = map(rgb, ("17161f", "232337", "323a58"))
SLATE, STEEL, MIST = map(rgb, ("4c5a80", "7184a3", "a3b1bf"))
ASH, CREAM, IVORY, BONE = map(rgb, ("cfc8b4", "f3e6c4", "fff1cf", "d9b98a"))
WINE, ROSE, BLUSH, PETAL = map(rgb, ("5c1638", "a31d48", "cb3f66", "ea8a96"))
AMBER = rgb("ffc04a")
wave = lambda u, *k: sum(a * np.sin(u * f + o) for a, f, o in k)


def paint_body(p, n, occl):
    """Side view paint in rest space. Broad storm-cloud bands with round scutes on top."""
    x, u, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    c = np.empty((len(p), 3))
    def lay(mask, color, a=1.):
        c[mask] = c[mask] * (1 - a) + np.asarray(color) * a
    def ring(a, b, s, color, core, mask, k=.8):
        if u[0] - s < a < u[-1] + s:
            r = np.hypot(u - a, z - b)
            lay((r < s) & mask, color, k)
            lay((r < s * .55) & mask, core, k)
    r = np.random.default_rng(6)
    c[:] = SLATE
    d = parts(np.stack([x, u, z], -1))
    limb = np.minimum(np.minimum(np.minimum(d["arm"], d["fore"]), d["hand"]), np.minimum(np.minimum(d["thigh"], d["shin"]), d["foot"]))
    trunk = np.minimum(d["core"], np.minimum(d["tail"], d["head"])) < limb + .01
    # Storm above, mist below. Both edges billow.
    back = np.interp(u, [-1.6, -.9, -.3, .3, .9, 1.4, 2.0, 2.9], [1.62, 1.64, 1.62, 1.66, 1.68, 1.42, 1.10, .80]) \
        + .055 * np.abs(np.sin(u * 5.2 + .4)) - .03 + wave(u, (.014, 23, 1))
    lay(z > back - .13, DUSK, .55)
    lay(z > back, DUSK)
    lay(z > back + .16, NIGHT, .75)
    pale = np.interp(u, [-1.6, -1.1, -.6, -.1, .4, .9, 1.3, 1.8, 2.4, 2.9], [1.26, 1.08, .98, .96, .96, 1.06, 1.17, 1.02, .87, .75]) \
        + .05 * np.abs(np.sin(u * 5.6 + 1.2)) - .02 + wave(u, (.012, 27, 0))
    lay((z < pale + .15) & trunk, STEEL)
    lay((z < pale + .03) & trunk, MIST)
    lay((z < pale - .09) & trunk, ASH)
    # The belly is on show when it rolls over. Warm, freckled and crossed by wide soft scales.
    under = trunk & (n[:, 2] < -.35) & (z < pale) & (u > -1.25) & (u < 1.25)
    lay(under & (x < .62 + .05 * np.sin(u * 9)), CREAM)
    tummy = np.hypot((u + .02) / .82, x / .44) + .035 * np.sin(np.arctan2(x, u) * 9)
    lay(under & (tummy < 1), rgb("f6c9a4"))
    lay(under & (tummy < .66), rgb("f8b695"))
    lay(under & (np.abs((u * 6.2 + .35 * x * x * 6) % 1 - .5) < .045) & (x < .58), BONE, .75)
    for i in range(26):
        a, b = r.uniform(-.95, .95), r.uniform(.10, .60)
        lay(under & (np.hypot(u - a, x - b) < r.uniform(.012, .026)), (BLUSH, BONE)[i % 2], .75)
    # Bolts of night run down from the spine.
    for i, at in enumerate((-.86, -.46, -.05, .36, .76, 1.12, 1.44, 1.74)):
        reach = back - (.34 if i % 2 else .22) * (1 if at < 1 else .7)
        k = np.abs(u - at - (z - 1.7) * -.22 - .02 * np.sin(z * 22 + i))
        lay((k < .075 * ramp(z, reach, reach + .5)) & (z > reach) & trunk, NIGHT, .85)
    for i, at in enumerate((2.02, 2.22, 2.40, 2.56, 2.72)):
        lay(np.abs(u - at + (z - .9) * .4) < .050 - .005 * i, NIGHT if i % 2 == 0 else BLUSH)
    lay(u > 2.80, NIGHT)
    # Round scutes, each in a ring of small scales, spaced as on the fossil hide.
    for i in range(46):
        a, b = -1.05 + (i * .618 % 1) * 2.9, 1.0 + (i * .755 % 1) * .72
        s = r.uniform(.026, .052)
        dark = b > np.interp(a, [-1, .9, 1.9], [1.62, 1.66, 1.2])
        ring(a, b, s, SLATE if dark else DUSK, STEEL if dark else MIST, (z > pale) | ~trunk)
    for i in range(520):
        a, b, s = r.uniform(-1.2, 2.2), r.uniform(.5, 1.9), r.uniform(.007, .015)
        if u[0] - s < a < u[-1] + s:
            lay((np.hypot(u - a, z - b) < s) & ((z > pale + .03) | ~trunk), (STEEL, DUSK, MIST, NIGHT)[i % 4], .6)
    # Shoulder and haunch planes, then dark stockings with creased knees.
    for key, (a, b), s in (("arm", (-.62, 1.10), .20), ("thigh", (.56, 1.20), .30)):
        m = (d[key] < np.minimum(np.minimum(d["core"], d["fore"]), d["shin"]) + .02)
        blot = np.hypot(u - a, (z - b) * .85) / s + wave(np.arctan2(z - b, u - a), (.07, 5, .5))
        lay(m & (blot < 1), STEEL, .75)
        lay(m & (blot < .62), MIST, .55)
    leg = np.minimum(np.minimum(d["fore"], d["hand"]), np.minimum(d["shin"], d["foot"])) < np.minimum(trunk * 9., np.minimum(d["arm"], d["thigh"])) + .02
    leg &= np.minimum(np.minimum(d["fore"], d["hand"]), np.minimum(d["shin"], d["foot"])) < d["core"] - .05
    lay(leg & (z < .80 + .035 * np.sin(u * 26)), DUSK)
    lay(leg & (z < .50 + .03 * np.sin(u * 31 + 1)), NIGHT)
    for h in (.60, .67, .74, .81):
        lay(leg & (np.abs(z - h - .035 * np.sin(u * 7)) < .009) & (z > .5), INK, .8)
    for h in (.17, .23, .29, .36, .43):
        lay(leg & (np.abs(z - h - .012 * np.sin(u * 19)) < .008), DUSK)
    # Soles, with a broad pad and three toes.
    sole = (n[:, 2] < -.8) & (z < .05)
    for cx, cy in ((.605, -.80), (.555, .58)):
        near = sole & (np.abs(u - cy) < .35)
        lay(near, STEEL)
        lay(near & (np.hypot((x - cx) / .115, (u - cy - .02) / .10) < 1), PETAL)
        for dx in (-.105, 0, .105):
            lay(near & (np.hypot(x - cx - dx, u - cy + .185 - abs(dx) * .35) < .042), PETAL)
    c *= (1 - (.42 - .22 * under) * occl)[:, None]
    if u[0] > -1.2:
        return np.clip(c, 0, 1)

    # ------------------------------------------------ face
    f = (d["head"] < d["core"] + .02) & (u < -1.40)
    lay(f, SLATE)
    lay(f & (z > 1.60 + .25 * (u + 2.0) + .02 * np.sin(u * 22)), DUSK)
    low = lip(u) + np.interp(u, [-2.6, -2.2, -1.9, -1.6], [.06, .13, .16, .30])
    lay(f & (z < low + .05 + .02 * np.sin(u * 19)), STEEL)
    lay(f & (z < low + .018 * np.sin(u * 19 + .6)), CREAM)
    lay(f & (z < low - .11), ASH)
    lay(f & (np.hypot(u + 1.60, z - 1.11) < .10), BONE)                       # cheek spike
    # A blush runs from the frill, through the eye and down the muzzle.
    q, w = u - EYE[0], z - EYE[1]
    band = np.interp(u, [-2.42, -2.25, -2.05, -1.8, -1.45], [.0, .045, .10, .135, .22])
    mid = np.interp(u, [-2.42, -2.05, -1.8, -1.45], [1.36, 1.54, 1.55, 1.56])
    lay(f & (np.abs(z - mid) < band + .012 * np.sin(u * 40)) & (x > .06), WINE)
    lay(f & (np.abs(z - mid) < band * .72 + .01 * np.sin(u * 40)) & (x > .06), ROSE)
    lay(f & (np.abs(z - mid - .02) < band * .25) & (u > -1.88), BLUSH)
    for i in range(16):
        a, b = r.uniform(-2.35, -1.7), r.uniform(1.20, 1.45)
        lay(f & (np.hypot(u - a, z - b) < r.uniform(.008, .017)), (SLATE, WINE)[i % 2], .8)
    # The bill, ivory at the edge and dusk on the ridge.
    edge = -2.40 + .22 * (z - 1.2) + .008 * np.sin(z * 70)
    bill = f & (u < edge)
    lay(bill, BONE)
    lay(bill & (z > 1.20 + .3 * (u + 2.55)), DUSK)
    lay(bill & (z > 1.27 + .3 * (u + 2.55)), NIGHT)
    lay(bill & (u < -2.655), IVORY)
    lay(f & (np.abs(u - edge) < .011), INK)
    lay(f & (np.hypot((u + 2.36) / 1.35, (z - 1.335 - .3 * (u + 2.36))) < .030) & (x > .04), INK)
    # Small, steady and heavy lidded.
    ball = np.hypot(q, w * 1.10)
    e = f & (x > .12)
    lay(e & (ball < .098), INK)
    lay(e & (ball < .072), rgb("d98324"))
    lay(e & (ball < .072) & (w < .008), AMBER)
    lay(e & (np.hypot(q * 1.15, w) < .038), INK)
    lay(e & (np.hypot(q + .020, w - .020) < .015), IVORY)
    lay(e & (np.abs(w - .070 + q * .10) < .022) & (np.abs(q) < .105), NIGHT)     # lowered lid
    smile = lip(u) + np.interp(u, [-2.1, -1.95, -1.84], [0, .012, .055])
    lay(f & (np.abs(z - smile) < np.interp(u, [-2.6, -1.84], [.014, .005])) & (u < -1.84) & (u > -2.63), INK)
    lay(f & (n[:, 2] < -.6) & (z < lip(u) + .02) & (u < -1.9) & (u > -2.6), rgb("5c2439"))
    return np.clip(c, 0, 1)


def paint_jaw(p, n, occl):
    u, z = p[:, 1], p[:, 2]
    top = lip(u) - .008
    c = np.empty((len(p), 3))
    c[:] = CREAM
    c[z < top - .10] = ASH
    c[u < -2.34] = BONE
    c[z > top - .013] = INK
    c[(n[:, 2] > .8) & (z > top - .013)] = rgb("a9434f")
    return c * (1 - .3 * occl)[:, None]


def paint_frill(a, r, front):
    """A wild rose from the front, with an eyespot on each side. Plain dusk behind."""
    s = r / rim(a)
    x, y = r * np.sin(a), r * np.cos(a)
    c = np.empty(a.shape + (3,))
    def lay(mask, color, k=1.):
        c[mask] = c[mask] * (1 - k) + np.asarray(color) * k
    petal = np.abs(((a / SPAN * (THORNS - .5)) + .5) % 1 - .5) * 2         # 0 under each thorn
    if not front:
        c[:] = DUSK
        lay(s < .62 + .08 * petal, NIGHT)
        lay((petal < .20 * (1.1 - s)) & (s > .35), SLATE)
        lay(s > .84 + .05 * petal, WINE)
        lay(s > .925 + .03 * petal, ROSE)
        return c
    c[:] = ROSE
    drift = wave(s, (.05, 9, 0), (.02, 23, 1)) * np.sign(np.sin(a * 7))
    fold = np.abs(((a / SPAN * (THORNS - .5)) + drift) % 1 - .5) * 2       # 1 along the middle of a petal
    fold = 1 - fold
    lay(s > .84 - .10 * (1 - petal) ** 2, WINE)               # each petal darkens toward its edge
    lay((fold > .93 - .16 * s) & (s > .50), WINE)
    lay((np.abs(fold - .45) < .06 * (.86 - s)) & (s > .40), BLUSH)
    lay(s > .945 + .02 * petal, CREAM)
    heart = .50 - .20 * fold + .03 * np.sin(a * 11)
    lay(s < heart + .09, BLUSH)
    lay(s < heart, PETAL)
    lay(s < heart - .13, CREAM)
    lay(s < .27 + .03 * petal, SLATE)
    # The false eyes.
    k = np.hypot(x - .56, y - .47)
    turn = np.arctan2(y - .47, x - .56)
    lay(k < .245 + .012 * np.sin(turn * 9), WINE)
    lay(k < .205, CREAM)
    lay(k < .165, AMBER)
    lay(k < .125, INK)
    lay(np.hypot(x - .60, y - .53) < .036, IVORY)
    return c


# ---------------------------------------------------------------- frill, horns and nails
TILES = ("brow", "thorn", "nail", "scute", "lid", "tongue")
SHEET = (STRIP - ROW)


def tile_art(name, w, h):
    v, u = np.meshgrid((np.arange(h) + .5) / h, (np.arange(w) + .5) / w, indexing="ij")
    img = np.empty((h, w, 3))
    if name == "brow":
        img[:] = CREAM
        img[(u > .62)] = BONE
        img[(np.abs(u - .30) < .07)] = IVORY
        for at in (.09, .16, .24, .33):
            img[np.abs(v - at - .02 * np.sin(u * 6)) < .014] = BONE if at > .2 else STEEL
        img[v < .05] = STEEL
        img[v > .70 + .05 * np.sin(u * 13)] = SLATE
        img[v > .80 + .04 * np.sin(u * 13)] = NIGHT
    elif name == "thorn":
        img[:] = CREAM
        img[u > .60] = BONE
        img[v < .18] = WINE
        img[v > .82] = IVORY
    elif name == "nail":
        img[:] = BONE
        img[u < .5] = CREAM
        img[v < .2] = STEEL
    elif name == "scute":
        img[:] = SLATE
        img[u < .5] = STEEL
        img[v > .55] = MIST
        img[v < .2] = NIGHT
    elif name == "tongue":
        img[:] = rgb("e08278")
        img[np.abs(u - .5) < .05] = rgb("c95e60")
    else:
        img[:] = ROSE
        img[v > .60 + .1 * np.cos((u - .5) * 5)] = WINE
        arc = .32 + 1.1 * (u - .5) ** 2
        img[np.abs(v - arc) < .055] = INK
    return img


class Build(kit.Build):
    def tile(self, name, u, v):
        i, k = TILES.index(name), len(TILES)
        return np.stack([(i + .05 + .9 * u) / k, 1 - ROW + ROW * (.04 + .92 * v)], -1)


def frill(out, atlas):
    """Two sheets closed at the rim. Both halves share one half of paint."""
    h, half = int(SIZE * SHEET), SIZE // 2
    base = SIZE - int(SIZE * STRIP)
    for i, front in enumerate((True, False)):
        taps = [(.5, .5)] if kit.DRAFT else [(.25, .25), (.75, .25), (.25, .75), (.75, .75)]
        c = 0
        for du, dv in taps:
            v, u = np.meshgrid((np.arange(h) + dv) / h, (np.arange(half) + du) / half, indexing="ij")
            a = np.clip((u - .01) / .98, 0, 1) * SPAN
            c = c + paint_frill(a, (INNER + (1 - INNER) * np.clip((v - .02) / .96, 0, 1)) * rim(a), front) / len(taps)
        atlas[base:base + h, i * half:(i + 1) * half] = c
    cols, stops = 73, A(0, .2, .42, .62, .78, .89, .96, 1)
    a = np.linspace(-SPAN, SPAN, cols)
    for i, face in enumerate((1, -1)):
        s = np.repeat(stops[:, None], cols, 1)
        aa = np.repeat(a[None], len(stops), 0)
        r = (INNER + (1 - INNER) * s) * rim(aa)
        thick = np.interp(stops, [0, .5, .9, .96, 1], [.075, .045, .040, .032, 0])[:, None] * np.ones((1, cols))
        def at(aa, r):
            return shell(aa, r, face * thick)
        p = at(aa, r)
        # A gentle ripple gives each petal its own plane of light.
        da, dr = at(aa + .02, r) - at(aa - .02, r), at(aa, r + .02) - at(aa, r - .02)
        n = unit(np.cross(da, dr))
        n *= np.sign((n * OUT_).sum(-1, keepdims=True)) * face
        if face > 0:
            # The paint shader adds its gold rim to anything that faces back towards
            # the sun, and this dish leans back. Shade it as an upright shallow bowl.
            n = unit(np.stack([.5 * np.tanh(p[..., 0] / .3), -np.ones_like(r), -.2 * np.ones_like(r)], -1))
        ripple = np.sin(aa / SPAN * pi * (THORNS - .5) * 2) * (.13 if face > 0 else .30) * s
        n = unit(n + ripple[..., None] * unit(da) * face + ((s > .97) * .8)[..., None] * unit(dr))
        uv = np.stack([(i + .01 + .98 * np.abs(aa) / SPAN) / 2, 1 - STRIP + SHEET * (.02 + .96 * s)], -1)
        ink = np.interp(stops, [0, .3, .8, 1], [0, .3, .55, .60])[:, None] * np.ones((1, cols))
        t = []
        for j in range(len(stops) - 1):
            for k in range(cols - 1):
                q = j * cols + k
                t += [(q, q + 1, q + cols), (q + 1, q + cols + 1, q + cols)]
        v, n, t = p.reshape(-1, 3), n.reshape(-1, 3), np.array(t)
        flip = (np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]) * n[t].sum(1)).sum(1) < 0
        t[flip] = t[flip][:, ::-1]
        out.add(v, n, uv.reshape(-1, 2), ink.ravel(), np.repeat(only("Skull")[None], len(v), 0), t)
    # One thorn on each petal.
    t = np.linspace(0, 1, 5)[:, None]
    for i in range(-THORNS + 1, THORNS):
        a = np.array(i / (THORNS - .5) * SPAN)
        root, inner = shell(a, rim(a) * .95), shell(a, rim(a) * .75)
        d = unit(root - inner)
        size = np.interp(abs(i), [0, 3, THORNS - 1], [.27, .24, .13]) * (1.0 if i % 2 else .82)
        line = root + d * size * t + OUT_ * .05 * t ** 2 * size / .2
        wide = np.interp(abs(i), [0, 3, THORNS - 1], [.115, .11, .075])
        f = A(1, .92, .70, .40, 0)
        kit.horn(out, line, wide * f, .050 * f, OUT_, "thorn", only("Skull"), (.45, .18), 6)


def surface(origin, direction, far=1.6):
    return kit.hit(origin, direction, far)


def details(out):
    for m, s in ((1, ".L"), (-1, ".R")):
        k = A(m, 1, 1)
        # Brow horns leave steeply, level off, then lift at the point.
        t = np.linspace(0, 1, 10)[:, None]
        line = A(.225, -1.93, 1.76) + A(.20, -1.12, .62) * t + A(.10, 0, -.34) * np.sin(pi * t) * .5 + A(.02, -.04, .22) * t ** 3
        f = np.interp(t[:, 0], [0, .12, .5, .8, 1], [1.08, .92, .66, .36, 0])
        kit.horn(out, line * k, .128 * f, .128 * f, A(0, 0, 1), "brow", only("Skull"), (.62, .25), 8)
        t = np.linspace(0, 1, 4)[:, None]
        f = A(1, .9, .6, 0)
        line = A(.44, -1.61, 1.14) + A(.17, .08, -.17) * t
        kit.horn(out, line * k, .070 * f, .060 * f, A(0, 0, 1), "thorn", only("Skull"), (.4, .2), 6)
        for x, y, z, bone in ((.49, -.985, .085, "Digit"), (.605, -1.005, .09, "Digit"), (.72, -.965, .085, "Digit"),
                              (.44, .345, .09, "Toe"), (.555, .315, .095, "Toe"), (.67, .35, .09, "Toe")):
            away = unit(A((x - (.605 if y < 0 else .555)) * 1.6, -1, 0))
            line = A(x, y, z) - away * .03 + (away * .115 + A(0, 0, -.045)) * t
            kit.horn(out, line * k, .062 * A(1, .95, .7, 0), .062 * A(1, .85, .55, 0), A(0, 0, 1), "nail", only(bone + s), (.35, .15), 6)
        lid(out, k, s)
    t = np.linspace(0, 1, 6)[:, None]
    f = np.interp(t[:, 0], [0, .3, .7, 1], [1.05, .85, .5, 0])
    line = A(0, -2.375, 1.43) + A(0, -.09, .30) * t + A(0, -.10, 0) * t ** 2
    kit.horn(out, line, .085 * f, .105 * f, A(0, 1, 0), "brow", only("Skull"), (.5, .2), 8)
    # The tongue lies along the jaw until it is let out.
    t = np.linspace(0, 1, 6)[:, None]
    f = A(.8, 1, 1.05, 1, .8, 0)
    kit.horn(out, A(0, -1.98, 1.165) + A(0, -.46, -.085) * t, .070 * f, .018 * f, A(0, 0, 1), "tongue", only("Tongue"), (.15, .1), 6)
    # Blunt scutes down the spine, with a gap for the saddle.
    for i, y in enumerate((*np.arange(.80, 2.6, .20),)):
        p = surface((0, y, float(np.interp(y, [-1, 1.1, 1.7, 2.2, 2.8], [1.4, 1.4, 1.16, .94, .78]))), (0, .12, 1), .9)
        size = float(np.interp(y, [-1, .8, 1.2, 2.6], [.9, 1.0, 1.0, .45]))
        t = np.linspace(0, 1, 4)[:, None]
        line = p + A(0, -.02, -.05) + A(0, .12, .17) * t * size
        kit.horn(out, line, .060 * A(1, .85, .55, 0) * size, .13 * A(1, .85, .5, 0) * size, A(0, 1, 0), "scute", tidy(skin(p[None] + A(.001, 0, -.05)))[0], (.4, .2), 6)


def lid(out, k, s):
    """Waits inside the skull. The Lid bone slides it out over the eye."""
    rows, cols = 4, 12
    x = np.linspace(.1, .5, 300)
    at = A(x[np.argmin(np.abs(body(np.stack([x, np.full(300, EYE[0]), np.full(300, EYE[1])], -1))))], *EYE)
    face = gradient(body, at[None], .05)[0]
    over = unit(np.cross(A(0, 0, 1), face)); up = np.cross(face, over)
    v, n, uv = [], [], []
    for i in range(rows + 1):
        for j in range(cols):
            a, b = i / rows * pi * .5, tau * j / cols
            q = over * cos(b) * sin(a) * .108 + up * sin(b) * sin(a) * .098 + face * (cos(a) * .040 - .130)
            v.append((at + q) * k); n.append(unit(over * cos(b) * sin(a) * .5 + up * sin(b) * sin(a) * .5 + face * (cos(a) + .4)) * k)
            uv.append((.5 + .46 * cos(b) * sin(a), .5 + .46 * sin(b) * sin(a)))
    t = [(i * cols + j, (i + 1) * cols + j, i * cols + (j + 1) % cols) for i in range(rows) for j in range(cols)]
    t += [(i * cols + (j + 1) % cols, (i + 1) * cols + j, (i + 1) * cols + (j + 1) % cols) for i in range(rows) for j in range(cols)]
    v, n, t, uv = map(np.array, (v, n, t, uv))
    t = t[np.linalg.norm(np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]), axis=1) > 1e-9]
    flip = (np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]) * n[t].sum(1)).sum(1) < 0
    t[flip] = t[flip][:, ::-1]
    out.add(v, n, out.tile("lid", uv[:, 0], uv[:, 1]), np.full(len(v), .12), np.repeat(only("Lid" + s)[None], len(v), 0), t)


# ---------------------------------------------------------------- tack
def tack(rig):
    """A cloth, two girths and a broad breast collar to push against. All ride the hide's own bind."""
    V, N, T, C, W = [], [], [], [], []
    count = 0
    sea, jade, teal, gold, seam, tan, hide, light_ = map(rgb, ("114046", "146666", "268581", "efa94b", "38202a", "844d33", "5a3327", "ffd98a"))
    def bind(p):
        near = p - body(p)[:, None] * gradient(body, p)
        return tidy(np.mean([kit.relaxed(near + k) for k in (A(0, 0, 0), A(0, .06, 0), A(0, -.06, 0))], 0))
    def sheet(grid, colors, wrap=False):
        nonlocal count
        rows, cols = grid.shape[:2]
        p = grid.reshape(-1, 3)
        V.append(p); N.append(gradient(body, p, .03)); W.append(bind(p))
        for i in range(rows - 1):
            for j in range(cols if wrap else cols - 1):
                a, b = i * cols + j, i * cols + (j + 1) % cols
                T.extend([(a + count, b + count, a + cols + count), (b + count, b + cols + count, a + cols + count)])
                C.extend([colors(i, j)] * 2)
        count += len(p)
    def around(y, a, off):
        q = surface((0, y, 1.38), (sin(a), 0, cos(a)))
        return q + gradient(body, q[None], .03)[0] * off
    ys, angles = np.linspace(-.60, .30, 15), np.radians(np.linspace(-80, 80, 31))
    def cloth(i, j):
        e = min(i, 13 - i, j, 29 - j)
        return seam if e == 0 else gold if e == 1 else light_ if j in (4, 25) else teal if j in (3, 5, 24, 26) else jade
    sheet(np.array([[around(y, a, .015 if i in (0, 14) or j in (0, 30) else .050) for j, a in enumerate(angles)] for i, y in enumerate(ys)]), cloth)
    def patch(points, side, off, color):
        nonlocal count
        p = np.array([around(-.30 + u, side * (1.02 - v / .80), off) for u, v in points])
        V.append(p); N.append(gradient(body, p, .03)); W.append(bind(p))
        for i in range(1, len(p) - 1):
            T.append((count, count + i, count + i + 1)); C.append(color)
        count += len(p)
    kite = lambda x, y, dx, dy, w: [(x, y), (x + dx * .45 - dy * w, y + dy * .45 + dx * w), (x + dx, y + dy), (x + dx * .45 + dy * w, y + dy * .45 - dx * w)]
    for m in (1, -1):
        for size, off, color in ((.170, .062, gold), (.145, .070, sea)):
            patch([(0, 0), (0, size * 1.2), (size, 0), (0, -size * 1.2), (-size, 0), (0, size * 1.2)], m, off, color)
        patch(kite(0, .04, 0, .11, .28), m, .078, light_)
        for i in range(4):
            for q in (1, -1):
                patch(kite(.004 * q, .02 - .030 * i, .072 * q * (1 - .12 * i), .05, .22), m, .078, gold if q > 0 else rgb("d98a3c"))
        patch([(-.005, .05), (.005, .05), (.004, -.14), (-.004, -.14)], m, .081, light_)
    strap = lambda i, j: tan if i == 1 else seam
    for y in (-.34, .16):
        ring = np.linspace(0, tau, 41)[:-1]
        sheet(np.array([[around(y + d, a, o) for a in ring] for d, o in ((-.055, .005), (-.046, .034), (.046, .034), (.055, .005))]), strap, True)
        for a in (radians(103), radians(-103)):
            sheet(np.array([[around(y + d, a + b, o) for b in (-.072, -.055, .055, .072)] for d, o in ((-.076, .015), (-.062, .052), (.062, .052), (.076, .015))]),
                  lambda i, j: gold if i == 1 and j == 1 else rgb("a55524"))
    # The collar crosses the breast between neck and shoulder, then runs back to the cloth.
    def trunk(p):
        k = parts(np.concatenate([np.abs(p[..., :1]), p[..., 1:]], -1))
        return join(join(k["core"], k["arm"], .16), k["thigh"], .2)
    def collar(s, d, off):
        """s runs -1 to 1 around the front of the chest, d up the strap."""
        ang = s * radians(118)
        o = A(0, -.55, .90 + .76 * abs(s) ** 1.8 + d)
        ray = o + np.linspace(0, 1.5, 500)[:, None] * unit(A(sin(ang), -cos(ang), 0))
        q = ray[np.flatnonzero(trunk(ray) < 0)[-1]]
        return q + gradient(trunk, q[None], .05)[0] * off * (1 - .55 * ramp(np.array(abs(s)), .80, .95))
    s = np.linspace(-1, 1, 45)
    sheet(np.array([[collar(k, d, o) for k in s] for d, o in ((-.115, .005), (-.10, .045), (-.075, .055), (.075, .055), (.10, .045), (.115, .005))]),
          lambda i, j: seam if i in (0, 4) else gold if i in (1, 3) or 20 < j < 23 else hide if (j // 2) % 4 else tan)
    v, n, t = np.concatenate(V), np.concatenate(N), np.array(T)
    flip = (np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]) * n[t[:, 0]]).sum(1) < 0
    t[flip] = t[flip][:, ::-1]
    obj = kit.skinned("Blanket", v, n, t, np.concatenate(W), rig)
    kit.pigment(obj, np.array(C))
    print(f"Tack {len(t):,} triangles")


# ---------------------------------------------------------------- assembly
def armature():
    data = bpy.data.armatures.new(RIG)
    rig = bpy.data.objects.new(RIG, data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for n in NAMES:
        b = data.edit_bones.new(n)
        b.head, b.tail = HEAD[n] * SCALE, tail_of(n) * SCALE
        d = unit(tail_of(n) - HEAD[n])
        b.align_roll((0, 0, 1) if abs(d[2]) < .8 else (0, -1, 0))
        if PARENT[n]:
            b.parent = data.edit_bones[PARENT[n]]
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def model():
    detail = lambda p: np.clip(1 - .85 * ramp(-p[:, 1], 1.45, 1.75), 0, 1)
    v, q = kit.nets(body, (0, -2.85, -.06), (1.05, 3.1, 2.25), .023)
    bv, bt, _, bs = kit.reduce(body, v, q, 3700, detail)
    v, q = kit.nets(jaw, (0, -2.75, .85), (.4, -1.5, 1.5), .014)
    jv, jt, _, js = kit.reduce(jaw, v, q, 200)
    bn, jn = light(body, bv, bs), light(jaw, jv, js, .03)
    dense = lambda p: 2.8 if p[1] < -1.75 and p[2] > 1.0 else 1.3 if p[1] < -1.3 else .95
    both = kit.unwrap(np.concatenate([bv, jv]), np.concatenate([bt, jt + len(bv)]), dense)
    buv, juv = both[:len(bt)], both[len(bt):]
    atlas, filled = np.zeros((SIZE, SIZE, 3)) + SLATE, np.zeros((SIZE, SIZE), bool)
    kit.bake(buv, bv, bn, bt, body, paint_body, atlas, filled)
    kit.bake(juv, jv, jn, jt, jaw, paint_jaw, atlas, filled)
    kit.spread(atlas, filled)
    out = Build()
    frill(out, atlas)
    details(out)
    k, h = SIZE // len(TILES), int(SIZE * ROW)
    for i, name in enumerate(TILES):
        atlas[SIZE - h:, i * k:(i + 1) * k] = tile_art(name, k, h)
    image = bpy.data.images.new(RIG, SIZE, SIZE, alpha=False)
    image.pixels.foreach_set(np.concatenate([atlas, np.ones((SIZE, SIZE, 1))], -1).astype(np.float32).ravel())
    image.pack()
    bv, bt, bn, buv = kit.mirror(bv, bt, bn, bs, buv)
    jv, jt, jn, juv = kit.mirror(jv, jt, jn, js, juv)
    ink = 1 - .45 * ramp(-bv[:, 1], 1.5, 2.2) - .30 * ramp(-bv[:, 2], -.5, -.15)
    base, extra = len(bv), len(bv) + len(jv)
    V = np.concatenate([bv, jv] + out.v)
    N = np.concatenate([bn, jn] + out.n)
    T = np.concatenate([bt, jt + base] + [t + extra for t in out.t])
    W = np.concatenate([tidy(relax(skin(bv), bt, 5)), np.repeat(only("Jaw")[None], len(jv), 0)] + out.w)
    K = np.concatenate([ink, np.full(len(jv), .35)] + out.ink)
    loose = np.concatenate(out.uv)
    corner = np.concatenate([buv, juv, loose[np.concatenate(out.t)]])
    rig = armature()
    obj = kit.skinned("Folio", V, N, T, W, rig)
    obj.data.uv_layers.new(name="Paint").data.foreach_set("uv", corner.ravel())
    obj.data.uv_layers.new(name="Line width").data.foreach_set("uv", np.stack([K[T.ravel()], np.zeros(T.size)], -1).ravel())
    obj.data.uv_layers["Paint"].active_render = True
    mat = kit.material(image)
    mat.name = "Thorncrest • enamel"
    obj.data.materials.append(mat)
    if obj.data.validate(verbose=True):
        raise ValueError("Invalid mesh")
    size = np.ptp(V, 0) * SCALE
    print(f"Folio {len(V):,} vertices {len(T):,} triangles. Hide {len(bt):,}. {len(NAMES)} bones")
    print(f"Bind size {size[1]:.2f} m long, {size[0]:.2f} m wide, {size[2]:.2f} m tall. Back {bv[(np.abs(bv[:, 1]) < 1), 2].max() * SCALE:.2f} m")
    return rig


def stage():
    scene = bpy.context.scene.objects
    kit.export("Thorncrest", [scene[RIG], scene["Folio"]], True)
    kit.export("ThorncrestTack", [scene[RIG], scene["Blanket"]], False, "ACTIVE")


def main():
    if not bpy.app.background:
        raise RuntimeError("Run in background mode to keep your editing session open")
    if "--export" in sys.argv:
        if RIG not in bpy.context.scene.objects:
            raise ValueError("Open Models/Thorncrest.blend before --export")
        stage()
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 60
    rig = model()
    import ThorncrestMotion as motion
    motion.animate(rig, HEAD, PARENT, NAMES, SCALE)
    tack(rig)
    kit.OUT.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(kit.OUT / "Thorncrest.blend"), compress=True)
    stage()


if __name__ == "__main__":
    main()
