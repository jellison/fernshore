#!/usr/bin/env python3
"""Two guests race to drop a shared stack, then race to pick it up after a restart.

Only the starting positions on a temporary coast are staged. All eight timber
come from the camp and must return to that same camp once, via normal commands.
"""
import json
from pathlib import Path
from tempfile import TemporaryDirectory

from cargo_lan_test import action, contest
from herd_lan_test import pair, replay
from lan_test import require, server


def pouches(client):
    return client.frame["Danger"]["Caches"]


def balances(session, clients, bag_counts, packed, dropped):
    def correct(c):
        bags = {u["Id"]:u["Bag"].get("timber", 0) for u in c.frame["Users"]}
        pack = c.frame["Dino"]["Pack"]
        return (bags == dict(zip((u.player for u in clients), bag_counts))
                and pack.get("Gear") == "saddle" and pack["Items"].get("timber", 0) == packed
                and all(b.get("Loose") and set(b["Items"]) == {"timber"} for b in pouches(c))
                and sum(b["Items"]["timber"] for b in pouches(c)) == dropped
                and c.camp["TimberLeft"] == 44 - sum(bag_counts) - packed - dropped)
    session.until(lambda: all(correct(c) for c in clients), "both players see the same eight timber")
    require(pouches(clients[0]) == pouches(clients[1]), "Different pouch locations or identities")


def exercise(root):
    save = root / "world" / "coast-417.json"
    with server(root, "dedicated") as s:
        clients = pair(s)
    fixture = json.loads(save.read_bytes())
    state = fixture["State"]
    stock, mount = state["Camp"]["StackId"], state["Frame"]["Dino"]["Id"]
    for u in state["Frame"]["Users"]:
        u["Pos"].update(X=.8 if u["Id"] == clients[0].player else -6, Y=3.1, Z=4.5)
    save.write_text(json.dumps(fixture))
    with server(root, "dedicated") as s:
        clients = pair(s, clients)
        a, b = clients
        action(s, a, "store", Id=stock, Incoming=False, Count=8)
        action(s, a, "transfer", Id=mount, Item="timber", Count=6, Incoming=True)
        balances(s, clients, [2, 0], 6, 0)

        personal = dict(Id=a.player, Item="timber", Count=1, Expected="2")
        pack = dict(Id=mount, Item="timber", Count=6, Expected="6")
        action(s, b, "drop", False, **personal)  # Another player's satchel.
        action(s, b, "drop", False, **pack)      # Out of the pack's reach.
        action(s, a, "drop", False, Id=mount, Item="saddle", Count=1, Expected="1")
        for bad in (0, -1, 3, 2147483647):
            action(s, a, "drop", False, **dict(personal, Count=bad))
        receipt = action(s, a, "drop", **personal)
        action(s, a, "drop", False, **personal)  # Stale count.
        replay(s, [a], [receipt])
        balances(s, clients, [1, 0], 6, 1)
        action(s, b, "recover", False, Id=pouches(a)[0]["Id"])
        print("PASS  One personal drop, no remote pickup, spoofed bag, distant pack, saddle or stale debit", flush=True)

        s.walk(b, "X", -.6)
        _, drops = contest(s, clients, [c.make("drop", **pack) for c in clients])
        balances(s, clients, [1, 0], 0, 7)
        saved = pouches(a)
        print("PASS  Two guests dropped the same pack stack once and saw the same pouches", flush=True)

    with server(root, "dedicated") as s:
        clients = pair(s, clients)
        replay(s, clients, drops)
        balances(s, clients, [1, 0], 0, 7)
        require(pouches(clients[0]) == saved, "A dropped stack changed after restart")
        held, remaining = [1, 0], 7
        for pouch in saved:
            winner, _ = contest(s, clients, [c.make("recover", Id=pouch["Id"]) for c in clients])
            n = pouch["Items"]["timber"]
            held[winner] += n
            remaining -= n
            balances(s, clients, held, 0, remaining)
        print("PASS  Reopened pouches keep their positions and contents, each recovered exactly once", flush=True)
        for c, n in zip(clients, held):
            if n:
                action(s, c, "store", Id=stock, Incoming=True, Count=n)
        balances(s, clients, [0, 0], 0, 0)
        print("PASS  Both clients see the starting balance with no lost or duplicated timber", flush=True)


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-drop-") as folder:
        exercise(Path(folder))
