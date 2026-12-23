#!/usr/bin/env python3
"""Run three branches of one staged P4 casualty with real loopback clients.

The starting world and two guests come from a dedicated server. The only
fixture edits happen before either branch opens. They put the guests beside
a critical loaded tame at the bend or at camp, give each one treatment, and shorten the loss
branch's deadline. The normal command path handles aid, construction, delivery
and recovery. Copying only the closed world to a new host checks continuity.
"""
import json
from pathlib import Path
from tempfile import TemporaryDirectory

from cargo_lan_test import action, contest
from herd_lan_test import member, pair, replay
from lan_test import require, server


def coast(root):
    return root / "world" / "coast-417.json"


def stage(root, guests, deadline):
    doc = json.loads(coast(root).read_bytes())
    state = doc["State"]
    frame = state["Frame"]
    frame["Dino"]["Pos"].update(X=6, Y=3.1, Z=8)
    animal = frame["Herd"][0]
    animal.update(Mood="wait", Trait="Contented", Trust=3, Bonus=[2, 2, 2],
                  Pack={"Gear": "harness", "Items": {"timber": 24}})
    animal["Pos"].update(X=-.8, Y=3.1, Z=1.68)
    state["Field"]["Discoveries"] = ["bloom", "reed", "timber"]
    for player in frame["Users"]:
        x = -1.4 if player["Id"] == guests[0].player else -.15
        player["Pos"].update(X=x, Y=3.1, Z=4)
        player["Bag"] = {"bloom": 1, "reed": 1}
    frame["Danger"]["Wounds"][animal["Id"]] = {
        "Hp": 0, "Stage": "critical", "Until": frame["Seconds"] + deadline
    }
    return doc


def copy_world(root, data):
    coast(root).parent.mkdir(parents=True)
    coast(root).write_bytes(data)


def shared(session, clients, predicate, label, timeout=12):
    session.until(lambda: all(predicate(c.frame) for c in clients), label, timeout)


def wound(frame, animal):
    return frame["Danger"]["Wounds"][animal]


def supplies(frame, clients):
    bags = {p["Id"]: p["Bag"] for p in frame["Users"]}
    return sorted((bags[c.player].get("reed", 0), bags[c.player].get("bloom", 0))
                  for c in clients)


def reopen(session, clients, expected):
    # A new host profile starts on this coast with two returning guests.
    guest = [session.join(c.profile) for c in clients]
    shared(session, guest, lambda f: len(f["Users"]) == 3, "new host and old party")
    for old, new in zip(clients, guest):
        require((old.player, old.seq) == (new.player, new.seq), "Lost identity or command sequence")
        for field in ("World", "Terrain", "Camp", "Field"):
            require(new.state[field] == expected[field], f"Reopened {field} changed")
        require(new.frame["Danger"]["Hunters"][0]["Id"] == expected["Frame"]["Danger"]["Hunters"][0]["Id"],
                "Utahraptor was replaced")
    return guest


def divert(root, original):
    # The raptor starts on the clear seed-417 trail facing the healer. Only
    # positions are prepared. Detection, pursuit and the strike happen live.
    doc = stage(root, original, 120)
    frame = doc["State"]["Frame"]
    patient = frame["Herd"][0]
    patient["Pos"].update(X=3, Y=4.75, Z=-29)
    hunter = frame["Danger"]["Hunters"][0]
    hunter.update(Mode="patrol", Angle=0, Time=0, Pos={"X": 2, "Y": 3.72, "Z": -24})
    for p in frame["Users"]:
        if p["Id"] == original[0].player:
            p["Pos"].update(X=4, Y=5.15, Z=-31)
        else:
            p["Pos"].update(X=1, Y=3.12, Z=-14)
    trail = root / "diversion"
    copy_world(trail, json.dumps(doc).encode())
    with server(trail, "dedicated") as s:
        clients = pair(s, original)
        medic, runner = clients

        def sees(mode, player):
            def targets(f):
                h = f["Danger"]["Hunters"][0]
                return h["Mode"] == mode and h.get("Target") == player.player
            shared(s, clients, targets, mode + " against " + player.player)

        sees("warning", medic)
        animal = patient["Id"]
        action(s, medic, "treat", False, Id=animal)
        started = medic.frame["Seconds"]
        action(s, runner, "lure")
        sees("chase", runner)
        sees("windup", runner)
        action(s, runner, "dodge", X=1, Z=0)
        safe = medic.frame["Seconds"]
        action(s, medic, "treat", Id=animal)
        sees("recover", runner)
        for c in clients:
            observed = next(p for p in c.frame["Users"] if p["Id"] == runner.player)
            require(observed["Health"] == 100 and observed["Pos"]["X"] > 2,
                    "Guest failed to evade the committed lunge")
        shared(s, clients, lambda f: wound(f, animal)["Stage"] == "stable", "treatment after diversion")
        for c in clients:
            require(supplies(c.frame, clients) == [(0, 0), (1, 1)] and
                    c.frame["Danger"]["Hunters"][0]["Id"] == hunter["Id"] and
                    member(c.frame, animal)["Pack"] == patient["Pack"],
                    "Treatment after a diversion changed the load, cost or hunter")
        print(f"PASS  Warning blocked aid. Guest diverted the hunter and dodged. "
              f"Partner stabilized the full pack after {safe-started:.2f}s to divert "
              f"and {medic.frame['Seconds']-safe:.2f}s to treat.", flush=True)


