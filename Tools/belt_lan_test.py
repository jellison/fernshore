#!/usr/bin/env python3
"""Dedicated test of ownership, save continuity and a host-resolved reed pipe shot."""
import json, math
from pathlib import Path
from tempfile import TemporaryDirectory
from cargo_lan_test import action
from herd_lan_test import pair, replay
from lan_test import server, require


def run(root):
    save = root / "world" / "coast-417.json"
    with server(root, "dedicated") as s:
        clients = pair(s)
    fixture = json.loads(save.read_bytes())
    frame = fixture["State"]["Frame"]
    prey = frame["Herd"][0]
    target = prey["Id"]
    xyz = prey["Pos"]
    for u in frame["Users"]:
        if u["Id"] == clients[0].player:
            u["Pos"] = dict(X=xyz["X"]+.65,Y=xyz["Y"],Z=xyz["Z"]+8.6)
            u["Bag"] = dict(pipe=1,dart=3)
        else:
            u["Pos"].update(X=2.7, Z=9.5)
    save.write_text(json.dumps(fixture))
    with server(root, "dedicated") as s:
        clients = pair(s,clients)
        a,b = clients
        action(s,b,"bind",False,Slot=6,Item="pipe")
        action(s,a,"bind",False,Slot=8,Item="pipe")
        action(s,a,"bind",True,Slot=6,Item="pipe")
        action(s,a,"dart",False,Id=target,Slot=6,AimYaw=0,AimPitch=0)
        action(s,a,"select",True,Slot=6,Item="pipe")
        s.until(lambda:a.pose().get("Selected")==6,"equipped reed pipe")
        require(a.pose()["Bag"]["dart"]==3 and b.pose()["Selected"]==-1,"Equipment leaked between guests")
        print("PASS  Only the player with a bound and activated reed pipe can fire",flush=True)
        # A supplied target ID does not override a miss.
        missed=action(s,a,"dart",Id=target,Slot=6,AimYaw=0,AimPitch=1.1)
        s.until(lambda:a.pose()["Bag"]["dart"]==2,"one miss")
        replay(s,[a],[missed])
        require(all(c.frame["Herd"][0]["Mood"]!="resting" for c in clients),"Forged hit accepted")
        print("PASS  A high shot misses despite a target ID. Replaying it cannot spend another dart",flush=True)
    with server(root, "dedicated") as s:
        clients = pair(s,clients)
        a,b=clients
        require(a.pose()["Selected"]==6 and a.pose()["Belt"][6]=="pipe","Equipped slot not restored")
        s.until(lambda:a.frame["Seconds"]>=a.pose()["LastShot"]+1,"ready after reload")
        here = a.pose()["Pos"]
        pos = a.frame["Herd"][0]["Pos"]
        x,z=pos["X"]-here["X"],pos["Z"]-here["Z"]
        shot=action(s,a,"dart",Slot=6,AimYaw=math.atan2(-x,-z),
                     AimPitch=math.atan2(pos["Y"]-here["Y"]-.26,math.hypot(x,z)))
        s.until(lambda:all(c.frame["Herd"][0]["Mood"]=="resting" for c in clients),"both clients see the hit")
        replay(s,[a],[shot])
        require(a.pose()["Bag"]["dart"]==1,"Wrong number of darts")
        print("PASS  Both guests see the same sleeping animal after an aimed shot on a reopened world",flush=True)
        action(s,a,"drop",Id=a.player,Item="pipe",Count=1,Expected="1")
        s.until(lambda:a.pose()["Selected"]==-1 and not a.pose()["Belt"][6],"dropped pipe unbound")
        action(s,a,"dart",False,Slot=6,AimYaw=0,AimPitch=0)
        require(a.pose()["Bag"]["dart"]==1,"Dropped tool fired")
        print("PASS  Dropping the pipe clears its binding and preserves loose ammunition",flush=True)


with TemporaryDirectory(prefix="fern-belt-") as tmp:
    run(Path(tmp))
