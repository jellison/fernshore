"""Lay out the Thorncrest marketing images and film from finished captures.

    python3 -B Concepts/Thorncrest/compose.py stills
    python3 -B Concepts/Thorncrest/compose.py film

Run shoot.py first. README.md lists the takes. Needs Pillow, plus NumPy and
ffmpeg for the film. Everything is written to Builds/Thorncrest/marketing.
Type, shading and encoding come from the Mosscrest layouts.
"""
from pathlib import Path
import subprocess
import sys
import wave
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "Mosscrest"))
import compose as kit
from compose import CREAM, FPS, INK, NOTE, ROOT, RUST, bold, caption, cover, cut, encode, font, lora, place, save, shade, shot, text

STAGE = ROOT / "Builds" / "Thorncrest"
kit.STAGE, kit.SHOTS, kit.OUT = STAGE, STAGE / "shots", STAGE / "marketing"
TAG = "Stands in front. Stays there."
VIEW, FADE = 5.2, 12                      # lens.Size in ThorncrestShow.cs, frames in a crossfade


def title(im, x, y, size, tag=TAG, anchor="la", note=True):
    text(im, (x, y), "Thorncrest", lora(size), CREAM, anchor)
    if tag:
        text(im, (x, y + size * 1.36), tag, font(size * .27), CREAM, anchor)
    if note:
        k = im.width / 1920
        text(im, (im.width - 28 * k, im.height - 24 * k), NOTE, font(max(13, 19 * k)), CREAM, "rs")


def stills():
    key = shot("key")
    im = key.copy()
    w, h = im.size
    shade(im, 0, .50, .60)
    title(im, w * .042, h * .10, h * .112)
    save(im, "key-art.jpg")
    save(key, "key-art-clean.jpg")
    im = cover(key, (1840, 860), (.5, .53))
    shade(im, 0, .5, .60)
    title(im, 70, 80, 116, None, note=False)
    save(im, "capsule-wide-920x430@2x.jpg")
    im = cover(shot("tall"), (1496, 1792), (.5, .5))
    shade(im, 1, .62, .72, "y")
    title(im, 748, 1420, 184, anchor="ma", note=False)
    save(im, "capsule-tall-748x896@2x.jpg")
    im = cover(shot("face"), (1080, 1080), (.50, .5))
    shade(im, 1, .66, .66, "y")
    title(im, 540, 872, 124, None, "ma", False)
    save(im, "square-1080.jpg")
    for name in ("graze-1.2", "stand-3.6", "charge-1.2", "push-3.4", "shake-1.7", "ride-3.4", "flop-3.9", "scratch-2.5", "face"):
        save(shot(name).resize((2560, 1440), Image.LANCZOS), f"screenshot-{name.split('-')[0]}.jpg")
    im = shot("family").resize((2560, 1440), Image.LANCZOS)
    shade(im, 1, .74, .66, "y")
    for x, name, line in ((.26, "Reedcrest", "Parasaur"), (.374, "Wren", "Ranger"), (.555, "Thorncrest", "Triceratops concept"), (.845, "Firecrest", "Utahraptor")):
        text(im, (im.width * x, im.height - 172), name, lora(46), anchor="ma")
        text(im, (im.width * x, im.height - 110), line, font(26), anchor="ma")
    save(im, "line-up.jpg")
    sheet()


