"""Lay out the Mosscrest marketing images and film from finished captures.

    python3 -B Concepts/Mosscrest/compose.py stills
    python3 -B Concepts/Mosscrest/compose.py film

Run shoot.py first. README.md lists the takes. Needs Pillow, plus NumPy and
ffmpeg for the film. Everything is written to Builds/Mosscrest/marketing.
"""
from pathlib import Path
import subprocess
import sys
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
STAGE = ROOT / "Builds" / "Mosscrest"
SHOTS, OUT = STAGE / "shots", STAGE / "marketing"
UI = ROOT / "Game" / "UI"
PAPER, INK, MOSS, RUST, CREAM, GOLD = "#e9dcbd", "#2c1a24", "#2f5a3c", "#a4512a", "#fff3d6", "#f2c265"
NOTE = "Creature concept. Not in the game yet."


def font(size, face="DMSans_400Regular"):
    return ImageFont.truetype(str(UI / f"{face}.ttf"), round(size))


def lora(size):
    return font(size, "Lora_700Bold")


def bold(size):
    return font(size, "DMSans_700Bold")


def shot(name):
    return Image.open(SHOTS / f"{name}.jpg").convert("RGB")


def cover(im, size, at=(.5, .5), zoom=1):
    """Fill a frame. `at` is the point of the source to keep central."""
    w, h = size
    k = max(w / im.width, h / im.height) * zoom
    cw, ch = w / k, h / k
    x = min(max(at[0] * im.width - cw / 2, 0), im.width - cw)
    y = min(max(at[1] * im.height - ch / 2, 0), im.height - ch)
    return im.resize(size, Image.LANCZOS, (x, y, x + cw, y + ch))


def shade(im, start, end, strength, axis="x"):
    """Darken towards `start`, both given as a fraction of the frame."""
    n = im.width if axis == "x" else im.height
    ramp = Image.new("L", (n, 1))
    for i in range(n):
        u = min(max((i / n - end) / (start - end), 0), 1)
        ramp.putpixel((i, 0), round(255 * strength * u * u * (3 - 2 * u)))
    if axis == "y":
        ramp = ramp.transpose(Image.ROTATE_270)
    im.paste(Image.new("RGB", im.size, "#14211f"), (0, 0), ramp.resize(im.size))


def text(im, at, words, face, fill=CREAM, anchor="la", glow=True, gap=0):
    """Text over a picture. `gap` letterspaces, measured in pixels."""
    def draw(target, colour):
        d = ImageDraw.Draw(target)
        if not gap:
            d.text(at, words, colour, face, anchor)
            return
        total = sum(face.getlength(c) + gap for c in words) - gap
        x = at[0] - (total / 2 if anchor[0] == "m" else 0)
        for c in words:
            d.text((x, at[1]), c, colour, face, "l" + anchor[1])
            x += face.getlength(c) + gap
    if glow:
        veil = Image.new("L", im.size)
        draw(veil, 255)
        veil = veil.filter(ImageFilter.GaussianBlur(face.size * .16)).point(lambda v: min(255, int(v * 1.1)))
        im.paste(Image.new("RGB", im.size, "#101a1b"), (0, 0), veil)
    draw(im, fill)


def title(im, x, y, size, tag=None, anchor="la", note=True):
    text(im, (x, y), "Mosscrest", lora(size), CREAM, anchor)
    if tag:
        for i, line in enumerate(tag.split("\n")):
            text(im, (x, y + size * (1.36 + .36 * i)), line, font(size * .25), CREAM, anchor)
    if note:
        text(im, (im.width - 28 * im.width / 1920, im.height - 24 * im.width / 1920), NOTE, font(max(13, 19 * im.width / 1920)), CREAM, "rs")


def save(im, name, quality=93):
    OUT.mkdir(parents=True, exist_ok=True)
    im.save(OUT / name, quality=quality, subsampling=0)
    print(OUT / name, im.size)


def cut(name):
    """Lift a sheet view from its plain ground and trim it."""
    im = shot(name)
    ground = Image.new("RGB", im.size, im.getpixel((4, 4)))
    mask = ImageChops.difference(im, ground).convert("L").point(lambda v: 255 if v > 9 else 0)
    return im.crop(mask.getbbox())


