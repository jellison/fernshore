#!/usr/bin/env python3
"""Exercise named worlds through the dedicated CLI and a real loopback visitor.

Run after building Game, or set FERN_EXE to a release build.
"""
import json
from math import hypot
import os
from pathlib import Path
import socket
import subprocess
from tempfile import TemporaryDirectory
from time import sleep
import uuid

from lan_test import FORMAT, GAME, LOCAL, Session, require


def visit(root, profile, *options, gather=False, interact=None):
    with socket.socket() as reserve:
        reserve.bind((LOCAL, 0))
        port = reserve.getsockname()[1]
    stop = root / f"stop-{uuid.uuid4().hex}"
    log = root / "host.log"
    exe = os.environ.get("FERN_EXE")
    args = [exe] if exe else [os.environ.get("GODOT", "godot"), "--path", str(GAME)]
    args += ["--headless", "--", "--dedicated", "--loopback", f"--port={port}",
             f"--save-dir={root / 'world'}", f"--stop-file={stop}", *options]
    env = dict(os.environ, XDG_DATA_HOME=str(root), APPDATA=str(root))
    try:
        with log.open("wb") as out, subprocess.Popen(
                args, stdout=out, stderr=subprocess.STDOUT, env=env) as host:
            session = Session(host, port)
            try:
                user = session.join(profile)
                state = user.state
                require(state["Version"] == FORMAT and state["WorldName"] and state["Camp"]["Survival"],
                        "Expected a named wilderness welcome")
                require(len(state["Frame"]["Users"]) == 1 and user.pose()["Id"] == user.player,
                        "Expected just the returning profile on the dedicated host")
                if gather:
                    pos = user.pose()["Pos"]
                    wood = min((p for p in state["Field"]["Spots"] if p["Kind"] == "wood"),
                               key=lambda p: hypot(p["X"] - pos["X"], p["Z"] - pos["Z"]))
                    session.changed(user, "gather", Id=wood["Id"])
                if interact is not None:
                    interact(session, user)
                require(host.poll() is None, "Host exited before stop request")
            finally:
                for guest in list(session.clients.values()):
                    session.leave(guest)
                stop.touch()
                try:
                    host.wait(timeout=12)
                except subprocess.TimeoutExpired:
                    host.kill()
                    raise
        require(host.returncode == 0 and "ERROR:" not in log.read_text(errors="replace"),
                f"Host failure, exit code {host.returncode}")
        return state
    except BaseException:
        print(log.read_text(errors="replace")[-5000:], flush=True)
        raise


def animal(entry):
    """Read either form of a wild animal. See WildRow in Records.cs."""
    if isinstance(entry, dict):
        return entry
    row = {"Id": entry[0]}
    if len(entry) in (14, 23):  # A Parasaur. A hunter has 8 values, or 12 to 15 once it has walked.
        home = entry[17:20] or entry[9:12]
        row |= {"Pattern": entry[1], "Salt": entry[3], "Wild": entry[4:7], "Home": dict(zip("XYZ", home))}
    return row


def layout(state):
    frame = state["Frame"]
    patches = [(p["Kind"], p["X"], p["Z"], p.get("Shore", False)) for p in state["Field"]["Spots"]]
    grazers = sorted([a["Salt"], a["Pattern"], a["Wild"], *a["Home"].values()] for a in map(animal, frame["Herd"]))
    regions = [(r["At"], r["Capacity"]) for r in state["Regions"]]
    return frame["Users"][0]["Pos"], patches, grazers, regions


def wildlife(state):
    frame = state["Frame"]
    return {animal(a)["Id"] for a in frame["Herd"] + frame["Danger"]["Hunters"]}


def identities(state):
    frame = state["Frame"]
    return {state["World"], state["Camp"]["StackId"], frame["Users"][0]["Id"],
            *(p["Id"] for p in state["Field"]["Spots"])}


