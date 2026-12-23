"""Run one step of a solo scenario in the game and return its saved coast.

Set FERN_EXE to a release build or GODOT to the .NET editor for a built source tree.
"""
import json
import os
from pathlib import Path
import subprocess

GAME = Path(__file__).resolve().parents[1] / "Game"


def play(folder, executable, probe, *, baseline=False):
    args = [executable] if executable else [os.environ.get("GODOT", "godot"), "--path", str(GAME)]
    args.extend(["--headless", "--fixed-fps", "60", "--", "--starter-fixture", "--loopback", "--save-dir=" + str(folder)])
    if probe:
        args.append("--probe=" + probe)
        if baseline:
            args.append("--baseline")
    else:
        stop = (folder / "stop").resolve()
        stop.touch()
        args.append("--stop-file=" + str(stop))
    run = subprocess.run(args, text=True, timeout=120,
                         stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    print(run.stdout, flush=True)
    assert not run.returncode and "ERROR:" not in run.stdout and "FAIL " not in run.stdout
    return json.loads((folder / "coast-417.json").read_bytes())
