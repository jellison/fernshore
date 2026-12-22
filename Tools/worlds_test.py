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
from unittest.mock import patch
import uuid

import lan_test
from lan_test import GAME, LOCAL, Session, require


class WildernessClient(lan_test.Client):
    # The coast tests deliberately retain their v7 handshake.
    def send(self, **packet):
        if packet["Type"] == "hello":
            packet["Seq"] = 8
        super().send(**packet)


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
                with patch.object(lan_test, "Client", WildernessClient):
                    user = session.join(profile)
                state = user.state
                require(state["Version"] == 8 and state["WorldName"] and state["Camp"]["Survival"],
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


def layout(state):
    frame = state["Frame"]
    patches = [(p["Kind"], p["X"], p["Z"], p.get("Shore", False)) for p in state["Field"]["Spots"]]
    grazers = [(a["Pattern"], a["Home"], a["Wild"]) for a in frame["Herd"]]
    return frame["Users"][0]["Pos"], patches, grazers, frame["Danger"]["Hunter"]["Pos"]


def identities(state):
    frame = state["Frame"]
    return {state["World"], state["Camp"]["StackId"], frame["Users"][0]["Id"],
            frame["Danger"]["Hunter"]["Id"], *(a["Id"] for a in frame["Herd"]),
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
        created.append(state)
    first, twin, other = created
    require(layout(first) == layout(twin), "Same seed gave different starting locations or resources")
    require(all(a != b for a, b in zip(layout(first), layout(other))), "Seed failed to move part of the habitat")
    print("PASS  Same name and seed, matching geography, independent worlds. Different seed moved the habitat.")

    first_path = worlds / (first["World"] + ".json")
    saved = json.loads(snapshots[first_path])["State"]
    reopened = visit(root, profile, "--world=" + first["World"])
    require(identities(reopened) == identities(first), "Loading by ID changed the world or visitor")
    require(all(reopened[k] == saved[k] for k in ("WorldName", "Seed", "Revision", "Field", "Camp")),
            "Opening a saved world regenerated its contents")
    require(reopened["Frame"]["Users"][0]["Bag"].get("wood") == 2 and "wood" in reopened["Field"]["Discoveries"],
            "Harvest or player inventory lost across restart")
    require(set(worlds.glob("*.json")) == snapshots.keys() and
            all(p.read_bytes() == data for p, data in snapshots.items() if p != first_path),
            "Reopening one world wrote another save")
    require(not list(saves.glob("*.json")) and not list(saves.glob("last-*.txt")),
            "Named games touched the legacy coast slots")
    print("PASS  Reopened by ID, restored the visitor and harvest, preserved both other saves byte for byte.")

    # Load an equipped pre-spear save through the same path as a returning guest.
    old = json.loads(first_path.read_bytes())
    old["State"]["WorldName"] = "knife"
    visitor = old["State"]["Frame"]["Users"][0]
    visitor["Bag"]["knife"] = 1
    visitor["Belt"] = [None, "knife"] + [None] * 6
    visitor["Selected"] = 1
    first_path.write_text(json.dumps(old), encoding="utf-8")
    updated = visit(root, profile, "--world=" + first["World"])
    owner = updated["Frame"]["Users"][0]
    require(updated["WorldName"] == "knife" and owner["Selected"] == 1 and owner["Belt"][1] == "spear"
            and owner["Bag"].get("spear") == 1 and "knife" not in owner["Bag"],
            "Legacy tool migration must preserve names, inventory and selected slot")
    print("PASS  Equipped knife upgrades to a spear in the same slot on rejoin.")


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-worlds-") as temp:
        run(Path(temp).resolve())