def run(root):
    profile = uuid.uuid4().hex
    saves = root / "world"
    worlds = saves / "worlds"
    snapshots = {}
    created = []
    for name, seed in [("Cedar Hollow", 417), ("Cedar Hollow", 417), ("Fern Run", -931)]:
        state = visit(root, profile, f"--new-world={name}", f"--seed={seed}", gather=not created)
        require((state["WorldName"], state["Seed"]) == (name, seed), "CLI name or seed ignored")
        require(not state["Camp"]["Parts"] and not state["Field"]["Discoveries"]
                and not any(state["Frame"]["Users"][0]["Bag"].values()), "Carried progress into a new world")
        require(all(identities(state).isdisjoint(identities(other)) for other in created),
                "Independent worlds shared a persistent identity")
        path = worlds / (state["World"] + ".json")
        require(all(p.read_bytes() == data for p, data in snapshots.items()), "Earlier save changed")
        snapshots[path] = path.read_bytes()
        disk = json.loads(snapshots[path])["State"]
        require(identities(disk) == identities(state), "Welcome and save disagree about world identities")
        # The guest builds the land from these, not from its own table.
        require(disk["Biomes"] == state["Biomes"] and disk["Biomes"]["Woodland"] > 0,
                "The welcome and the save disagree about the biome weights")
        # A guest hears only about nearby animals. The save has every one.
        require(wildlife(state) <= wildlife(disk) and wildlife(disk) and "Regions" not in state,
                "The welcome described wildlife that the save does not have")
        require(all(wildlife(disk).isdisjoint(wildlife(other)) for other in created),
                "Independent worlds shared an animal")
        disk["Frame"]["Users"] = state["Frame"]["Users"]  # Compare arrivals, before anyone moves.
        created.append(disk)
    first, twin, other = created
    require(layout(first) == layout(twin), "Same seed gave different starting locations or resources")
    require(all(a != b for a, b in zip(layout(first), layout(other))), "Seed failed to move part of the habitat")
    print("PASS  Same name and seed, matching geography, independent worlds. Different seed moved the habitat.")

    first_path = worlds / (first["World"] + ".json")
    saved = json.loads(snapshots[first_path])["State"]
    reopened = visit(root, profile, "--world=" + first["World"])
    require(identities(reopened) == identities(first), "Loading by ID changed the world or visitor")
    require(all(reopened[k] == saved[k] for k in ("WorldName", "Seed", "Biomes", "Revision", "Field", "Camp")),
            "Opening a saved world regenerated its contents")
    require(reopened["Frame"]["Users"][0]["Bag"].get("wood") == 2 and "wood" in reopened["Field"]["Discoveries"],
            "Harvest or player inventory lost across restart")
    require(set(worlds.glob("*.json")) == snapshots.keys() and
            all(p.read_bytes() == data for p, data in snapshots.items() if p != first_path),
            "Reopening one world wrote another save")
    require(not list(saves.glob("*.json")) and not list(saves.glob("last-*.txt")),
            "Named games touched the legacy coast slots")
    kept = json.loads(first_path.read_bytes())["State"]
    require(wildlife(kept) == wildlife(first) and kept["Regions"] == first["Regions"],
            "Reopening rerolled the wildlife or its regions")
    print("PASS  Reopened by ID, restored the visitor and harvest, preserved both other saves byte for byte.")

    # On a disposable branch of the same save, put a returning player well
    # beyond the original boundary. A second player will arrive at spawn.
    copy = json.loads(first_path.read_bytes())
    traveler = copy["State"]["Frame"]["Users"][0]
    # East of camp is inland on seed 417. Give the explorer a saved view
    # that differs from a new arrival's view of the sea.
    traveler["Pos"] = {"X": 192, "Y": 0, "Z": 0}
    traveler["Angle"] = -1.25
    traveler["Bag"]["hoe"] = 1
    first_path.write_text(json.dumps(copy))

    def split_party(session, explorer):
        require(explorer.pose()["Angle"] == traveler["Angle"], "Reload reset the explorer's view")
        starter = session.join()
        coast_view = first["Frame"]["Users"][0]["Angle"]
        require(starter.pose()["Angle"] == coast_view and coast_view != 0,
                "A new visitor did not face the same beach as the first player")
        session.until(lambda: len(explorer.frame["Users"]) == 2, "both travelers")
        a, b = explorer.pose()["Pos"], starter.pose()["Pos"]
        require(a["X"] > 180 and abs(b["X"]) < 45, "Players failed to load in separate areas")
        session.equip_tool(explorer, "hoe")
        session.changed(explorer, "level", X=192, Z=6)
        require(starter.edits[-1]["Brush"]["X"] == 192, "Guest did not receive the distant brush")
        session.leave(starter)
        session.until(lambda: len(explorer.frame["Users"]) == 1, "visitor departure")

    visit(root, profile, "--world=" + first["World"], interact=split_party)
    distant = visit(root, profile, "--world=" + first["World"])
    require(distant["Terrain"] and distant["Frame"]["Users"][0]["Pos"]["X"] > 180,
            "Distant terrain or returning traveler lost on restart")
    print("PASS  Separated guests shared a leveling stroke and the explorer resumed on the edited continent.")

    # The next land takes seconds to plan. The host has to keep the visitor waiting
    # and must neither refuse them nor put them anywhere else.
    copy = json.loads(first_path.read_bytes())
    abroad = {"X": 4100, "Y": 0, "Z": 0}
    next(u for u in copy["State"]["Frame"]["Users"] if u["Id"] == traveler["Id"])["Pos"] = abroad
    first_path.write_text(json.dumps(copy))

    def slow(session, traveler):
        # Building the world takes a slow computer longer than anyone else may be silent.
        sleep(17)
        # Old news may still be waiting to be read, so ask for something new.
        session.equip_tool(traveler, "hoe")

    arrived = visit(root, profile, "--world=" + first["World"], interact=slow)["Frame"]["Users"][0]["Pos"]
    require(hypot(arrived["X"] - abroad["X"], arrived["Z"] - abroad["Z"]) < 4 and arrived["Y"] > -.5,
            f"A traveler on another land came back at {arrived}")
    print("PASS  A traveler who left on another land was let in there once it was ready, and had time to build it.")


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-worlds-") as temp:
        run(Path(temp).resolve())
