#!/usr/bin/env python3
"""Take a loaded pack from the P3 executable into P4."""
from pathlib import Path
import os
import tempfile

from upgrade_test import play


with tempfile.TemporaryDirectory(prefix="fernshore-p3-save-") as tmp:
    root = Path(tmp)
    prior = os.environ["FERN_P3"]
    current = os.environ.get("FERN_EXE")
    play(root, prior, "field-new")
    old = play(root, prior, "field-haul")["State"]
    original = (root / "coast-417.json").read_bytes()
    new = play(root, current, None)["State"]
    assert (old["Version"], new["Version"]) == (3, 7)
    assert (root / "coast-417.json.p3").read_bytes() == original
    for key in ["Seed", "World", "Terrain", "Camp", "Field"]:
        assert old[key] == new[key], key
    for key in ["Id", "Bag"]:
        assert old["Frame"]["Users"][0][key] == new["Frame"]["Users"][0][key], key
    for before, after in zip(old["Frame"]["Herd"], new["Frame"]["Herd"], strict=True):
        for key in ["Id", "Pack", "Trait", "Bonus", "Wild"]:
            assert before.get(key) == after.get(key), key
    animal = new["Frame"]["Herd"][0]
    assert animal["Pack"]["Gear"] == "harness" and animal["Pack"]["Items"]["timber"] == 24
    print("PASS  P4 opens a P3 coast with the satchel, discovered recipes and loaded pack intact.", flush=True)
    (root / "stop").unlink()
    # Keep the original hauling benchmark deterministic after migration.
    returned = play(root, current, "field-return", baseline=True)["State"]
    assert returned["Camp"]["Delivered"] == 24
    assert returned["Frame"]["Herd"][0]["Rider"] == returned["Frame"]["Users"][0]["Id"]
    assert (root / "coast-417.json.p3").read_bytes() == original
    print("PASS  The P3 delivery finishes on the P4 baseline and the player mounts the same animal.", flush=True)
