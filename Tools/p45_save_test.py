"""Load the prior desktop save, confirm identity and preserve original bytes."""
from pathlib import Path
import os
import tempfile
from upgrade_test import play

def run():
    with tempfile.TemporaryDirectory(prefix="fernshore-joinery-") as tmp:
        root = Path(tmp)
        before = play(root, os.environ["FERN_P45"], "solo")["State"]
        original = (root / "coast-417.json").read_bytes()
        after = play(root, os.environ.get("FERN_EXE"), "resume")["State"]
        assert (before["Version"], after["Version"]) == (5, 7)
        assert (root / "coast-417.json.p5").read_bytes() == original
        for key in ("World", "Terrain", "Camp", "Seed"):
            assert before[key] == after[key], key
        a, b = before["Frame"], after["Frame"]
        assert a["Dino"]["Rider"] == b["Users"][0]["Id"]
        assert not b["Dino"].get("Rider")
        for key in ("Pack", "Id"):
            assert a["Dino"][key] == b["Dino"][key]
        assert a["Danger"]["Hunter"]["Id"] == b["Danger"]["Hunter"]["Id"]
        for key in ("Pattern", "Wild", "Id"):
            assert [animal[key] for animal in a["Herd"]] == [animal[key] for animal in b["Herd"]]
        print("PASS  P4.5 mounted save reopened in P4.10, dismounted and changed coasts. Terrain, buildings, identities, markings and gear survived. Original .p5 copy matches byte for byte.")

if __name__ == "__main__":
    run()
