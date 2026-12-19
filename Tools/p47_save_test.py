#!/usr/bin/env python3
"""Open real P4.7 mounted worlds on P4.10, retaining save format 7.

Set FERN_P47 to the previous release and FERN_EXE to this release, or
use GODOT for the current built source tree. Uses a disposable profile.
"""
import json
import os
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory
from unittest.mock import patch

from p46_save_test import reopen
from survival_test import play as survival
from upgrade_test import play as sandbox


def compare(before, after):
    assert before["Version"] == after["Version"] == 7
    for key in ("World", "Seed", "Terrain", "Camp", "Field", "Revision"):
        assert before[key] == after[key], f"Changed {key} while reopening the mounted world"
    a, b = before["Frame"], after["Frame"]
    assert a["Danger"]["Hunter"]["Id"] == b["Danger"]["Hunter"]["Id"]
    assert len(a["Users"]) == len(b["Users"]) == 1
    for key in ("Id", "Bag", "Belt", "Selected", "Deaths"):
        assert a["Users"][0][key] == b["Users"][0][key], key
    assert len(a["Herd"]) == len(b["Herd"]) == 4
    for old, current in zip(a["Herd"], b["Herd"]):
        for key in ("Id", "Wild", "Pattern", "Home", "Bonus", "Trait", "Pack", "Quality", "Rider"):
            assert old.get(key) == current.get(key), key
    if before["Camp"].get("Survival"):
        assert "Dino" not in b
        assert b["Herd"][0]["Rider"] == b["Users"][0]["Id"]
        assert b["Herd"][0]["Pack"] == {"Gear": "saddle", "Items": {"timber": 2}}
    else:
        assert b["Dino"]["Rider"] == b["Users"][0]["Id"]
        assert b["Dino"]["Id"] == a["Dino"]["Id"] and b["Dino"]["Pack"] == a["Dino"]["Pack"]


def exercise(folder):
    old = os.environ["FERN_P47"]
    coast = folder / "survival-417.json"
    pen = folder / "coast-417.json"
    with patch.dict(os.environ, FERN_EXE=old):
        acquired = survival(folder, 417, "calm")
    original = coast.read_bytes()
    prepared = sandbox(folder, old, "solo")["State"]
    assert coast.read_bytes() == original and acquired["World"] != prepared["World"]
    assert acquired["Frame"]["Users"][0]["Id"] != prepared["Frame"]["Users"][0]["Id"]
    assert acquired["Frame"]["Herd"][0]["Trait"] == "Contented"
    assert prepared["Terrain"] and prepared["Camp"]["TimberLeft"] == 40

    # The title must preserve both files. A seed-only launch must remember the prior mode.
    reopen(pen, coast)
    compare(prepared, json.loads(pen.read_bytes())["State"])
    reopen(coast, pen, "--survival", "--seed=417")
    compare(acquired, json.loads(coast.read_bytes())["State"])
    print("PASS  Both mounted P4.7 worlds reopened with distinct characters, seats and cargo.", flush=True)

    current = coast.read_bytes()
    after = sandbox(folder, os.environ.get("FERN_EXE"), "resume")["State"]
    assert coast.read_bytes() == current
    assert not after["Frame"]["Dino"].get("Rider")
    assert prepared["Frame"]["Dino"]["Id"] == after["Frame"]["Dino"]["Id"]
    assert all(after[k] == prepared[k] for k in ("World", "Terrain", "Camp"))

    # The survival route probes expect a profile containing only Survival.
    # Copy the unmodified save and its identity into a separate temporary branch.
    branch = folder / "delivery"
    branch.mkdir()
    for src in (folder / "profile.txt", coast):
        shutil.copyfile(src, branch / src.name)
    returned = survival(branch, 417, "resume")
    assert returned["World"] == acquired["World"] and returned["Field"] == acquired["Field"]
    animal = returned["Frame"]["Herd"][0]
    assert animal["Id"] == acquired["Frame"]["Herd"][0]["Id"]
    assert not animal.get("Rider") and animal["Pack"] == {"Gear": "saddle", "Items": {}}
    assert returned["Camp"]["LargestHaul"] == 2
    assert [p["Items"] for p in returned["Camp"]["Parts"] if "Items" in p] == [{"timber": 2}]
    print("PASS  Dismounted Bracken and switched seeds. Unloaded the original two timber from Ochre.", flush=True)


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-p47-") as tmp:
        exercise(Path(tmp))
