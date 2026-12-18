#!/usr/bin/env python3
"""Two real TCP clients contest one harvest and one final feed on seed 417.

Run like lan_test.py. Only the temporary coast made here is modified. Between
launches, while the server is closed, stage both players beside a patch, then
beside an already guarded, sedated animal with one flower each. This isolates
simultaneous claims and their persistence from travel and preparation. The
server performs all gathering, awards, payments and follow orders.
"""
import json
from math import hypot
from pathlib import Path
from tempfile import TemporaryDirectory

from lan_test import require, server


def pair(session, previous=()):
    users = [session.join(c.profile) for c in previous] if previous else [session.join(), session.join()]
    session.until(lambda: all(len(c.frame["Users"]) == 2 for c in users), "both guest poses")
    for old, new in zip(previous, users):
        require((old.player, old.seq, old.state["World"]) == (new.player, new.seq, new.state["World"]),
                "Changed world, identity or action sequence on reconnect")
    return users


def replay(session, users, results):
    for client, (request, receipt) in zip(users, results):
        client.act(request)
        require(session.ack(client, request) == receipt, f"Receipt changed for {request}")


def contest(session, users, operation, target):
    requests = [c.make(operation, Id=target) for c in users]
    # Send both before reading either response. The result must not depend on
    # which client the server visits first.
    for c, request in zip(users, requests):
        c.act(request)
    results = [(request, session.ack(c, request)) for c, request in zip(users, requests)]
    wins = [receipt["Ok"] for _, receipt in results]
    require(sum(wins) == 1, f"Expected one successful {operation}, received {results}")
    cause = {"gather": "Already gathered", "offer": "Already tame"}[operation]
    rejection = results[wins.index(False)][1]
    require(rejection.get("Note", "").startswith(cause),
            f"Contender lost for an unexpected reason: {rejection}")
    replay(session, users, results)
    return wins.index(True), results


def count(client, item):
    return client.pose()["Bag"].get(item, 0)


def herd(frame):
    return {a["Id"]: (a["Pattern"], a["Wild"]) for a in frame["Herd"]}


def member(frame, identity):
    return next(a for a in frame["Herd"] if a["Id"] == identity)


