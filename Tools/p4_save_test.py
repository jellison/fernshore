"""Open an actual P4 rescue with P4.1 and compare its pinned backup on disk."""
import os, tempfile
from pathlib import Path
from upgrade_test import play

with tempfile.TemporaryDirectory(prefix="fern-p4-") as tmp:
    folder=Path(tmp)
    original=play(folder,os.environ["FERN_P4"],"risk-begin")["State"]
    file=folder/"coast-417.json"
    raw=file.read_bytes()
    new=play(folder,os.environ.get("FERN_EXE"),None)["State"]
    assert (file.with_suffix(".json.p4")).read_bytes()==raw
    assert (original["Version"],new["Version"])==(4,5)
    for key in ["World","Seed","Field","Camp","Terrain"]:
        assert original[key]==new[key]
    first,second=original["Frame"],new["Frame"]
    assert first["Danger"]["Hunter"]["Id"]==second["Danger"]["Hunter"]["Id"]
    assert first["Danger"]["Wounds"]==second["Danger"]["Wounds"]
    for a,b in zip(first["Herd"],second["Herd"],strict=True):
        for key in ["Id","Trait","Wild","Bonus","Pack"]:
            assert a.get(key)==b.get(key)
    assert first["Users"][0]["Bag"]==second["Users"][0]["Bag"]
    assert second["Users"][0]["Selected"]==-1 and second["Users"][0]["Belt"]==[None]*8
    print("PASS  P4 rescue migrates to P4.1 with the exact backup, injury deadline, predator, loaded harness and satchel intact")
    print("PASS  Old characters receive an unassigned belt without free ammunition or weapons")
