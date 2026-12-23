"""Author the Quillcrest concept in Blender 4.3, or re-export the edited file.

    blender -b --factory-startup --python-exit-code 1 -P Tools/MakeQuillcrest.py
    blender -b Models/Quillcrest.blend --python-exit-code 1 -P Tools/MakeQuillcrest.py -- --export

Add -- --draft to the first for a quarter-size atlas while shaping the form.

Both paths stage Quillcrest.glb in Builds/Quillcrest. Nothing here writes to
Game/. Axes match MakeMosscrest.py, whose sculpting, unwrapping, painting and
export helpers are reused. The body, bones, colors and quills are new.
"""
import sys
from math import cos, sin, pi, tau, radians
from pathlib import Path
import bpy
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent))
import MakeMosscrest as kit
from MakeMosscrest import A, cone, egg, join, gradient, ramp, rgb, inside, unit, tidy, relax, SIZE, STRIP

SCALE = .50          # sculpted about twice life size, so the shared helpers keep their detail
RIG = "Siskin"
rng = np.random.default_rng(11209)

# ---------------------------------------------------------------- rig
SPINE = [("Pelvis", None, (0, .16, 1.04)), ("Chest", "Pelvis", (0, -.26, 1.06)), ("Neck", "Chest", (0, -.56, 1.20)),
         ("Skull", "Neck", (0, -.80, 1.47)), ("Jaw", "Skull", (0, -.90, 1.42)),
         ("Tail1", "Pelvis", (0, .50, 1.03)), ("Tail2", "Tail1", (0, .84, 1.01)), ("Tail3", "Tail2", (0, 1.18, 1.0)),
         ("Tail4", "Tail3", (0, 1.50, 1.02)),
         # The fan turns on these. Positive pitch raises the quills.
         ("Quill1", "Tail1", (0, .60, 1.20)), ("Quill2", "Tail1", (0, .80, 1.15)), ("Quill3", "Tail2", (0, 1.0, 1.11))]
LIMBS = [("Arm", "Chest", (.27, -.47, .98)), ("Forearm", "Arm", (.37, -.37, .79)), ("Hand", "Forearm", (.33, -.56, .70)),
         ("Thigh", "Pelvis", (.22, .14, 1.0)), ("Shin", "Thigh", (.32, -.14, .66)), ("Foot", "Shin", (.29, .17, .36)),
         ("Toe", "Foot", (.29, .02, .075)), ("Lid", "Skull", (.17, -1.03, 1.625))]
ENDS = {"Skull": (0, -1.36, 1.50), "Jaw": (0, -1.24, 1.37), "Tail4": (0, 1.92, 1.08), "Hand": (.30, -.72, .62), "Toe": (.29, -.27, .05),
        "Lid": (.30, -1.03, 1.625), "Quill1": (0, .75, 1.8), "Quill2": (0, 1.1, 1.8), "Quill3": (0, 1.4, 1.7)}
NEXT = {"Pelvis": "Chest", "Chest": "Neck", "Neck": "Skull", "Tail1": "Tail2", "Tail2": "Tail3", "Tail3": "Tail4", "Arm": "Forearm",
        "Forearm": "Hand", "Thigh": "Shin", "Shin": "Foot", "Foot": "Toe"}
BONES = SPINE + [(n + s, p + s if p in NEXT and p not in ("Chest", "Pelvis") else p, (h[0] * m, h[1], h[2]))
                 for s, m in ((".L", 1), (".R", -1)) for n, p, h in LIMBS]


def exaggerate(p):
    """Turn sensible anatomy into a character. A big head, short legs and a stub of tail.

    Everything is sculpted, painted and dressed first, then pushed through this."""
    p = np.asarray(p, float)
    y, z = p[..., 1], p[..., 2]
    k = 1 + .30 * ramp(-y + (z - 1.35) * .6, .64, .92)[..., None]
    pivot = A(0, -.72, 1.36)
    out = pivot + (p - pivot) * k
    out[..., 1] = np.where(out[..., 1] < 0, out[..., 1] + .13 * ramp(-y, .02, .55), out[..., 1]) - .30 * np.maximum(y - 1.0, 0)
    out[..., 2] -= .13 * ramp(z, .14, .70)
    return out


