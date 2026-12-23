"""Author the Mosscrest concept in Blender 4.3, or re-export the edited file.

    blender -b --factory-startup --python-exit-code 1 -P Tools/MakeMosscrest.py
    blender -b Models/Mosscrest.blend --python-exit-code 1 -P Tools/MakeMosscrest.py -- --export

Add -- --draft to the first for a quarter-size atlas while shaping the form.

Both paths stage GLBs in Builds/Mosscrest. The animal is a concept and nothing
here writes to Game/. Geometry uses Blender axes in metres with the head on -Y,
the same rest facing as Bracken. The left side is +X.
"""
import sys
from math import cos, sin, pi, tau, radians, exp
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import bpy
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Builds" / "Mosscrest"
DRAFT = "--draft" in sys.argv
SIZE = 1024 if DRAFT else 2048
CELL = .024
SCALE = 1.16         # sculpted at a convenient size, then enlarged with its rig
rng = np.random.default_rng(11209)
A = lambda *v: np.array(v, float)

# ---------------------------------------------------------------- rig
# name, parent, head. Limb joints are listed for the left and mirrored.
SPINE = [("Pelvis", None, (0, .58, 1.55)), ("Spine", "Pelvis", (0, .02, 1.66)), ("Chest", "Spine", (0, -.55, 1.62)),
         ("Neck", "Chest", (0, -1.12, 1.68)), ("Nape", "Neck", (0, -1.5, 1.83)), ("Skull", "Nape", (0, -1.9, 1.98)),
         ("Jaw", "Skull", (0, -2.02, 1.83)), ("Tongue1", "Jaw", (0, -2.24, 1.735)), ("Tongue2", "Tongue1", (0, -2.42, 1.71)),
         ("Tail1", "Pelvis", (0, 1.12, 1.42)), ("Tail2", "Tail1", (0, 1.72, 1.04)), ("Tail3", "Tail2", (0, 2.28, .68)),
         ("Tail4", "Tail3", (0, 2.78, .42))]
LIMBS = [("Arm", "Chest", (.46, -.88, 1.48)), ("Forearm", "Arm", (.68, -.66, .98)), ("Hand", "Forearm", (.62, -.98, .36)),
         ("Claw", "Hand", (.57, -1.24, .17)),
         ("Thigh", "Pelvis", (.40, .62, 1.42)), ("Shin", "Thigh", (.64, .26, .88)), ("Foot", "Shin", (.60, .62, .25)),
         ("Toe", "Foot", (.55, .16, .11))]
ENDS = {"Skull": (0, -2.66, 1.76), "Jaw": (0, -2.52, 1.66), "Tongue2": (0, -2.58, 1.69), "Tail4": (0, 3.25, .30),
        "Claw": (.50, -1.62, .05), "Toe": (.52, -.12, .06)}
BONES = SPINE + [(n + s, (p + s if p not in ("Chest", "Pelvis") else p), (h[0] * m, h[1], h[2]))
                 for s, m in ((".L", 1), (".R", -1)) for n, p, h in LIMBS]
HEAD = {n: A(*h) for n, p, h in BONES}
PARENT = {n: p for n, p, h in BONES}
NAMES = [b[0] for b in BONES]


def tail_of(n):
    base, side = n.split(".")[0], n[-2:]
    if base in ENDS:
        e = A(*ENDS[base])
        return e * A(-1, 1, 1) if side == ".R" else e
    nxt = {"Pelvis": "Spine", "Spine": "Chest", "Chest": "Neck", "Neck": "Nape", "Nape": "Skull", "Tongue1": "Tongue2",
           "Tail1": "Tail2", "Tail2": "Tail3", "Tail3": "Tail4", "Arm": "Forearm", "Forearm": "Hand", "Hand": "Claw",
           "Thigh": "Shin", "Shin": "Foot", "Foot": "Toe"}[base]
    return HEAD[nxt + (side if "." in n else "")]


# ---------------------------------------------------------------- sculpt
def cone(p, a, b, ra, rb):
    a, b = A(*a), A(*b)
    d = b - a
    t = np.clip((p - a) @ d / (d @ d), 0, 1)
    return np.linalg.norm(p - a - t[..., None] * d, axis=-1) - (ra + (rb - ra) * t)


def egg(p, c, r, tilt=0):
    q = p - A(*c)
    if tilt:
        s, k = sin(tilt), cos(tilt)
        q = np.stack([q[..., 0], q[..., 1] * k + q[..., 2] * s, -q[..., 1] * s + q[..., 2] * k], -1)
    r = A(*r)
    k0 = np.linalg.norm(q / r, axis=-1)
    k1 = np.linalg.norm(q / (r * r), axis=-1)
    return k0 * (k0 - 1) / np.maximum(k1, 1e-9)


def lip(y):
    return 1.755 + (y + 2.05) * .04


def join(a, b, k):
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * k * .25


def parts(p):
    """Distance to each mass. The keys also decide which bones carry the skin."""
    core = egg(p, (0, .60, 1.64), (.80, .86, .90), .16)                      # broad haunch
    core = join(core, egg(p, (0, -.18, 1.53), (.68, .90, .70)), .34)          # barrel
    core = join(core, egg(p, (0, -.80, 1.66), (.55, .58, .60), -.2), .30)     # shoulder hump
    core = join(core, cone(p, (0, -1.0, 1.66), (0, -1.78, 1.93), .43, .245), .26)
    tail = cone(p, (0, 1.05, 1.44), (0, 1.72, 1.02), .50, .35)
    tail = join(tail, cone(p, (0, 1.72, 1.02), (0, 2.30, .66), .35, .23), .1)
    tail = join(tail, cone(p, (0, 2.30, .66), (0, 3.18, .28), .23, .07), .1)
    head = egg(p, (0, -1.95, 1.985), (.232, .33, .25), .10)
    head = join(head, cone(p, (0, -2.06, 1.945), (0, -2.50, 1.835), .205, .142), .14)
    head = join(head, cone(p, (.10, -2.0, 1.83), (.07, -2.40, 1.80), .125, .075), .09)   # cheek
    head = join(head, egg(p, (.138, -2.12, 2.09), (.075, .13, .042), .22), .06)         # brow
    head = join(head, egg(p, (0, -2.60, 1.845), (.112, .085, .082)), .05)              # nose pad
    head = join(head, egg(p, (.225, -1.80, 2.08), (.05, .07, .08), -.3), .05)         # ear
    head = np.maximum(head, -cone(p, (.055, -2.70, 1.845), (.095, -2.63, 1.865), .021, .014))
    # Underside of the muzzle, cut to seat the separate jaw.
    q = (p[..., 2] - lip(p[..., 1])) * -1
    front = p[..., 1] + 2.16
    head = np.where(front < .1, np.maximum(head, q - np.maximum(front, 0) * 1.2), head)
    arm = cone(p, (.42, -.88, 1.48), (.67, -.68, 1.0), .34, .235)
    fore = join(cone(p, (.68, -.67, .98), (.65, -.86, .62), .24, .262), cone(p, (.65, -.86, .62), (.61, -1.0, .34), .262, .18), .1)
    hand = join(cone(p, (.61, -1.0, .31), (.575, -1.21, .17), .165, .135), cone(p, (.53, -1.14, .15), (.64, -1.14, .15), .11, .11), .08)
    thigh = cone(p, (.36, .62, 1.38), (.62, .30, .90), .52, .325)
    shin = cone(p, (.63, .28, .88), (.60, .60, .32), .315, .19)
    foot = join(cone(p, (.60, .70, .19), (.565, .20, .15), .19, .165), cone(p, (.46, .20, .12), (.67, .20, .12), .115, .115), .1)
    return dict(core=core, tail=tail, head=head, arm=arm, fore=fore, hand=hand, thigh=thigh, shin=shin, foot=foot)


BLEND = dict(tail=.36, head=.15, arm=.20, fore=.10, hand=.08, thigh=.24, shin=.12, foot=.10)


