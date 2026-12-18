#!/usr/bin/env python3
"""Create a P1 save, open it in P2, and compare the backup and the restored state.
Set FERN_P1 and FERN_EXE to the respective standalone executable paths.
"""
import json
import os
from pathlib import Path
import subprocess
import tempfile

with tempfile.TemporaryDirectory(prefix="fernshore-upgrade-") as tmp:
    save=Path(tmp)/"coast-417.json"
    def play(exe, action):
        run=subprocess.run([exe,"--headless","--fixed-fps","60","--","--loopback",
            "--save-dir="+tmp,"--probe="+action],text=True,timeout=100,
            stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
        print(run.stdout,flush=True)
        assert not run.returncode and "ERROR:" not in run.stdout and "FAIL " not in run.stdout
        return json.loads(save.read_bytes())["State"]
    before=play(os.environ["FERN_P1"],"solo")
    old=save.read_bytes()
    current=play(os.environ["FERN_EXE"],"resume")
    assert before["Version"]==1 and current["Version"]==2
    assert (Path(tmp)/"coast-417.json.p1").read_bytes()==old
    assert all(before[key]==current[key] for key in ["Seed","World","Camp","Terrain"])
    assert before["Frame"]["Dino"]["Id"]==current["Frame"]["Dino"]["Id"]
    assert before["Frame"]["Users"][0]["Id"]==current["Frame"]["Users"][0]["Id"]
    assert len(current["Frame"]["Herd"])==4 and current["Field"]["Spots"]
    print("PASS  P1 original preserved byte for byte. P2 added the herd and kept the world, player, Bracken, terrain and camp.")
