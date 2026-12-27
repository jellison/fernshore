#!/usr/bin/env python3
"""P4 black-box co-op checks. Run after building Game or set FERN_EXE to the release.
All hosts use loopback, an ephemeral port and a temporary save directory.
The dedicated run also copies the world to a new player-hosted session.
"""
import argparse
from contextlib import contextmanager
from math import hypot
import json
import os
from pathlib import Path
import select
import shutil
import socket
import struct
import subprocess
import tempfile
from time import monotonic, sleep
import uuid

GAME = Path(__file__).resolve().parents[1] / "Game"
LOCAL = "127.0.0.1"


def require(value, explanation):
    if not value:
        raise AssertionError(explanation)


def conserved(camp):
    parts = camp["Parts"]
    spent = sum((4, 8, 12, 8, 3, 2, 3, 4, 4)[p["Kind"]] for p in parts)
    initial = 0 if camp.get("Survival") else 64
    require(spent + camp["TimberLeft"] == initial + camp["Delivered"], f"Unbalanced camp: {camp}")
    require(len({camp["StackId"], *(p["Id"] for p in parts)}) == len(parts) + 1,
            "Stack or part identity was duplicated")


FORMAT = 14  # RecordFormat.Version


class Client:
    def __init__(self, sock, profile):
        self.sock = sock
        self.profile = profile
        self.acks = []
        self.jabs = []
        self.edits = []
        self.state = self.frame = None
        self.send(Type="hello", Profile=profile, Seq=FORMAT)

    def send(self, **packet):
        body = json.dumps(packet, separators=(",", ":")).encode()
        self.sock.sendall(struct.pack(">I", len(body)) + body)
        self.sent = monotonic()

    def exact(self, length):
        data = bytearray()
        while len(data) < length:
            chunk = self.sock.recv(length - len(data))
            require(chunk, "Unexpected EOF from server")
            data.extend(chunk)
        return data

    def receive(self):
        size, = struct.unpack(">I", self.exact(4))
        require(0 < size <= 4 * 1024 * 1024, f"Invalid frame size {size}")
        p = json.loads(self.exact(size))
        kind = p["Type"]
        if kind == "welcome":
            self.state, self.player, self.seq = p["State"], p["Player"], p["Seq"]
            self.frame = self.state["Frame"]
            self.camp = self.state["Camp"]
            self.revision = self.state["Revision"]
            conserved(self.camp)
        elif kind == "frame":
            self.frame = p["Frame"]
        elif kind == "jab":
            self.jabs.append(p["Player"])
        elif kind == "ack":
            self.acks.append(p["Result"])
        elif kind == "edit":
            change = p["Change"]
            require(change["Revision"] > self.revision, "Duplicate or reordered edit")
            self.revision = change["Revision"]
            self.edits.append(change)
            if "Camp" in change:
                self.camp = change["Camp"]
                conserved(self.camp)
        elif kind in ("error", "reject", "bye"):
            raise AssertionError(f"Server refused request: {p}")

    def make(self, op, **params):
        self.seq += 1
        return dict(Op=op, Seq=self.seq, **params)

    def act(self, action):
        self.send(Type="act", Action=action)

    def move(self, x=0, z=0):
        self.send(Type="input", Input={"X": x, "Z": z})

    def pose(self):
        return next(p for p in self.frame["Users"] if p["Id"] == self.player)


