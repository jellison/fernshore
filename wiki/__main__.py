"""Build the player wiki from a clean, disposable import of the current game."""
import argparse
from html.parser import HTMLParser
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

import release
from .site import Wiki

ROOT = release.ROOT
WIKI = ROOT / "wiki"
GAME = ROOT / "Game"
BUILDS = ROOT / "Builds"

# Each study runs in the same fresh import as the model portraits. Keep the
# public filenames stable, even when the art team renames a camera.
STUDIES = [
    (["--woodland-art"], {"Reedcrest": "grazer", "Finch": "ranger", "Firecrest": "hunter"}),
    (["--timber-yard"], {"Lodge": "lodge", "Chest": "storage"}),
    (["--timber-yard", "--trail-kit"], {"Freight": "load"}),
    (["--forage", "--alderfall"], {"stable": "aid", "Recovery": "cache", "Sound": "coast"}),
]


def capture(folder):
    godot = shutil.which(os.environ.get("GODOT", "godot"))
    if not godot:
        raise ValueError("Set GODOT to the Godot 4.8 .NET executable")
    godot = str(Path(godot).resolve())
    project = folder / "project"
    shutil.copytree(GAME, project, ignore=shutil.ignore_patterns(
        ".godot", ".mono", "bin", "obj", "coasts", "saves", "server", "export_credentials.cfg"))
    for source in (WIKI / "capture").iterdir():
        shutil.copy(source, project)
    shots = folder / "shots"
    env = dict(os.environ, WIKI_CAPTURE=str(folder), FERNSHORE_SHOTS=str(shots),
               FERNSHORE_CONTINENT_SHOTS=str(shots))
    for command in (["dotnet", "build", "Fernshore.sln"],
                    [godot, "--headless", "--import"],
                    [godot, "--resolution", "1200x840", "--audio-driver", "Dummy", "--fixed-fps", "60",
                     "res://WikiCapture.tscn"]):
        subprocess.run(command, cwd=project, env=env, check=True, timeout=300)

    def scene(resolution, fps, *args):
        command = [godot, "--resolution", resolution, "--fixed-fps", str(fps), "--disable-vsync",
                   "--audio-driver", "Dummy", "--", *args]
        subprocess.run(command, cwd=project, env=env, check=True, timeout=300)

    for args, frames in STUDIES:
        scene("1024x576", 30, "--shoot", *args, "--photos=" + ",".join(frames))
        for frame, name in frames.items():
            (shots / f"{frame}.jpg").rename(folder / f"{name}.jpg")

    # Same camera as the game menu, captured from this revision's model.
    scene("1920x1080", 30, "--shoot", "--landscapes", "--cover", "--plate=7")
    (shots / "Glade07.jpg").rename(folder / "Glade.jpg")

    # The First steps beach uses the actual new-world start and roaming herd.
    scene("1280x720", 60, "--verify", "--continents-only")
    (shots / "Tide.png").rename(folder / "CoastalStart.png")


class Links(HTMLParser):
    def __init__(self, page):
        super().__init__()
        self.page = page
        self.links = set()

    def handle_starttag(self, tag, attrs):
        for attr, url in attrs:
            if attr not in ("href", "src") or url.startswith(("https://", "#")):
                continue
            target = self.page.parent / url
            if url.startswith("/") or ".." in target.parts or not target.is_file() or not target.stat().st_size:
                raise ValueError(f"{self.page.name} has a broken reference to {url}")
            self.links.add(url)


def check_site(out, wiki):
    remaining = set(wiki.links.values())
    pending = {"index.html"}
    while pending:
        page = pending.pop()
        remaining.remove(page)
        parser = Links(out/page)
        parser.feed((out/page).read_text(encoding="utf-8"))
        pending.update(parser.links & remaining)
    if remaining:
        raise ValueError(f"Unreachable pages: {remaining}")


def generate(folder, out, tag, development=False):
    wiki = Wiki(json.loads((folder/"game.json").read_text(encoding="utf-8")), development)
    if wiki.tag != tag:
        raise ValueError(f"Captured {wiki.tag}, expected {tag}")
    assets = out/"assets"
    assets.mkdir(parents=True)
    ui = GAME/"UI"
    for source in [*ui.glob("*.ttf"), *ui.glob("OFL-*.txt"), ui/"Crest.svg", folder/"CoastalStart.png",
                   WIKI/"static/wiki.css", WIKI/"static/wiki.js", WIKI/"static/Mountains.jpg",
                   *folder.glob("*.webp"), *folder.glob("*.jpg")]:
        shutil.copy(source, assets)
    for group, keys in (("Items",wiki.items), ("Build",wiki.pieces)):
        icons = {icon.stem for icon in (ui/group).glob("*.svg")}
        if icons != keys.keys():
            raise ValueError(f"{group} icons do not match game entries: {icons ^ keys.keys()}")
        for key in keys:
            shutil.copy(ui/group/(key+".svg"),assets)
    wiki.render(out)
    check_site(out, wiki)
    print(f"Verified {len(wiki.links)} pages for Fernshore {tag}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--version", help="Require this release tag")
    args = parser.parse_args()
    tag = args.version or release.current_tag()
    release.check(tag)
    subprocess.run([sys.executable, "-B", ROOT/"Tools/check_art.py"], check=True)
    BUILDS.mkdir(exist_ok=True)
    with TemporaryDirectory(dir=BUILDS) as tmp:
        folder = Path(tmp)
        capture(folder)
        generate(folder, folder/"site", tag, development=args.version is None)
        output = BUILDS/"wiki"
        if output.exists():
            shutil.rmtree(output)
        (folder/"site").rename(output)
    print(f"Open {output/'index.html'}")


if __name__ == "__main__":
    try:
        main()
    except (OSError, subprocess.SubprocessError, ValueError) as error:
        sys.exit(f"Wiki build failed: {error}")