HEAD = {n: exaggerate(h) for n, p, h in BONES}
PARENT = {n: p for n, p, h in BONES}
NAMES = [b[0] for b in BONES]
kit.NAMES, kit.SCALE, kit.OUT = NAMES, SCALE, kit.ROOT / "Builds" / "Quillcrest"      # skinned() and export() read these
EYE = A(-1.035, 1.625)


def tail_of(n):
    base, side = n.split(".")[0], n[-2:] if "." in n else ""
    if base in ENDS:
        return exaggerate(ENDS[base]) * A(-1 if side == ".R" else 1, 1, 1)
    return HEAD[NEXT[base] + side]


# ---------------------------------------------------------------- sculpt
def lip(y):
    return 1.437 + .06 * (y + 1.1) ** 2


def parts(p):
    core = egg(p, (0, -.10, .965), (.475, .60, .47), -.16)                      # pear belly
    core = join(core, egg(p, (0, .26, 1.0), (.38, .44, .36)), .22)
    core = join(core, cone(p, (0, -.46, 1.12), (0, -.80, 1.48), .245, .185), .20)
    tail = cone(p, (0, .44, 1.02), (0, .95, 1.01), .275, .165)
    tail = join(tail, cone(p, (0, .95, 1.01), (0, 1.48, 1.02), .165, .075), .1)
    tail = join(tail, cone(p, (0, 1.48, 1.02), (0, 1.88, 1.08), .075, .030), .05)
    head = egg(p, (0, -.94, 1.60), (.265, .285, .245))                          # a round skull
    head = join(head, egg(p, (.13, -.98, 1.475), (.135, .19, .095), .1), .10)    # full cheeks
    head = join(head, cone(p, (0, -1.10, 1.575), (0, -1.255, 1.535), .175, .115), .08)
    bill = cone(p, (0, -1.235, 1.555), (0, -1.335, 1.475), .098, .058)            # hooked, deep and narrow
    bill = join(bill, cone(p, (0, -1.335, 1.475), (0, -1.335, 1.405), .055, .018), .05)
    head = join(head, bill, .035)
    head = join(head, egg(p, (.165, -1.02, 1.725), (.08, .13, .045), .15), .06)      # brow
    cut = lip(p[..., 1]) - p[..., 2]
    head = np.where(p[..., 1] < -.93, np.maximum(head, np.where(p[..., 1] > -1.285, cut, -1)), head)
    arm = cone(p, (.25, -.46, 1.0), (.365, -.375, .80), .125, .082)
    fore = cone(p, (.365, -.375, .80), (.335, -.55, .705), .080, .056)
    hand = join(cone(p, (.335, -.55, .70), (.325, -.62, .67), .060, .052), cone(p, (.29, -.62, .665), (.365, -.62, .665), .036, .036), .04)
    thigh = join(egg(p, (.235, .06, .90), (.175, .27, .27), .35), cone(p, (.27, .02, .86), (.32, -.12, .66), .19, .125), .1)
    shin = cone(p, (.32, -.13, .665), (.29, .16, .37), .125, .070)
    foot = cone(p, (.29, .165, .36), (.29, .02, .085), .070, .068)
    toe = join(cone(p, (.29, .03, .075), (.29, -.21, .055), .070, .046), cone(p, (.29, .03, .07), (.385, -.15, .052), .060, .040), .03)
    toe = join(toe, cone(p, (.29, .03, .07), (.195, -.15, .052), .060, .040), .03)
    return dict(core=core, tail=tail, head=head, arm=arm, fore=fore, hand=hand, thigh=thigh, shin=shin, foot=foot, toe=toe)


