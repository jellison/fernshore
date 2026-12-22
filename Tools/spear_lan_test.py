#!/usr/bin/env python3
"""Check host validation and jab replication with two loopback guests."""
from math import hypot
from pathlib import Path
from tempfile import TemporaryDirectory

from cargo_lan_test import action
from lan_test import server, require


def exercise(root):
    with server(root, "dedicated", survival=True) as s:
        a, b = s.join(), s.join()
        aim = dict(Slot=2, AimYaw=0, AimPitch=-.1, Shoulder=True)
        action(s, a, "jab", False, **aim)
        s.gather_pair(a)
        s.walk(a, "X", -5.4)
        s.walk(a, "Z", 3.3)
        reed = min((p for p in a.state["Field"]["Spots"] if p["Kind"] == "reed"),
                   key=lambda p: hypot(p["X"] + 7, p["Z"] - 2.1))
        s.changed(a, "gather", Id=reed["Id"])
        s.equip_tool(a, "spear", slot=2, craft=True)
        action(s, a, "jab", False, **(aim | {"AimPitch": 8}))
        action(s, a, "jab", **aim)
        action(s, a, "jab", False, **aim)
        s.until(lambda: a.jabs and b.jabs, "both guests to see the jab")
        require(a.jabs == b.jabs == [a.player], "Rejected jab animated")
        start = a.frame["Seconds"]
        s.until(lambda: a.frame["Seconds"] >= start + .7, "jab recovery")
        action(s, a, "jab", **aim)
        s.until(lambda: len(b.jabs) == 2, "second jab after recovery")
        print("PASS  Guests see one jab per accepted input and the host enforces aim, equipment and recovery")


if __name__ == "__main__":
    with TemporaryDirectory(prefix="fernshore-spear-") as folder:
        exercise(Path(folder))