def sheet():
    W, H = 3600, 2400
    side = shot("side")
    im = Image.new("RGB", (W, H), side.getpixel((4, 4)))
    d = ImageDraw.Draw(im)
    metre = 124                           # pixels to the metre in every full view
    k = metre / (side.height / VIEW)
    d.text((130, 96), "Thorncrest", INK, lora(150))
    d.text((138, 290), "Large guardian concept, after Triceratops", RUST, font(46))
    rows = (900, 1520, 2140)
    grid = ((("side", "Side"), ("front", "Front"), ("rear", "Rear"), ("quarter", "Three-quarter")),
            (("tack", "Saddled, with Wren"), ("wall", "Standing guard"), ("running", "Charging")),
            (("brow", "Pushing through brush"), ("bow", "Lying down"), ("flat", "Waiting for a belly scratch")))
    for y, row in zip(rows, grid):
        d.line((130, y + 3, 2720, y + 3), fill="#c9b78f", width=4)
        views = [cut(name) for name, _ in row]
        x = 290 if y == rows[0] else 150      # the height is marked on the left of the first row
        gap = (2700 - x - sum(v.width * k for v in views)) / (len(row) - 1)
        for (name, label), view in zip(row, views):
            wide = view.width * k
            after, x = x + wide + gap, x + wide / 2
            place(im, view, x, y, k)
            if name == "side":
                tall, long = view.height * k, view.width * k
                label += f", {long / metre:.1f} m horn tips to tail"
                left = x - long / 2 - 44
                d.line((left, y, left, y - tall), fill=RUST, width=4)
                for e in (y, y - tall):
                    d.line((left - 14, e, left + 14, e), fill=RUST, width=4)
                d.text((left - 20, y - tall / 2), f"{tall / metre:.1f} m", RUST, bold(34), "rm")
                print(f"height {tall / metre:.3f} m, length {long / metre:.3f} m")
            d.text((x, y + 20), label, INK, bold(34), "ma")
            x = after
    for name, box, at, zoom, words in (("face", (2830, 110, 3470, 750), (.50, .44), 1.18, "Crimson frill, false eyes, amber eye"),
                                       ("size", (2830, 850, 3470, 1490), (.5, .5), 1.0, "Beside Wren")):
        im.paste(cover(shot(name), (box[2] - box[0], box[3] - box[1]), at, zoom), box[:2])
        d.rectangle(box, outline=INK, width=6)
        d.text((box[0], box[3] + 20), words, INK, font(32))
    for i, c in enumerate(("#4c5a80", "#a31d48", "#ea8a96", "#fff1cf", "#ffc04a", "#232337")):
        d.ellipse((2830 + 109 * i, 1610, 2922 + 109 * i, 1702), fill=c, outline=INK, width=5)
    d.text((2830, 1730), "Storm, crimson, blush, ivory, amber, night", INK, font(32))
    for i, line in enumerate(("Head down, the frill stands up", "and shows two more eyes.", "Slow to turn. Soft flanks.", "Rideable, with a breast collar.", "Rolls over for people it trusts.")):
        d.text((2830, 1830 + 52 * i), line, INK, font(36))
    d.text((W - 130, H - 70), NOTE + " Rendered with the game's paint and ink shaders.", INK, font(32), "rs")
    save(im, "design-sheet.jpg")


# take, first and last second, caption
CUTS = (("graze", .2, 4.4, "It would rather be eating."),
        ("stand", .15, 5.0, "But someone has to\nstand in front."),
        ("charge", .1, 2.7, None),
        ("push", .5, 5.2, "Paths are for smaller animals."),
        ("shake", .3, 2.8, None),
        ("ride", .3, 4.4, "There is room for one more."))
STINGER, FLOP, SCRATCH, CARD = "Every fortress has a weak spot.", 6.9, 4.6, 3.4
LANDED = 2.2, 3.85                        # when the belly, then the back, meets the ground in the flop take


def shaded(im, card, u):
    if u > 0:
        im.paste(Image.new("RGB", im.size, "#101a1b"), (0, 0), card[2].point(lambda v: int(v * u * .8)))
        im.paste(card[0], (0, 0), card[1].point(lambda v: int(v * u)))