def place(sheet, im, x, foot, scale):
    im = im.resize((round(im.width * scale), round(im.height * scale)), Image.LANCZOS)
    sheet.paste(im, (round(x - im.width / 2), round(foot - im.height)))


def stills():
    key = shot("key")
    im = cover(key, (3840, 2160)) if key.width >= 3840 else key.copy()
    w, h = im.size
    shade(im, 0, .52, .62)
    title(im, w * .042, h * .36, h * .118, "A gentle giant with a garden on its back.")
    save(im, "key-art.jpg")
    save(key, "key-art-clean.jpg")

    im = cover(key, (1840, 860), (.5, .56))
    shade(im, 0, .5, .62)
    title(im, 76, 330, 122, note=False)
    save(im, "capsule-wide-920x430@2x.jpg")

    im = cover(shot("tall"), (1496, 1792), (.5, .5))
    shade(im, 1, .62, .72, "y")
    title(im, 748, 1420, 190, "Large. Mossy. Mostly interested in termites.", "ma", False)
    save(im, "capsule-tall-748x896@2x.jpg")

    im = cover(shot("face"), (1080, 1080), (.44, .5))
    shade(im, 1, .60, .62, "y")
    title(im, 540, 852, 128, anchor="ma", note=False)
    save(im, "square-1080.jpg")
    for name in ("forage", "meet", "rest", "ride", "rise", "walk", "face"):
        save(shot(name), f"screenshot-{name}.jpg")
    family()
    sheet()


def family():
    im = shot("family")
    im = im.crop((0, round(im.height * .06), im.width, round(im.height * .88)))
    k = im.width / 2560
    shade(im, 1, .74, .66, "y")
    for x, name, line in ((.19, "Reedcrest", "Parasaur"), (.39, "Wren", "Ranger"), (.575, "Mosscrest", "Ground sloth concept"), (.80, "Firecrest", "Utahraptor")):
        text(im, (im.width * x, im.height - 132 * k), name, lora(46 * k), anchor="ma")
        text(im, (im.width * x, im.height - 70 * k), line, font(26 * k), anchor="ma")
    save(im, "line-up.jpg")


def sheet():
    W, H = 3600, 2400
    im = Image.new("RGB", (W, H), shot("side").getpixel((4, 4)))
    d = ImageDraw.Draw(im)
    side = shot("side")
    metre = side.height / 5.2                 # lens.Size in MosscrestShow.cs
    k = 190 / metre                           # every full view shares one scale
    d.text((130, 96), "Mosscrest", INK, lora(150))
    d.text((138, 290), "Ground sloth concept, after Megatherium americanum", RUST, font(46))
    rows = (1090, 2120)
    for y in rows:
        d.line((130, y + 3, W - 130 if y == rows[1] else 2720, y + 3), fill="#c9b78f", width=4)
    views = {n: cut(n) for n in ("side", "front", "rear", "quarter", "upright", "upfront", "tack", "sit")}
    for name, x, y, label in (("side", 800, 0, "Side"), ("front", 1880, 0, "Front"), ("rear", 2440, 0, "Rear"),
                              ("tack", 790, 1, "Saddled, with Wren"), ("upright", 1970, 1, "Standing"),
                              ("sit", 3040, 1, "Resting")):
        foot = rows[y]
        place(im, views[name], x, foot, k)
        d.text((x, foot + 26), label, INK, bold(34), "ma")
    # Heights are measured from the views themselves, soles to the top of the mantle.
    def height(name, x):
        h = views[name].height * k
        y = rows[1 if name == "upright" else 0]
        d.line((x, y, x, y - h), fill=RUST, width=4)
        for e in (y, y - h):
            d.line((x - 14, e, x + 14, e), fill=RUST, width=4)
        d.text((x + 24, y - h / 2), f"{h / 190:.1f} m", RUST, bold(36), "lm")
    height("side", 1500)
    height("upright", 2505)
    face = cover(shot("face"), (700, 620), (.44, .5), 1.12)
    im.paste(face, (2770, 110))
    d.rectangle((2770, 110, 3470, 730), outline=INK, width=6)
    d.text((2770, 756), "Drooping eye stripe, pale cheek, small gold eye", INK, font(30))
    for i, c in enumerate(("#4e8f3f", "#a9b84a", "#8a4a1e", "#c8803a", "#e8d2a8", "#2a1622")):
        d.ellipse((2770 + 118 * i, 850, 2866 + 118 * i, 946), fill=c, outline=INK, width=5)
    d.text((2770, 976), "Moss, new growth, bark, rust, cream, umber", INK, font(30))
    d.text((W - 130, H - 90), NOTE + " Rendered with the game's paint and ink shaders.", INK, font(32), "rs")
    save(im, "design-sheet.jpg")


