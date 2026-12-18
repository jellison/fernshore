"""Compare two complete headless StrideCheck logs. Usage: python3 compare.py old.log new.log"""
import re
import sys
from pathlib import Path


def collect(path):
    log = Path(path).read_text()
    if "PASS  Six forward gaits" not in log or "ERROR:" in log or "FAIL  " in log:
        raise ValueError(f"Incomplete or failed stride check in {path}")
    rows = {}
    for line in log.splitlines():
        if " m/s   body range " in line:
            name, values = line.split(" m/s   ")
            rows[name] = [float(v) for v in re.findall(r"(-?[0-9]+\.[0-9]+) cm", values)]
    if len(rows) != 6 or any(len(v) != 5 for v in rows.values()):
        raise ValueError(f"Expected six rows with five metrics in {path}")
    return rows


def main(old, new):
    original, current = collect(old), collect(new)
    if original.keys() != current.keys():
        raise ValueError("The actors and travel speeds differ between logs.")
    print("Steady movement over four seconds on level ground. Each pair compares earlier → later, in cm.")
    print("Knee gap is the smallest vertical separation from the hip. A negative gap means the knee rose above the hip.\n")
    print("| Actor and speed (m/s) | Body range | Head range | Peak knee | Knee gap | Rear sweep |")
    print("|---|---:|---:|---:|---:|---:|")
    for key in original:
        pairs = [f"{x:.1f} → {y:.1f}" for x,y in zip(original[key],current[key])]
        print("| " + " | ".join([key.replace("Visual", ""), *pairs]) + " |")


if __name__ == "__main__":
    main(*sys.argv[1:])