class Session:
    def __init__(self, process, port):
        self.process = process
        self.port = port
        self.clients = {}

    def join(self, profile=None):
        deadline = monotonic() + 60
        while True:
            require(self.process.poll() is None, f"Host exited early: {self.process.returncode}")
            try:
                sock = socket.create_connection((LOCAL, self.port), timeout=3)
                break
            except ConnectionRefusedError:
                if monotonic() >= deadline:
                    raise
                sleep(.05)
        sock.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
        user = Client(sock, profile or uuid.uuid4().hex)
        self.clients[sock] = user
        self.until(lambda: user.state is not None, "welcome", 20)
        return user

    def leave(self, user):
        self.clients.pop(user.sock)
        user.sock.close()

    def until(self, ready, label, timeout=8):
        deadline = monotonic() + timeout
        while not ready():
            if monotonic() >= deadline:
                compact = [(c.player, c.pose()["Pos"], c.revision) for c in self.clients.values() if c.state]
                raise TimeoutError(f"Timed out waiting for {label}. Guest state {compact}")
            for c in self.clients.values():
                # Like the game, say nothing more until the host has let us in. It may
                # have a land to plan first.
                if c.state and monotonic() - c.sent > 3:
                    c.move()
            for sock in select.select(list(self.clients), [], [], .05)[0]:
                self.clients[sock].receive()

    def ack(self, user, act):
        self.until(lambda: user.acks, f"receipt for {act}")
        result = user.acks.pop(0)
        require((result["Seq"], result["Player"], result["Op"]) ==
                (act["Seq"], user.player, act["Op"]), f"Wrong receipt {result}")
        return result

    def changed(self, user, op, **params):
        before = user.revision
        act = user.make(op, **params)
        user.act(act)
        result = self.ack(user, act)
        require(result["Ok"], f"{act} failed: {result}")
        self.until(lambda: all(c.revision > before for c in self.clients.values()), f"{op} broadcast")
        for other in self.clients.values():
            require(other.edits[-1] == user.edits[-1], f"Divergent {op} edits")

    def gather_pair(self, user, second=False):
        # Two different patches of each material on the classic 417 coast.
        # Approach from behind spawn to clear a stationary player-host.
        start = user.pose()["Pos"].copy()
        x, z = (-6.0, 10.3) if second else (-4.3, 8.3)
        self.walk(user, "Z", 10.3)
        self.walk(user, "X", x)
        if not second:
            self.walk(user, "Z", z)
        for kind in ("wood", "stone"):
            patch = min((p for p in user.state["Field"]["Spots"] if p["Kind"] == kind),
                        key=lambda p: hypot(p["X"] - x, p["Z"] - (z if second else 6.2)))
            self.changed(user, "gather", Id=patch["Id"])
        if not second:
            self.walk(user, "Z", 10.3)
        self.walk(user, "X", start["X"])
        self.walk(user, "Z", start["Z"])

    def equip_tool(self, user, item, slot=0, *, craft=False):
        # The tool must be on the player's hotbar and in hand. Wait until
        # the server broadcasts its state, including after a reconnect.
        def do(op, **kwargs):
            req = user.make(op, **kwargs)
            user.act(req)
            reply = self.ack(user, req)
            require(reply["Ok"], f"Could not {op} {item}: {reply}")
        if craft:
            do("craft", Id=item)
        do("bind", Item=item, Slot=slot)
        do("select", Item=item, Slot=slot)
        self.until(lambda: user.pose()["Selected"] == slot and user.pose()["Belt"][slot] == item,
                   f"{item} equipped in slot {slot + 1}")

    def walk(self, user, axis, target):
        # Follow observed world coordinates, independent of host frame rate.
        direction = 1 if target > user.pose()["Pos"][axis] else -1
        def arrived():
            if (target - user.pose()["Pos"][axis]) * direction <= .25:
                return True
            if monotonic() - user.sent > .08:
                user.move(direction, 0) if axis == "X" else user.move(0, direction)
            return False
        self.until(arrived, f"walk along {axis} to {target}")
        user.move()
        self.until(lambda: user.pose()["Speed"] < .05, "player to stop")


@contextmanager
def server(directory, mode, *, survival=False):
    with socket.socket() as reserve:
        reserve.bind((LOCAL, 0))
        port = reserve.getsockname()[1]
    save = directory / "world"
    save.mkdir(exist_ok=True)
    exe = os.environ.get("FERN_EXE")
    args = [exe, "--headless"] if exe else [os.environ.get("GODOT", "godot"), "--headless", "--path", str(GAME)]
    stop = (directory / f"stop-{uuid.uuid4().hex}").resolve()
    args += ["--", "--" + mode, "--survival" if survival else "--starter-fixture",
             "--loopback", f"--port={port}", f"--save-dir={save.resolve()}",
             "--seed=417", f"--stop-file={stop}"]
    log = directory / "server.log"
    env = dict(os.environ, XDG_DATA_HOME=str(directory), APPDATA=str(directory))
    with log.open("wb") as output:
        process = subprocess.Popen(args, stdout=output, stderr=subprocess.STDOUT, env=env)
        session = Session(process, port)
        try:
            try:
                yield session
                require(process.poll() is None, f"{mode} exited before shutdown")
            finally:
                for c in list(session.clients.values()):
                    session.leave(c)
                if process.poll() is None:
                    stop.touch()
                    try:
                        process.wait(timeout=12)
                    except subprocess.TimeoutExpired:
                        process.kill()
                        process.wait()
                        raise
            require(process.returncode == 0, f"Shutdown returned {process.returncode}")
        except BaseException:
            print(log.read_text(errors="replace")[-5000:], flush=True)
            raise


