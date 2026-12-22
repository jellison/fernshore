"""Check Blender exports before importing them. Optional paths replace matching game files in memory."""

import argparse
import json
from pathlib import Path
import struct

ROOT = Path(__file__).resolve().parents[1]
ACTORS = {
    "Bracken": "Idle Walk Trot Run Alert Graze Reach Rest",
    "Hunter": "Idle Walk Trot Run Warning Windup Lunge Recover",
    "Traveler": "Idle Walk Run Sprint Air Hold Aim Seat SeatRun",
}
PARTS = {
    "FieldKit": "Axe Hammer Hoe Spear Bloom Glove PipeGlove Sleeve Grip DartBand",
    "Reed": "ReedPipe",
    "TrailGear": "Mantle Tree Bags PackFrame ShortLoad FullLoad RearShortLoad RearFullLoad",
    "Recovery": "Drop Wound Dressing Pouch TrailMarker",
    "Forage": " ".join(f"{kind}{cut}{i}" for kind in "Bloom Poppy Reed Stone Wood Shore Timber".split()
                      for cut in ("", "Cut") for i in range(3)),
}
FITTED = {"TrailGear": {"Mantle"}, "Recovery": {"Wound", "Dressing"}}


def read(path):
    data = path.read_bytes()
    magic, version, size, count, tag = struct.unpack_from("<4sIII4s", data)
    if (magic, version, size, tag) != (b"glTF", 2, len(data), b"JSON"):
        raise ValueError(f"{path} is not a binary glTF 2 asset")
    content = json.loads(data[20:20 + count])
    length, tag = struct.unpack_from("<I4s", data, 20 + count)
    if tag != b"BIN\0" or 28 + count + length != size:
        raise ValueError(f"{path} has a missing or truncated binary payload")
    return content, memoryview(data)[28 + count:]


def binding(doc, data):
    skin, = doc["skins"]
    acc = doc["accessors"][skin["inverseBindMatrices"]]
    view = doc["bufferViews"][acc["bufferView"]]
    start = view.get("byteOffset", 0) + acc.get("byteOffset", 0)
    if acc["type"] != "MAT4" or acc["componentType"] != 5126 or acc["count"] != len(skin["joints"]):
        raise ValueError("Expected one float inverse bind matrix per joint")
    return {doc["nodes"][node]["name"]: struct.unpack_from("<16f", data, start + i * view.get("byteStride", 64))
            for i, node in enumerate(skin["joints"])}


def check(name, path):
    doc, data = read(path)
    nodes = [n for n in doc["nodes"] if "mesh" in n]
    actor = name in ACTORS
    expected = {"Folio"} if actor else set(PARTS[name].split())
    actual = {n["name"] for n in nodes}
    if actual != expected or len(actual) != len(nodes):
        raise ValueError(f"{path} has duplicate or changed mesh names. Check {sorted(actual ^ expected)}")
    clips = {a["name"] for a in doc.get("animations", [])}
    if actor:
        missing = set(ACTORS[name].split()) - clips
        if missing or len(doc.get("images", [])) != 1:
            raise ValueError(f"{name} needs one atlas and the full action set. Missing {sorted(missing)}")
    elif clips:
        raise ValueError(f"{name} includes animations from the reference rig")
    total = 0
    for node in nodes:
        key = node["name"]
        primitive, = doc["meshes"][node["mesh"]]["primitives"]
        required = {"POSITION", "NORMAL"} | ({"TEXCOORD_0", "TEXCOORD_1"} if actor else {"COLOR_0"})
        soft = actor or key in FITTED.get(name, set())
        if soft:
            required.update(("JOINTS_0", "WEIGHTS_0"))
        missing = required.difference(primitive["attributes"])
        if missing or soft != ("skin" in node):
            raise ValueError(f"{name}/{key} has an incorrect binding or missing attributes {sorted(missing)}")
        count = doc["accessors"][primitive["indices"]]["count"]
        if primitive.get("mode", 4) != 4 or not count or count % 3:
            raise ValueError(f"{name}/{key} needs indexed triangles")
        total += count // 3
    print(f"{name:10}  {len(nodes):2} meshes  {total:6,} base triangles  {len(clips)} clips")
    if actor or name in FITTED:
        return binding(doc, data)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("staged", type=Path, nargs="*", help="Candidate GLBs with their runtime file names")
    args = parser.parse_args()
    library = {key: ROOT / "Game" / ("World" if key == "Forage" else "Art") / f"{key}.glb"
               for key in (*ACTORS, *PARTS)}
    for path in args.staged:
        if path.stem not in library or path.suffix != ".glb":
            parser.error(f"Unknown asset {path}. Add it to the library first.")
        library[path.stem] = path
    rigs = {key: check(key, path) for key, path in library.items()}
    body = rigs["Bracken"]
    for name in FITTED:
        accessory = rigs[name]
        if body.keys() != accessory.keys():
            raise ValueError(f"{name} joints differ from Bracken")
        for bone, matrix in body.items():
            if max(abs(a - b) for a, b in zip(matrix, accessory[bone])) > .0001:
                raise ValueError(f"{name} rest transform differs at {bone}. Refit to the current Bracken.")
    print("PASS  Alderfall surfaces, actions and shared Parasaur bindings")


if __name__ == "__main__":
    main()
