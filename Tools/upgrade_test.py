#!/usr/bin/env python3
"""Open actual P1 and P2 worlds in P4 and verify the upgrade and original backups.

Set FERN_P1 and FERN_P2 to the old executables. Set FERN_EXE to the P4 executable
or GODOT to the .NET editor for a built source tree. Each case has its own profile.
"""
import json
from math import hypot
import os
from pathlib import Path
import subprocess
import tempfile

GAME = Path(__file__).resolve().parents[1] / "Game"


def play(folder, executable, probe, *, baseline=False):
    args = [executable] if executable else [os.environ.get("GODOT", "godot"), "--path", str(GAME)]
    args.extend(["--headless", "--fixed-fps", "60", "--", "--starter-fixture", "--loopback", "--save-dir=" + str(folder)])
    if probe:
        args.append("--probe=" + probe)
        if baseline:
            args.append("--baseline")
    else:
        stop = (folder / "stop").resolve()
        stop.touch()
        args.append("--stop-file=" + str(stop))
    run = subprocess.run(args, text=True, timeout=120,
                         stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    print(run.stdout, flush=True)
    assert not run.returncode and "ERROR:" not in run.stdout and "FAIL " not in run.stdout
    return json.loads((folder / "coast-417.json").read_bytes())


def heavy_rider(folder, old):
    # This separate branch models a P2 rider whose previously unlimited
    # satchel now outweighs the starter saddle. All items must survive.
    branch = folder / "heavy"
    branch.mkdir()
    (branch / "profile.txt").write_bytes((folder / "profile.txt").read_bytes())
    doc = json.loads(old)
    frame = doc["State"]["Frame"]
    rider = frame["Users"][0]
    frame["Dino"]["Rider"] = rider["Id"]
    rider["Pos"] = frame["Dino"]["Pos"].copy()
    rider["Pos"]["Y"] += 2
    rider["Bag"]["wood"] = 200
    initial = json.dumps(doc).encode()
    (branch / "coast-417.json").write_bytes(initial)
    after = play(branch, os.environ.get("FERN_EXE"), None)["State"]
    assert after["Version"] == 7 and (branch / "coast-417.json.p2").read_bytes() == initial
    mount = after["Frame"]["Dino"]
    current = after["Frame"]["Users"][0]
    assert not mount.get("Rider") and mount["Pack"]["Gear"] == "saddle"
    assert current["Bag"] == rider["Bag"] and current["Id"] == rider["Id"]
    assert hypot(*(mount["Pos"][k] - current["Pos"][k] for k in ("X", "Z"))) > 1.27
    print("PASS  Overweight P2 rider restored safely on foot, with the complete satchel and saddle.", flush=True)


def exercise(version, create, reopen):
    with tempfile.TemporaryDirectory(prefix=f"fernshore-p{version}-") as tmp:
        folder = Path(tmp)
        save = folder / "coast-417.json"
        original = play(folder, os.environ[f"FERN_P{version}"], create)
        old = save.read_bytes()
        upgrade = play(folder, os.environ.get("FERN_EXE"), reopen)
        before, after = original["State"], upgrade["State"]
        assert (before["Version"], after["Version"]) == (version, 7)
        assert (folder / f"coast-417.json.p{version}").read_bytes() == old
        assert all(before[k] == after[k] for k in ("Seed", "World", "Terrain"))
        assert all(after["Camp"][k] == value for k, value in before["Camp"].items())
        assert after["Camp"]["Delivered"] == 0
        frame, current = before["Frame"], after["Frame"]
        assert current["Dino"]["Id"] == frame["Dino"]["Id"]
        assert current["Dino"]["Pack"] == {"Gear": "saddle", "Items": {}}
        assert current["Users"][0]["Id"] == frame["Users"][0]["Id"]
        assert current["Users"][0]["Bag"] == frame["Users"][0].get("Bag", {})
        assert all(receipt in upgrade["History"] for receipt in original["History"])
        assert len(current["Herd"]) == 4
        assert any(s["Kind"] == "timber" for s in after["Field"]["Spots"])
        if version == 2:
            assert before["Field"]["Discoveries"] == after["Field"]["Discoveries"]
            sites = {s["Id"]: s for s in after["Field"]["Spots"]}
            assert all(sites[s["Id"]] == s for s in before["Field"]["Spots"])
            animals = {a["Id"]: a for a in current["Herd"]}
            assert frame["Herd"][0]["Trait"] == "Resilient"
            for original_animal in frame["Herd"]:
                restored = animals[original_animal["Id"]]
                for k in ("Pattern", "Home", "Wild", "Quality", "Bonus", "Trait"):
                    assert restored.get(k) == original_animal.get(k)
                assert not restored.get("Rider") and not restored["Pack"].get("Gear")
                assert restored["Pack"]["Items"] == {}
            heavy_rider(folder, old)
        print(f"PASS  P{version} → P4.1 keeps the original bytes, player, world, history, terrain, "
              "camp and Bracken" + (" plus all prior patches, supplies and tame data." if version == 2 else "."),
              flush=True)


if __name__ == "__main__":
    exercise(1, "solo", "resume")
    exercise(2, "field-dart", "field-reload")
