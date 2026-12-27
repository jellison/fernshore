#!/usr/bin/env python3
"""Build on a mountain top in a new world, alone and with a guest.

Run like lan_test.py. Every step is a separate run of the real game over the same
saves. Both players build and use the hoe on the summit, the host shapes a land the
guest has never seen, and the guest leaves the game there. Each pair of runs has to
find the same ground and the same camp to the last bit.
"""
import os
from pathlib import Path
import re
import socket
import subprocess
from tempfile import TemporaryDirectory
from time import sleep

from lan_test import GAME, require

SEED = 16  # Its mountain is 160 m high and a new world starts at the foot of it.


def listening(host, port):
    for _ in range(1200):
        require(host.poll() is None, "The host stopped early")
        try:
            socket.create_connection(("127.0.0.1", port), timeout=1).close()
            return
        except ConnectionRefusedError:
            sleep(.05)
    raise TimeoutError("No host")


def play(root, *runs):
    """Run one game, or a host and its guest. Return what each printed."""
    with socket.socket() as reserve:
        reserve.bind(("127.0.0.1", 0))
        port = reserve.getsockname()[1]
    exe = os.environ.get("FERN_EXE")
    base = [exe, "--headless"] if exe else [os.environ.get("GODOT", "godot"), "--headless", "--path", str(GAME)]
    games = []
    try:
        for who, probe, *options in runs:
            log = root / f"{probe}.log"
            args = [*base, "--", "--loopback", f"--port={port}", f"--save-dir={root / who}", f"--probe={probe}", *options]
            with log.open("wb") as out:
                games.append((subprocess.Popen(args, stdout=out, stderr=subprocess.STDOUT), log))
            if "--host" in options:
                listening(games[-1][0], port)
        for game, _ in games:
            game.wait(timeout=400)
    finally:
        for game, log in games:
            if game.poll() is None:
                game.kill()
                game.wait()
            print(log.read_text(errors="replace"), flush=True)
    texts = [log.read_text(errors="replace") for _, log in games]
    require(all(game.returncode == 0 for game, _ in games) and not any("ERROR:" in t or "FAIL " in t for t in texts),
            f"A game failed: {[game.returncode for game, _ in games]}")
    return texts


def seen(text, name):
    found = set(re.findall(rf"^(GROUND|CAMP) {name} (.+?)\r?$", text, re.M))
    require(len(found) == 2, f"Not one ground and one camp for {name}: {found}")
    return found


def spot(text, word):
    return [float(n) for n in re.search(rf"^{word} AT (\S+) (\S+) (\S+)", text, re.M).groups()]


def exercise(root):
    alone, = play(root, ("host", "summit-alone", "--new-world=High camp", f"--seed={SEED}"))
    world, = (p.stem for p in (root / "host" / "worlds").glob("*.json"))
    host, guest = play(root, ("host", "summit-host", f"--world={world}", "--host"),
                       ("guest", "summit-guest", "--join=127.0.0.1"))
    require(seen(alone, "alone") == seen(host, "alone") == seen(guest, "alone"), "The camp or the ground changed on reopening")
    print("PASS  A camp and hoe work on a summit came back after reopening, and a guest found the same", flush=True)
    for name in ("together", "abroad"):
        require(seen(host, name) == seen(guest, name), f"Host and guest see something else: {name}")
    require(seen(host, "together") != seen(host, "alone"), "Nobody changed the summit")
    print("PASS  Both built and used the hoe there, and strokes on a land new to the guest gave the same ground", flush=True)

    later, back = play(root, ("host", "summit-later-host", f"--world={world}", "--host"),
                       ("guest", "summit-later-guest", "--join=127.0.0.1"))
    for name in ("together", "abroad"):
        require(seen(host, name) == seen(later, name) == seen(back, name), f"Not all of it is back: {name}")
    left, found = spot(guest, "LEFT"), spot(back, "BACK")
    require(all(abs(a - b) < .3 for a, b in zip(left, found)), f"The guest left at {left} and came back at {found}")
    print("PASS  All of it was back for both, and the guest woke up on the other land where they had left", flush=True)


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-summit-") as folder:
        exercise(Path(folder))
