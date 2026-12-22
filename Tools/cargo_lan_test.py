#!/usr/bin/env python3
"""P3 shared hauling and riding on a dedicated loopback server.

Run like lan_test.py. Stage one bare tame and two equipped players beside camp
in a disposable world. Transfer only the actual starting timber. All changes
from there, including fitting gear and contending for the final stack, run on
the server through the same operations as the game UI.
"""
import json
from math import hypot
from pathlib import Path
from tempfile import TemporaryDirectory

from herd_lan_test import member, pair, replay
from lan_test import require, server


def action(session, client, op, ok=True, **kw):
    request = client.make(op, **kw)
    client.act(request)
    result = session.ack(client, request)
    require(result["Ok"] == ok, f"Expected {request} ok={ok}, got {result}")
    return request, result


def contest(session, clients, commands):
    # Send both before waiting on either. The result may depend on which
    # reaches the simulation first but both effects must never commit.
    for c, op in zip(clients, commands):
        c.act(op)
    results = [(op, session.ack(c, op)) for c, op in zip(clients, commands)]
    wins = [receipt["Ok"] for op, receipt in results]
    require(sum(wins) == 1, f"Expected exactly one success, got {results}")
    replay(session, clients, results)
    return wins.index(True), results


def loadout(frame, animal):
    a = member(frame, animal)
    pack = a["Pack"]
    held = {p["Id"]: p["Bag"].get("timber", 0) for p in frame["Users"]}
    return pack.get("Gear"), pack["Items"].get("timber", 0), held


def inspect(session, clients, animal, gear, carried, personal):
    expected = {c.player: n for c, n in zip(clients, personal)}
    balance = 44 - carried - sum(personal)
    session.until(lambda: all(loadout(c.frame, animal) == (gear, carried, expected)
                              and c.camp["TimberLeft"] == balance for c in clients),
                  f"{gear} carrying {carried}, satchels {personal}, stack {balance}")
    require(clients[0].camp == clients[1].camp, "Divergent stockpiles")
    for c in clients:
        # One harness and one saddle were provided in the staged fixture.
        for item in ("harness", "saddle"):
            units = sum(p["Bag"].get(item, 0) for p in c.frame["Users"])
            require(units + (gear == item) == 1, f"Lost or duplicated {item}")


