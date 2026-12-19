#!/usr/bin/env python3
"""Bring a completed Survival expedition from P4.8 into the current build.

FERN_P48 points at the old standalone executable. Set FERN_EXE for the
current export, or use GODOT to launch the current project. All data comes
from normal player actions in a temporary save directory.
"""
import os
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest.mock import patch

from survival_test import play


def exercise(folder):
    with patch.dict(os.environ, FERN_EXE=os.environ["FERN_P48"]):
        fresh = play(folder, 417, "new")
        before = play(folder, 417, "haul")
    profile = folder / "profile.txt"
    identity = profile.read_bytes()
    assert before["World"] == fresh["World"] and before["Camp"]["LargestHaul"] == 24
    assert [p["Items"] for p in before["Camp"]["Parts"] if "Items" in p] == [{"timber": 24}]
    prior = before["Frame"]
    owner = prior["Users"][0]
    assert owner["Id"] == fresh["Frame"]["Users"][0]["Id"] and owner["Bag"]["axe"] == 1
    assert "axe" in owner["Belt"] and not owner["Bag"].get("timber")
    assert prior["Herd"][0]["Leader"] == owner["Id"]
    assert prior["Herd"][0]["Pack"] == {"Gear": "harness", "Items": {}}

    # Also reopen the new build's own save to catch delayed duplication.
    elapsed = prior["Seconds"]
    for _ in range(2):
        now = play(folder, 417, "delivered")
        assert profile.read_bytes() == identity and now["Version"] == before["Version"] == 7
        for key in ("World", "Seed", "Terrain", "Camp", "Field"):
            assert now[key] == before[key], f"Changed {key} during upgrade"
        frame = now["Frame"]
        assert frame["Seconds"] > elapsed
        elapsed = frame["Seconds"]
        assert frame["Danger"]["Hunter"]["Id"] == prior["Danger"]["Hunter"]["Id"]
        assert frame["Danger"]["Caches"] == prior["Danger"]["Caches"]
        for key in ("Id", "Bag", "Belt", "Selected", "Deaths", "Health"):
            assert frame["Users"][0][key] == owner[key], f"Changed player {key}"
        for old, current in zip(prior["Herd"], frame["Herd"]):
            for key in ("Id", "Home", "Pattern", "Wild", "Trait", "Bonus", "Quality", "Pack", "Leader"):
                assert old.get(key) == current.get(key), f"Changed {old['Id']} {key}"
    print("PASS  P4.8 24-timber delivery survived two restarts with one chest load, original "
          "traveler, hotbar, follower, harness and discoveries.", flush=True)


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-p48-") as tmp:
        exercise(Path(tmp))
