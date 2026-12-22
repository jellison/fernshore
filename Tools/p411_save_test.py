"""Move a real P4.11 named world and its original character into P4.12.
Set FERN_P411 and FERN_EXE to the older and newer builds, respectively.
Only the marked branch stages a return order in the temporary world.
"""
import json
import os
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest.mock import patch
import uuid

from worlds_test import visit, identities, layout
from p410_save_test import kit, add_hammer


def run(root):
    profile = uuid.uuid4().hex
    with patch.dict(os.environ, FERN_EXE=os.environ["FERN_P411"]):
        old = visit(root, profile, "--new-world=Juniper", "--seed=11209", interact=kit, version=8)
    option = "--world=" + old["World"]
    path = root / "world" / "worlds" / (old["World"] + ".json")
    prior = json.loads(path.read_bytes())
    assert "Waypoint" in prior["State"]["Frame"]["Danger"]["Hunter"]
    current = visit(root, profile, option, interact=add_hammer, version=8)
    assert identities(current) == identities(old)
    assert current["Field"] == prior["State"]["Field"]
    assert current["Camp"] == prior["State"]["Camp"]
    assert layout(old)[1:3] == layout(current)[1:3]
    print("PASS  Unmodified P4.11 save kept the seeded habitat, structures, character, animals and equipped axe.")
    final = visit(root, profile, option, version=8)
    u = final["Frame"]["Users"][0]
    assert identities(final) == identities(old)
    assert u["Selected"] == 0 and u["Belt"] == ["hammer", None, "axe", None, None, None, None, None]
    assert u["Bag"] == {"hammer": 1, "axe": 1}
    print("PASS  Freshly crafted hammer and old axe survived another dedicated restart.")

    # Exercise the retired behavior on a branch of this same older save.
    frame = prior["State"]["Frame"]
    hunter = frame["Danger"]["Hunter"]
    hunter.update(Mode="return", Time=3, Waypoint=2)
    animal = frame["Herd"][0]
    animal.update(Mood="roam", Destination=animal["Home"], Timer=7)
    path.write_text(json.dumps(prior))
    new = visit(root, profile, option, version=8)
    h = new["Frame"]["Danger"]["Hunter"]
    assert identities(old) == identities(new)
    assert "Waypoint" not in h and h["Mode"] == "patrol" and h["Pos"] == hunter["Pos"]
    assert new["Frame"]["Herd"][0]["Mood"] == "graze"
    print("PASS  Staged old return orders cleared in place without losing the individual animals.")


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-p411-") as tmp:
        run(Path(tmp))
