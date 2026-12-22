#!/usr/bin/env python3
"""Compare a walk with a pack run on copies of one fresh save, including reloads."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

game = Path(__file__).resolve().parents[1] / "Game"
exe = os.environ.get("FERN_EXE")
args = [exe] if exe else [os.environ.get("GODOT", "godot"), "--path", str(game)]
args += ["--headless", "--fixed-fps", "60", "--", "--starter-fixture", "--loopback", "--baseline"]


def play(path, probe, seed):
    run = subprocess.run(args + ["--save-dir=" + str(path), f"--seed={seed}", "--probe=field-" + probe],
                         timeout=240, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    print(run.stdout, flush=True)
    if run.returncode or "ERROR:" in run.stdout or "FAIL " in run.stdout or "Valid world saved" not in run.stdout:
        raise RuntimeError(f"Route {probe} failed on seed {seed}")
    return json.loads((path / f"coast-{seed}.json").read_text())["State"]


def run_pair(seed):
    with tempfile.TemporaryDirectory(prefix="fernshore-haul-") as tmp:
        walker = Path(tmp) / "walker"
        pack = Path(tmp) / "pack"
        origin = play(walker, "new", seed)
        shutil.copytree(walker, pack)
        loaded = play(pack, "haul", seed)
        person = loaded["Frame"]["Users"][0]
        follower = loaded["Frame"]["Herd"][0]
        assert follower["Trait"] == "Contented" and follower["Leader"] == person["Id"]
        assert follower["Pack"]["Gear"] == "harness" and follower["Pack"]["Items"]["timber"] == 24
        assert loaded["Camp"]["TimberLeft"] == 40 and loaded["Camp"]["Delivered"] == 0
        assert person["Bag"]["saddle"] == 1 and not person["Bag"].get("timber")
        ridden = play(pack, "return", seed)
        assert ridden["Frame"]["Herd"][0]["Rider"] == person["Id"]
        back = play(pack, "rider", seed)
        assert not back["Frame"]["Herd"][0].get("Rider")
        foot = play(walker, "foot", seed)
        for state in [loaded, ridden, back, foot]:
            assert state["World"] == origin["World"]
            assert state["Frame"]["Herd"][0]["Id"] == origin["Frame"]["Herd"][0]["Id"]
            assert state["Frame"]["Dino"] == origin["Frame"]["Dino"]
            assert state["Frame"]["Users"][0]["Id"] == person["Id"]
            assert not state["Frame"]["Users"][0]["Bag"].get("timber")
            if state is not loaded:
                assert state["Camp"]["TimberLeft"] == 64 and state["Camp"]["Delivered"] == 24
            if state is ridden or state is back:
                animal = state["Frame"]["Herd"][0]
                assert animal["Trait"] == follower["Trait"] and animal["Bonus"] == follower["Bonus"]
                assert animal["Pack"]["Gear"] == "saddle" and not animal["Pack"]["Items"].get("timber")
                assert state["Frame"]["Users"][0]["Bag"]["harness"] == 1
        assert all(not a.get("Trait") for a in foot["Frame"]["Herd"])
        assert [p["Id"] for p in foot["Field"]["Spots"] if p["Kind"] == "timber" and p.get("Cuts") == 1] == [
            p["Id"] for p in loaded["Field"]["Spots"] if p["Kind"] == "timber" and p.get("Cuts") == 1
        ]
        print(f"PASS  Seed {seed} • 24 timber • four comfortable returns on foot and one by pack • loaded and ridden reloads", flush=True)


for seed in (417, 932):
    run_pair(seed)