def trailer(folder):
    size = Image.open(folder / "graze-006.jpg").size
    dark, tail = Image.new("RGB", size, "#101a1b"), []
    for take, a, b, words in CUTS:
        n, card, frames = round((b - a) * FPS), words and caption(size, words), []
        for i in range(n):
            im = Image.open(folder / f"{take}-{round(a * FPS) + i:03}.jpg").convert("RGB")
            if card:
                shaded(im, card, max(0, min(1, (i - 14) / 12, (n - 14 - i) / 12)))
            if i < FADE:
                im = Image.blend(tail[i] if tail else dark, im, (i + 1) / (FADE + 1))
            frames.append(im)
            if len(frames) > FADE:
                yield frames.pop(0)
        tail = frames
    end, n = shot("key").resize(size, Image.LANCZOS), round(FPS * CARD)
    shade(end, 0, .50, .60)
    title(end, size[0] * .042, size[1] * .10, size[1] * .112)
    for i in range(n):
        im = Image.blend(tail[i], end, (i + 1) / (FADE + 1)) if i < FADE else end
        yield Image.blend(dark, im, min(1, (n - 1 - i) / 15))
    card, n, m = caption(size, STINGER), round(FLOP * FPS), round(SCRATCH * FPS)
    for i in range(n + m):                # a straight cut to the scratch
        im = Image.open(folder / (f"flop-{i:03}.jpg" if i < n else f"scratch-{i - n + 6:03}.jpg")).convert("RGB")
        shaded(im, card, max(0, min(1, (i - 14) / 10, (100 - i) / 12)))
        yield Image.blend(dark, im, min(1, (i + 1) / 10, (n + m - 1 - i) / 15))


def footfalls(take):
    """Contact times in a take, from the same speeds as ThorncrestShow.cs."""
    smooth = lambda a, b, t: (lambda u: u * u * (3 - 2 * u))(min(max((t - a) / (b - a), 0), 1))
    trot, charge, push = (2.336, 3.186, (0, .54, .5, .04)), (3.493, 6.164, (0, .42, .11, .53)), (1.487, .826, (0, .24, .5, .74))
    if take == "stand":
        way = lambda t: (trot[0], trot[1] * (1 - smooth(1.75, 2.55, t)), trot[2])
    elif take == "charge":
        way = lambda t: charge
    elif take == "push":
        way = lambda t: (push[0], push[1] * 1.45, push[2])
    elif take == "ride":
        way = lambda t: (trot[0] + (charge[0] - trot[0]) * smooth(1.5, 2.6, t), trot[1] + (charge[1] - trot[1]) * smooth(1.5, 2.6, t), (trot if t < 2.05 else charge)[2])
    else:
        return []
    phase, times = .1, []
    for i in range(6 * 240):
        stride, speed, feet = way(i / 240)
        step = speed / stride / 240
        times += [i / 240 for f in feet if (phase - f) % 1 > (phase + step - f) % 1]
        phase += step
    return times