def exercise(root):
    save = root / "world" / "coast-417.json"
    with server(root, "dedicated") as session:
        users = pair(session)
        markings = herd(users[0].frame)
        require(len(markings) == len({pattern for pattern, _ in markings.values()}) == 4,
                "Expected four distinct wild animals")

    # Keep the generated patch, its yield, identity and availability intact.
    fixture = json.loads(save.read_text())
    state = fixture["State"]
    patch = min((p for p in state["Field"]["Spots"] if p["Kind"] != "poppy"),
                key=lambda p: hypot(p["X"], p["Z"] - 8.3))
    item = patch["Kind"]
    require(item not in state["Field"]["Discoveries"], "Material already discovered on fresh coast")
    for pose, dx in zip(state["Frame"]["Users"], (-.9, .9)):
        pose["Pos"].update(X=patch["X"] + dx, Z=patch["Z"] + 1.2)
    save.write_text(json.dumps(fixture))

    with server(root, "dedicated") as session:
        users = pair(session, users)
        require(all(count(c, item) == 0 for c in users), "Expected empty bags")
        require(all(hypot(c.pose()["Pos"]["X"] - patch["X"], c.pose()["Pos"]["Z"] - patch["Z"]) < 3.5
                    for c in users), "Both players must be in reach of the patch")
        winner, harvest = contest(session, users, "gather", patch["Id"])
        session.until(lambda: all(any("Field" in e for e in c.edits) for c in users)
                      and count(users[winner], item) > 0, "field updates and harvest")
        fields = [[e["Field"] for e in c.edits if "Field" in e] for c in users]
        require(len(fields[0]) == 1 and fields[0] == fields[1], "Gather duplicated or diverged")
        field = fields[0][0]
        spent = next(p for p in field["Spots"] if p["Id"] == patch["Id"])
        require(spent["Ready"] > users[0].frame["Seconds"] and item in field["Discoveries"],
                "Spent patch or discovery missing")
        amounts = [count(c, item) for c in users]
        expected_yield = {"stone": 2, "wood": 2, "reed": 3, "bloom": 3}[item]
        require(amounts[winner] == expected_yield and amounts[1 - winner] == 0,
                f"Expected one yield of {expected_yield} {item}, got {amounts}")
        print("PASS  Two gather requests, one harvest, one shared discovery and identical replays", flush=True)

    fixture = json.loads(save.read_text())
    frame = fixture["State"]["Frame"]
    require(fixture["State"]["Field"] == field, "Patch or discovery lost on shutdown")
    require(herd(frame) == markings, "Wild animals changed across restarts")
    require([next(p for p in frame["Users"] if p["Id"] == c.player)["Bag"].get(item, 0)
             for c in users] == amounts, "Inventory changed on shutdown")
    animal = frame["Herd"][0]
    identity = animal["Id"]
    animal.update(Mood="resting", Timer=38, Guard=8, Trust=0)
    for pose, dx in zip(frame["Users"], (-2.7, 2.7)):
        pose["Pos"].update(X=animal["Pos"]["X"] + dx, Y=animal["Pos"]["Y"], Z=animal["Pos"]["Z"])
        pose["Bag"]["bloom"] = 1
    save.write_text(json.dumps(fixture))

    with server(root, "dedicated") as session:
        users = pair(session, users)
        require(all(c.state["Field"] == field for c in users), "Returning guests lost shared discovery")
        replay(session, users, harvest)
        require(all(hypot(c.pose()["Pos"]["X"] - animal["Pos"]["X"],
                          c.pose()["Pos"]["Z"] - animal["Pos"]["Z"]) < 4 for c in users),
                "Both players must be in reach of the guarded animal")
        winner, feed = contest(session, users, "offer", identity)
        session.until(lambda: all(member(c.frame, identity).get("Trait") == "Resilient" for c in users),
                      "shared Resilient trait")
        bonus = member(users[0].frame, identity)["Bonus"]
        require(sum(bonus) == 6, "Expected six bonus points for a perfect feed")
        expected = [int(i != winner) for i in range(2)]
        require([count(c, "bloom") for c in users] == expected, "Unexpected final feeding cost")
        friend = users[1 - winner]
        mount = friend.make("mount", Id=identity)
        friend.act(mount)
        require(not session.ack(friend, mount)["Ok"], "A bareback mount was accepted")
        order = friend.make("lead", Id=identity)
        friend.act(order)
        require(session.ack(friend, order)["Ok"], "Partner could not lead the tame")
        session.until(lambda: all(member(c.frame, identity).get("Leader") == friend.player for c in users),
                      "partner's follow order")
        require(all(member(c.frame, identity)["Bonus"] == bonus for c in users), "Divergent bonus rolls")
        print("PASS  One flower spent, one Resilient tame, identical bonuses, partner follow and no bareback riding",
              flush=True)

    with server(root, "dedicated") as session:
        users = pair(session, users)
        replay(session, users, feed)
        for c in users:
            animal = member(c.frame, identity)
            require(herd(c.frame) == markings and len(c.frame["Herd"]) == 4, "Herd identity changed")
            require(animal["Trait"] == "Resilient" and animal["Bonus"] == bonus, "Tame rerolled")
            require(sum(bool(a.get("Trait")) for a in c.frame["Herd"]) == 1, "Expected exactly one tame")
            require(animal.get("Leader") is None, "Follower retained a disconnected leader")
            require(c.state["Field"] == field, "Shared discoveries or patch timers changed")
        require([count(c, "bloom") for c in users] == expected, "Replay or reload charged a second feed")
        print("PASS  Reconnect and replay preserve IDs, markings, trait, bonus rolls and both bags", flush=True)


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-herd-") as directory:
        exercise(Path(directory))