# take, first and last second, caption
CUTS = (("walk", .3, 4.0, "Something old is walking\nthrough the woods."),
        ("forage", .9, 6.5, "It came for the termites."),
        ("rise", .6, 5.2, "It stands to look around."),
        ("meet", .5, 4.4, "Earn its trust."),
        ("ride", .4, 4.2, "Then climb aboard."),
        ("rest", .4, 4.2, None))
STINGER = "It can also do this."          # over the flip take, after the title
FLIP, LANDING = 5.3, 2.8
FPS, FADE = 30, 12
STOMP = "stomp{}.wav"


def caption(size, words):
    im = Image.new("RGB", size)
    veil = Image.new("L", size)
    d = ImageDraw.Draw(veil)
    f = lora(58 * size[1] / 1080)
    d.multiline_text((size[0] * .06, size[1] * .90), words, 255, f, "ld", spacing=12)
    return Image.new("RGB", size, CREAM), veil, veil.filter(ImageFilter.GaussianBlur(11)).point(lambda v: min(255, int(v * 1.25)))


def encode(frames, name, size, sound=None, crf=17):
    OUT.mkdir(parents=True, exist_ok=True)
    pipe = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{size[0]}x{size[1]}",
                             "-r", str(FPS), "-i", "-", *(["-i", str(sound), "-c:a", "aac", "-b:a", "192k", "-shortest"] if sound else []), "-c:v", "libx264", "-crf", str(crf), "-preset", "slow", "-pix_fmt", "yuv420p",
                             "-movflags", "+faststart", str(OUT / name)], stdin=subprocess.PIPE)
    count = 0
    for frame in frames:
        pipe.stdin.write(frame.tobytes())
        count += 1
    pipe.stdin.close()
    if pipe.wait():
        raise SystemExit("ffmpeg failed")
    print(OUT / name, f"{count / FPS:.1f} s")


def trailer(folder):
    size = Image.open(folder / "walk-000.jpg").size
    dark = Image.new("RGB", size, "#101a1b")
    tail = []
    for index, (take, a, b, words) in enumerate(CUTS):
        n = round((b - a) * FPS)
        card = caption(size, words) if words else None
        frames = []
        for i in range(n):
            im = Image.open(folder / f"{take}-{round(a * FPS) + i:03}.jpg").convert("RGB")
            if card:
                u = max(0, min(1, (i - 14) / 12, (n - 14 - i) / 12))
                if u:
                    im.paste(dark, (0, 0), card[2].point(lambda v: int(v * u * .8)))
                    im.paste(card[0], (0, 0), card[1].point(lambda v: int(v * u)))
            if i < FADE:
                before = tail[i] if tail else dark
                im = Image.blend(before, im, (i + 1) / (FADE + 1))
            frames.append(im)
            if len(frames) > FADE:
                yield frames.pop(0)
        tail = frames
    end = shot("key").resize(size, Image.LANCZOS)
    shade(end, 0, .52, .62)
    title(end, size[0] * .042, size[1] * .36, size[1] * .118, "A gentle giant with a garden on its back.")
    for i in range(FPS * 4):
        im = Image.blend(tail[i], end, (i + 1) / (FADE + 1)) if i < FADE else end
        out = (FPS * 4 - 1 - i) / 15
        yield Image.blend(dark, im, out) if out < 1 else im
    card, n = caption(size, STINGER), round(FLIP * FPS)
    for i in range(n):
        im = Image.open(folder / f"flip-{i:03}.jpg").convert("RGB")
        u = max(0, min(1, (i - 14) / 10, (n - 10 - i) / 12))
        im.paste(dark, (0, 0), card[2].point(lambda v: int(v * u * .8)))
        im.paste(card[0], (0, 0), card[1].point(lambda v: int(v * u)))
        out = min((i + 1) / 10, (n - 1 - i) / 12)
        yield Image.blend(dark, im, out) if out < 1 else im