def rescue(root, original):
    start = stage(root, original, 120)
    for u in start["State"]["Frame"]["Users"]:
        u["Bag"]["hammer"] = 1
        if u["Id"] == original[1].player:
            u["Bag"]["hoe"] = 1
    live = root / "rescue"
    copy_world(live, json.dumps(start).encode())
    subject = start["State"]["Frame"]["Herd"][0]
    animal = subject["Id"]
    with server(live, "dedicated") as s:
        clients = pair(s, original)
        a, b = clients
        action(s, a, "unload", False, Id=animal, Count=24)
        requests = [c.make("treat", Id=animal) for c in clients]
        for c, request in zip(clients, requests):
            c.act(request)
        receipts = [(r, s.ack(c, r)) for c, r in zip(clients, requests)]
        require(any(r["Ok"] for _, r in receipts), f"Both attempts rejected {receipts}")
        shared(s, clients, lambda f: wound(f, animal)["Stage"] == "stable", "co-op stabilization")
        replay(s, clients, receipts)
        action(s, b, "treat", False, Id=animal)
        shared(s, clients, lambda f: supplies(f, clients) == [(0, 0), (1, 1)], "one paid treatment")
        for c in clients:
            casualty = member(c.frame, animal)
            for field in ("Trait", "Wild", "Bonus", "Pattern", "Pack"):
                require(casualty[field] == subject[field], f"Treatment changed {field}")
        print("PASS  Two rescuers, one treatment cost, original trait, bonuses and full harness", flush=True)

        # Build around the living animal. Leave a clear path to the pack until
        # the load is delivered, then close the last two-metre opening.
        s.equip_tool(b, "hoe", slot=1)
        s.changed(b, "level", X=-6, Z=7)
        for c in clients:
            s.equip_tool(c, "hammer")
        s.changed(a, "place", Kind=3, X=-6, Z=7)
        gate = next(p for p in a.camp["Parts"] if p["Kind"] == 1)
        s.changed(a, "refit", Id=gate["Id"], Kind=1)
        s.changed(b, "gate", Id=gate["Id"], Kind=2)
        s.changed(a, "gate", Id=gate["Id"], Kind=2, Open=True)
        for x in (-4, 2):
            for z in (-2, 0, 2):
                s.changed(b, "place", Kind=0, X=x, Z=z, Turned=True)
        s.changed(a, "place", Kind=0, X=-3, Z=3)
        require(a.camp["TimberLeft"] == 4, "Expected one last wall")
        orders = [c.make("place", Kind=0, X=x, Z=3) for c, x in zip(clients, (-1, 1))]
        winner, _ = contest(s, clients, orders)
        s.until(lambda: a.camp == b.camp and a.camp["TimberLeft"] == 0, "last post consumed")
        wall = next(p for p in a.camp["Parts"] if p["X"] == orders[winner]["X"] and p["Z"] == 3)
        s.changed(clients[1-winner], "remove", Kind=0, Id=wall["Id"])
        action(s, clients[winner], "remove", False, Kind=0, Id=wall["Id"])
        s.changed(b, "place", Kind=0, X=1, Z=3)
        shared(s, clients, lambda f: wound(f, animal)["Stage"] == "wounded", "impaired recovery", 30)
        unload = [c.make("unload", Id=animal, Count=24) for c in clients]
        contest(s, clients, unload)
        shared(s, clients, lambda f: not member(f, animal)["Pack"]["Items"], "empty pack")
        s.changed(a, "place", Kind=0, X=-1, Z=3)
        camp = a.camp
        require(camp == b.camp and camp["TimberLeft"] == 20 and camp["Delivered"] == 24,
                "Stockpile, shelter and enclosure are unbalanced")
        require(len(camp["Parts"]) == 14 and any(p["Kind"] == 2 and not p["Open"] and
                p["Id"] == gate["Id"] for p in camp["Parts"]), "Expected a closed wide gate")
        print("PASS  Two clients level, build shelter, refit the gate, compete for the last post, "
              "refund once, unload 24 timber once and finish a closed pen", flush=True)

    saved = coast(live).read_bytes()
    closed = json.loads(saved)["State"]
    require(closed["Terrain"] and closed["Camp"] == camp, "Missing edits on disk")
    new_host = root / "new-host"
    copy_world(new_host, saved)
    with server(new_host, "host") as s:
        clients = reopen(s, clients, closed)
        replay(s, clients, receipts)
        for c in clients:
            result = member(c.frame, animal)
            require(result["Pack"] == {"Gear": "harness", "Items": {}}, "Harness or delivery changed")
            for key in ("Trait", "Pattern", "Bonus", "Wild"):
                require(result[key] == subject[key], f"Changed {key} on transfer")
            injury = wound(c.frame, animal)
            require(injury["Stage"] == "wounded" and injury["Hp"] > 0 and
                    injury["Until"] == wound(closed["Frame"], animal)["Until"],
                    "Host transfer altered rescue outcome or recovery deadline")
            require(supplies(c.frame, clients) == [(0, 0), (1, 1)], "Replay consumed another treatment")
    print("PASS  Moving the coast to a new player-host retains both guests, injury, tame, "
          "hunter, discoveries, terrain, shelter, pen and delivery", flush=True)


