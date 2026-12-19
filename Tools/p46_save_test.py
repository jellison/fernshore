#!/usr/bin/env python3
"""Upgrade a live P4.6 coast and keep both modes isolated on the same seed.

Set FERN_P46 to the old executable and FERN_EXE to P4.10, or use GODOT for
the built P4.10 source tree. The test only writes to a temporary profile.
"""
import json
import os
from pathlib import Path
import subprocess
import tempfile

from upgrade_test import GAME, play


def launch(folder, *options, reject=False):
    exe = os.environ.get("FERN_EXE")
    args = [exe] if exe else [os.environ.get("GODOT", "godot"), "--path", str(GAME)]
    stop = folder / "stop"
    stop.touch()
    args.extend(["--headless", "--fixed-fps", "60", "--", "--loopback",
                 f"--save-dir={folder}", f"--stop-file={stop}", *options])
    if reject:
        args.append("--dedicated")  # Unreadable saves must fail before listening.
    result = subprocess.run(args, timeout=120, text=True, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT)
    print(result.stdout, flush=True)
    if reject:
        assert result.returncode == 2 and "Save unreadable" in result.stdout
    else:
        assert result.returncode == 0 and "ERROR:" not in result.stdout and "FAIL " not in result.stdout


def reopen(active, other, *options):
    # Check actual writes, independent of how the launcher stores its selection.
    before, untouched = active.read_bytes(), other.read_bytes()
    if not options:
        # A normal launch now waits at the title. Opening and closing the
        # catalog must leave both saves intact. Seed alone loads the last mode.
        launch(active.parent)
        assert active.read_bytes() == before and other.read_bytes() == untouched
        options = (f"--seed={json.loads(before)['State']['Seed']}",)
    launch(active.parent, *options)
    after = active.read_bytes()
    assert after != before and other.read_bytes() == untouched, f"Expected only {active.name} to change"
    first, second = (json.loads(blob)["State"] for blob in (before, after))
    assert all(first[k] == second[k] for k in ("World", "Seed", "Terrain", "Camp"))
    assert first["Frame"]["Users"][0]["Id"] == second["Frame"]["Users"][0]["Id"]


def exercise(folder):
    old = Path(os.environ.get("ROOT", GAME.parents[1])) / "bin/previous46/Fernshore.x86_64"
    sandbox = folder / "coast-417.json"
    survival = folder / "survival-417.json"
    backup = folder / "coast-417.json.p6"
    original = play(folder, os.environ.get("FERN_P46", str(old)), "solo")
    raw = sandbox.read_bytes()
    before = original["State"]
    assert before["Version"] == 6 and before["Terrain"] and before["Camp"]["TimberLeft"] == 40
    assert before["Frame"]["Dino"]["Rider"] == before["Frame"]["Users"][0]["Id"]

    launch(folder, "--survival", "--seed=417")
    fresh = json.loads(survival.read_bytes())
    state = fresh["State"]
    assert state["Version"] == 7 and state["Seed"] == 417 and state["World"] != before["World"]
    assert state["Camp"]["Survival"] and not state["Camp"]["Parts"] and not state["Camp"]["TimberLeft"]
    assert not state["Terrain"] and not state["Field"]["Discoveries"] and not fresh["History"]
    assert "Dino" not in state["Frame"] and not state["Frame"]["Users"][0]["Bag"]
    assert state["Frame"]["Users"][0]["Id"] != before["Frame"]["Users"][0]["Id"]
    reopen(survival, sandbox)
    assert sandbox.read_bytes() == raw and not backup.exists()
    print("PASS  Fresh Survival, title-only launch and seed-only restart left the P4.6 coast untouched.", flush=True)

    saved_survival = survival.read_bytes()
    # The resume probe dismounts the original rider and visits another seed.
    upgraded = play(folder, os.environ.get("FERN_EXE"), "resume")
    after = upgraded["State"]
    assert after["Version"] == 7 and not after["Camp"].get("Survival")
    assert backup.read_bytes() == raw and survival.read_bytes() == saved_survival
    assert all(before[k] == after[k] for k in ("World", "Seed", "Terrain"))
    assert all(after["Camp"][k] == v for k, v in before["Camp"].items())
    assert all(receipt in upgraded["History"] for receipt in original["History"])
    a, b = before["Frame"], after["Frame"]
    assert a["Users"][0]["Id"] == b["Users"][0]["Id"] and not b["Dino"].get("Rider")
    assert all(a["Dino"][k] == b["Dino"][k] for k in ("Id", "Pack"))
    assert a["Danger"]["Hunter"]["Id"] == b["Danger"]["Hunter"]["Id"]
    for key in ("Id", "Pattern", "Wild"):
        assert [h[key] for h in a["Herd"]] == [h[key] for h in b["Herd"]]
    print("PASS  Mounted P4.6 save upgraded with its edits, identities and exact .p6 backup.", flush=True)

    reopen(sandbox, survival)
    reopen(survival, sandbox, "--survival")
    reopen(survival, sandbox)
    assert backup.read_bytes() == raw and survival.read_bytes() != saved_survival
    print("PASS  Both modes remember the last selection and keep separate same-seed worlds.", flush=True)

    for source, wrong, mode in ((sandbox, survival, "--survival"), (survival, sandbox, "--sandbox")):
        branch = folder / mode[2:]
        branch.mkdir()
        misplaced = branch / wrong.name
        misplaced.write_bytes(source.read_bytes())
        launch(branch, mode, "--seed=417", reject=True)
        assert misplaced.read_bytes() == source.read_bytes() and not (branch / source.name).exists()
    print("PASS  A save under the wrong mode name is rejected in both directions without rewriting it.")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(prefix="fernshore-p46-") as tmp:
        exercise(Path(tmp))
