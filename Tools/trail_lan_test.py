#!/usr/bin/env python3
"""Two guests race the T-key transfer and unload operations in Survival.

Stage only the supplies, a waiting tame and the two guests' positions on a
closed, disposable server. Use real build, pack and chest actions from there.
The first chest alone cannot accept the final load. A second chest allows
a single delivery to span two destinations. Run like lan_test.py.
"""
import json
from pathlib import Path
from tempfile import TemporaryDirectory

from cargo_lan_test import action, contest
from herd_lan_test import member, pair, replay
from joinery_lan_test import CHEST, find, transfer
from lan_test import require, server


def stage(root):
    with server(root, "dedicated", survival=True) as s:
        users = pair(s)
    save = root / "world" / "survival-417.json"
    data = json.loads(save.read_bytes())
    frame = data["State"]["Frame"]
    tame = frame["Herd"][0]
    tame.update(Mood="wait", Trait="Contented", Trust=3, Bonus=[2, 2, 2])
    tame["Pos"].update(X=1.5, Y=3.1, Z=6)
    tame["Pack"] = {"Gear": "harness", "Items": {"timber": 12, "reed": 1}}
    for player in frame["Users"]:
        first = player["Id"] == users[0].player
        player["Pos"].update(X=0 if first else 1.3, Y=3.1, Z=8.4)
        player["Bag"]["timber"] = 741 if first else 6
        player["Bag"]["hammer"] = 1
    save.write_text(json.dumps(data))
    return users, tame["Id"]


def load(tame, bag, pack):
    return dict(Id=tame, Item="timber", Incoming=True, Count=bag,
                Expected=f"harness||{bag}|{pack}")


def check(s, users, tame, bags, pack, stored, best=0):
    expected = {u.player: n for u, n in zip(users, bags)}
    cargo = {"reed": 1}
    if pack:
        cargo["timber"] = pack

    def matches(c):
        counts = {p["Id"]: p["Bag"].get("timber", 0) for p in c.frame["Users"]}
        chests = {(p["X"], p["Z"]): p["Items"].get("timber", 0) for p in c.camp["Parts"]}
        return (counts == expected and chests == stored and c.camp.get("LargestHaul", 0) == best
                and member(c.frame, tame)["Pack"] == {"Gear": "harness", "Items": cargo})

    s.until(lambda: all(matches(c) for c in users), f"bags {bags}, pack {pack}, chests {stored}, best {best}")
    a, b = users
    require(a.camp == b.camp and a.camp["Delivered"] == 4 * len(stored), "Camp ledger mismatch")
    require(sum(bags) + pack + sum(stored.values()) + a.camp["Delivered"] == 759,
            "Timber lost or duplicated")


def exercise(root):
    users, tame = stage(root)
    near, far = (-1, 6), (-3, 8)
    with server(root, "dedicated", survival=True) as s:
        users = pair(s, users)
        a, b = users
        for c in users:
            s.equip_tool(c, "hammer")
        s.changed(a, "place", Kind=CHEST, X=near[0], Z=near[1])
        chest = find(a.camp, CHEST, *near)["Id"]
        s.changed(a, "transfer", **transfer(chest, "timber", 731, 737, 0, True))
        check(s, users, tame, (6, 6), 12, {near: 731})

        # Both requests fit, but their destination counts came from the same
        # stale view. Only one can still match after the first six are added.
        winner, loads = contest(s, users, [c.make("transfer", **load(tame, 6, 12)) for c in users])
        require("Stack changed" in loads[1 - winner][1]["Note"], "Unexpected load refusal")
        check(s, users, tame, (6, 0) if winner else (0, 6), 18, {near: 731})
        _, refused = action(s, users[winner], "unload", False, Id=tame, Count=12)
        require("Cargo changed" in refused["Note"], "Stale unload accepted")
        action(s, users[1 - winner], "transfer", **load(tame, 6, 18))
        replay(s, users, loads)
        check(s, users, tame, (0, 0), 24, {near: 731})
        print("PASS  Two quick loads raced. The stale load and unload left the pack intact.", flush=True)

        _, refused = action(s, b, "unload", False, Id=tame, Count=24)
        require("Make room for 5 more timber" in refused["Note"], "Incorrect chest overflow")
        check(s, users, tame, (0, 0), 24, {near: 731})
        s.changed(b, "place", Kind=CHEST, X=far[0], Z=far[1])
        check(s, users, tame, (0, 0), 24, {near: 727, far: 0})
        edits = [len(c.edits) for c in users]
        winner, drops = contest(s, users, [c.make("unload", Id=tame, Count=24) for c in users])
        require("Cargo changed" in drops[1 - winner][1]["Note"], "Unexpected unload refusal")
        check(s, users, tame, (0, 0), 0, {near: 750, far: 1}, 24)
        require(all(len(c.edits) == n + 1 for c, n in zip(users, edits)), "Multiple camp edits for one haul")
        saved = a.camp
        print("PASS  A chest with room for 19 refused all 24. One contested unload then split 23 + 1 "
              "and recorded one 24-timber haul.", flush=True)

    with server(root, "dedicated", survival=True) as s:
        users = pair(s, users)
        require(all(c.camp == saved for c in users), "Changed delivery or chests on restart")
        replay(s, users, loads)
        replay(s, users, drops)
        check(s, users, tame, (0, 0), 0, {near: 750, far: 1}, 24)
        require(all(not c.edits for c in users), "Replay published a second storage change")

        # Restore the exact 24 stack, so a missing receipt check really could
        # debit the pack a second time. Both old receipts must still replay.
        a = users[0]
        s.changed(a, "transfer", **transfer(chest, "timber", 24, 0, 750, False))
        action(s, a, "transfer", **load(tame, 24, 0))
        check(s, users, tame, (0, 0), 24, {near: 726, far: 1}, 24)
        replay(s, users, drops)
        check(s, users, tame, (0, 0), 24, {near: 726, far: 1}, 24)
        require(all(len(c.edits) == 1 for c in users), "Old unload spent a new stack")
        print("PASS  Two returning players kept both receipts and the record. Old unloads could "
              "not spend a newly packed load.", flush=True)


        # Both guests see the same 727 timber. Only the first withdrawal
        # can commit, even though there would be room for both requests.
        winner, takes = contest(s, users, [
            c.make("nearby", Item="timber", Count=2, Expected="0|727") for c in users])
        check(s, users, tame, (0, 2) if winner else (2, 0), 24, {near: 724, far: 1}, 24)
        s.changed(users[winner], "stash")
        replay(s, users, takes)
        check(s, users, tame, (0, 0), 24, {near: 726, far: 1}, 24)
        print("PASS  Contested nearby withdrawal and quick stash preserved the packed load.", flush=True)


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-trail-") as path:
        exercise(Path(path))
