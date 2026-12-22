#!/usr/bin/env python3
"""Check two guests sharing a tame while one rides on an isolated server.

The setup stages positions, fiber, a saddled companion and known materials.
All timber comes from the initial camp stock, via ordinary server commands.
"""
import json
from pathlib import Path
from tempfile import TemporaryDirectory

from cargo_lan_test import action
from herd_lan_test import member, pair
from lan_test import require, server


def run(root):
    with server(root, "dedicated") as session:
        guests = pair(session)
    path = root / "world" / "coast-417.json"
    doc = json.loads(path.read_bytes())
    state = doc["State"]
    state["Field"]["Discoveries"] = ["reed"]
    frame = state["Frame"]
    bracken = frame["Dino"]["Id"]
    frame["Dino"]["Pos"].update(X=2.2, Y=3.1, Z=4.0)
    second = frame["Herd"][0]
    second.update(Mood="wait", Trait="Contented", Trust=3, Bonus=[2, 2, 2])
    second["Pack"]["Gear"] = "saddle"
    second["Pos"].update(X=2.2, Y=3.1, Z=7.5)
    ochre, stack = second["Id"], state["Camp"]["StackId"]
    for user in frame["Users"]:
        rider = user["Id"] == guests[0].player
        user["Pos"].update(X=0.2, Y=3.1, Z=4.6 if rider else 5.8)
        user["Bag"] = {"reed": 632 if rider else 3}
    path.write_text(json.dumps(doc))

    with server(root, "dedicated") as s:
        guests = pair(s, guests)
        a, b = guests

        def transfer(who, animal, amount, incoming, ok=True, **kw):
            return action(s, who, "transfer", ok, Id=animal, Item="timber",
                          Count=amount, Incoming=incoming, **kw)

        def balance(hand, pack, rider):
            def agrees(c):
                d = c.frame["Dino"]
                bags = {p["Id"]: p["Bag"] for p in c.frame["Users"]}
                return (d.get("Rider") == rider and d["Pack"]["Gear"] == "saddle"
                        and d["Pack"]["Items"].get("timber", 0) == pack
                        and bags[a.player].get("timber", 0) == hand
                        and bags[a.player]["reed"] == 632
                        and bags[b.player] == {"reed": 3}
                        and c.camp["TimberLeft"] + hand + pack == 44)
            s.until(lambda: all(agrees(c) for c in guests), "rider and stack balances")

        action(s, a, "store", Id=stack, Count=17, Incoming=False)
        transfer(a, bracken, 13, True)
        balance(4, 13, None)
        action(s, a, "mount", Id=bracken)
        balance(4, 13, a.player)
        # 17 timber and 632 fiber weigh exactly 70 kg. Either direction
        # must work, and stale requests from before mounting must fail.
        transfer(a, bracken, 1, True, False, Expected="saddle||4|13")
        request, receipt = transfer(a, bracken, 4, True, Expected=f"saddle|{a.player}|4|13")
        balance(0, 17, a.player)
        transfer(a, bracken, 8, False, Expected=f"saddle|{a.player}|0|17")
        balance(8, 9, a.player)
        a.act(request)
        require(s.ack(a, request) == receipt, "Repeated request returned another receipt")
        transfer(a, bracken, 1, False, False, Expected=f"saddle|{a.player}|0|17")
        balance(8, 9, a.player)
        print("PASS  Both directions at 70 kg, replay protection and stale stack rejection", flush=True)

        transfer(b, bracken, 1, False, False)
        action(s, b, "transfer", False, Id=bracken, Item="reed", Count=1, Incoming=True)
        transfer(a, ochre, 1, True, False)
        action(s, a, "store", False, Id=stack, Count=1, Incoming=True)
        action(s, a, "equip", False, Id=bracken, Expected="saddle")
        action(s, a, "unload", False, Id=bracken, Count=9)
        action(s, a, "craft", False, Id="harness")
        balance(8, 9, a.player)
        print("PASS  Mounted access stays with the rider and never reaches camp or another animal", flush=True)

        action(s, b, "mount", Id=ochre)
        action(s, b, "transfer", Id=ochre, Item="reed", Count=3, Incoming=True)
        s.until(lambda: all(member(c.frame, ochre)["Pack"]["Items"].get("reed") == 3 for c in guests),
                "both riders see the second animal's pack")
        transfer(b, bracken, 1, False, False)
        action(s, b, "transfer", Id=ochre, Item="reed", Count=3, Incoming=False)
        action(s, b, "dismount", Id=ochre)
        action(s, a, "dismount", Id=bracken)
        balance(8, 9, None)
        transfer(a, bracken, 1, True, False, Expected=f"saddle|{a.player}|8|9")
        balance(8, 9, None)
        print("PASS  Separate mounts, exact satchel and saddle contents through dismount", flush=True)

    with server(root, "dedicated") as s:
        guests = pair(s, guests)
        a, b = guests
        balance(8, 9, None)
        require(not member(a.frame, ochre)["Pack"]["Items"], "Unexpected items on rejoining")
        # Another guest can access the same saddle once it is free.
        transfer(b, bracken, 1, False)
        s.until(lambda: b.pose()["Bag"].get("timber") == 1, "shared cargo unlocked")
        transfer(b, bracken, 1, True)
        balance(8, 9, None)
        print("PASS  Shared access returns after dismount and contents survive a restart", flush=True)


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-mounted-") as temp:
        run(Path(temp))
