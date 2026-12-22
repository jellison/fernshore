#!/usr/bin/env python3
"""Play both routes via controls in identical copies of a single new save."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

game = Path(__file__).resolve().parents[1]/"Game"
exe = os.environ.get("FERN_EXE")
args = [exe] if exe else [os.environ.get("GODOT","godot"),"--path",str(game)]
# Use the existing peaceful comparison mode to isolate food and dart costs.
# Wild disruption, the live haul and rescue are covered in separate encounters.
args += ["--headless","--fixed-fps","60","--","--starter-fixture","--loopback","--baseline"]

def check(path, probe, seed):
    result=subprocess.run(args+["--save-dir="+str(path),"--seed="+str(seed),"--probe=field-"+probe],
                          timeout=120,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True)
    print(result.stdout,flush=True)
    if result.returncode or 'ERROR:' in result.stdout or 'FAIL ' in result.stdout:
        raise RuntimeError(f"Route {probe} failed")
    return json.loads((path/f"coast-{seed}.json").read_text())["State"]

for seed in (417,932):
    with tempfile.TemporaryDirectory(prefix="fernshore-branches-") as root:
        fresh=Path(root)/"origin"
        state=check(fresh,"new",seed)
        initial=state["Frame"]["Herd"][0]
        for method,trait,flowers in (("feed","Contented",0),("dart","Resilient",2)):
            copy=Path(root)/method
            shutil.copytree(fresh,copy)
            done=check(copy,method,seed)
            resumed=check(copy,"reload",seed)
            first=done["Frame"]["Herd"][0]
            reload=resumed["Frame"]["Herd"][0]
            assert done["World"]==resumed["World"]==state["World"]
            for key in ["Id","Pattern","Home","Wild"]:
                assert initial[key]==first[key]==reload[key]
            assert first["Trait"]==reload["Trait"]==trait and first["Bonus"]==reload["Bonus"]
            assert sum(first["Bonus"])==6 and first["Quality"]==reload["Quality"]==100
            assert done["Field"]==resumed["Field"]
            bag=resumed["Frame"]["Users"][0]["Bag"]
            assert bag==done["Frame"]["Users"][0]["Bag"] and bag["bloom"]==flowers
            assert all(a.get("Trait") is None for a in resumed["Frame"]["Herd"][1:])
            print(f"PASS  Seed {seed} • {trait} • one identity and trait, unchanged wild and bonus points, inventory and patches on restart",flush=True)

        if seed==417:
            copy=Path(root)/"interrupted"
            shutil.copytree(fresh,copy)
            for probe in ["interrupt","retry"]:
                after=check(copy,probe,seed)
                assert after["Frame"]["Herd"][0]["Id"]==initial["Id"]