def body(p):
    p = np.concatenate([np.abs(p[..., :1]), p[..., 1:]], -1)
    d = parts(p)
    out = join(join(d["core"], d["tail"], .22), d["head"], .09)
    out = join(out, join(join(d["arm"], d["fore"], .05), d["hand"], .03), .08)
    out = join(out, join(join(join(d["thigh"], d["shin"], .07), d["foot"], .05), d["toe"], .03), .12)
    return np.maximum(out, .010 - p[..., 2])


def jaw(p):
    p = np.concatenate([np.abs(p[..., :1]), p[..., 1:]], -1)
    d = join(cone(p, (0, -.86, 1.43), (0, -1.225, 1.405), .15, .058), cone(p, (.09, -.96, 1.42), (.03, -1.18, 1.41), .085, .05), .05)
    return np.maximum(d, p[..., 2] - (lip(p[..., 1]) - .006))


def light(f, v, seam, wide=.05):
    """A slightly wider sample keeps toon light in broad planes."""
    n = gradient(f, v, .004) + 1.1 * gradient(f, v, wide)
    n[seam, 0] = 0
    return unit(n)


# ---------------------------------------------------------------- skin
def skin(p):
    side = p[:, 0] < 0
    q = np.abs(p * A(1, 0, 0)) + p * A(0, 1, 1)
    d = parts(q)
    keys = ["arm", "fore", "hand", "thigh", "shin", "foot", "toe"]
    trunk = np.minimum(np.minimum(d["core"], d["tail"]), d["head"])
    dist = np.stack([trunk] + [d[k] for k in keys], -1)
    w = np.exp(-(dist - dist.min(1, keepdims=True)) / A(.035, .030, .022, .018, .040, .026, .020, .016))
    w[:, 5] *= ramp(-q[:, 2], -.86, -.68)
    w[:, 6:] *= ramp(-q[:, 2], -.48, -.36)[:, None]
    w[:, 1:4] *= ramp(-q[:, 1], .22, .32)[:, None]
    w /= w.sum(1, keepdims=True)
    along = kit.chain(-q[:, 1] + .7 * np.maximum(q[:, 2] - 1, 0) * (q[:, 1] < 0),
                      [("Tail4", 0, 0), ("Tail3", -1.50, .12), ("Tail2", -1.18, .14), ("Tail1", -.84, .15), ("Pelvis", -.50, .16),
                       ("Chest", .20, .20), ("Neck", .66, .13), ("Skull", .98, .10)])
    full = np.zeros((len(p), len(NAMES)))
    for bone, v in along.items():
        full[:, NAMES.index(bone)] += v * w[:, 0]
    for i, bone in enumerate(("Arm", "Forearm", "Hand", "Thigh", "Shin", "Foot", "Toe"), 1):
        for k, s in enumerate((".L", ".R")):
            full[:, NAMES.index(bone + s)] += w[:, i] * (side == k)
    return full


# ---------------------------------------------------------------- paint
INK, NIGHT = rgb("17161f"), rgb("2a1d2e")
PLUM, WINE, ROSE, CLAY = map(rgb, ("5b3350", "8a475a", "b9685c", "d68f68"))
APRICOT, SAND, CREAM, CORAL = map(rgb, ("efb27c", "e8c48f", "f7e6bd", "e4583c"))
BILL, STRAW = rgb("dfa548"), rgb("ffdc7e")
wave = lambda u, *k: sum(a * np.sin(u * f + o) for a, f, o in k)