def body(p):
    p = np.concatenate([np.abs(p[..., :1]), p[..., 1:]], -1)
    d = parts(p)
    limb1 = join(join(d["arm"], d["fore"], .10), d["hand"], .08)
    limb2 = join(join(d["thigh"], d["shin"], .12), d["foot"], .10)
    out = join(join(d["core"], d["tail"], .36), d["head"], .15)
    out = join(join(out, limb1, .20), limb2, .24)
    return np.maximum(out, .012 - p[..., 2])          # flat soles


def jaw(p):
    p = np.concatenate([np.abs(p[..., :1]), p[..., 1:]], -1)
    d = join(cone(p, (0, -2.03, 1.80), (0, -2.47, 1.715), .15, .082), cone(p, (.085, -2.02, 1.79), (.05, -2.42, 1.725), .085, .055), .07)
    top = p[..., 2] - (lip(p[..., 1]) - .007)
    return np.maximum(d, top)


def gradient(f, p, e=.006):
    g = np.stack([f(p + e * d) - f(p - e * d) for d in np.eye(3)], -1)
    return g / np.maximum(np.linalg.norm(g, axis=-1, keepdims=True), 1e-9)


def nets(f, low, high, cell, whole=False):
    """Surface nets on the left half. Cells centred on X=0 leave an exact seam."""
    ax = [np.arange(low[0] if whole else -cell / 2, high[0] + cell, cell)] + [np.arange(low[i], high[i] + cell, cell) for i in (1, 2)]
    shape = [len(a) for a in ax]
    d = np.empty(shape)
    for i, x in enumerate(ax[0]):
        y, z = np.meshgrid(ax[1], ax[2], indexing="ij")
        d[i] = f(np.stack([np.full_like(y, x), y, z], -1))
    c = np.stack([d[i:shape[0] - 1 + i, j:shape[1] - 1 + j, k:shape[2] - 1 + k] for i in (0, 1) for j in (0, 1) for k in (0, 1)], -1)
    inside = c < 0
    live = inside.any(-1) & ~inside.all(-1)
    ids = np.full(live.shape, -1)
    ids[live] = np.arange(live.sum())
    corner = np.array([(i, j, k) for i in (0, 1) for j in (0, 1) for k in (0, 1)], float)
    v = c[live]
    acc, n = np.zeros((len(v), 3)), np.zeros(len(v))
    for a in range(8):
        for b in range(a + 1, 8):
            if np.abs(corner[a] - corner[b]).sum() != 1:
                continue
            m = (v[:, a] < 0) != (v[:, b] < 0)
            t = v[m, a] / (v[m, a] - v[m, b])
            acc[m] += corner[a] + t[:, None] * (corner[b] - corner[a])
            n[m] += 1
    cells = np.argwhere(live)
    verts = A(ax[0][0], ax[1][0], ax[2][0]) + (cells + acc / n[:, None]) * cell
    if not whole:
        verts[cells[:, 0] == 0, 0] = 0
    faces = []
    s = d < 0
    for axis in range(3):
        o1, o2 = [i for i in range(3) if i != axis]
        a = np.take(s, range(shape[axis] - 1), axis)
        b = np.take(s, range(1, shape[axis]), axis)
        for sign in (0, 1):
            e = np.argwhere((a & ~b) if sign == 0 else (~a & b))
            e = e[(e[:, o1] > 0) & (e[:, o2] > 0) & (e[:, o1] < shape[o1] - 1) & (e[:, o2] < shape[o2] - 1)]
            q = []
            for u, w in ((0, 0), (1, 0), (1, 1), (0, 1)):
                r = e.copy()
                r[:, o1] -= u
                r[:, o2] -= w
                q.append(ids[r[:, 0], r[:, 1], r[:, 2]])
            q = np.stack(q, -1)
            faces.append(q if (sign == 0) != (axis == 1) else q[:, ::-1])
    faces = np.concatenate(faces)
    return verts, faces[(faces >= 0).all(1)]


def reduce(f, verts, faces, count, detail=None, whole=False):
    mesh = bpy.data.meshes.new("half")
    mesh.from_pydata(verts.tolist(), [], faces.tolist())
    obj = bpy.data.objects.new("half", mesh)
    bpy.context.collection.objects.link(obj)
    tri = obj.modifiers.new("t", "TRIANGULATE")
    dec = obj.modifiers.new("d", "DECIMATE")
    if detail is not None:
        g = obj.vertex_groups.new(name="keep")
        for i, w in enumerate(detail(verts)):
            g.add([i], float(w), "REPLACE")
        dec.vertex_group, dec.vertex_group_factor = "keep", 1.4
    dec.ratio = count / (len(faces) * 2)
    out = obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    v = np.array([p.co[:] for p in out.vertices])
    t = np.array([q.vertices[:] for q in out.polygons])
    bpy.data.objects.remove(obj)
    edges = {}
    for q in t:
        for a, b in ((q[0], q[1]), (q[1], q[2]), (q[2], q[0])):
            edges[min(a, b), max(a, b)] = edges.get((min(a, b), max(a, b)), 0) + 1
    rim = np.unique([i for e, n in edges.items() if n == 1 for i in e])
    rim = rim[np.abs(v[rim, 0]) < .05] if len(rim) and not whole else np.array([])
    seam = np.zeros(len(v), bool)
    seam[rim.astype(int)] = True
    for _ in range(3):
        n = gradient(f, v)
        v = v - np.clip(f(v), -.03, .03)[:, None] * n
        v[seam, 0] = 0
        if not whole:
            v[~seam, 0] = np.maximum(v[~seam, 0], .001)
    # A wider sample relaxes the folds behind the limbs so toon light stays broad.
    n = gradient(f, v)
    if detail is not None:
        n = n + (1.6 * ramp(v[:, 1], -1.75, -1.35) * ramp(v[:, 2], .3, .6))[:, None] * gradient(f, v, .13)
        flank = ramp(v[:, 1], -.45, -.15) * (1 - ramp(v[:, 1], .55, .9)) * ramp(v[:, 2], .75, 1.0)
        n = n + (5 * flank)[:, None] * gradient(f, v, .30)
    n[seam, 0] = 0
    return v, t, n / np.linalg.norm(n, axis=1, keepdims=True), seam


# ---------------------------------------------------------------- skin
def ramp(v, a, b):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def chain(s, stops):
    """Partition of unity along a coordinate from (bone, joint position, softness)."""
    w, left = {}, np.ones_like(s)
    for bone, at, soft in reversed(stops[1:]):
        k = ramp(s, at - soft, at + soft)
        w[bone] = left * k
        left = left * (1 - k)
    w[stops[0][0]] = left
    return w


def skin(p):
    """Weights on +X for the left. Mirrored points swap the sides."""
    side = np.where(p[:, 0] >= 0, 0, 1)
    q = np.abs(p * A(1, 0, 0)) + p * A(0, 1, 1)
    d = parts(q)
    keys = ["trunk", "arm", "fore", "hand", "thigh", "shin", "foot"]
    trunk = np.minimum(np.minimum(d["core"], d["tail"]), d["head"])
    dist = np.stack([trunk] + [d[k] for k in keys[1:]], -1)
    soft = A(.075, .075, .05, .04, .085, .055, .04)
    w = np.exp(-(dist - dist.min(1, keepdims=True)) / soft)
    # A knee or elbow never pulls on the flank, and the hand never on the arm.
    w[:, 2] *= ramp(-q[:, 2], -1.22, -.90)
    w[:, 5] *= ramp(-q[:, 2], -1.08, -.74)
    w /= w.sum(1, keepdims=True)
    y = q[:, 1]
    along = chain(-y, [("Tail4", 0, 0), ("Tail3", -2.78, .2), ("Tail2", -2.28, .22), ("Tail1", -1.72, .25), ("Pelvis", -1.12, .30),
                       ("Spine", -.12, .34), ("Chest", .52, .30), ("Neck", 1.14, .20), ("Nape", 1.50, .16), ("Skull", 1.80, .10)])
    full = np.zeros((len(p), len(NAMES)))
    for bone, v in along.items():
        full[:, NAMES.index(bone)] += v * w[:, 0]
    toe = ramp(-y, -.24, -.14)
    claw = ramp(-y, 1.24, 1.30)
    split = {"Arm": w[:, 1], "Forearm": w[:, 2], "Hand": w[:, 3] * (1 - claw), "Claw": w[:, 3] * claw,
             "Thigh": w[:, 4], "Shin": w[:, 5], "Foot": w[:, 6] * (1 - toe), "Toe": w[:, 6] * toe}
    for bone, v in split.items():
        for k, s in enumerate((".L", ".R")):
            full[:, NAMES.index(bone + s)] += v * (side == k)
    return full


