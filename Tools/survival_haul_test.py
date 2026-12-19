#!/usr/bin/env python3
"""Verify the complete survival pack route on 417, including a real restart."""
from pathlib import Path
from tempfile import TemporaryDirectory
from survival_test import play


def run():
    with TemporaryDirectory(prefix="fernshore-survival-haul-") as root:
        folder = Path(root).resolve()
        fresh = play(folder, 417, "new")
        delivered = play(folder, 417, "haul")
        restored = play(folder, 417, "delivered")
        assert fresh["World"] == delivered["World"] == restored["World"]
        assert delivered["Camp"] == restored["Camp"] and delivered["Field"] == restored["Field"]
        assert fresh["Terrain"] == restored["Terrain"]
        camp = restored["Camp"]
        assert camp["LargestHaul"] == 24 and camp["Delivered"] == 12 and not camp["TimberLeft"]
        assert [p["Items"] for p in camp["Parts"] if "Items" in p] == [{"timber": 24}]
        patches = [p for p in restored["Field"]["Spots"] if p["Kind"] == "timber"]
        inland = [p for p in patches if not p.get("Shore")]
        assert len(inland) == 4 and all(p["Ready"] > restored["Frame"]["Seconds"] for p in inland)
        assert sum(p["Ready"] > 0 for p in patches if p.get("Shore")) == 3
        for state in (delivered, restored):
            frame = state["Frame"]
            player = frame["Users"][0]
            animal = frame["Herd"][0]
            danger = frame["Danger"]
            assert player["Id"] == fresh["Frame"]["Users"][0]["Id"] and not player["Deaths"]
            assert player["Bag"]["axe"] == 1 and not player["Bag"].get("timber")
            assert animal["Id"] == fresh["Frame"]["Herd"][0]["Id"] and animal["Leader"] == player["Id"]
            assert animal["Trait"] == "Contented" and animal["Pack"] == {"Gear": "harness", "Items": {}}
            assert danger["Hunter"]["Id"] == fresh["Frame"]["Danger"]["Hunter"]["Id"]
            assert danger["Hunter"]["Pos"] != fresh["Frame"]["Danger"]["Hunter"]["Pos"]
            assert danger["Wounds"].get(animal["Id"], {}).get("Hp", 100) > 0 and not danger["Caches"]
        print("PASS  417  •  Live patrol, four inland bundles, one 24-timber delivery and a restored survival chest.")


if __name__ == "__main__":
    run()
