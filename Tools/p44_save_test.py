"""Open a P4.4 coast in P4.9. Point FERN_P44 and FERN_EXE at the two builds."""
import os
from pathlib import Path
import tempfile
from upgrade_test import play


def run():
    with tempfile.TemporaryDirectory(prefix="fernshore-mount-") as tmp:
        root = Path(tmp)
        before = play(root, os.environ["FERN_P44"], "solo")["State"]
        after = play(root, os.environ.get("FERN_EXE"), "resume")["State"]
        assert before["Version"] == 5 and after["Version"] == 7
        for name in ("World", "Terrain", "Camp", "Seed"):
            assert before[name] == after[name], name
        a, b = before["Frame"], after["Frame"]
        assert a["Dino"]["Rider"] == b["Users"][0]["Id"]
        assert not b["Dino"].get("Rider")
        assert a["Dino"]["Pack"] == b["Dino"]["Pack"]
        assert a["Dino"]["Id"] == b["Dino"]["Id"]
        assert a["Danger"]["Hunter"]["Id"] == b["Danger"]["Hunter"]["Id"]
        for key in ("Pattern", "Wild", "Id"):
            assert [animal[key] for animal in a["Herd"]] == [animal[key] for animal in b["Herd"]]
        print("PASS  P4.4 mounted save reopened in P4.9. Dismounted and switched coasts. All animal identities, markings, wild stats, gear, building and terrain edits survived.")


if __name__ == "__main__":
    run()
