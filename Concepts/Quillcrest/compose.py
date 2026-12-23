"""Lay out the Quillcrest marketing images and film from finished captures.

    python3 -B Concepts/Quillcrest/compose.py stills
    python3 -B Concepts/Quillcrest/compose.py film

Run shoot.py first. README.md lists the takes. Needs Pillow, plus NumPy and
ffmpeg for the film. Everything is written to Builds/Quillcrest/marketing.
Type, shading and encoding come from the Mosscrest layouts.
"""
from pathlib import Path
import sys
import wave
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "Mosscrest"))
import compose as kit
from compose import CREAM, FPS, INK, NOTE, ROOT, RUST, bold, caption, cover, cut, encode, font, lora, place, save, shade, shot, text

STAGE = ROOT / "Builds" / "Quillcrest"
kit.STAGE, kit.SHOTS, kit.OUT = STAGE, STAGE / "shots", STAGE / "marketing"
TAG = "Small. Nervous. Mostly noise."
VIEW, FADE = 2.6, 12                      # lens.Size in QuillcrestShow.cs, frames in a crossfade


def title(im, x, y, size, tag=TAG, anchor="la", note=True):
    text(im, (x, y), "Quillcrest", lora(size), CREAM, anchor)
    if tag:
        text(im, (x, y + size * 1.36), tag, font(size * .27), CREAM, anchor)
    if note:
        k = im.width / 1920
        text(im, (im.width - 28 * k, im.height - 24 * k), NOTE, font(max(13, 19 * k)), CREAM, "rs")


def stills():
    key = shot("key")
    im = key.copy()
    w, h = im.size
    shade(im, 0, .50, .55)
    title(im, w * .042, h * .13, h * .118)
    save(im, "key-art.jpg")
    save(key, "key-art-clean.jpg")
    im = cover(key, (1840, 860), (.5, .56))
    shade(im, 0, .5, .55)
    title(im, 76, 90, 122, None, note=False)
    save(im, "capsule-wide-920x430@2x.jpg")
    im = cover(shot("tall"), (1496, 1792), (.52, .5))
    shade(im, 1, .62, .72, "y")
    title(im, 748, 1420, 190, anchor="ma", note=False)
    save(im, "capsule-tall-748x896@2x.jpg")
    im = cover(shot("face-.5"), (1080, 1080), (.60, .5))
    shade(im, 1, .66, .66, "y")
    title(im, 540, 872, 124, None, "ma", False)
    save(im, "square-1080.jpg")
    for name in ("graze-2", "hush-2.6", "rattle-1.9", "scatter-2.1", "dash-3.6", "sleep", "flop-6", "face-.5"):
        save(shot(name).resize((2560, 1440), Image.LANCZOS), f"screenshot-{name.split('-')[0]}.jpg")
    im = shot("family").resize((2560, 1440), Image.LANCZOS)
    shade(im, 1, .74, .66, "y")
    for x, name, line in ((.19, "Reedcrest", "Parasaur"), (.385, "Wren", "Ranger"), (.56, "Quillcrest", "Psittacosaurus concept"), (.77, "Firecrest", "Utahraptor")):
        text(im, (im.width * x, im.height - 172), name, lora(46), anchor="ma")
        text(im, (im.width * x, im.height - 110), line, font(26), anchor="ma")
    save(im, "line-up.jpg")
    sheet()


def sheet():
    W, H = 3600, 2400
    side = shot("side")
    im = Image.new("RGB", (W, H), side.getpixel((4, 4)))
    d = ImageDraw.Draw(im)
    k = 470 / (side.height / VIEW)        # 470 pixels to the metre in every full view
    d.text((130, 96), "Quillcrest", INK, lora(150))
    d.text((138, 290), "Small forager concept, after Psittacosaurus", RUST, font(46))
    rows = (1060, 1610, 2160)
    grid = ((("side", 560, "Side"), ("front", 1290, "Front"), ("rear", 1790, "Rear"), ("quarter", 2350, "Three-quarter")),
            (("still", 560, "Frozen"), ("nibble", 1400, "Pecking"), ("back", 2250, "Rattling")),
            (("running", 560, "Running"), ("asleep", 1400, "Asleep"), ("flat", 2250, "Playing dead")))
    for y, row in zip(rows, grid):
        d.line((130, y + 3, 2720, y + 3), fill="#c9b78f", width=4)
        for name, x, label in row:
            view = cut(name)
            place(im, view, x, y, k)
            d.text((x, y + 20), label, INK, bold(34), "ma")
            if name == "side":            # soles to the crown, measured off the skull half of the view
                front = view.crop((0, 0, round(view.width * .35), view.height))
                ground = front.getpixel((0, 0))
                top = next(j for j in range(front.height) if any(sum(abs(a - b) for a, b in zip(front.getpixel((i, j)), ground)) > 60 for i in range(front.width)))
                tall, long = (view.height - top) * k, view.width * k
                left = x - long / 2 - 40
                d.line((left, y, left, y - tall), fill=RUST, width=4)
                for e in (y, y - tall):
                    d.line((left - 14, e, left + 14, e), fill=RUST, width=4)
                d.text((left - 20, y - tall / 2), f"{tall / 470:.2f} m", RUST, bold(34), "rm")
                d.text((x, y - view.height * k - 60), f"{long / 470:.2f} m beak to tail", RUST, bold(34), "ma")
                print(f"height {tall / 470:.3f} m, length {long / 470:.3f} m")
    for name, box, at, zoom, words in (("face-.5", (2830, 110, 3470, 750), (.60, .42), 1.0, "Parrot bill, cheek horns, coral eye"),
                                       ("size", (2830, 850, 3470, 1490), (.46, .52), 1.45, "Beside Wren")):
        im.paste(cover(shot(name), (box[2] - box[0], box[3] - box[1]), at, zoom), box[:2])
        d.rectangle(box, outline=INK, width=6)
        d.text((box[0], box[3] + 20), words, INK, font(32))
    for i, c in enumerate(("#5b3350", "#b9685c", "#f7e6bd", "#e4583c", "#ffdc7e", "#17161f")):
        d.ellipse((2830 + 109 * i, 1610, 2922 + 109 * i, 1702), fill=c, outline=INK, width=5)
    d.text((2830, 1730), "Plum, rose, cream, coral, straw, ink", INK, font(32))
    for i, line in enumerate(("Dark above, pale below", "Quills fan open to rattle", "and fold flat to run.", "No saddle. It is far too small.")):
        d.text((2830, 1830 + 52 * i), line, INK, font(36))
    d.text((W - 130, H - 70), NOTE + " Rendered with the game's paint and ink shaders.", INK, font(32), "rs")
    save(im, "design-sheet.jpg")


