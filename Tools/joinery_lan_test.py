#!/usr/bin/env python3
"""P4.6 shared building and storage, two TCP guests and a dedicated restart.

The test uses the seed 417 starter camp. It gathers nearby flint and driftwood
and spends only the existing timber. No fixture edits or debug grants are used.
Run like lan_test.py, using GODOT or FERN_EXE.
"""
from pathlib import Path
from tempfile import TemporaryDirectory

from cargo_lan_test import action, contest
from herd_lan_test import pair, replay
from lan_test import require, server


WALL, BASE, FLOOR, ROOF, DOOR, CHEST = 0, 4, 5, 6, 7, 8


def find(camp, kind, x, z):
    return next(p for p in camp["Parts"] if (p["Kind"], p["X"], p["Z"]) == (kind, x, z))


def transfer(identity, item, amount, bag, stored, incoming):
    return dict(Id=identity, Item=item, Count=amount, Incoming=incoming,
                Expected=f"chest|{bag}|{stored}")


def check(session, users, stock, stored, bags):
    # The camp edit and the authoritative inventory frame travel separately.
    # Both guests must agree about both bags as well as the shared chest.
    # The tools stay in each player's own bag even while building from a chest.
    expected = {u.player: {"hammer": 1, **bag} for u, bag in zip(users, bags)}

    def matches(c):
        held = {u["Id"]: {k: n for k, n in u["Bag"].items() if n} for u in c.frame["Users"]}
        return (held == expected and c.camp["TimberLeft"] == stock
                and find(c.camp, CHEST, -1, 6)["Items"] == stored)
    session.until(lambda: all(matches(c) for c in users),
                  f"stock {stock}, chest {stored}, bags {expected}")
    require(users[0].camp == users[1].camp, "Guests see different camp data")


def exercise(root):
    with server(root, "dedicated") as s:
        users = pair(s)
        a, b = users
        original = a.camp
        require(original["TimberLeft"] == 44, "Expected seed 417 starter stock")

        # Both builders earn one hammer. Each has one set of ingredients
        # left to contribute to the chest, for one knife and one axe.
        for index, c in enumerate(users):
            s.gather_pair(c, second=bool(index))
            s.equip_tool(c, "hammer", slot=index, craft=True)
        s.changed(a, "place", X=-1, Z=6, Kind=BASE)
        s.changed(b, "place", X=-1, Z=6, Kind=FLOOR)
        action(s, a, "place", False, X=-1, Z=6, Kind=ROOF)
        s.changed(a, "place", X=-1, Z=5, Kind=DOOR)
        door = find(a.camp, DOOR, -1, 5)["Id"]
        s.changed(b, "gate", Id=door, Kind=DOOR)
        s.changed(a, "place", X=-1, Z=6, Kind=ROOF)
        s.changed(b, "place", X=-1, Z=6, Kind=CHEST)
        chest = find(a.camp, CHEST, -1, 6)["Id"]
        action(s, b, "remove", False, Id=door, Kind=DOOR, Open=True)
        check(s, users, 28, {}, [{"wood": 1, "stone": 1}] * 2)
        print("PASS  Two guests assembled a foundation, floor, opening door, supported roof and chest",
              flush=True)

        for item in ("wood", "stone"):
            for n, c in enumerate(users):
                s.changed(c, "transfer", **transfer(chest, item, 1, 1, n, True))
        action(s, a, "remove", False, Id=chest, Kind=CHEST)
        action(s, b, "transfer", False, **transfer(chest, "wood", 1, 0, 1, False))
        check(s, users, 28, {"wood": 2, "stone": 2}, [{}, {}])
        take = transfer(chest, "wood", 2, 0, 2, False)
        winner, withdrawals = contest(s, users, [u.make("transfer", **take) for u in users])
        check(s, users, 28, {"stone": 2}, [{"wood": 2} if i == winner else {} for i in range(2)])
        s.changed(users[winner], "transfer", **transfer(chest, "wood", 2, 2, 0, True))
        replay(s, users, withdrawals)
        check(s, users, 28, {"wood": 2, "stone": 2}, [{}, {}])
        print("PASS  Nonempty chest protected, stale transfer rejected, one withdrawal and safe replay after restock",
              flush=True)

        # One knife leaves exactly enough for one axe. Both players have empty
        # bags for materials. Only the chest can cover either recipe.
        s.changed(a, "craft", Id="knife")
        check(s, users, 28, {"wood": 1, "stone": 1}, [{"knife": 1}, {}])
        crafter, crafted = contest(s, users, [u.make("craft", Id="axe") for u in users])
        bags = [{}, {}]
        bags[crafter]["axe"] = 1
        s.changed(a, "transfer", **transfer(chest, "knife", 1, 1, 0, True))
        check(s, users, 28, {"knife": 1}, bags)
        print("PASS  Two crafts competing for the final shared ingredients yielded one axe", flush=True)

        # Move all remaining timber to the chest. Six walls leave enough for
        # one more wall. Both proposed sites must be legal with enough timber.
        s.changed(a, "store", Id=original["StackId"], Count=28, Incoming=False)
        s.changed(a, "transfer", **transfer(chest, "timber", 28, 28, 0, True))
        check(s, users, 0, {"knife": 1, "timber": 28}, bags)
        for z in (1, 3):
            for x in (-5, -3, -1):
                s.changed(b, "place", X=x, Z=z, Kind=WALL)
        check(s, users, 0, {"knife": 1, "timber": 4}, bags)
        requests = [u.make("place", X=x, Z=5, Kind=WALL) for u, x in zip(users, (-5, -3))]
        builder, built = contest(s, users, requests)
        check(s, users, 0, {"knife": 1}, bags)
        saved = a.camp
        require(find(saved, DOOR, -1, 5)["Open"], "Door did not stay open")
        print("PASS  Six walls and one contested final placement spent exactly 28 stored timber",
              flush=True)

    with server(root, "dedicated") as s:
        users = pair(s, users)
        a, b = users
        for receipts in (withdrawals, crafted, built):
            replay(s, users, receipts)
        require(a.camp == b.camp == saved, "Restart or command replay changed camp identity or contents")
        check(s, users, 0, {"knife": 1}, bags)
        print("PASS  Restart preserved stacked pieces, open door, chest contents, player bags and receipts",
              flush=True)

        winning = find(saved, WALL, requests[builder]["X"], 5)
        contest(s, users, [u.make("remove", Id=winning["Id"], Kind=WALL) for u in users])
        check(s, users, 4, {"knife": 1}, bags)
        s.changed(users[1 - builder], "place", X=requests[1 - builder]["X"], Z=5, Kind=WALL)
        s.changed(b, "transfer", **transfer(chest, "knife", 1, 0, 1, False))
        bags[1]["knife"] = 1
        check(s, users, 0, {}, bags)
        contest(s, users, [u.make("remove", Id=chest, Kind=CHEST) for u in users])
        action(s, a, "transfer", False, **transfer(chest, "knife", 1, 0, 1, False))
        for kind in (ROOF, DOOR, WALL, FLOOR, BASE):
            for part in a.camp["Parts"]:
                if part["Kind"] == kind and part["Z"] > 0:
                    s.changed(a, "remove", Id=part["Id"], Kind=kind, Open=part["Open"])
        require(a.camp == b.camp == original, "Dismantling failed to restore the original 44 timber")
        print("PASS  Contested salvage refunded once, losing site rebuilt and all 44 timber recovered",
              flush=True)


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-joinery-") as path:
        exercise(Path(path))
