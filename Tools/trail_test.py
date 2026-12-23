#!/usr/bin/env python3
"""A single Survival journey from spawn through a real pursuit to a saved delivery."""
from pathlib import Path
from tempfile import TemporaryDirectory
from survival_test import play


def run():
    with TemporaryDirectory(prefix="fernshore-trail-") as root:
        folder = Path(root).resolve()
        fresh = play(folder, 417, "new")
        delivered = play(folder, 417, "trail")
        resumed = play(folder, 417, "delivered")
        origin = fresh["Frame"]
        assert not fresh["Camp"]["Parts"] and not fresh["Field"]["Discoveries"]
        assert not origin["Users"][0]["Bag"] and not any(a.get("Trait") for a in origin["Herd"])
        assert fresh["World"] == delivered["World"] == resumed["World"]
        assert delivered["Camp"] == resumed["Camp"] and delivered["Field"] == resumed["Field"]
        assert origin["Seconds"] < delivered["Frame"]["Seconds"] < resumed["Frame"]["Seconds"]
        camp = resumed["Camp"]
        assert len(camp["Parts"]) == 2 and camp["LargestHaul"] == 24
        assert [p["Items"] for p in camp["Parts"] if "Items" in p] == [{"timber": 24}]
        logs = [p for p in resumed["Field"]["Spots"] if p["Kind"] == "timber" and not p.get("Shore")]
        # One six-timber chop on each tree leaves four standing, partially cut trunks.
        assert len(logs) == 4 and all(p.get("Cuts") == 1 and p["Ready"] == 0 for p in logs)
        for state in (delivered, resumed):
            frame = state["Frame"]
            user = frame["Users"][0]
            tame = frame["Herd"][0]
            danger = frame["Danger"]
            assert user["Id"] == origin["Users"][0]["Id"] and not user["Deaths"] and user["Health"] == 100
            assert user["Bag"]["axe"] == 1 and not user["Bag"].get("timber")
            assert tame["Id"] == origin["Herd"][0]["Id"] and tame["Leader"] == user["Id"]
            assert tame["Trait"] == "Contented" and tame["Pack"] == {"Gear": "harness", "Items": {}}
            assert danger["Hunters"][0]["Id"] == origin["Danger"]["Hunters"][0]["Id"]
            assert not danger["Caches"] and danger["Wounds"].get(tame["Id"], {}).get("Hp", 100) == 100
            # Check the order of the live encounter independent of other sound effects.
            cues = [sound["Kind"] for sound in danger["Sounds"]]
            required = ["warning", "lure", "windup", "dodge", "snap", "windup", "dodge", "snap"]
            assert [cue for cue in cues if cue in required] == required, cues
        print("PASS  417  •  Drew pursuit off the hauler, dodged twice and delivered 24 timber."
              " The same player, follower, empty harness and full chest survived restart.", flush=True)


if __name__ == "__main__":
    run()
