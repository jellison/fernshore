"""Load a real P4.10 hotbar in P4.11, equip a hammer, and check a further restart."""
import os
import uuid
from math import hypot
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest.mock import patch

from worlds_test import visit, identities

def kit(session, user):
    pos = user.pose()["Pos"]
    for kind in ("wood", "stone"):
        patch = min((p for p in user.state["Field"]["Spots"] if p["Kind"] == kind),
                    key=lambda p: hypot(p["X"] - pos["X"], p["Z"] - pos["Z"]))
        session.changed(user, "gather", Id=patch["Id"])
    session.equip_tool(user, "axe", 2, craft=True)


def add_hammer(session, user):
    assert user.pose()["Belt"] == [None, None, "axe", None, None, None, None, None]
    assert user.pose()["Selected"] == 2
    session.equip_tool(user, "hammer", 0, craft=True)


def run(root):
    profile = uuid.uuid4().hex
    with patch.dict(os.environ, FERN_EXE=os.environ["FERN_P410"]):
        old = visit(root, profile, "--new-world=Juniper", "--seed=11209", interact=kit, version=8)
    world = "--world=" + old["World"]
    current = visit(root, profile, world, interact=add_hammer, version=8)
    assert identities(current) == identities(old) and current["WorldName"] == "Juniper"
    print("PASS  P4.10 named world, axe on slot 3, selected slot and all identities carried over.")
    final = visit(root, profile, world, version=8)
    pose = final["Frame"]["Users"][0]
    assert pose["Selected"] == 0 and pose["Belt"] == ["hammer", None, "axe", None, None, None, None, None]
    assert pose["Bag"] == {"hammer": 1, "axe": 1}
    assert identities(final) == identities(current)
    assert final["Camp"] == current["Camp"] and final["Field"] == current["Field"]
    print("PASS  New hammer in slot 1 survived another restart alongside the axe, with materials spent once.")


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-p410-") as tmp:
        run(Path(tmp))