def tidy(w):
    order = np.argsort(-w, 1)[:, :4]
    keep = np.zeros_like(w)
    np.put_along_axis(keep, order, np.take_along_axis(w, order, 1), 1)
    keep[keep < .015] = 0
    return keep / keep.sum(1, keepdims=True)


def relax(w, tris, n):
    a = np.concatenate([tris[:, [0, 1]], tris[:, [1, 2]], tris[:, [2, 0]]])
    a = np.unique(np.sort(a, 1), axis=0)
    deg = np.bincount(a.ravel(), minlength=len(w))[:, None]
    for _ in range(n):
        s = np.zeros_like(w)
        np.add.at(s, a[:, 0], w[a[:, 1]])
        np.add.at(s, a[:, 1], w[a[:, 0]])
        w = .5 * w + .5 * s / np.maximum(deg, 1)
    return w


# ---------------------------------------------------------------- paint
rgb = lambda h: np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], float) / 255
INK, NIGHT = rgb("17161f"), rgb("2b2029")
BARK, UMBER, RUSSET, COPPER, HONEY = map(rgb, ("4a2a2b", "713d2f", "96502f", "bd7038", "e2a352"))
CREAM, SAND, TAN = rgb("f0dba9"), rgb("d3ad78"), rgb("a97b57")
MOSS = [rgb(h) for h in ("1c3530", "2b5140", "477247", "7d9649", "b9b85a", "ead27a")]


def inside(poly, u, v):
    poly = np.asarray(poly, float)
    hit = np.zeros(u.shape, bool)
    lo, hi = poly.min(0), poly.max(0)
    box = np.flatnonzero((u >= lo[0]) & (u <= hi[0]) & (v >= lo[1]) & (v <= hi[1]))
    if not len(box):
        return hit
    x, y = u[box], v[box]
    r = np.zeros(len(box), bool)
    for (x1, y1), (x2, y2) in zip(poly, np.roll(poly, -1, 0)):
        if y1 != y2:
            r ^= ((y1 > y) != (y2 > y)) & (x < (x2 - x1) * (y - y1) / (y2 - y1) + x1)
    hit[box] = r
    return hit


def near(at, reach, u, z):
    """Whether a stroke can touch this tile of samples."""
    return u[0] - reach < at[0] < u[-1] + reach


def teeth(x, step, depth, seed=0):
    """A swept saw edge with uneven teeth, like combed wet hair."""
    r = np.random.default_rng(seed)
    n = 400
    size = r.uniform(.45, 1.15, n)
    k = np.floor(x / step).astype(int)
    f = x / step - k
    return depth * size[k % n] * np.where(f < .72, f / .72, (1 - f) / .28)


def blade(x, y, angle, length, width, bend=.18):
    d, n = A(cos(angle), sin(angle)), A(-sin(angle), cos(angle))
    o = A(x, y)
    return [o - d * length * .5, o + n * width * .5 - d * length * .1, o + d * length * .5 + n * bend * length * .5,
            o - n * width * .42 - d * length * .16]