def loss(root, original):
    start = stage(root, original, 2)
    lost = root / "loss"
    copy_world(lost, json.dumps(start).encode())
    animal = start["State"]["Frame"]["Herd"][0]["Id"]
    with server(lost, "dedicated") as s:
        clients = pair(s, original)
        shared(s, clients, lambda f: wound(f, animal)["Stage"] == "dead", "blood loss")
        for c in clients:
            caches = c.frame["Danger"]["Caches"]
            require(len(caches) == 1 and caches[0]["Owner"] == animal and
                    caches[0]["Items"] == {"harness": 1, "timber": 24}, "Missing or duplicated cargo")
        cache = clients[0].frame["Danger"]["Caches"][0]
        action(s, clients[0], "treat", False, Id=animal)
        action(s, clients[1], "lead", False, Id=animal)
        action(s, clients[1], "unload", False, Id=animal, Count=24)
        print("PASS  Bleeding ends in one permanent death and one recoverable gear and timber cache",
              flush=True)
    with server(lost, "dedicated") as s:
        clients = pair(s, clients)
        for c in clients:
            require(c.frame["Danger"]["Caches"] == [cache] and wound(c.frame, animal)["Stage"] == "dead",
                    "Reopening lost or revived the casualty")
        recover = [c.make("recover", Id=cache["Id"]) for c in clients]
        winner, receipts = contest(s, clients, recover)
        shared(s, clients, lambda f: not f["Danger"]["Caches"], "claimed cache")
        for c in clients:
            bags = {p["Id"]: p["Bag"] for p in c.frame["Users"]}
            for i, player in enumerate(clients):
                bag = bags[player.player]
                require((bag.get("timber", 0), bag.get("harness", 0)) ==
                        ((24, 1) if i == winner else (0, 0)), "Cache transfer diverged")
            require(supplies(c.frame, clients) == [(1, 1), (1, 1)], "Treatment charged after death")
        replay(s, clients, receipts)
    end = json.loads(coast(lost).read_bytes())["State"]["Frame"]
    require(not end["Danger"]["Caches"] and wound(end, animal)["Stage"] == "dead" and
            not member(end, animal)["Pack"]["Items"] and not member(end, animal)["Pack"].get("Gear"),
            "Lost animal or cargo reappeared")
    print("PASS  Dedicated restart and concurrent cache claims preserve one load, one harness and no revival",
          flush=True)


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-danger-lan-") as directory:
        root = Path(directory)
        with server(root, "dedicated") as session:
            guests = pair(session)
        divert(root, guests)
        rescue(root, guests)
        loss(root, guests)