def transfer(directory, clients, terrain, camp, stamp, attempts):
    # Copy just the closed coast. Keep the new host's installation identity separate.
    target = directory / "new-host"
    (target / "world").mkdir(parents=True)
    source = directory / "world" / "coast-417.json"
    shutil.copyfile(source, target / "world" / source.name)
    with server(target, "host") as s:
        original_profile = (directory / "world" / "profile.txt").read_text().strip()
        guests = []
        for old in clients:
            user = s.join(old.profile)
            guests.append(user)
            require(stamp == (user.state["World"], user.frame["Dino"]["Id"], user.camp["StackId"]),
                    "World, animal or stack identity changed on transfer")
            require(user.camp == camp and user.state["Terrain"] == terrain, "Transferred edits changed")
            require((user.player, user.seq) == (old.player, old.seq), "Transferred guest history changed")
            _, replay, receipt = next(entry for entry in attempts if entry[0] == old)
            user.act(replay)
            require(s.ack(user, replay) == receipt and user.revision == user.state["Revision"],
                    "Old request was not idempotent on new host")
        require((target / "world" / "profile.txt").read_text().strip() != original_profile,
                "New host inherited the old installation profile")
        require(len(guests[-1].frame["Users"]) == 3, "Expected a new player-host and two returning guests")
        part = next(p for p in camp["Parts"] if p["X"] == -3 and p["Z"] == 3)
        s.changed(guests[0], "remove", Id=part["Id"], Kind=0)
        require(all(g.camp["TimberLeft"] == 4 for g in guests), "New host did not honor one refund")
    print("PASS transfer: one coast file, fresh host profile, two returning players and one shared refund",
          flush=True)


