#!/usr/bin/env python3
"""Run the live timber route from an empty satchel on 417 with the wildlife active."""
import os
from pathlib import Path
import tempfile
from solo import play


def run():
    with tempfile.TemporaryDirectory(prefix="fernshore-expedition-") as root:
        def step(name):
            # No fixtures, time edits or baseline switch on the expedition route.
            return play(Path(root), os.environ.get("FERN_EXE"), "field-" + name)["State"]

        start = step("new")
        origin = start["Frame"]
        target = origin["Herd"][0]["Id"]
        player = origin["Users"][0]["Id"]
        hunter = origin["Danger"]["Hunters"][0]["Id"]
        assert not origin["Users"][0]["Bag"] and not any(a.get("Trait") for a in origin["Herd"])
        prior = 0.0
        spawn = origin["Danger"]["Hunters"][0]["Pos"]
        for name in ("haul", "return", "rider"):
            world = step(name)
            frame = world["Frame"]
            pack = frame["Herd"][0]
            danger = frame["Danger"]
            assert world["World"] == start["World"] and frame["Seconds"] > prior
            prior = frame["Seconds"]
            assert danger["Hunters"][0]["Id"] == hunter
            assert frame["Users"][0]["Id"] == player and not frame["Users"][0]["Deaths"]
            assert pack["Id"] == target and pack["Trait"] == "Contented"
            health = danger["Wounds"].get(target, {}).get("Hp", 100)
            assert 0 < health <= 100 and not danger["Caches"]
            print(f"TRAIL  {name}  •  {prior:.2f} s  •  {danger['Hunters'][0]['Mode']}  •  Ochre {health:.1f} HP")
            if name == "haul":
                assert pack["Pack"]["Gear"] == "harness" and pack["Pack"]["Items"]["timber"] == 24
                assert world["Camp"]["TimberLeft"] == 40
                # A free-roaming hunter need not cross this route. Check that
                # it actually moved and the pack was brought through alive.
                # The trail and rescue tests exercise forced encounters.
                h = danger["Hunters"][0]
                assert h["Pos"] != spawn and h["RoamStep"] > 0
                assert h["Mode"] != "return"
            else:
                assert pack["Pack"]["Gear"] == "saddle" and not pack["Pack"]["Items"].get("timber")
                assert world["Camp"]["Delivered"] == 24 and world["Camp"]["TimberLeft"] == 64
                assert pack.get("Rider") == (player if name == "return" else None)
        print("PASS  The hunter roamed freely. Rider and 24 timber made it home.")


if __name__ == "__main__":
    run()