# take, first and last second, caption
CUTS = (("graze", .2, 4.5, "Every food chain\nstarts somewhere."),
        ("face", .1, 2.7, None),
        ("hush", .5, 4.5, "It is sure that you can't see it\nif it holds still."),
        ("rattle", .2, 4.0, "It has one weapon.\nIt is mostly noise."),
        ("scatter", .35, 3.0, None),
        ("dash", .3, 4.1, "So it has a second plan."),
        ("sleep", .3, 4.2, "By evening, all is forgotten."))
STINGER, FLOP, CARD = "It also has a third plan.", 7.4, 3.4
FALL = 1.9 + 44 / 60                      # when the body lands in the flop take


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
    shade(end, 0, .50, .55)
    title(end, size[0] * .042, size[1] * .13, size[1] * .118)
    for i in range(n):
        im = Image.blend(tail[i], end, (i + 1) / (FADE + 1)) if i < FADE else end
        yield Image.blend(dark, im, min(1, (n - 1 - i) / 15))
    card, n = caption(size, STINGER), round(FLOP * FPS)
    for i in range(n):
        im = Image.open(folder / f"flop-{i:03}.jpg").convert("RGB")
        shaded(im, card, max(0, min(1, (i - 14) / 10, (104 - i) / 12)))
        yield Image.blend(dark, im, min(1, (i + 1) / 10, (n - 1 - i) / 12))


def soundtrack(path):
    """The game's forest bed and footsteps. The quill rattle is synthesized here."""
    import numpy as np

    def load(name):
        with wave.open(str(ROOT / "Game" / "Audio" / name)) as w:
            data = np.frombuffer(w.readframes(w.getnframes()), "<i2").reshape(-1, w.getnchannels()) / 32768
            return np.repeat(data, 2, 1) if data.shape[1] == 1 else data, w.getframerate()
    bed, rate = load("Forest/forest.wav")
    length = (sum(round((b - a) * FPS) for _, a, b, _ in CUTS) - FADE * len(CUTS) + round(FPS * CARD) + round(FLOP * FPS)) / FPS
    n = round(length * rate)
    mix = np.resize(bed, (n, 2)) * 1.6

    def add(data, at, gain):
        at = round(at * rate)
        data = data[:n - at]
        mix[at:at + len(data)] += data * gain
    steps = []
    for i in range(4):
        data, own = load(f"step{i}.wav")
        t = np.arange(round(len(data) / own * rate)) * own / rate
        steps.append(np.stack([np.interp(t, np.arange(len(data)), c) for c in data.T], 1))
    thud, own = load("stomp1.wav")
    assert own == rate, "stomp1.wav needs resampling"
    r = np.random.default_rng(5)
    t = np.arange(round(.022 * rate)) / rate
    click = lambda: np.repeat((r.normal(size=len(t)) * np.exp(-t * 330) * np.sin(tau * r.uniform(2600, 4200) * t))[:, None], 2, 1)
    tau = 2 * np.pi
    start = 0
    for take, a, b, _ in CUTS:
        if take == "rattle":              # eight shakes a clip second, two clicks each, swelling as the clip does
            for at in np.arange(.15, b - a - .35, 1 / 32):
                add(click(), start + at + r.uniform(0, .006), .20 * (.75 + .25 * np.sin(tau * (at + a))) * min(1, at * 3, (b - a - .3 - at) * 4))
        if take in ("scatter", "dash"):   # light feet, several at once
            for i, at in enumerate(np.arange(1.5 if take == "scatter" else a, b - .3, 1 / 13)):
                add(steps[i % 4], start + at - a + r.uniform(0, .03), .16)
        start += (round((b - a) * FPS) - FADE) / FPS
    add(thud, length - FLOP + FALL, .32)
    ends = np.minimum(np.arange(n) / rate, (n - np.arange(n)) / rate / 2).clip(0, 1)
    mix = np.tanh(mix * ends[:, None])
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((mix * 32000).astype("<i2").tobytes())
    print(f"peak {abs(mix).max():.2f}, rms {(mix ** 2).mean() ** .5:.3f}, {length:.1f} s")
    return path


# Same order and lengths as `reel` in QuillcrestShow.cs.
REEL = (("Idle", 4), ("Walk", 3), ("Run", 2.4), ("Peck", 4), ("Alert", 3), ("Rattle", 3), ("Hop", 1.4), ("Sleep", 4), ("Flop", 2.6), ("Peek", 3.5))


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
        encode(trailer(folder), "quillcrest-trailer.mp4", size("graze-006.jpg"), soundtrack(STAGE / "trailer.wav"))
        encode(reel(folder), "animation-reel.mp4", size("clips-000.jpg"))
    else:
        raise SystemExit(__doc__)


if __name__ == "__main__":
    main()