def challenge(mode, directory):
    with server(directory, mode) as s:
        a = s.join()
        stamp = a.state["World"], a.frame["Dino"]["Id"], a.camp["StackId"]
        gate = next(p for p in a.camp["Parts"] if p["Kind"] == 1)
        require(a.state["Seed"] == 417 and a.camp["TimberLeft"] == 44, "Expected fresh seed 417")
        s.gather_pair(a)
        s.equip_tool(a, "hoe", slot=5, craft=True)
        s.changed(a, "level", X=-5, Z=9)
        s.equip_tool(a, "hammer", slot=1, craft=True)
        require("Brush" in a.edits[-1], "Missing brush broadcast")
        s.walk(a, "Z", 5)
        s.walk(a, "X", -1.6)
        s.walk(a, "Z", 1)
        s.changed(a, "refit", Id=gate["Id"], Kind=1, Open=False)
        s.changed(a, "gate", Id=gate["Id"], Kind=2, Open=False)
        s.walk(a, "Z", 8)
        b = s.join()
        s.until(lambda: all({a.player, b.player} <= {p["Id"] for p in c.frame["Users"]}
                            for c in (a, b)), "both players visible to each other")
        s.gather_pair(b, second=True)
        s.equip_tool(b, "hammer", slot=3, craft=True)
        terrain = b.state["Terrain"]
        require(terrain and b.player != a.player and b.camp == a.camp, "Late join mismatch")
        require(any(p["Id"] == gate["Id"] and p["Kind"] == 2 and p["Open"]
                    for p in b.camp["Parts"]), "Opening or widening replaced the gate")
        require(stamp == (b.state["World"], b.frame["Dino"]["Id"], b.camp["StackId"]), "Identity drift")
        print(f"PASS {mode}: input movement, level, refit, gate and late join", flush=True)

        for x, z in [(x, 3) for x in (-5, -3, -1, 1, 3, 5)] + [(-5, 5), (-3, 5), (3, 5)]:
            s.changed(a, "place", X=x, Z=z, Kind=0)
        require(a.camp["TimberLeft"] == 4, "Preparation failed to reserve exactly four timber")
        before = a.revision
        for x, z in [(-3, 3), (2, 5), (55, 55)]:
            # The first cell is occupied, the second off grid and the last beyond reach.
            invalid = a.make("place", X=x, Z=z, Kind=0)
            a.act(invalid)
            require(not s.ack(a, invalid)["Ok"] and a.revision == before and a.camp["TimberLeft"] == 4,
                    f"Invalid wall was accepted or charged at ({x}, {z})")
        print(f"PASS {mode}: overlapping, off-grid and out-of-reach placements rejected", flush=True)
        racers = [(a, a.make("place", X=-1, Z=5, Kind=0)), (b, b.make("place", X=1, Z=5, Kind=0))]
        for client, request in racers:
            client.act(request)
        attempts = [(c, request, s.ack(c, request)) for c, request in racers]
        require(sum(r["Ok"] for _, _, r in attempts) == 1, f"Expected one winner: {attempts}")
        s.until(lambda: a.revision > before and b.revision > before, "shared last placement")
        require(a.camp == b.camp and a.camp["TimberLeft"] == 0, "Last spend diverged")
        for c, request, receipt in attempts:
            c.act(request)
            require(s.ack(c, request) == receipt, "Replayed request changed receipt")
        require(a.revision == b.revision == before + 1, "Replayed action changed state")
        winner, won, _ = next(t for t in attempts if t[2]["Ok"])
        loser, lost, _ = next(t for t in attempts if not t[2]["Ok"])
        wall = next(p for p in a.camp["Parts"] if p["X"] == won["X"] and p["Z"] == won["Z"])
        s.changed(loser, "remove", Id=wall["Id"], Kind=0)
        require(a.camp["TimberLeft"] == 4, "Missing refund")
        retry = winner.make("remove", Id=wall["Id"], Kind=0)
        winner.act(retry)
        require(not s.ack(winner, retry)["Ok"], "Duplicate dismantle succeeded")
        # The losing site must itself have been legal when enough timber was available.
        s.changed(loser, "place", X=lost["X"], Z=lost["Z"], Kind=0)
        require(a.camp == b.camp and a.camp["TimberLeft"] == 0, "Timber accounting failed")
        print(f"PASS {mode}: two contenders, one spend, exact replay, one refund, legal retry", flush=True)
        camp = a.camp
        positions = {u.player: u.pose()["Pos"] for u in (a, b)}
        s.leave(b)
        sleep(.35)
        again = s.join(b.profile)
        require(again.player == b.player and again.seq == b.seq and again.camp == camp,
                "Reconnect changed identity, sequence or construction")
        s.leave(again)
        s.leave(a)
        sleep(1.1)
        first = s.join(a.profile)
        if mode == "dedicated":
            elapsed = first.state["Frame"]["Seconds"] - again.state["Frame"]["Seconds"]
            require(0 <= elapsed < .45, f"Empty server progressed by {elapsed}s")
            print("PASS dedicated: world clock held while empty", flush=True)
        s.leave(first)
        sleep(.5)

    if mode == "dedicated":
        transfer(directory, (a, b), terrain, camp, stamp, attempts)
    with server(directory, mode) as s:
        guests = []
        for old in (a, b):
            user = s.join(old.profile)
            guests.append(user)
            require(stamp == (user.state["World"], user.frame["Dino"]["Id"], user.camp["StackId"]),
                    "World, animal or timber identity changed across shutdown")
            require(user.player == old.player and user.seq == old.seq, "Player or sequence lost on reload")
            require(user.state["Terrain"] == terrain and user.camp == camp, "Saved camp or heights changed")
            require(all(abs(user.pose()["Pos"][axis] - positions[user.player][axis]) < .2
                        for axis in ("X", "Z")), "Player moved during restart")
            _, replay, receipt = next(entry for entry in attempts if entry[0] == old)
            user.act(replay)
            require(s.ack(user, replay) == receipt and user.revision == user.state["Revision"],
                    "A retried pre-restart request changed its outcome")
        print(f"PASS {mode}: reconnect and process restart preserve players, IDs, receipts, terrain and camp",
              flush=True)

        # Clear the temporary test walls before approaching Bracken from the south.
        a, b = guests
        for wall in camp["Parts"]:
            if wall["Z"] in (3, 5):
                s.changed(a, "remove", Id=wall["Id"], Kind=0)
        require(a.camp["TimberLeft"] == 40, "Unexpected balance after removing test walls")
        for guest in guests:
            s.walk(guest, "Z", 3.5)
            s.walk(guest, "X", 0 if guest is a else 2)
        animal = stamp[1]
        seats = [(guest, guest.make("mount", Id=animal)) for guest in guests]
        for guest, action in seats:
            guest.act(action)
        riders = [guest for guest, action in seats if s.ack(guest, action)["Ok"]]
        require(len(riders) == 1, "Shared saddle must have exactly one winner")
        rider = riders[0]
        s.until(lambda: all(g.frame["Dino"].get("Rider") == rider.player for g in guests),
                "shared rider identity")
        dismount = rider.make("dismount", Id=animal)
        rider.act(dismount)
        require(s.ack(rider, dismount)["Ok"], "Dismount failed")
        s.until(lambda: all(not g.frame["Dino"].get("Rider") for g in guests), "empty saddle")
        print(f"PASS {mode}: one rider, matching seat ownership and safe dismount", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mode", choices=["dedicated", "host", "both"], default="both")
    mode = parser.parse_args().mode
    for item in (["dedicated", "host"] if mode == "both" else [mode]):
        with tempfile.TemporaryDirectory(prefix="fernshore-lan-") as root:
            challenge(item, Path(root))