def paint_body(p, n, occl):
    """Side view paint in rest space. Rounded blots, where the Mosscrest has combed hair."""
    x, u, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    c = np.empty((len(p), 3))
    def lay(mask, color, a=1.):
        c[mask] = c[mask] * (1 - a) + np.asarray(color) * a
    def dot(a, b, s, color, mask, k=1., flat=1.):
        if u[0] - s < a < u[-1] + s:
            lay(((u - a) ** 2 + ((z - b) * flat) ** 2 < s * s) & mask, color, k)
    r = np.random.default_rng(4)
    c[:] = ROSE
    d = parts(np.stack([x, u, z], -1))
    limb = np.minimum(np.minimum(np.minimum(d["arm"], d["fore"]), d["hand"]), np.minimum(np.minimum(d["shin"], d["foot"]), np.minimum(d["toe"], d["thigh"])))
    trunk = np.minimum(d["core"], np.minimum(d["tail"], d["head"])) < limb + .012
    # Dark above. The edge dips in lobes between pale bays.
    back = np.interp(u, [-.9, -.6, -.3, .2, .6, 1.0, 1.5, 1.9], [1.50, 1.28, 1.13, 1.10, 1.04, 1.00, 1.0, 1.04]) + wave(u, (.045, 15, 0), (.022, 31, 1))
    lay(z > back - .075, WINE)
    lay(z > back, PLUM)
    lay((z > back + .15) & (u > -.8), NIGHT, .55)
    # Pale below, from the chin to under the tail.
    pale = np.interp(u, [-1.2, -.9, -.62, -.42, -.1, .3, .5, .9, 1.4, 1.8], [1.40, 1.36, 1.16, .99, .87, .84, .90, .92, .97, 1.03]) + wave(u, (.022, 17, 2), (.012, 37, 0))
    lay((z < pale + .055) & trunk, CLAY)
    lay((z < pale) & trunk, SAND)
    lay((z < pale - .07) & trunk & (x < .33), CREAM)
    # Saddles across the back and rings down the tail.
    for i, at in enumerate((-.34, -.08, .20, .47)):
        k = np.abs(u - at - (z - 1.2) * .25)
        lay((k < .060 * ramp(z, back - .10, back + .12)) & (z > back - .10) & trunk, INK, .55)
    for i, at in enumerate((1.20, 1.37, 1.53, 1.68, 1.80)):
        lay(np.abs(u - at) < .040 - .004 * i, STRAW if i % 2 else NIGHT)
    # Pebbled hide, bigger along the flank.
    for i in range(420):
        a, b = r.uniform(-.75, 1.15), r.uniform(.45, 1.45)
        s = r.uniform(.006, .017)
        dot(a, b, s, [APRICOT, CLAY, NIGHT, WINE][r.choice(4, p=[.30, .30, .15, .25])], ~(trunk & (z < pale + .02)), .75)
    for i in range(12):         # the dark shoulder spots seen on the fossil
        a, b = -.50 + r.uniform(-.13, .13), 1.03 + r.uniform(-.13, .10)
        dot(a, b, r.uniform(.016, .030), NIGHT, trunk & (x > .16))
    # Barred shins, slate feet.
    leg = d["thigh"] > np.minimum(d["shin"], d["foot"])
    shank = (np.minimum(np.minimum(d["shin"], d["foot"]), d["toe"]) < np.minimum(trunk * 9., d["thigh"])) & (z < .74) & (u > -.4)
    lay(shank & leg & (np.abs((z * 9.5) % 1 - .5) < .20) & (z > .36), PLUM)
    lay(shank & (z < .34 + .02 * np.sin(u * 40)), PLUM)
    lay(shank & (z < .34) & (np.abs((z * 17 - u * 3) % 1 - .5) < .08), WINE)
    lay((d["toe"] < .02) & (z < .15) & (np.abs((u * 15) % 1 - .5) < .09), WINE)
    lay(np.minimum(d["fore"], d["hand"]) < np.minimum(d["arm"], .02), WINE)
    lay(d["hand"] < np.minimum(d["fore"], .02), PLUM)
    lay((d["thigh"] < np.minimum(d["core"], d["shin"]) + .01) & (((u - .06) / .19) ** 2 + ((z - .90) / .16) ** 2 < 1 + wave(np.arctan2(z - .9, u), (.12, 5, 0))), CLAY)
    lay((d["thigh"] < np.minimum(d["core"], d["shin"]) + .01) & (((u - .03) / .12) ** 2 + ((z - .93) / .09) ** 2 < 1), APRICOT)
    c *= (1 - .40 * occl)[:, None]
    if u[0] > -.6:
        return np.clip(c, 0, 1)

    # ------------------------------------------------ face
    f = (d["head"] < d["core"] + .02) & (u < -.70)
    lay(f, PLUM)
    cheek = f & (((u + 1.03) / .235) ** 2 + ((z - 1.50) / .155) ** 2 < 1 + wave(np.arctan2(z - 1.5, u + 1.03), (.07, 7, 1)))
    lay(cheek, CREAM)
    lay(cheek & (z < 1.455), SAND)
    q, w = u - EYE[0], z - EYE[1]
    patch = f & (x > .08) & ((q / .150) ** 2 + ((w + .008) / .122) ** 2 < 1 + wave(np.arctan2(w, q), (.10, 6, .6)))
    lay(patch, CORAL)
    lay(f & (x > .08) & ((q / .165) ** 2 + ((w - .10) / .035) ** 2 < 1), WINE)
    for i, (a, b) in enumerate(((-.86, 1.47), (-.90, 1.43), (-.94, 1.475), (-1.10, 1.47), (-1.14, 1.50), (-1.07, 1.505))):
        dot(a, b, .010 + .003 * (i % 2), CLAY, f)
    crown = f & (z > 1.755 + .02 * np.sin(u * 30))
    lay(crown, NIGHT)
    for a, b, s in ((-.80, 1.70, .022), (-.76, 1.63, .018), (-.84, 1.76, .02), (-.74, 1.56, .014)):
        dot(a, b, s, WINE, f)
    # Bill, darker toward the hook.
    edge = -1.215 + .30 * (z - 1.50) + .006 * np.sin(z * 90)
    bill = f & (u < edge)
    lay(bill, BILL)
    lay(bill & (z > 1.565), STRAW)
    lay(bill & (u < -1.305) & (z < 1.50), rgb("8f5a34"))
    lay(f & (np.abs(u - edge) < .009), NIGHT)
    lay(f & (np.hypot((u + 1.245) / 1.3, z - 1.60) < .020) & (x > .03), INK)
    # A big round eye does most of the acting.
    ring = np.hypot(q, w * 1.04)
    e = f & (x > .08)
    lay(e & (ring < .100), INK)
    lay(e & (ring < .084), rgb("d98324"))
    lay(e & (ring < .084) & (w < .012), rgb("ffc04a"))
    lay(e & (np.hypot(q, w) < .054), INK)
    lay(e & (np.hypot(q + .022, w - .024) < .019), rgb("fffbe8"))
    lay(e & (np.hypot(q - .020, w + .022) < .009), rgb("ffd98a"))
    smile = lip(u) + np.interp(u, [-1.0, -.93, -.86], [0, .012, .058])
    lay(f & (np.abs(z - smile) < np.interp(u, [-1.28, -.86], [.011, .004])) & (u < -.86) & (u > -1.30), INK)
    lay(f & (n[:, 2] < -.6) & (z < lip(u) + .015) & (u < -.95) & (u > -1.285), rgb("6d2c3c"))
    return np.clip(c, 0, 1)