def paint_body(p, n, occl):
    """Side view paint in rest space. u runs from the nose (-) to the tail (+)."""
    x, u, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    c = np.empty((len(p), 3))
    def lay(mask, color, a=1.):
        c[mask] = c[mask] * (1 - a) + np.asarray(color) * a
    t = ramp(z, .35, 1.9)[:, None]
    c[:] = UMBER * (1 - t) + RUSSET * t
    # Broad planes on the flank, haunch and shoulder.
    for poly, col, a in [([(-1.1, 1.75), (-.45, 1.62), (-.42, 1.2), (-.72, .9), (-1.02, 1.0), (-1.2, 1.3)], COPPER, .5),
                         ([(.1, 1.45), (.35, 1.72), (.9, 1.66), (1.2, 1.3), (.72, .98), (.42, .82), (.2, 1.0)], COPPER, .5),
                         ([(-.42, 1.32), (.14, 1.42), (.16, 1.0), (-.1, .92), (-.4, 1.0)], BARK, .42)]:
        lay(inside(poly, u, z), col, a)
    limb = x > .33
    # Dark stockings with a ragged top.
    stock = np.where(u < -.3, .66, .60) - teeth(u + x * .6, .085, .19, 3)
    lay((z < stock + .10) & (z < .95), BARK)
    lay(z < stock - .07, NIGHT)
    # Throat, breast and belly. The edge runs along the underside from groin to chin.
    run = z - u
    half = np.interp(run, [.35, .7, 1.4, 2.0, 2.5, 3.0, 3.4, 3.8], [.02, .24, .34, .36, .36, .30, .25, .22])
    top = np.interp(u, [-2.4, -1.95, -1.6, -1.32, -1.12, -.8, .5], [1.9, 1.80, 1.70, 1.60, 1.52, 1.30, 1.15])
    trunk = (u < .55) & (z > .7) & (z < top) & (n[:, 2] < .45)
    if u[-1] > -1.5 and u[0] < .6:      # keep the pale breast off the sleeves
        d = parts(np.stack([x, u, z], -1))
        trunk &= np.minimum(np.minimum(d["arm"], d["fore"]), d["thigh"]) > np.minimum(d["core"], d["head"]) - .01
    brim = half - teeth(-run + 9, .15, .13, 5) - x
    lay((brim > -.075) & trunk, TAN)
    lay((brim > 0) & trunk, SAND)
    lay((brim > .10) & trunk, CREAM)
    soft = (brim > -.06) & trunk
    # Tail rings beyond the mantle.
    for i, at in enumerate((1.95, 2.2, 2.43, 2.65, 2.85, 3.03)):
        k = u + (z - .8) * .55 + teeth(z * 1.0 + 3, .09, .05, i)
        lay((np.abs(k - at) < .065 - i * .006) & (u > 1.6), BARK if i % 2 else HONEY, .85)
    # Combed strokes follow the lie of the hair.
    r = np.random.default_rng(8)
    for i in range(560):
        a, b = r.uniform(-1.6, 2.3), r.uniform(.45, 2.0)
        lean = -1.15 + .28 * np.clip(a, -1, 1.5) + r.uniform(-.18, .18)
        tone = [HONEY, COPPER, BARK, UMBER][r.choice(4, p=[.17, .33, .3, .2])]
        mark = blade(a, b, lean, r.uniform(.10, .27), r.uniform(.012, .034))
        if not near((a, b), .3, u, z):
            continue
        m = inside(mark, u, z)
        m &= ~soft & (z > stock)
        lay(m, tone, .8)
    # The moss mantle. Light tips sit above darker roots.
    edge = np.interp(u, [-1.75, -1.5, -1.1, -.6, .0, .6, 1.1, 1.5, 1.9, 2.1], [2.2, 1.98, 1.74, 1.62, 1.66, 1.70, 1.52, 1.36, 1.3, 1.4])
    e = edge - teeth(u + (z - 1.7) * .45 + 5, .13, .30, 11)
    up = z - e
    lay((up > -.035) & (u > -1.72) & (u < 2.0), MOSS[0])
    for level, tone in ((0, MOSS[2]), (.07, MOSS[1]), (.36, MOSS[2]), (.62, MOSS[1])):
        lay((up > level + .05 * np.sin(u * 17)) & (u > -1.70) & (u < 1.98), tone)
    for i in range(330):
        a, b = r.uniform(-1.6, 1.8), r.uniform(1.25, 2.4)
        mark = blade(a, b, -.95 + r.uniform(-.25, .25), r.uniform(.08, .24), r.uniform(.012, .034))
        tone = [MOSS[3], MOSS[4], MOSS[0]][r.choice(3, p=[.5, .17, .33])]
        if near((a, b), .3, u, z):
            lay(inside(mark, u, z) & (up > .02) & (u < 1.95), tone, .85)
    for i in range(46):     # pale lichen
        a = r.uniform(-1.4, 1.6)
        b = np.interp(a, [-1.4, -.6, .6, 1.6], [1.95, 1.72, 1.82, 1.32]) + r.uniform(-.03, .34)
        for j in range(3):
            q, s = (a + r.normal(0, .03), b + r.normal(0, .03)), r.uniform(.008, .021)
            if near(q, .05, u, z):
                lay(((u - q[0]) ** 2 + ((z - q[1]) * 1.3) ** 2 < s * s) & (up > 0), MOSS[5] if j else CREAM)
    c *= (1 - .42 * occl)[:, None] * np.where(occl[:, None] > .3, A(.97, .95, 1.03), 1.)

    if u[0] > -1.6:
        return np.clip(c, 0, 1)
    # Face. Everything ahead of the nape is redrawn at a finer scale.
    f = (u < -1.70) & (z > 1.62)
    back = -1.74 - teeth(z + 4, .055, .10, 21)
    face = f & (u < back)
    lay(face, SAND)
    lay(face & (z > 1.80 + (u + 2.1) * .12), CREAM)
    lay(face & (z < 1.80 - teeth(u + 7, .07, .035, 4) + (u + 2.1) * .10), TAN)
    # Copper crown running down the bridge.
    crown = np.interp(u, [-2.62, -2.45, -2.25, -2.0, -1.8, -1.7], [1.95, 1.985, 2.068, 2.13, 2.09, 1.98])
    lay(face & (z > crown - .02 - teeth(-u + 3, .075, .035, 6)), COPPER)
    lay(face & (z > crown + .012), RUSSET)
    # The drooping stripe of a sloth. It falls from the eye toward the jaw.
    stripe = [(-2.40, 1.935), (-2.30, 1.995), (-2.20, 2.045), (-2.08, 2.062), (-1.96, 2.045), (-1.84, 1.985), (-1.74, 1.895), (-1.64, 1.75),
              (-1.755, 1.835), (-1.74, 1.72), (-1.835, 1.845), (-1.87, 1.775), (-1.93, 1.885), (-2.04, 1.935), (-2.15, 1.945), (-2.28, 1.94)]
    lay(face & inside(stripe, u, z), NIGHT)
    lay(face & inside([(-2.06, 1.985), (-1.93, 1.985), (-1.80, 1.90), (-1.71, 1.79), (-1.83, 1.885), (-1.94, 1.945)], u, z), BARK)
    for a, b, l in ((-2.08, 1.885, .12), (-2.02, 1.85, .11), (-2.17, 1.905, .09), (-2.13, 1.84, .10), (-2.26, 1.90, .07)):
        lay(face & inside(blade(a, b, -.55, l, .015), u, z), SAND)
    lay(face & inside([(-2.48, 1.93), (-2.36, 1.985), (-2.28, 2.03), (-2.34, 1.965)], u, z), SAND)
    for i in range(18):
        a, b = r.uniform(-2.46, -2.24), r.uniform(1.785, 1.875)
        lay(face & ((u - a) ** 2 + (z - b) ** 2 < r.uniform(.003, .007) ** 2), TAN if i % 3 else BARK)
    # Small amber eye, heavy upper lid.
    ey, ez = -2.155, 1.998
    q, w = u - ey, z - ez
    ring = np.hypot(q / .046, w / .038)
    eye = f & (ring < 1) & (x > .06)
    lay(f & (ring < 1.30) & (x > .06), INK)
    lay(eye, rgb("c8701f"))
    lay(eye & (w < .010), rgb("f0a530"))
    lay(eye & (np.hypot(q, w + .006) < .034) & (w < -.012), rgb("ffd873"))
    lay(eye & (np.hypot(q + .003, w - .001) < .0225), INK)
    lay(eye & (np.hypot(q + .014, w - .011) < .0095), rgb("fffbe8"))
    lay(eye & (np.hypot(q - .014, w + .014) < .0048), HONEY)
    lay(f & (x > .06) & (ring < 1.34) & (w > .022 - q * .12), INK)
    lay(f & (x > .06) & (ring < 1.58) & (ring > 1.34) & (w < -.010), TAN)
    # Leathery nose, and a mouth that turns up at the cheek.
    nose = f & (u < -2.515 - (z - 1.85) * .45)
    lay(nose, NIGHT)
    lay(nose & (z > 1.885) & (u < -2.55), rgb("5b4a55"))
    lay(nose & (np.hypot(u + 2.655, (z - 1.853) * 1.2) < .034) & (x > .03), INK)
    smile = lip(u) + np.interp(u, [-2.16, -2.05, -1.93], [0, .022, .085])
    lay(f & (np.abs(z - lip(u)) < .012) & (u < -2.10), INK)
    lay(f & (z < lip(u) + .02) & (n[:, 2] < -.6) & (u < -2.16) & (u > -2.56), rgb("5c2a35"))
    lay(f & (np.abs(z - smile) < np.interp(u, [-2.12, -1.93], [.011, .003])) & (u > -2.14) & (u < -1.93), INK)
    return np.clip(c, 0, 1)


def paint_jaw(p, n, occl):
    x, u, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    top = lip(u) - .007
    c = np.empty((len(p), 3))
    c[:] = SAND
    c[z < top - .075] = TAN
    c[(z > top - .012)] = INK
    c[(n[:, 2] > .8) & (z > top - .012)] = rgb("8c3f49")
    c[u < -2.505] = NIGHT
    for i in range(9):
        c[inside(blade(-2.42 + i * .05, 1.70 + .01 * (i % 3), -.25, .08, .012), u, z)] = CREAM if i % 2 else UMBER
    return c * (1 - .3 * occl)[:, None]


TILES = {"moss": (MOSS[0], MOSS[1], MOSS[2], MOSS[3], MOSS[4]), "gold": (MOSS[1], MOSS[2], MOSS[3], MOSS[4], MOSS[5]),
         "fern": (MOSS[0], MOSS[0], MOSS[1], MOSS[2], MOSS[3]), "fur": (BARK, UMBER, RUSSET, COPPER, HONEY),
         "dark": (INK, NIGHT, BARK, BARK, UMBER), "cream": (TAN, TAN, SAND, CREAM, CREAM),
         "claw": (NIGHT, BARK, TAN, SAND, CREAM), "tongue": (rgb("7c2f3f"), rgb("a94450"), rgb("c95e60"), rgb("e08278"), rgb("f0a08c"))}
STRIP = .125        # height of the hair and claw tiles at the top of the atlas


def tile_art(name, w, h):
    v, u = np.meshgrid((np.arange(h) + .5) / h, (np.arange(w) + .5) / w, indexing="ij")
    a, b, c, d, e = TILES[name]
    img = np.empty((h, w, 3))
    if name == "claw":
        img[:] = c
        img[v < .30 + .10 * np.abs(u - .5)] = b
        img[v < .16] = a
        img[(v > .55 + .3 * np.abs(u - .4))] = d
        img[(np.abs(u - .30) < .10 * (1 - v)) & (v > .2)] = e
        img[(np.abs(u - .72) < .05 * (1 - v)) & (v > .22)] = b
        return img
    k = np.abs(u - .5) * 2
    img[:] = b
    img[v < .22 + .18 * k] = a
    img[v > .40 + .26 * k] = c
    img[v > .66 + .22 * k] = d
    img[(np.abs(u - .36 - .1 * v) < .085 * (1 - np.abs(v - .55) * 1.8)) & (v > .2)] = d
    img[(np.abs(u - .42 - .06 * v) < .035 * (1 - np.abs(v - .7) * 2.6)) & (v > .3)] = e
    img[(np.abs(u - .76 + .1 * v) < .06 * (1 - v)) & (v > .25)] = a
    return img


