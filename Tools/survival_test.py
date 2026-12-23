#!/usr/bin/env python3
"""Walk two fresh coasts through survival, ending with a mounted save and restart."""
import json
import os
from pathlib import Path
import subprocess
import tempfile

GAME = Path(__file__).resolve().parents[1] / "Game"


def play(folder, seed, route):
    executable = os.environ.get("FERN_EXE")
    args = [executable] if executable else [os.environ.get("GODOT", "godot"), "--path", str(GAME)]
    args += ["--headless", "--fixed-fps", "60", "--", "--loopback", "--survival",
             f"--seed={seed}", f"--save-dir={folder}", f"--probe=survival-{route}"]
    result = subprocess.run(args, text=True, timeout=120, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    print(result.stdout, flush=True)
    if result.returncode or "ERROR:" in result.stdout or "FAIL " in result.stdout:
        raise RuntimeError(f"Survival route {route} failed on {seed}")
    assert not (folder / f"coast-{seed}.json").exists(), "A sandbox save appeared during survival"
    state = json.loads((folder / f"survival-{seed}.json").read_bytes())["State"]
    assert state["Seed"] == seed and state["Camp"]["Survival"]
    assert not state["Camp"]["TimberLeft"] and state["Frame"].get("Dino") is None
    assert len(state["Frame"]["Users"]) == 1 and len(state["Frame"]["Herd"]) == 4
    return state


def exercise(seed, method, trait):
    with tempfile.TemporaryDirectory(prefix="fernshore-survival-") as root:
        folder = Path(root).resolve()
        fresh = play(folder, seed, "new")
        origin = fresh["Frame"]
        assert not fresh["Camp"]["Parts"] and not fresh["Field"]["Discoveries"]
        assert not origin["Users"][0]["Bag"] and not any(a.get("Trait") for a in origin["Herd"])
        player = origin["Users"][0]["Id"]
        coast = play(folder, seed, method)
        resumed = play(folder, seed, "resume")
        assert origin["Seconds"] < coast["Frame"]["Seconds"] < resumed["Frame"]["Seconds"]
        assert fresh["Terrain"] == coast["Terrain"] == resumed["Terrain"]
        assert coast["Field"] == resumed["Field"]
        before, after = coast["Camp"], resumed["Camp"]
        assert len(before["Parts"]) == len(after["Parts"]) == 2 and before["Delivered"] == after["Delivered"] == 12
        assert after["LargestHaul"] == 2
        for original, part in zip(before["Parts"], after["Parts"]):
            expected = original | {"Items": {"timber": 2}} if original.get("Items") == {} else original
            assert part == expected
        timber = [s for s in coast["Field"]["Spots"] if s["Kind"] == "timber"]
        assert sum(bool(s.get("Shore")) for s in timber) == 4
        assert all(s.get("Cuts", 0) == int(bool(s.get("Shore"))) and s["Ready"] == 0 for s in timber)
        assert {"wood", "stone", "reed", "bloom", "timber"} <= set(coast["Field"]["Discoveries"])
        for world, rider in ((coast, player), (resumed, None)):
            frame = world["Frame"]
            user = frame["Users"][0]
            assert world["World"] == fresh["World"] and user["Id"] == player and not user["Deaths"]
            assert user["Bag"] == coast["Frame"]["Users"][0]["Bag"]
            assert user["Bag"]["axe"] == user["Bag"]["hoe"] == 1
            assert user["Bag"].get("bloom", 0) == (2 if method == "dart" else 0)
            assert user["Belt"] == coast["Frame"]["Users"][0]["Belt"]
            assert frame["Danger"]["Hunters"][0]["Id"] == origin["Danger"]["Hunters"][0]["Id"]
            for old, current in zip(origin["Herd"], frame["Herd"]):
                assert all(old[k] == current[k] for k in ("Id", "Wild", "Pattern", "Home"))
            tame = frame["Herd"][0]
            assert tame["Trait"] == trait and tame["Quality"] == 100 and tame.get("Rider") == rider
            assert sum(tame["Bonus"]) == 6 and tame["Bonus"] == coast["Frame"]["Herd"][0]["Bonus"]
            assert tame["Pack"] == {"Gear": "saddle", "Items": {"timber": 2} if rider else {}}
            assert not any(a.get("Trait") for a in frame["Herd"][1:])
        print(f"PASS  {seed}  •  {trait}  •  Four harvests funded a chest, a shelter, a saddle and two cargo timber."
              " All survive restart.", flush=True)


if __name__ == "__main__":
    exercise(417, "calm", "Contented")
    exercise(932, "dart", "Resilient")
