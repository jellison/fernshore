#!/usr/bin/env python3
"""Two TCP guests start empty, earn their first chest and resume together.

Run like lan_test.py. Both modes use the same seed and temporary save directory.
All progress comes from guest actions, with no grants or save-file edits.
"""
from math import hypot
from pathlib import Path
from tempfile import TemporaryDirectory

from cargo_lan_test import action, contest
from herd_lan_test import pair, replay
from joinery_lan_test import CHEST, check, find, transfer
from lan_test import require, server


def no_starter(users):
    for c in users:
        require(c.camp["Survival"] and c.camp["TimberLeft"] == 0, "Unexpected starter stock")
        for frame in (c.state["Frame"], c.frame):
            require("Dino" not in frame, "Bracken was present in survival")
            require(frame["Herd"] and all(not h.get("Trait") for h in frame["Herd"]),
                    "Expected an untamed herd")


def exercise(root):
    # A valid Bracken ID from the same seed must have no meaning in survival.
    with server(root, "dedicated") as s:
        guest = s.join()
        bracken = guest.frame["Dino"]["Id"]
        sandbox = root / "world" / "coast-417.json"
    original = sandbox.read_bytes()

    with server(root, "dedicated", survival=True) as s:
        users = pair(s)
        a, b = users
        no_starter(users)
        empty = a.camp
        site = dict(X=-1, Z=6, Kind=CHEST)
        require(a.state["World"] != guest.state["World"], "Sandbox opened as survival")
        require(not empty["Parts"] and not empty["Delivered"], "Prebuilt camp")
        require(not a.state["Field"]["Discoveries"], "Free material discoveries")
        require(all(not any(u["Bag"].values()) for u in a.frame["Users"]), "Free starting items")
        for op in ("follow", "wait", "mount", "equip"):
            action(s, a, op, False)
            action(s, b, op, False, Id=bracken)
        action(s, b, "store", False, Id=empty["StackId"], Count=1)
        action(s, b, "craft", False, Id="axe")
        _, denial = action(s, a, "place", False, **site)
        require("hammer" in denial["Note"].lower(), f"Unexpected empty-hand denial: {denial}")
        require(a.camp == b.camp == empty and not a.edits and not b.edits,
                "Rejected starter requests changed the world")
        print("PASS  Two empty satchels, wild herd, no starter camp or Bracken commands", flush=True)

        for index, c in enumerate(users):
            s.gather_pair(c, second=bool(index))
            s.equip_tool(c, "hammer", slot=index, craft=True)
        _, denial = action(s, a, "place", False, **site)
        require("timber" in denial["Note"].lower(), f"Unexpected build denial: {denial}")
        spots = a.state["Field"]["Spots"]
        shore = [p for p in spots if p.get("Shore") and p["Kind"] == "timber"]
        require(shore, "No timber near landfall")
        wood = min(shore, key=lambda p: hypot(p["X"] + 8, p["Z"] - 9))
        s.walk(a, "X", wood["X"])
        s.walk(a, "Z", wood["Z"])
        _, denial = action(s, a, "gather", False, Id=wood["Id"])
        require("axe" in denial["Note"].lower(), f"Unexpected harvest denial: {denial}")
        action(s, a, "craft", Id="axe")
        action(s, a, "chop", False, Id=wood["Id"])
        s.equip_tool(a, "axe", slot=7)
        action(s, a, "gather", False, Id=wood["Id"])
        s.changed(a, "chop", Id=wood["Id"])
        action(s, a, "select", Item="hammer", Slot=0)
        field = b.edits[-1]["Field"]
        require(next(p for p in field["Spots"] if p["Id"] == wood["Id"])["Cuts"] == 1, "Missing first axe hit")
        require(set(field["Discoveries"]) == {"wood", "stone", "timber"},
                "Second guest missed a discovery")
        s.walk(a, "Z", 8.3)
        s.walk(a, "X", 0)
        action(s, a, "store", False, Id=empty["StackId"], Count=4, Incoming=True)
        s.changed(a, "place", **site)
        chest = find(a.camp, CHEST, -1, 6)["Id"]
        check(s, users, 0, {}, [{"axe": 1}, {"wood": 1, "stone": 1}])
        print("PASS  Flint axe required, one shore harvest paid exactly for the first chest", flush=True)

        for item in ("wood", "stone"):
            s.changed(b, "transfer", **transfer(chest, item, 1, 1, 0, True))
        s.changed(a, "transfer", **transfer(chest, "axe", 1, 1, 0, True))
        s.changed(b, "craft", Id="hoe")
        denied = [action(s, a, "place", False, X=1, Z=6, Kind=CHEST),
                  action(s, b, "remove", False, Id=chest, Kind=CHEST)]
        check(s, users, 0, {"axe": 1}, [{}, {"hoe": 1}])
        saved = a.camp
        print("PASS  Partner crafted a hoe using shared discoveries and stored materials", flush=True)

    require((root / "world" / "survival-417.json").is_file(), "Missing survival save")
    with server(root, "dedicated", survival=True) as s:
        users = pair(s, users)
        a, b = users
        no_starter(users)
        replay(s, users, denied)
        require(all(c.camp == saved and c.state["Field"] == field for c in users),
                "Restart changed the chest, discoveries or harvest deadlines")
        check(s, users, 0, {"axe": 1}, [{}, {"hoe": 1}])
        print("PASS  Restart kept identities, satchels, chest, discoveries and a partially cut tree", flush=True)

        take = transfer(chest, "axe", 1, 0, 1, False)
        owner, _ = contest(s, users, [c.make("transfer", **take) for c in users])
        builder, _ = contest(s, users, [c.make("remove", Id=chest, Kind=CHEST) for c in users])
        bags = [{"hammer": 1}, {"hammer": 1, "hoe": 1}]
        bags[owner]["axe"] = 1
        bags[builder]["timber"] = 4
        expected = {c.player: bag for c, bag in zip(users, bags)}
        s.until(lambda: all(c.camp == empty and
                            {u["Id"]: u["Bag"] for u in c.frame["Users"]} == expected
                            for c in users), "one axe and one full refund into satchels")
        replay(s, users, denied)
        require(a.camp == b.camp == empty, "Replay restored stock or duplicated timber")
        print("PASS  Contested withdrawal and salvage returned one axe and four timber", flush=True)
        cutter = users[owner]
        s.walk(cutter, "X", wood["X"])
        s.walk(cutter, "Z", wood["Z"])
        s.equip_tool(cutter, "axe", slot=7)
        for _ in range(3):
            s.changed(cutter, "chop", Id=wood["Id"])
            start = cutter.frame["Seconds"]
            s.until(lambda: cutter.frame["Seconds"] > start + .4, "axe recovery")
        action(s, cutter, "gather", False, Id=wood["Id"])
        s.until(lambda: cutter.pose()["Bag"].get("timber") == 12 + 4 * (owner == builder), "three remaining axe hits")
        print("PASS  A guest finished the tree after restart and a fifth hit paid nothing", flush=True)

    require(sandbox.read_bytes() == original, "Survival overwrote the same-seed sandbox")
    print("PASS  Same-seed sandbox stayed byte-for-byte unchanged", flush=True)


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-survival-") as path:
        exercise(Path(path))