# ---------------------------------------------------------------- hair, claws
class Build:
    def __init__(self):
        self.v, self.n, self.uv, self.ink, self.w, self.t, self.count = [], [], [], [], [], [], 0

    def add(self, v, n, uv, ink, w, t):
        t = np.asarray(t)
        self.v.append(v); self.n.append(n); self.uv.append(uv); self.ink.append(ink); self.w.append(w)
        self.t.append(t + self.count)
        self.count += len(v)

    def tile(self, name, u, v):
        i = list(TILES).index(name)
        k = len(TILES)
        return np.stack([(i + .06 + .88 * u) / k, 1 - STRIP + STRIP * (.05 + .9 * v)], -1)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def horn(out, line, wide, thick, up, name, weight, ink=(.6, .12), sides=4, soft=0.):
    """A closed tapering lock. Vertices share a ring so the ink shell stays joined."""
    line = np.asarray(line, float)
    m = len(line)
    d = unit(np.gradient(line, axis=0))
    up = unit(up - (d @ up)[:, None] * d) if np.ndim(up) == 1 else unit(up - (up * d).sum(1)[:, None] * d)
    side = np.cross(d, up)
    v, n, uv, k = [], [], [], []
    for i in range(m):
        s = i / (m - 1)
        if i == m - 1:
            v.append(line[i]); n.append(d[i]); uv.append((.5, 1.)); k.append(ink[1])
            break
        for j in range(sides):
            a = tau * j / sides
            v.append(line[i] + side[i] * cos(a) * wide[i] + up[i] * sin(a) * thick[i])
            n.append(unit(side[i] * cos(a) * max(thick[i], .3 * wide[i]) + up[i] * sin(a) * wide[i]))
            uv.append((.5 - .5 * cos(a), s)); k.append(ink[0] + (ink[1] - ink[0]) * s if i else 0)
    t = []
    for i in range(m - 2):
        for j in range(sides):
            a, b = i * sides + j, i * sides + (j + 1) % sides
            t += [(a, a + sides, b), (b, a + sides, b + sides)]
    tip = (m - 1) * sides
    t += [((m - 2) * sides + j, tip, (m - 2) * sides + (j + 1) % sides) for j in range(sides)]
    uv = np.array(uv)
    w = np.repeat(weight[None], len(v), 0) if weight.ndim == 1 else np.repeat(weight, [sides] * (m - 1) + [1], 0)
    v, n, t = np.array(v), np.array(n), np.array(t)
    q = v[t[0]]
    if np.cross(q[1] - q[0], q[2] - q[0]) @ n[t[0]].sum(0) < 0:
        t = t[:, ::-1]
    if soft:        # borrow the light of the hide below, so hair reads as one coat
        n = unit(n * (1 - soft) + soft * np.concatenate([np.repeat(up[:-1], sides, 0), up[-1:]]))
    out.add(v, n, out.tile(name, uv[:, 0], uv[:, 1]), np.array(k), w, t)


def hit(origin, direction, far=1.4):
    s = np.linspace(0, far, 400)
    pts = A(*origin) + s[:, None] * unit(A(*direction))
    inside_ = np.flatnonzero(body(pts) < 0)
    return pts[inside_[-1]] if len(inside_) else None


def lock(out, p, flow, length, width, name, lift=.03, sink=.05, sag=.25, both=True, ink=(.42, .10), curl=0., soft=.5):
    """Lay a pointed lock on the hide, following the surface before its tip lifts."""
    for m in ((1, -1) if both else (1,)):
        q = p * A(m, 1, 1)
        d = unit(A(*flow) * A(m, 1, 1))
        line, ups = [], []
        at = q.copy()
        steps = 4
        for i in range(steps + 1):
            nrm = gradient(body, at[None])[0]
            s = i / steps
            off = -sink * (1 - s) ** 2 + lift * s * s + .012
            foot_ = at - body(at[None])[0] * nrm
            line.append(foot_ + nrm * off)
            ups.append(nrm)
            along = unit(unit(d - (d @ nrm) * nrm) + A(0, curl * s, -sag * s))
            at = foot_ + along * length / steps
        prof = A(.7, 1., .92, .62, 0)
        root = tidy(relaxed(np.array([q])))[0]
        horn(out, line, prof * width * .5, prof * width * .15, np.array(ups), name, root, ink, 4, soft)


def relaxed(p):
    """Average the bind over a small patch so a lock rides with nearby hide."""
    o = np.concatenate([[A(0, 0, 0)], np.eye(3) * .06, -np.eye(3) * .06])
    return np.mean([skin(p + k * (np.abs(p[:, :1]) > .08)) for k in o], 0)


