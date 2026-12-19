#!/usr/bin/env python3
"""Two guest whistles, one rider and an obstructed gate on a disposable coast.

Run like lan_test.py. With the server closed, give two Parasaurs the tamed
state and put the participants on opposite sides of the starter gate. From
that point all commands, movement, collisions and edits run on the server.
"""
import json
from pathlib import Path
from tempfile import TemporaryDirectory
from uuid import uuid4

from cargo_lan_test import action
from herd_lan_test import member, pair
from lan_test import require, server


def stage(root):
    with server(root, "dedicated") as s:
        users = pair(s)
    path = root / "world" / "coast-417.json"
    data = json.loads(path.read_bytes())
    frame = data["State"]["Frame"]
    # Ochre starts 5 m south of the gate. Tide and Bracken stay clear of
    # the opening. The two remaining wild grazers must ignore all calls.
    ochre, tide = frame["Herd"][:2]
    for tame, x, z in ((ochre, -2, 2), (tide, 6, 3.5)):
        tame.update(Mood="wait", Trait="Contented", Trust=3, Bonus=[2, 2, 2])
        tame["Pos"].update(X=x, Y=3.1, Z=z)
    ochre["Pack"] = {"Gear": "harness", "Items": {"timber": 12}}
    for pose in frame["Users"]:
        x, z = (-2, -8.8) if pose["Id"] == users[0].player else (2.25, 4.4)
        pose["Pos"].update(X=x, Y=3.1, Z=z)
        if pose["Id"] == users[0].player:
            pose["Bag"]["hammer"] = 1
    path.write_text(json.dumps(data))
    return users, ochre["Id"], tide["Id"], frame["Dino"]["Id"]


def exercise(root):
    users, ochre, tide, bracken = stage(root)
    with server(root, "dedicated") as s:
        users = pair(s, users)
        a, b = users
        world = a.state["World"]
        gate = next(p for p in a.camp["Parts"] if p["Kind"] == 1)

        def order_seen(first, second, label):
            def ready(c):
                frame = c.frame
                return (frame["Dino"].get("Rider") == b.player and not frame["Dino"].get("Leader")
                        and member(frame, ochre).get("Leader") == first
                        and member(frame, tide).get("Leader") == second
                        and all(not h.get("Leader") for h in frame["Herd"] if not h.get("Trait")))
            s.until(lambda: all(ready(c) for c in users), label)

        def blocked(advice):
            def waiting(c):
                target = member(c.frame, ochre)
                require(target["Pos"]["Z"] > -3, "A follower crossed an impassable gate")
                return (c.frame.get("Trouble", {}).get(ochre) == advice
                        and target["Pos"]["Z"] < 1.5 and target["Speed"] < .15)
            s.until(lambda: all(waiting(c) for c in users), advice)

        action(s, b, "lead", Id=tide)
        action(s, b, "mount", Id=bracken)
        order_seen(None, b.player, "Tide follows the rider")
        action(s, a, "group", ok=False, Id=uuid4().hex)
        call, receipt = action(s, a, "group", Id=world)
        order_seen(a.player, b.player, "No takeover of mount or companion")
        a.act(call)
        require(s.ack(a, call) == receipt, "Replay toggled the group order")
        blocked("Open the gate")
        order_seen(a.player, b.player, "Receipt replay preserved leader identity")
        print("PASS  Stale world rejected, replay honored, other rider and follower unaffected", flush=True)

        # A rider can issue the same commands. Changing Tide's order must
        # leave Ochre waiting on the far side of the closed gate.
        action(s, b, "group", Id=world)
        order_seen(a.player, None, "Rider stopped only Tide")
        action(s, b, "group", Id=world)
        order_seen(a.player, b.player, "Rider recalled only Tide")
        s.changed(a, "gate", Id=gate["Id"], Kind=1, Open=False)
        blocked("Widen the gate")
        s.equip_tool(a, "hammer", slot=6)
        s.changed(a, "refit", Id=gate["Id"], Kind=1, Open=True)
        s.until(lambda: all(member(c.frame, ochre)["Pos"]["Z"] < -4.3
                            and ochre not in c.frame.get("Trouble", {}) for c in users),
                "Both clients see the loaded follower cross and its warning clear")
        order_seen(a.player, b.player, "Crossed on the original follow order")
        print("PASS  Closed and narrow warnings reached both guests and cleared after widening", flush=True)

        stop, stopped = action(s, a, "group", Id=world)
        order_seen(None, b.player, "Walker stopped only Ochre")
        s.until(lambda: all(member(c.frame, ochre)["Speed"] < .1 for c in users), "Follower settled")
        saved = a.camp
        require(saved == b.camp and saved["TimberLeft"] == 40, "Expected a single gate charge")
    with server(root, "dedicated") as s:
        users = pair(s, users)
        a, b = users
        a.act(stop)
        require(s.ack(a, stop) == stopped, "Replayed stop became a call after restart")
        for c in users:
            herd = [c.frame["Dino"], *c.frame["Herd"]]
            require(c.camp == saved and not c.frame.get("Trouble"), "Gate or transient warning changed")
            require(all(not t.get("Leader") and not t.get("Rider") for t in herd), "Orphaned order")
            require(member(c.frame, ochre)["Pack"] == {"Gear": "harness", "Items": {"timber": 12}},
                    "Follower lost its pack")
            require(member(c.frame, ochre)["Pos"]["Z"] < -4.3, "Follower moved back through gate")
        action(s, a, "group", Id=world)
        s.until(lambda: all(all(t.get("Leader") == a.player for t in
                                (c.frame["Dino"], member(c.frame, ochre), member(c.frame, tide)))
                            for c in users), "All three shared tames answered after restart")
        action(s, b, "group", Id=world, ok=False)
        action(s, a, "group", Id=world)
        s.until(lambda: all(all(not t.get("Leader") for t in [c.frame["Dino"], *c.frame["Herd"]])
                            for c in users), "All followers stopped")
        print("PASS  Restart preserved gate, cargo and receipts. Three shared tames answered and stopped.", flush=True)


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-follow-") as folder:
        exercise(Path(folder))
