"""Copy a naturally downed tame into a rescue branch and a separate loss branch."""
import json, os, shutil, tempfile
from pathlib import Path
from solo import play

with tempfile.TemporaryDirectory(prefix="fernshore-solo-") as tmp:
    root = Path(tmp)
    def trip(folder, step):
        return play(root / folder, os.environ.get("FERN_EXE"), "risk-" + step)["State"]
    origin = trip("rescue", "begin")
    shutil.copytree(root / "rescue", root / "loss")
    ready = trip("rescue", "rescue")
    safe = trip("rescue", "safe")
    # Shorten only the loss branch's clock. Stage the player outside sight,
    # with the same attack frozen. No action on the hunter or wounded animal.
    p = root / "loss" / "coast-417.json"
    data = json.loads(p.read_bytes())
    frame = data["State"]["Frame"]
    animal = frame["Herd"][0]
    frame["Danger"]["Wounds"][animal["Id"]]["Until"] = frame["Seconds"] + 2
    frame["Users"][0]["Pos"].update(X=72, Y=19, Z=63)
    p.write_text(json.dumps(data))
    dead = trip("loss", "loss")
    final = trip("loss", "end")
    for state in (ready, safe, dead, final):
        assert state["Frame"]["Danger"]["Hunters"][0]["Id"] == frame["Danger"]["Hunters"][0]["Id"]
        for k in ["Id","Trait","Bonus","Wild"]:
            assert state["Frame"]["Herd"][0][k] == animal[k]
    print("PASS  Separate save branches preserve the original hunter, animal, traits, and rolled levels.")
    trip("practice", "practice")