def paint_jaw(p, n, occl):
    u, z = p[:, 1], p[:, 2]
    top = lip(u) - .006
    c = np.empty((len(p), 3))
    c[:] = CREAM
    c[z < 1.36] = SAND
    c[u < -1.13 + .3 * (z - 1.4)] = BILL
    c[u < -1.225] = rgb("8f5a34")
    c[z > top - .010] = INK
    c[(n[:, 2] > .8) & (z > top - .010)] = rgb("d3626a")
    return c * (1 - .3 * occl)[:, None]


# ---------------------------------------------------------------- quills, horns and claws
TILES = ("quill", "dusk", "horn", "claw", "lid")


def tile_art(name, w, h):
    v, u = np.meshgrid((np.arange(h) + .5) / h, (np.arange(w) + .5) / w, indexing="ij")
    img = np.empty((h, w, 3))
    if name in ("quill", "dusk"):
        img[:] = STRAW if name == "quill" else SAND
        img[u > .66] = BILL if name == "quill" else CLAY
        for lo, hi, tone in ((0, .13, PLUM), (.44, .54, WINE), (.72, .80, WINE)) if name == "quill" else ((0, .24, PLUM), (.52, .66, NIGHT)):
            img[(v > lo) & (v < hi)] = tone
        img[v > (.86 if name == "quill" else .84)] = CORAL if name == "quill" else CREAM
        img[(np.abs(u - .30) < .07) & (v > .76) & (v < .86)] = CREAM
    elif name == "horn":
        img[:] = BILL
        img[v < .22] = CLAY
        img[(u < .50) & (v > .22)] = SAND
        img[v > .80] = rgb("8f5a34")
        img[(np.abs(v - .40) < .025) | (np.abs(v - .58) < .02)] = CLAY
    elif name == "claw":
        img[:] = NIGHT
        img[np.abs(u - .35) < .12] = rgb("5d4a5c")
    else:       # a closed eye, upside down in v like the dome that wears it
        img[:] = CORAL
        img[v > .62 + .1 * np.cos((u - .5) * 5)] = WINE
        arc = .34 + .55 * (u - .5) ** 2 * 2
        img[np.abs(v - arc) < .050] = INK
        for k in (.22, .40, .60, .78):
            img[(np.abs(u - k - (v - .3) * (.5 - k)) < .022) & (v < arc[0][int(k * w)]) & (v > arc[0][int(k * w)] - .13)] = INK
    return img