def exercise(root):
    save = root / "world" / "coast-417.json"
    with server(root, "dedicated") as session:
        clients = pair(session)
    doc = json.loads(save.read_bytes())
    state = doc["State"]
    stock = state["Camp"]["StackId"]
    # Keep both dismount points in range for the final unload after restart.
    state["Frame"]["Dino"].update(Pos={"X": 4.3, "Y": 3.1, "Z": 4.8}, Angle=-1.57)
    first = state["Frame"]["Herd"][0]
    animal = first["Id"]
    first.update(Mood="wait", Trait="Contented", Trust=3, Bonus=[2, 2, 2])
    first["Pos"].update(X=1.8, Y=3.1, Z=6.5)
    # Leave 7 kg free in the saddle for the contested swap.
    ballast = 640 + (first["Wild"][2] + 2) * 10 - 70
    for p in state["Frame"]["Users"]:
        p["Bag"]["reed"] = 260 if p["Id"] == clients[0].player else ballast - 260
        p["Pos"].update(X=0.3, Y=3.1, Z=4.3 if p["Id"] == clients[0].player else 5.6)
        p["Bag"]["hammer"] = 1
        p["Bag"]["harness" if p["Id"] == clients[0].player else "saddle"] = 1
    save.write_text(json.dumps(doc))

    with server(root, "dedicated") as s:
        clients = pair(s, clients)
        a, b = clients

        def transfer(c, amount, incoming, ok=True):
            return action(s, c, "transfer", ok, Id=animal, Item="timber", Incoming=incoming, Count=amount)

        def store(c, amount, incoming):
            return action(s, c, "store", Id=stock, Item="timber", Incoming=incoming, Count=amount)

        def check(gear, pack, bags=(0, 0)):
            inspect(s, clients, animal, gear, pack, bags)

        check(None, 0)
        for c in clients:
            s.equip_tool(c, "hammer")
        gate = next(p for p in a.camp["Parts"] if p["Kind"] == 1)
        s.changed(a, "remove", Id=gate["Id"], Kind=1)
        require(a.camp["TimberLeft"] == 52, "The narrow gate must refund eight timber")
        action(s, b, "remove", False, Id=gate["Id"], Kind=1)
        s.changed(b, "place", X=gate["X"], Z=gate["Z"], Kind=2, Turned=gate["Turned"])
        wide = next(p for p in b.camp["Parts"] if p["Kind"] == 2)
        require(a.camp["TimberLeft"] == 40, "A wide gate costs twelve timber")
        s.changed(a, "remove", Id=wide["Id"], Kind=2)
        require(b.camp["TimberLeft"] == 52, "The wide gate must refund twelve timber")
        s.changed(b, "place", X=gate["X"], Z=gate["Z"], Kind=1, Turned=gate["Turned"])
        check(None, 0)
        rebuilt = a.camp
        require(rebuilt["StackId"] == stock and len(rebuilt["Parts"]) == 4 and
                all(p["Id"] not in {gate["Id"], wide["Id"]} for p in rebuilt["Parts"]),
                "Old gate survived the rebuild or stockpile identity changed")
        print("PASS  Guest gate dismantle and rebuild, narrow and wide refunds, no duplicate refund", flush=True)

        # Restore the original exact pack weights through ordinary drops.
        for c in clients:
            action(s, c, "drop", Id=c.player, Item="hammer", Count=1, Expected="1")
        s.until(lambda: all(c.pose()["Selected"] == -1 and not c.pose()["Belt"][0]
                            and not c.pose()["Bag"].get("hammer") for c in clients),
                "both hammers put down and hotbar slots cleared")

        # Fiber, a harness and seven timber put the traveler exactly
        # at 30 kg. An eighth must suppress both sprinting and jumping.
        store(a, 7, False)
        check(None, 0, (7, 0))
        a.send(Type="input", Input={"X": 1, "Run": True})
        s.until(lambda: a.pose()["Speed"] > 6, "normal sprint with 30 kg")
        a.move()
        s.until(lambda: a.pose()["Speed"] < .05, "stop sprinting")
        store(a, 1, False)
        check(None, 0, (8, 0))
        y = a.pose()["Pos"]["Y"]
        a.send(Type="input", Input={"X": -1, "Run": True, "Jump": True})
        s.until(lambda: a.pose()["Speed"] > .7, "start walking with 30.4 kg")
        start = a.frame["Seconds"]
        s.until(lambda: a.frame["Seconds"] - start >= .16, "sustain the heavy walk")
        require(.7 < a.pose()["Speed"] < 1.1 and abs(a.pose()["Pos"]["Y"] - y) < .2,
                "Overloaded traveler sprinted or jumped")
        a.move()
        s.until(lambda: a.pose()["Speed"] < .05, "stop walking")
        action(s, a, "home", False)
        print("PASS  30 kg sprints, 30.4 kg walks slowly, jumping and shortcut disabled", flush=True)
        store(a, 16, False)
        transfer(a, 24, True, False)  # Cannot load a bare tame.
        action(s, a, "equip", Id=animal, Item="harness")
        for c, count in ((a, 260), (b, ballast - 260)):
            action(s, c, "transfer", Id=animal, Item="reed", Incoming=True, Count=count)
        check("harness", 0, (24, 0))
        action(s, b, "mount", False, Id=animal)
        for invalid in (0, -1, 25, 2147483647):
            transfer(a, invalid, True, False)
        transfer(a, 24, True)
        check("harness", 24)
        action(s, b, "equip", False, Id=animal, Expected="harness", Item="saddle")
        action(s, a, "equip", False, Id=animal, Expected="harness")
        check("harness", 24)
        print("PASS  Bare and harness restrictions, invalid quantities, overweight swap and loaded removal",
              flush=True)

        take = [c.make("transfer", Id=animal, Item="timber", Count=24, Incoming=False) for c in clients]
        win, receipts = contest(s, clients, take)
        check("harness", 0, (0, 24) if win else (24, 0))
        transfer(clients[win], 24, True)
        # Replay even after the same stack becomes available a second time.
        replay(s, clients, receipts)
        check("harness", 24)
        print("PASS  Last stack went to one player. Replays after restocking made no new transfer", flush=True)

        transfer(a, 20, False)
        # One order puts 24 in the harness. The other puts 4 in the saddle,
        # retaining 20 in the satchel. The losing action must leave no debt.
        put = a.make("transfer", Id=animal, Item="timber", Count=20, Incoming=True)
        fit = b.make("equip", Id=animal, Expected="harness", Item="saddle")
        win, race = contest(s, clients, [put, fit])
        if win == 0:
            check("harness", 24)
            transfer(a, 20, False)
            action(s, b, "equip", Id=animal, Expected="harness", Item="saddle")
        check("saddle", 4, (20, 0))
        transfer(a, 20, True, False)  # This load fits the harness but exceeds saddle capacity.
        action(s, a, "mount", False, Id=animal)  # Rider and cargo exceed the saddle limit.
        store(a, 20, True)
        check("saddle", 4)
        print("PASS  Deposit versus saddle swap serialized, legal swap preserved four timber and both pieces of gear",
              flush=True)

        action(s, a, "transfer", Id=animal, Item="reed", Incoming=False, Count=260)
        action(s, b, "transfer", Id=animal, Item="reed", Incoming=False, Count=ballast - 260)
        seats = [c.make("mount", Id=animal) for c in clients]
        win, _ = contest(s, clients, seats)
        rider, other = clients[win], clients[1 - win]
        s.until(lambda: all(member(c.frame, animal).get("Rider") == rider.player for c in clients),
                "both guests see one rider")
        action(s, rider, "home", False)
        transfer(other, 1, False, False)
        action(s, b, "equip", False, Id=animal, Expected="saddle", Item="harness")
        bracken = state["Frame"]["Dino"]["Id"]
        action(s, other, "mount", Id=bracken)
        s.until(lambda: all(c.frame["Dino"].get("Rider") == other.player and
                            member(c.frame, animal).get("Rider") == rider.player for c in clients),
                "independent riders on Bracken and the tame")
        start = member(rider.frame, animal)["Pos"]["Z"]
        rider.move(z=1)
        s.until(lambda: all(member(c.frame, animal)["Pos"]["Z"] > start + .45 for c in clients),
                "movement of the correct mount")
        rider.move()
        s.until(lambda: member(other.frame, animal)["Speed"] < .05, "mount to stop")
        s.leave(rider)
        s.until(lambda: len(other.frame["Users"]) == 1 and not member(other.frame, animal).get("Rider"),
                "rider disconnect released saddle")
        require(other.frame["Dino"].get("Rider") == other.player, "Disconnected the wrong rider")
        action(s, other, "dismount", Id=bracken)
        clients[win] = s.join(rider.profile)
        require(clients[win].player == rider.player and clients[win].seq == rider.seq,
                "Rejoining rider lost identity or receipts")
        check("saddle", 4)
        print("PASS  Two independent riders, correct movement, cargo lock and saddle release on disconnect",
              flush=True)

    with server(root, "dedicated") as s:
        clients = pair(s, clients)
        replay(s, clients, receipts)
        replay(s, clients, race)
        inspect(s, clients, animal, "saddle", 4, (0, 0))
        require(all(not member(c.frame, animal).get("Rider") for c in clients), "Stale rider on reload")
        for c in clients:
            p, a = c.pose()["Pos"], member(c.frame, animal)["Pos"]
            require(hypot(p["X"] - 3.5, p["Z"] - 6.5) < 6 and hypot(p["X"] - a["X"], p["Z"] - a["Z"]) < 5.75,
                    f"Guest out of unload range {p} at animal {a}")
        unload = [c.make("unload", Id=animal, Count=4) for c in clients]
        contest(s, clients, unload)
        inspect(s, clients, animal, "saddle", 0, (0, 0))

    final = json.loads(save.read_bytes())["State"]
    require(final["Camp"] == rebuilt, "Stockpile did not return to original balance and identity")
    gear, carried, bags = loadout(final["Frame"], animal)
    require(gear == "saddle" and carried == 0 and sum(bags.values()) == 0, "Unloaded cargo reappeared")
    print("PASS  Loaded save, guest replay and contested unload returned exactly the starting timber", flush=True)


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-cargo-") as path:
        exercise(Path(path))