def dress(out):
    r = np.random.default_rng(5)
    spine = lambda y: np.interp(y, [-1.7, -1.1, 0, .6, 1.2, 1.8], [1.88, 1.68, 1.62, 1.6, 1.4, 1.0])
    # Mantle curtains. The lower rows hang longest and break up the flank.
    for j, (phi, size, wide) in enumerate(((78, .50, .19), (56, .56, .20), (33, .56, .20))):
        for i, y in enumerate(np.arange(1.66, -1.50, -.205)):
            y = y + (j % 2) * .1 + r.uniform(-.035, .035)
            a = radians(phi + r.uniform(-5, 5))
            p = hit((0, y, spine(y)), (sin(a), 0, cos(a)))
            taper = np.interp(y, [-1.5, -1.0, .9, 1.7], [.60, 1, 1, .62])
            under = -1.2 < y < .12 and j > 0            # lies flat below a saddle
            name = (("moss", "fern", "gold", "moss", "fern"), ("fern", "moss", "moss", "gold", "moss"), ("moss", "gold", "moss", "fern", "moss"))[j][(i * 2 + r.integers(2)) % 5]
            lock(out, p, (.55, .62, -.5), size * taper * r.uniform(.8, 1.25), wide * taper * r.uniform(.85, 1.15), name,
                 lift=.01 if under else (.07, .05, .05)[j], sag=(.9, .35, .2)[j], curl=r.uniform(-.25, .5))
    for i, y in enumerate(np.arange(1.60, -1.40, -.20)):        # beside the crest
        if not -.95 < y < .30:
            a = radians(84 + r.uniform(-3, 3))
            k = np.interp(y, [-1.4, -1.0, .6, 1.6], [.7, 1, 1.1, .8])
            lock(out, hit((0, y, spine(y)), (cos(a), 0, sin(a))), (.42, .9, 0), .50 * k, .20 * k, ("fern", "moss", "moss", "gold")[i % 4], lift=.05, sag=.3, curl=r.uniform(-.2, .2))
    for j, x in enumerate((.42, .20)):          # overlap the slope above the tail
        for i, y in enumerate(np.arange(1.66, .70, -.21)):
            p = hit((x * np.interp(y, [.7, 1.7], [1.1, .7]), y, .9), (0, .15, 1), 2)
            lock(out, p, (.12, 1, -.6), .46 * r.uniform(.85, 1.2), .20, ("moss", "fern", "gold", "moss")[(i + j) % 4], lift=.045, sag=.2, curl=r.uniform(-.2, .2))
    for i, y in enumerate(np.arange(1.70, -1.66, -.17)):       # dorsal crest
        p = hit((0, y, spine(y)), (r.uniform(-.12, .12), 0, 1))
        k = np.interp(y, [-1.7, -1.2, -.8, .1, .6, 1.8], [.85, 1.2, .8, .8, 1.1, .7])
        flat = -.85 < y < .2
        lock(out, p, (r.uniform(-.3, .3), 1, .05), .44 * k, .21 * k, ("moss", "gold", "moss", "fern")[i % 4], lift=.012 if flat else .085 * k, sag=.1, both=False)
    def row(points, dirs, size, wide, names, **kw):
        for i, (p, d) in enumerate(zip(points, dirs)):
            if p is not None:
                lock(out, p, d, size * r.uniform(.8, 1.25), wide * r.uniform(.85, 1.15), names[i % len(names)], curl=r.uniform(-.2, .3), **kw)
    s = np.linspace(0, 1, 6)
    # Trousers and sleeves. Two staggered rows read as one shaggy edge.
    for k, (side, back, lift) in enumerate(((.25, 1, .10), (.8, .75, .06))):
        row([hit((.67 - .05 * t, -.70 - .22 * t, 1.12 - .56 * t - .05 * k), (side, back, .05)) for t in s], [(.05, .32, -1)] * 6, .36, .15, ("fur", "fur", "dark"), lift=lift, sag=.5)
        row([hit((.50, .56 + .03 * t, 1.36 - .70 * t - .05 * k), (side, back, .05)) for t in s], [(.05, .32, -1)] * 6, .38, .17, ("fur", "dark", "fur"), lift=lift, sag=.5)
    row([hit((0, y, 1.55), (.55, 0, -1)) for y in np.linspace(-.52, -.05, 5)], [(-.1, .35, -.8)] * 5, .34, .18, ("fur", "cream", "fur"), lift=.10, sag=1.)
    # Breast ruff, cheeks and beard.
    row([hit((0, -1.0 - .13 * i, 1.55 + .065 * i), (.60, -.40, -.52)) for i in range(5)], [(-.1, .22, -1)] * 5, .34, .16, ("cream", "fur", "cream"), lift=.05, sag=.5)
    row([hit((0, -1.60, 1.86), (cos(a), .0, sin(a))) for a in (.85, .45, .05, -.35, -.75)], [(.2, .7, -.55)] * 5, .32, .14, ("fur", "cream", "cream", "fur", "cream"), lift=.04, sag=.4, ink=(.34, .08))
    row([hit((0, -1.80, 2.02), (.5, .1, 1)), hit((0, -1.70, 2.0), (.9, .1, .6))], [(.15, 1, 0), (.25, 1, -.15)], .28, .13, ("fur", "fur"), lift=.05, sag=.1, ink=(.34, .08))
    for i, y in enumerate((-1.62, -1.46, -1.30, -1.14)):
        lock(out, hit((0, y, 1.66), (0, -.35, -1)), (0, .30, -1), .32, .18, ("cream", "fur", "cream", "cream")[i], lift=.05, sag=.6, both=False)
    # Fringe under the tail.
    for i, y in enumerate(np.linspace(1.35, 2.85, 7)):
        c = np.interp(y, [1.1, 1.72, 2.3, 3.2], [1.4, 1.02, .66, .28])
        lock(out, hit((0, y, c), (.7, 0, -.6), 1), (.05, 1, -.8), .36 - .025 * i, .17 - .01 * i, ("fur", "dark")[i % 2], lift=.03, sag=.2)
        if i % 2 == 0:
            lock(out, hit((0, y + .25, c - .16), (0, .3, 1), 1), (0, 1, -.35), .36 - .03 * i, .18 - .012 * i, ("moss", "fur", "fur", "fur")[i // 2], lift=.03, sag=.1, both=False)


def claws(out):
    def one(root, points, r0, bone, name="claw", sides=6):
        for m, s in ((1, ".L"), (-1, ".R")):
            line = np.asarray(points, float) * A(m, 1, 1) + A(*root) * A(m, 1, 1)
            w = np.zeros(len(NAMES))
            w[NAMES.index(bone + s)] = 1
            f = 1 - np.linspace(0, 1, len(line)) ** 1.5
            horn(out, line, r0 * .72 * f, r0 * f, A(0, 0, 1), name, w, (.5, .15), sides)
    # Three great digging claws swing inward, resting on their outer edge.
    for i, (x, l, r) in enumerate(((.655, .36, .050), (.575, .46, .058), (.495, .40, .052))):
        k = [(-.0 - .16 * s * s, -l * s, .055 * sin(pi * min(1, s * 1.15)) - .115 * s * s) for s in np.linspace(0, 1, 7)]
        one((x, -1.235, .150), k, r, "Claw")
    for i, (x, l) in enumerate(((.665, .19), (.565, .24), (.47, .21))):
        k = [(-.05 * s * s, -l * s, .03 * sin(pi * s) - .07 * s * s) for s in np.linspace(0, 1, 5)]
        one((x, .075, .105), k, .045, "Toe")


def tongue(out):
    pts = [(0, y, lip(y) - .016) for y in np.linspace(-2.08, -2.45, 9)]
    w = np.zeros((9, len(NAMES)))
    for i, p in enumerate(pts):
        k = ramp(np.array(-p[1]), 2.34, 2.48)
        w[i, NAMES.index("Tongue1")], w[i, NAMES.index("Tongue2")] = 1 - k, k
    f = A(.8, 1, 1, 1, .95, .9, .8, .6, 0)
    horn(out, pts, .036 * f, .013 * f, A(0, 0, 1), "tongue", w, (.18, .1), 6)


# ---------------------------------------------------------------- assembly
def unwrap(v, t, dense):
    """Smart islands on the half body, with a larger share for the face."""
    mesh = bpy.data.meshes.new("uv")
    mesh.from_pydata(v.tolist(), [], t.tolist())
    obj = bpy.data.objects.new("uv", mesh)
    bpy.context.collection.objects.link(obj)
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    layer = mesh.uv_layers.new(name="Paint").name
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=radians(62), island_margin=.003, area_weight=.2)
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = np.array([q.uv[:] for q in mesh.uv_layers[layer].data]).reshape(-1, 3, 2)
    # Grow whole islands around their centre, then pack once more.
    parent = list(range(len(t)))
    def root(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    seen = {}
    for i, q in enumerate(t):
        for j in range(3):
            key = (q[j], round(uv[i, j, 0], 5), round(uv[i, j, 1], 5))
            if key in seen:
                parent[root(i)] = root(seen[key])
            seen[key] = i
    groups = np.array([root(i) for i in range(len(t))])
    for g in np.unique(groups):
        m = groups == g
        c = uv[m].reshape(-1, 2).mean(0)
        uv[m] = c + (uv[m] - c) * dense(v[t[m]].reshape(-1, 3).mean(0))
    mesh.uv_layers[layer].data.foreach_set("uv", uv.ravel())
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(margin=.0035, rotate=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = np.array([q.uv[:] for q in mesh.uv_layers[layer].data]).reshape(-1, 3, 2)
    uv = (uv - uv.min((0, 1))) / (uv.max((0, 1)) - uv.min((0, 1)))
    bpy.data.objects.remove(obj)
    print(f"{len(np.unique(groups))} paint islands")
    return .002 + uv * A(.996, 1 - STRIP - .006)


def occlusion(f, p, n):
    return np.clip(sum((h - f(p + n * h)) / h * k for h, k in ((.10, .45), (.26, .55))) * 1.5, 0, 1)


def bake(uv, v, n, t, f, paint, atlas, filled):
    xs, ys, pos, nor = [], [], [], []
    px = uv * SIZE - .5
    for i, q in enumerate(t):
        a, b, c = px[i]
        lo, hi = np.floor(np.min(px[i], 0) - 1).astype(int), np.ceil(np.max(px[i], 0) + 1).astype(int)
        lo, hi = np.maximum(lo, 0), np.minimum(hi, SIZE - 1)
        gx, gy = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9:
            continue
        w1 = ((gx - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (gy - a[1])) / d
        w2 = ((b[0] - a[0]) * (gy - a[1]) - (gx - a[0]) * (b[1] - a[1])) / d
        slack = .6 / max(1., min(np.linalg.norm(b - a), np.linalg.norm(c - a), np.linalg.norm(c - b)))
        m = (w1 > -slack) & (w2 > -slack) & (w1 + w2 < 1 + slack)
        w1, w2 = w1[m], w2[m]
        w = np.stack([1 - w1 - w2, w1, w2], -1)
        xs.append(gx[m]); ys.append(gy[m]); pos.append(w @ v[q]); nor.append(w @ n[q])
    xs, ys, pos, nor = map(np.concatenate, (xs, ys, pos, nor))
    nor = unit(nor)
    # Four samples per texel keep the cut paper edges clean.
    step = .0011
    order = np.argsort(pos[:, 1])
    taps = ((0, 0),) if DRAFT else ((-.5, -.5), (.5, -.5), (-.5, .5), (.5, .5))
    def tile(ids):
        p, n_ = pos[ids], nor[ids]
        occ = occlusion(f, p, n_)
        return ids, sum(paint(p + A(0, a * step, b * step), n_, occ) for a, b in taps) / len(taps)
    color = np.empty_like(pos)
    with ThreadPoolExecutor(4) as pool:
        for ids, c in pool.map(tile, np.array_split(order, 80)):
            color[ids] = c
    atlas[ys, xs] = color
    filled[ys, xs] = True


def spread(atlas, filled, n=10):
    for _ in range(n):
        acc, k = np.zeros_like(atlas), np.zeros(filled.shape)
        for ax, s in ((0, 1), (0, -1), (1, 1), (1, -1)):
            f = np.roll(filled, s, ax)
            acc += np.roll(atlas, s, ax) * f[..., None]
            k += f
        m = ~filled & (k > 0)
        atlas[m] = acc[m] / k[m][:, None]
        filled |= m


def material(image):
    mat = bpy.data.materials.new("Bunting • enamel")
    mat.use_nodes = True
    tree = mat.node_tree
    bsdf = tree.nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = .89
    tex = tree.nodes.new("ShaderNodeTexImage")
    tex.image, tex.extension = image, "EXTEND"
    tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def armature():
    data = bpy.data.armatures.new("Bunting")
    rig = bpy.data.objects.new("Bunting", data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for n in NAMES:
        b = data.edit_bones.new(n)
        b.head, b.tail = HEAD[n] * SCALE, tail_of(n) * SCALE
        b.align_roll((0, 0, 1) if abs((tail_of(n) - HEAD[n])[2]) < .8 * np.linalg.norm(tail_of(n) - HEAD[n]) else (0, -1, 0))
        if PARENT[n]:
            b.parent = data.edit_bones[PARENT[n]]
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def skinned(name, v, n, t, w, rig):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata((v * SCALE).tolist(), [], t.tolist())
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    for p in mesh.polygons:
        p.use_smooth = True
    mesh.normals_split_custom_set_from_vertices(n.tolist())
    for j, b in enumerate(NAMES):
        ids = np.flatnonzero(w[:, j] > 0)
        if len(ids):
            g = obj.vertex_groups.new(name=b)
            for i in ids:
                g.add([int(i)], float(w[i, j]), "REPLACE")
    obj.parent = rig
    obj.modifiers.new("Skin", "ARMATURE").object = rig
    return obj


def mirror(v, t, n, seam, uv):
    """Reflect the half, sharing the seam and the paint."""
    ids = np.where(seam, np.arange(len(v)), -1)
    ids[~seam] = len(v) + np.arange((~seam).sum())
    k = A(-1, 1, 1)
    return (np.concatenate([v, v[~seam] * k]), np.concatenate([t, ids[t][:, ::-1]]),
            np.concatenate([n, n[~seam] * k]), np.concatenate([uv, uv[:, ::-1]]))


def model():
    from time import time
    began = time()
    log = lambda what: print(f"{time() - began:6.1f}s  {what}", flush=True)
    detail = lambda p: np.clip(1 - .9 * ramp(-p[:, 1], 1.72, 1.95), 0, 1)
    v, q = nets(body, (0, -3.0, -.06), (1.15, 3.4, 2.7), CELL)
    bv, bt, bn, bs = reduce(body, v, q, 3700, detail)
    log('hide')
    v, q = nets(jaw, (0, -2.8, 1.5), (.3, -1.8, 2.0), .012)
    jv, jt, jn, js = reduce(jaw, v, q, 230)
    dense = lambda p: 3.8 if p[1] < -1.86 and p[2] > 1.6 else 1.25 if p[1] < -1.5 else .9
    both = unwrap(np.concatenate([bv, jv]), np.concatenate([bt, jt + len(bv)]), dense)
    buv, juv = both[:len(bt)], both[len(bt):]
    log('unwrap')
    atlas = np.zeros((SIZE, SIZE, 3)) + UMBER
    filled = np.zeros((SIZE, SIZE), bool)
    bake(buv, bv, bn, bt, body, paint_body, atlas, filled)
    bake(juv, jv, jn, jt, jaw, paint_jaw, atlas, filled)
    log('paint')
    spread(atlas, filled)
    k, h = SIZE // len(TILES), int(SIZE * STRIP)
    for i, name in enumerate(TILES):
        atlas[SIZE - h:, i * k:(i + 1) * k] = tile_art(name, k, h)
    image = bpy.data.images.new("Bunting", SIZE, SIZE, alpha=False)
    image.pixels.foreach_set(np.concatenate([atlas, np.ones((SIZE, SIZE, 1))], -1).astype(np.float32).ravel())
    image.pack()

    bv, bt, bn, buv = mirror(bv, bt, bn, bs, buv)
    jv, jt, jn, juv = mirror(jv, jt, jn, js, juv)
    bw = tidy(relax(skin(bv), bt, 5))
    jw = np.zeros((len(jv), len(NAMES)))
    jw[:, NAMES.index("Jaw")] = 1
    out = Build()
    dress(out)
    claws(out)
    tongue(out)
    log('hair and claws')
    # Thin the contour around the face and digits.
    ink = 1 - .62 * ramp(-bv[:, 1], 1.65, 2.3) * (bv[:, 2] > 1.4) - .35 * ramp(-bv[:, 2], -.5, -.15)
    base, extra = len(bv), len(bv) + len(jv)
    V = np.concatenate([bv, jv] + out.v)
    N = np.concatenate([bn, jn] + out.n)
    T = np.concatenate([bt, jt + base] + [t + extra for t in out.t])
    W = np.concatenate([bw, jw] + out.w)
    K = np.concatenate([ink, np.full(len(jv), .3)] + out.ink)
    loose = np.concatenate(out.uv)
    corner = np.concatenate([buv, juv, loose[np.concatenate(out.t)]])
    rig = armature()
    obj = skinned("Folio", V, N, T, W, rig)
    obj.data.uv_layers.new(name="Paint").data.foreach_set("uv", corner.ravel())
    wide = np.stack([K[T.ravel()], np.zeros(T.size)], -1)
    obj.data.uv_layers.new(name="Line width").data.foreach_set("uv", wide.ravel())
    obj.data.uv_layers["Paint"].active_render = True
    obj.data.materials.append(material(image))
    print(f"Folio {len(V):,} vertices {len(T):,} triangles. Hide {len(bt):,}")
    return rig, obj


# ---------------------------------------------------------------- blanket, mound
def pigment(obj, colors):
    """One linear color per triangle corner, as in the trail kit."""
    mesh = obj.data
    layer = mesh.color_attributes.new(name="Pigment", type="BYTE_COLOR", domain="CORNER")
    c = np.where(colors <= .04045, colors / 12.92, ((colors + .055) / 1.055) ** 2.4)
    c = np.concatenate([np.repeat(c, 3, 0), np.ones((len(c) * 3, 1))], 1)
    layer.data.foreach_set("color", c.ravel())
    mesh.color_attributes.active_color = layer
    mat = bpy.data.materials.get("Pigment") or bpy.data.materials.new("Pigment")
    mesh.materials.append(mat)


def blanket(rig):
    """Cloth and girths fitted by casting onto the hide, with the hide's own bind."""
    V, N, T, C, W = [], [], [], [], []
    count = 0
    def sheet(grid, colors, wrap=False):
        nonlocal count
        r, c = grid.shape[:2]
        p = grid.reshape(-1, 3)
        near_ = p - body(p)[:, None] * gradient(body, p)
        V.append(p); N.append(gradient(body, p)); W.append(tidy(np.mean([relaxed(near_ + k) for k in (A(0, 0, 0), A(0, .05, 0), A(0, -.05, 0))], 0)))
        for i in range(r - 1):
            for j in range(c if wrap else c - 1):
                a, b = i * c + j, i * c + (j + 1) % c
                T.extend([(a + count, b + count, a + c + count), (b + count, b + c + count, a + c + count)])
                C.extend([colors(i, j)] * 2)
        count += len(p)
    def ring(y, a, off):
        q = hit((0, y, 1.60), (sin(a), 0, cos(a)))
        return q + gradient(body, q[None])[0] * off
    sea, jade, teal, gold, seam, tan = map(rgb, ("114046", "146666", "268581", "efa94b", "38202a", "844d33"))
    ys, angles = np.linspace(-.74, .14, 15), np.radians(np.linspace(-74, 74, 29))
    rows = [[ring(y, a, .02 if (i in (0, 14) or j in (0, 28)) else .082) for j, a in enumerate(angles)] for i, y in enumerate(ys)]
    def cloth(i, j):
        e = min(i, 13 - i, j, 27 - j)
        if e == 0: return seam
        if e == 1: return gold
        if j in (4, 23): return rgb("73c1a4")
        return teal if j in (3, 24, 5, 22) else jade
    sheet(np.array(rows), cloth)
    # The ranger's leaf in a diamond, on each side.
    def patch(points, side, off, color):
        nonlocal count
        g = [ring(-.30 + u, side * (.86 - v / .72), off) for u, v in points]
        p = np.array(g)
        V.append(p); N.append(gradient(body, p)); W.append(tidy(relaxed(p - body(p)[:, None] * gradient(body, p))))
        for i in range(1, len(p) - 1):
            T.append((count, count + i, count + i + 1)); C.append(color)
        count += len(p)
    kite = lambda x, y, dx, dy, w: [(x, y), (x + dx * .45 - dy * w, y + dy * .45 + dx * w), (x + dx, y + dy), (x + dx * .45 + dy * w, y + dy * .45 - dx * w)]
    for m in (1, -1):
        for size, off, color in ((.200, .098, gold), (.172, .106, sea)):
            patch([(0, 0), (0, size * 1.2), (size, 0), (0, -size * 1.2), (-size, 0), (0, size * 1.2)], m, off, color)
        patch(kite(0, .05, 0, .13, .28), m, .114, rgb("ffd98a"))
        for i in range(4):
            for q in (1, -1):
                patch(kite(.004 * q, -.03 - .035 * i + .05, .085 * q * (1 - .12 * i), .06, .22), m, .114, gold if q > 0 else rgb("d98a3c"))
        patch([(-.006, .06), (.006, .06), (.004, -.17), (-.004, -.17)], m, .117, rgb("ffd98a"))
    for y in (-.52, -.10):
        around = np.linspace(0, tau, 33)[:-1]
        band = np.array([[ring(y + d, a, o) for a in around] for d, o in ((-.052, .01), (-.045, .055), (.045, .055), (.052, .01))])
        sheet(band, lambda i, j: tan if i == 1 else seam, True)
        for a in (radians(97), radians(-97)):       # brass keepers
            plate = np.array([[ring(y + d, a + b, o) for b in (-.062, -.048, .048, .062)] for d, o in ((-.072, .03), (-.06, .08), (.06, .08), (.072, .03))])
            sheet(plate, lambda i, j: gold if i == 1 and j == 1 else rgb("a55524"))
    v, n, t = np.concatenate(V), np.concatenate(N), np.array(T)
    flip = (np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]) * n[t[:, 0]]).sum(1) < 0
    t[flip] = t[flip][:, ::-1]
    obj = skinned("Blanket", v, n, t, np.concatenate(W), rig)
    pigment(obj, np.array(C))
    print(f"Blanket {len(t):,} triangles")


def mound():
    """A termite spire to work on. Origin on the ground, opened on the +Y face."""
    r = np.random.default_rng(3)
    spires = [((0, 0), 1.42, .50, .10), ((.34, -.12), .92, .30, .07), ((-.32, -.18), 1.08, .32, .07), ((-.12, .28), .60, .32, .10),
              ((.22, .26), .48, .30, .09), ((-.48, .10), .42, .24, .08), ((.52, .08), .36, .22, .07), ((.05, -.38), .74, .30, .08)]
    lean = r.uniform(-.07, .07, (len(spires), 2))
    def f(p):
        d = None
        for ((x, y), h, a, b), l in zip(spires, lean):
            k = cone(p, (x, y, -.05), (x + l[0], y + l[1], h), a, b)
            d = k if d is None else join(d, k, .10)
        ang = np.arctan2(p[..., 1], p[..., 0])
        d = d + .016 * np.sin(ang * 13 + p[..., 2] * 4) + .012 * np.sin(p[..., 2] * 21 + ang * 3)
        hole = egg(p, (.02, .50, .86), (.17, .34, .24), .5)
        hole = np.minimum(hole, egg(p, (-.16, .56, .44), (.10, .2, .12)))
        d = -join(-d, hole, .05)
        return np.maximum(d, -.08 - p[..., 2])
    v, q = nets(f, (-1.0, -1.0, -.12), (1.0, 1.0, 1.7), .034, True)
    v, t, n, _ = reduce(f, v, q, 2600, whole=True)
    c, m = v[t].mean(1), unit(n[t].mean(1))
    clay, red, dust, pale, deep = map(rgb, ("9c5c38", "7c4230", "c98a52", "e7b978", "3a2229"))
    lit = np.round(np.clip(.45 + .55 * m[:, 2] + .30 * m[:, 1] + .12 * np.sin(c[:, 2] * 9 + c[:, 0] * 3), 0, 1) * 4)[:, None] / 4
    tone = np.where(lit < .5, red + (clay - red) * lit * 2, clay + (dust - clay) * (lit * 2 - 1))
    tone = np.where((c[:, 2] > np.interp(np.hypot(c[:, 0], c[:, 1]), [0, .5], [1.25, .6]))[:, None], tone * .45 + pale * .55, tone)
    pit = np.minimum(np.linalg.norm((c - A(.02, .42, .86)) / A(.21, .30, .27), axis=1), np.linalg.norm((c - A(-.16, .48, .44)) / A(.12, .22, .14), axis=1))
    tone = np.where((pit < 1.12)[:, None], pale, tone)
    tone = np.where((pit < .93)[:, None], deep, tone)
    mesh = bpy.data.meshes.new("Mound")
    mesh.from_pydata(v.tolist(), [], t.tolist())
    obj = bpy.data.objects.new("Mound", mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = (3, 0, 0)
    pigment(obj, np.clip(tone, 0, 1))
    print(f"Mound {len(t):,} triangles")


# ---------------------------------------------------------------- export
def export(name, objects, actions, colors="NONE"):
    bpy.ops.object.select_all(action="DESELECT")
    rig = next((o for o in objects if o.type == "ARMATURE"), None)
    for o in objects:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    if rig:
        rig.animation_data_create()
        rig.animation_data.action = None
        for track in list(rig.animation_data.nla_tracks):
            rig.animation_data.nla_tracks.remove(track)
        if actions:
            for action in bpy.data.actions:
                track = rig.animation_data.nla_tracks.new()
                track.name = action.name
                track.strips.new(action.name, 0, action)
                track.mute = True
    OUT.mkdir(parents=True, exist_ok=True)
    path = OUT / f"{name}.glb"
    bpy.ops.export_scene.gltf(filepath=str(path), export_format="GLB", use_selection=True, export_vertex_color=colors,
                              export_animations=actions, export_animation_mode="ACTIONS", export_force_sampling=True, export_frame_range=False,
                              export_optimize_animation_size=True, export_yup=True, export_anim_single_armature=False)
    print(f"{path}  {path.stat().st_size:,} bytes")


def stage():
    scene = bpy.context.scene.objects
    rig = scene["Bunting"]
    export("Mosscrest", [rig, scene["Folio"]], True)
    if "Blanket" in scene:
        export("MosscrestTack", [rig, scene["Blanket"]], False, "ACTIVE")
    if "Mound" in scene:
        prop = scene["Mound"]
        shown = prop.location.copy()
        prop.location = (0, 0, 0)       # the display offset stays in the source
        export("Mound", [prop], False, "ACTIVE")
        prop.location = shown


def main():
    if not bpy.app.background:
        raise RuntimeError("Run in background mode to keep your editing session open")
    if "--export" in sys.argv:
        if "Bunting" not in bpy.context.scene.objects:
            raise ValueError("Open Models/Mosscrest.blend before --export")
        stage()
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 60
    rig, hide = model()
    try:
        import MosscrestMotion as motion
    except ImportError:
        sys.path.insert(0, str(Path(__file__).parent))
        import MosscrestMotion as motion
    motion.animate(rig, HEAD, PARENT, NAMES, SCALE)
    blanket(rig)
    mound()
    OUT.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / "Mosscrest.blend"), compress=True)
    stage()


if __name__ == "__main__":
    main()