class Build(kit.Build):
    def tile(self, name, u, v):
        i, k = TILES.index(name), len(TILES)
        return np.stack([(i + .05 + .9 * u) / k, 1 - STRIP + STRIP * (.04 + .92 * v)], -1)


def only(bone):
    w = np.zeros(len(NAMES))
    w[NAMES.index(bone)] = 1
    return w


def quills(out):
    """Four staggered rows. Few and thick, so the bands still read across a meadow."""
    r = np.random.default_rng(12)
    count = 0
    for i, y in enumerate(np.linspace(.48, 1.10, 9)):
        s = (y - .48) / .62
        xs = (-.55, 0, .55) if i % 2 else (-.85, -.29, .29, .85)
        for a in xs:
            a = a * (.80 - .2 * s) + r.uniform(-.05, .05)
            p = np.stack([A(sin(a) * k, y, 1.02 + cos(a) * k) for k in np.linspace(.05, .45, 81)])
            root = p[np.argmin(np.abs(body(p)))]
            length = np.interp(s, [0, .3, .7, 1], [.70, 1.0, .98, .70]) * r.uniform(.86, 1.12) * (1 - .22 * abs(a))
            lean = .10 + .80 * s + r.uniform(-.09, .09)              # fans from upright to swept back
            d = unit(A(sin(a) * .85, sin(lean), cos(lean)))
            t = np.linspace(0, 1, 6)[:, None]
            line = root - d * .035 + d * length * t + A(0, .20 * length, -.10 * length) * t ** 2.2
            wide = .042 * A(.75, 1, .95, .8, .5, 0)
            bone = "Quill1" if s < .34 else "Quill2" if s < .68 else "Quill3"
            kit.horn(out, line, wide, wide * .8, A(1, 0, 0), "quill" if count % 5 else "dusk", only(bone), (.32, .12), 4)
            count += 1
    for a in (-.55, 0, .55):                    # a last few at the tip
        d = unit(A(a * .5, 1, .30 - abs(a) * .5))
        line = A(0, 1.84, 1.075) + d * .36 * t + A(0, 0, .04) * t ** 2
        kit.horn(out, line, wide * .8, wide * .7, A(1, 0, 0), "quill", only("Tail4"), (.32, .12), 4)
    print(f"{count + 3} quills")