def soundtrack(path):
    """The game's forest bed, footfall and danger sounds. The brush, scratching and tail are synthesized here."""
    import numpy as np

    def load(name):
        with wave.open(str(ROOT / "Game" / "Audio" / name)) as w:
            data = np.frombuffer(w.readframes(w.getnframes()), "<i2").reshape(-1, w.getnchannels()) / 32768
            return np.repeat(data, 2, 1) if data.shape[1] == 1 else data, w.getframerate()
    bed, rate = load("Forest/forest.wav")

    def fit(name):
        data, own = load(name)
        t = np.arange(round(len(data) / own * rate)) * own / rate
        return np.stack([np.interp(t, np.arange(len(data)), c) for c in data.T], 1)
    length = (sum(round((b - a) * FPS) for _, a, b, _ in CUTS) - FADE * len(CUTS) + round(FPS * CARD) + round(FLOP * FPS) + round(SCRATCH * FPS)) / FPS
    n = round(length * rate)
    mix = np.resize(bed, (n, 2)) * 1.6

    def add(data, at, gain):
        at = round(at * rate)
        if at < n:
            data = data[:n - at]
            mix[at:at + len(data)] += data * gain
    r = np.random.default_rng(8)

    def hiss(seconds, low, high):         # band of noise with soft ends
        m = round(seconds * rate)
        f = np.fft.rfft(r.normal(size=m))
        hz = np.fft.rfftfreq(m, 1 / rate)
        x = np.fft.irfft(f * np.exp(-((np.log(np.maximum(hz, 1)) - np.log((low * high) ** .5)) / np.log(high / low)) ** 2 * 4), m)
        return np.repeat((x / np.abs(x).max() * np.sin(np.pi * np.arange(m) / m) ** 1.5)[:, None], 2, 1)
    stomps, warning = [fit(f"stomp{i}.wav") for i in range(3)], fit("Danger/warning.wav")
    start = 0
    for take, a, b, _ in CUTS:
        for i, t in enumerate(x for x in footfalls(take) if a <= x < b - .3):
            add(stomps[i % 3], start + t - a, {"push": .20, "stand": .30}.get(take, .34))
        if take == "stand":
            add(warning, start + .35, .5)
        if take == "push":
            for at in np.arange(.1, b - a - .5, .16):
                add(hiss(r.uniform(.25, .5), 1500, 6000), start + at + r.uniform(0, .08), r.uniform(.05, .16))
        if take == "shake":
            for i in range(10):
                add(hiss(.16, 700, 3500), start + .75 + .10 * i, .20 * np.sin(np.pi * (i + 1) / 11))
        start += (round((b - a) * FPS) - FADE) / FPS
    joke = length - FLOP - SCRATCH
    add(stomps[0], joke + LANDED[0], .40)
    for stomp, late, loud in zip(stomps, (0, .06, .14), (.75, .6, .35)):
        add(stomp, joke + LANDED[1] + late, loud)
    for i in range(int(SCRATCH * 4.6)):   # two strokes a rub
        add(hiss(.15, 2200, 7000), joke + FLOP + .05 + i / 4.6, .10)
    for i in range(int(SCRATCH * 2.5)):
        add(stomps[i % 3], joke + FLOP + .7 + i / 2.5, .10)
    ends = np.minimum(np.arange(n) / rate, (n - np.arange(n)) / rate / 2).clip(0, 1)
    mix = np.tanh(mix * ends[:, None])
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((mix * 32000).astype("<i2").tobytes())
    print(f"peak {abs(mix).max():.2f}, rms {(mix ** 2).mean() ** .5:.3f}, {length:.1f} s")
    return path


# Same order and lengths as `reel` in ThorncrestShow.cs.
REEL = (("Idle", 4), ("Walk", 3.2), ("Trot", 2.2), ("Charge", 2.3), ("Push", 3.6), ("Graze", 5), ("Guard", 4),
        ("Thrust", 1.8), ("Shake", 2.1), ("Flop", 5.5), ("Belly", 3.6), ("Scratch", 3.4), ("Rise", 5.2))


def reel(folder):
    i = 0
    for name, seconds in REEL:
        for _ in range(round(seconds * FPS)):
            im = Image.open(folder / f"clips-{i:03}.jpg").convert("RGB")
            ImageDraw.Draw(im).text((44, 30), name, INK, lora(52))
            i += 1
            yield im


def main():
    if sys.argv[1:] == ["stills"]:
        stills()
    elif sys.argv[1:] == ["film"]:
        folder = STAGE / "film"
        size = lambda name: Image.open(folder / name).size
        encode(trailer(folder), "thorncrest-trailer.mp4", size("graze-006.jpg"), soundtrack(STAGE / "trailer.wav"))
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(kit.OUT / "thorncrest-trailer.mp4"), "-vf", "scale=1280:720:flags=lanczos", "-c:v", "libx264",
                        "-crf", "25", "-preset", "slow", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "128k", "-movflags", "+faststart", str(kit.OUT / "thorncrest-trailer-share.mp4")], check=True)
        encode(reel(folder), "animation-reel.mp4", size("clips-000.jpg"))
    else:
        raise SystemExit(__doc__)


if __name__ == "__main__":
    main()
