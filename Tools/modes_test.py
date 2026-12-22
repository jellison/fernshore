#!/usr/bin/env python3
"""Use a full game client to verify Survival startup and visit another world over LAN."""
from pathlib import Path
from tempfile import TemporaryDirectory
import json, os, subprocess, socket, time

from lan_test import GAME, server
from survival_test import play


def client(folder, probe, *args):
    exe = os.environ.get("FERN_EXE")
    base = [exe] if exe else [os.environ.get("GODOT","godot"), "--path", str(GAME)]
    run = subprocess.run(base + ["--headless","--","--loopback",f"--save-dir={folder}",
                                f"--probe={probe}", *args], timeout=90, text=True,
                         stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    print(run.stdout,flush=True)
    assert run.returncode == 0 and "FAIL " not in run.stdout and "ERROR:" not in run.stdout


with TemporaryDirectory(prefix="fernshore-modes-") as tmp:
    root = Path(tmp).resolve()
    guest = root / "visitor"
    guest.mkdir()
    retired = guest / "coast-417.json"
    retired.write_bytes(b"unused")
    (guest / "last-mode.txt").write_text("sandbox")
    client(guest, "modes", "--sandbox", "--seed=417")
    assert retired.read_bytes() == b"unused" and not (guest / "coast-932.json").exists()
    current = guest / "survival-932.json"
    first = guest / "survival-417.json"
    private = json.loads(current.read_bytes())["State"]
    home = first.read_bytes()
    assert private["Camp"]["Survival"] and "Dino" not in private["Frame"] and json.loads(home)["State"]["Frame"]["Users"][0]["Bag"]["wood"]==2
    world = root / "world"
    world.mkdir()
    host = play(world,417,"calm")
    with server(root,"dedicated",survival=True) as session:
        for _ in range(1200):
            if session.process.poll() is not None:
                raise RuntimeError("Dedicated host quit")
            try:
                with socket.create_connection(("127.0.0.1",session.port),timeout=1):
                    break
            except ConnectionRefusedError:
                time.sleep(.05)
        else:
            raise TimeoutError("Server not ready")
        client(guest,"guest-coast","--join=127.0.0.1",f"--port={session.port}")
    after = json.loads(current.read_bytes())["State"]
    remote = json.loads((world/"survival-417.json").read_bytes())["State"]
    assert "ERROR:" not in (root/"server.log").read_text()
    assert after["World"]==private["World"] and after["Camp"]==private["Camp"] and home==first.read_bytes()
    assert remote["World"]==host["World"] and "Dino" not in remote["Frame"]
    assert remote["Frame"]["Herd"][0]["Pack"]==host["Frame"]["Herd"][0]["Pack"]
    assert not remote["Frame"]["Herd"][0].get("Rider")
    print("PASS  The traveler, the host and the same-seed solo save remained separate.")