def footfalls(take):
    """Contact times in a take, from the same speeds as MosscrestShow.cs."""
    if take == "walk":
        feet, stride, speed, gallop = (0, .22, .5, .72), (1.740, 1.740), lambda t: 1.0875, lambda t: 0
    elif take == "ride":
        ease = lambda t: (lambda u: u * u * (3 - 2 * u))(min(max((t - 1.5) / 1.5, 0), 1))
        feet, stride, speed, gallop = (0, .04, .5, .54), (2.842, 4.118), lambda t: 3.876 + 2.987 * ease(t), ease
    else:
        return []
    phase, times = 0, []
    for i in range(int(6 * 240)):
        t = i / 240
        step = speed(t) / (stride[0] + (stride[1] - stride[0]) * gallop(t)) / 240
        times += [t for f in feet if (phase - f) % 1 > (phase + step - f) % 1]
        phase += step
    return times


def soundtrack(path):
    """The game's forest bed, with its own footfall under the walk and ride."""
    import wave
    import numpy as np

    def load(name):
        with wave.open(str(ROOT / "Game" / "Audio" / name)) as w:
            data = np.frombuffer(w.readframes(w.getnframes()), "<i2").reshape(-1, w.getnchannels()) / 32768
            return np.repeat(data, 2, 1) if data.shape[1] == 1 else data, w.getframerate()
    bed, rate = load("Forest/forest.wav")
    length = sum(round((b - a) * FPS) for _, a, b, _ in CUTS) - FADE * (len(CUTS) - 1) + FPS * 4 - FADE + round(FLIP * FPS)
    n = round(length / FPS * rate)
    mix = np.resize(bed, (n, 2)) * 1.6
    stomps = [load(STOMP.format(i))[0] for i in range(3)]
    start = 0
    for take, a, b, _ in CUTS:
        for i, t in enumerate(x for x in footfalls(take) if a <= x < b - .3):
            at = round((start + t - a) * rate)
            hit = stomps[i % 3][:n - at] * (.30 if take == "walk" else .42)
            mix[at:at + len(hit)] += hit
        start += (round((b - a) * FPS) - FADE) / FPS
    at = round((length / FPS - FLIP + LANDING) * rate)
    for stomp in stomps:                             # both feet and the tail
        mix[at:at + len(stomp)] += stomp[:n - at] * .6
        at += round(.05 * rate)
    ends = np.minimum(np.arange(n) / rate, (n - np.arange(n)) / rate / 2).clip(0, 1)
    mix = np.tanh(mix * ends[:, None])
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((mix * 32000).astype("<i2").tobytes())
    print(f"peak {abs(mix).max():.2f}, rms {(mix ** 2).mean() ** .5:.3f}, {length / FPS:.1f} s")
    return path


# Same order and lengths as `reel` in MosscrestShow.cs.
REEL = (("Idle", 3.6), ("Walk", 3.2), ("Trot", 2.2), ("Run", 2.4), ("Alert", 3.5), ("Reach", 3), ("Forage", 7), ("Rise", 1.8), ("Stand", 4), ("Rest", 4), ("Backflip", 4))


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
        encode(trailer(folder), "mosscrest-trailer.mp4", Image.open(folder / "walk-000.jpg").size, soundtrack(STAGE / "trailer.wav"))
        encode((Image.open(f).convert("RGB") for f in sorted(folder.glob("flip-*.jpg"))), "backflip.mp4", Image.open(folder / "flip-000.jpg").size)
        encode(reel(folder), "animation-reel.mp4", Image.open(folder / "clips-000.jpg").size)
    else:
        raise SystemExit(__doc__)


if __name__ == "__main__":
    main()