def details(out):
    for m, s in ((1, ".L"), (-1, ".R")):
        k = A(m, 1, 1)
        t = np.linspace(0, 1, 6)[:, None]
        # Cheek horns, blunt and a little too big.
        line = A(.17, -.90, 1.485) + A(.31, .02, .0) * t + A(.0, .15, -.09) * t ** 2
        f = A(1, .95, .82, .62, .36, 0)
        kit.horn(out, line * k, .090 * f, .076 * f, A(0, 0, 1), "horn", only("Skull"), (.45, .2), 6)
        for (a, b), l in zip(((.29, -.235), (.402, -.172), (.178, -.172)), (.085, .07, .07)):
            d = A(a - .29, b - .03, 0) / np.hypot(a - .29, b - .03)
            t5 = np.linspace(0, 1, 4)[:, None]
            kit.horn(out, (A(a, b, .062) + d * l * t5 + A(0, 0, -.045) * t5 ** 2) * k, .030 * A(1, .9, .6, 0), .026 * A(1, .9, .6, 0), A(0, 0, 1), "claw", only("Toe" + s), (.3, .15), 5)
        for a in (.292, .328, .364):
            t5 = np.linspace(0, 1, 4)[:, None]
            kit.horn(out, (A(a, -.645, .662) + A((a - .328) * .5, -.075, -.01) * t5 + A(0, 0, -.03) * t5 ** 2) * k, .017 * A(1, .9, .6, 0), .016 * A(1, .9, .6, 0), A(0, 0, 1), "claw", only("Hand" + s), (.25, .12), 4)
        # Eyelids wait inside the skull. The Lid bone slides them out over the eye.
        rows, cols = 4, 12
        at = A(.0, EYE[0], EYE[1])
        x = np.linspace(.1, .4, 200)
        at[0] = x[np.argmin(np.abs(body(np.stack([x, np.full(200, EYE[0]), np.full(200, EYE[1])], -1))))]
        face = gradient(body, at[None], .05)[0]
        over = unit(np.cross(A(0, 0, 1), face)); up = np.cross(face, over)
        v, n, uv = [], [], []
        for i in range(rows + 1):
            for j in range(cols):
                a, b = i / rows * pi * .5, tau * j / cols
                q = over * cos(b) * sin(a) * .108 + up * sin(b) * sin(a) * .105 + face * (cos(a) * .042 - .115)
                v.append((at + q) * k); n.append(unit(over * cos(b) * sin(a) * .5 + up * sin(b) * sin(a) * .5 + face * (cos(a) + .4)) * k)
                uv.append((.5 + .46 * cos(b) * sin(a), .5 + .46 * sin(b) * sin(a)))
        t = [(i * cols + j, (i + 1) * cols + j, i * cols + (j + 1) % cols) for i in range(rows) for j in range(cols)]
        t += [(i * cols + (j + 1) % cols, (i + 1) * cols + j, (i + 1) * cols + (j + 1) % cols) for i in range(rows) for j in range(cols)]
        v, n, t, uv = map(np.array, (v, n, t, uv))
        good = np.linalg.norm(np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]), axis=1) > 1e-9
        t = t[good]
        flip = (np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]) * n[t].sum(1)).sum(1) < 0
        t[flip] = t[flip][:, ::-1]
        out.add(v, n, out.tile("lid", uv[:, 0], uv[:, 1]), np.full(len(v), .12), np.repeat(only("Lid" + s)[None], len(v), 0), t)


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
    detail = lambda p: np.clip(1 - .85 * ramp(-p[:, 1], .66, .85) - .5 * (p[:, 2] < .2) , 0, 1)
    v, q = kit.nets(body, (0, -1.5, -.04), (.62, 2.0, 2.0), .0135)
    bv, bt, _, bs = kit.reduce(body, v, q, 2700, detail)
    v, q = kit.nets(jaw, (0, -1.4, 1.2), (.3, -.6, 1.62), .010)
    jv, jt, _, js = kit.reduce(jaw, v, q, 170)
    bn, jn = light(body, bv, bs), light(jaw, jv, js, .02)
    dense = lambda p: 2.6 if p[1] < -.78 and p[2] > 1.3 else 1.
    both = kit.unwrap(np.concatenate([bv, jv]), np.concatenate([bt, jt + len(bv)]), dense)
    buv, juv = both[:len(bt)], both[len(bt):]
    atlas, filled = np.zeros((SIZE, SIZE, 3)) + WINE, np.zeros((SIZE, SIZE), bool)
    kit.bake(buv, bv, bn, bt, body, paint_body, atlas, filled)
    kit.bake(juv, jv, jn, jt, jaw, paint_jaw, atlas, filled)
    kit.spread(atlas, filled)
    k, h = SIZE // len(TILES), int(SIZE * STRIP)
    for i, name in enumerate(TILES):
        atlas[SIZE - h:, i * k:(i + 1) * k] = tile_art(name, k, h)
    image = bpy.data.images.new(RIG, SIZE, SIZE, alpha=False)
    image.pixels.foreach_set(np.concatenate([atlas, np.ones((SIZE, SIZE, 1))], -1).astype(np.float32).ravel())
    image.pack()
    bv, bt, bn, buv = kit.mirror(bv, bt, bn, bs, buv)
    jv, jt, jn, juv = kit.mirror(jv, jt, jn, js, juv)
    out = Build()
    quills(out)
    details(out)
    ink = .62 - .22 * ramp(-bv[:, 1], .9, 1.15) * (bv[:, 2] > 1.3) - .15 * ramp(-bv[:, 2], -.5, -.15)
    base, extra = len(bv), len(bv) + len(jv)
    V = np.concatenate([bv, jv] + out.v)
    N = np.concatenate([bn, jn] + out.n)
    T = np.concatenate([bt, jt + base] + [t + extra for t in out.t])
    W = np.concatenate([tidy(relax(skin(bv), bt, 4)), np.repeat(only("Jaw")[None], len(jv), 0)] + out.w)
    K = np.concatenate([ink, np.full(len(jv), .3)] + out.ink)
    loose = np.concatenate(out.uv)
    corner = np.concatenate([buv, juv, loose[np.concatenate(out.t)]])
    rig = armature()
    obj = kit.skinned("Folio", exaggerate(V), N, T, W, rig)
    obj.data.uv_layers.new(name="Paint").data.foreach_set("uv", corner.ravel())
    obj.data.uv_layers.new(name="Line width").data.foreach_set("uv", np.stack([K[T.ravel()], np.zeros(T.size)], -1).ravel())
    obj.data.uv_layers["Paint"].active_render = True
    mat = kit.material(image)
    mat.name = "Quillcrest • enamel"
    obj.data.materials.append(mat)
    if obj.data.validate(verbose=True):
        raise ValueError("Invalid mesh")
    print(f"Folio {len(V):,} vertices {len(T):,} triangles. Hide {len(bt):,}")
    return rig


def stage():
    scene = bpy.context.scene.objects
    kit.export("Quillcrest", [scene[RIG], scene["Folio"]], True)


def main():
    if not bpy.app.background:
        raise RuntimeError("Run in background mode to keep your editing session open")
    if "--export" in sys.argv:
        if RIG not in bpy.context.scene.objects:
            raise ValueError("Open Models/Quillcrest.blend before --export")
        stage()
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 60
    rig = model()
    import QuillcrestMotion as motion
    motion.animate(rig, HEAD, PARENT, NAMES, SCALE)
    kit.OUT.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(kit.OUT / "Quillcrest.blend"), compress=True)
    stage()


if __name__ == "__main__":
    main()
