#!/usr/bin/env python3
"""Build, verify and package Fernshore desktop releases with Python 3.10+."""

import argparse
import hashlib
import os
import plistlib
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
from zipfile import ZipFile, ZIP_DEFLATED

import release

ROOT = release.ROOT
GAME = ROOT / "Game"
TOOLS = ROOT / "Tools"


def run(*args):
    print("+", *args, flush=True)
    subprocess.run(args, cwd=GAME, check=True)


def verify(godot, migrations):
    # Always test the freshly compiled project, even in a standalone test shell.
    os.environ.pop("FERN_EXE", None)
    run(sys.executable, "-B", TOOLS / "check_art.py")
    run(godot, "--headless", "--fixed-fps", "60", "--", "--verify", "--roaming-only")
    run(godot, "--headless", "--fixed-fps", "60", "--", "--verify", "--many-worlds")
    for check in ("--ride-test", "--trail-test"):
        run(godot, "--headless", "--fixed-fps", "30", "--", check)
    run(godot, "--headless", "--audio-driver", "Dummy", "res://Art/StrideCheck.tscn")

    for test in sorted(TOOLS.glob("*_test.py")):
        historical = test.name == "upgrade_test.py" or test.name.endswith("_save_test.py")
        if historical and not migrations:
            continue
        run(sys.executable, "-B", test)


def build_tag(requested=None):
    tag = None
    if os.environ.get("GITHUB_REF_TYPE") == "tag":
        tag = os.environ["GITHUB_REF_NAME"]
    elif (ROOT / ".git").exists() and shutil.which("git"):
        tags = release.git("tag", "--points-at", "HEAD", "--list", "v[0-9]*").splitlines()
        if len(tags) > 1:
            raise ValueError("Multiple version tags on HEAD: " + ", ".join(tags))
        if tags:
            tag = tags[0]
    if tag and requested and requested != tag:
        raise ValueError(f"Cannot override Git tag {tag} with {requested}")
    tag = tag or requested or release.current_tag()
    release.check(tag)
    return tag


def package(godot, version):
    builds = ROOT / "Builds"
    builds.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=builds) as tmp:
        stage = Path(tmp)
        windows = stage / "Windows"
        windows.mkdir()
        dist = stage / "dist"
        dist.mkdir()
        win = dist / f"Fernshore-{version}-Windows-x64.zip"
        mac = dist / f"Fernshore-{version}-macOS-arm64.zip"
        run(godot, "--headless", "--export-release", "Windows", windows / "Fernshore.exe")
        run(godot, "--headless", "--export-release", "macOS", mac)

        with ZipFile(win, "w", ZIP_DEFLATED) as archive:
            for file in sorted(windows.rglob("*")):
                if file.is_file():
                    archive.write(file, file.relative_to(windows))

        # Append to Godot's macOS ZIP to preserve the signed bundle and file modes.
        required = {
            win: ["Fernshore.exe", "Fernshore.pck", "data_Fernshore_windows_x86_64/Fernshore.dll"],
            mac: ["Fernshore.app/Contents/" + name for name in (
                "MacOS/Fernshore", "Resources/Fernshore.pck",
                "Resources/data_Fernshore_macos_arm64/Fernshore.dll")],
        }
        extras = [ROOT / "PLAY.txt", ROOT / "HOSTING.txt", *sorted((ROOT / "Notices").rglob("*"))]
        checksums = []
        for path, names in required.items():
            with ZipFile(path, "a", ZIP_DEFLATED) as archive:
                archive.writestr("VERSION.txt", release.version(version) + "\n")
                for file in extras:
                    if file.is_file():
                        archive.write(file, file.relative_to(ROOT))
            with ZipFile(path) as archive:
                for name in names + ["PLAY.txt", "HOSTING.txt", "Notices/NOTICE.txt"]:
                    if not archive.getinfo(name).file_size:
                        raise ValueError(f"Empty release file: {name}")
                if path == mac:
                    info = plistlib.loads(archive.read("Fernshore.app/Contents/Info.plist"))
                    for key in ("CFBundleVersion", "CFBundleShortVersionString"):
                        if info[key] != release.version(version):
                            raise ValueError(f"Unexpected macOS {key}: {info[key]}")
                bad = archive.testzip()
                if bad:
                    raise ValueError(f"Corrupt release file: {bad}")
            digest = hashlib.sha256()
            with path.open("rb") as stream:
                for chunk in iter(lambda: stream.read(1024 * 1024), b""):
                    digest.update(chunk)
            checksums.append(f"{digest.hexdigest()}  {path.name}\n")
        (dist / "SHA256SUMS.txt").write_text("".join(checksums), encoding="ascii", newline="\n")

        output = builds / version
        output.mkdir(exist_ok=True)
        for file in (win, mac, dist / "SHA256SUMS.txt"):
            file.replace(output / file.name)
        print(f"Verified release files in {output}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--version", help="Require this version tag, e.g. v0.1.13")
    parser.add_argument("--menu-test", action="store_true", help="Also test the graphical menu on a display")
    parser.add_argument("--migration-tests", action="store_true",
                        help="Also check upgrades from historical executables (see README)")
    args = parser.parse_args()
    if args.migration_tests:
        versions = ["P1", "P2", *(test.stem.split("_")[0].upper()
                                  for test in sorted(TOOLS.glob("p*_save_test.py")))]
        missing = [f"FERN_{v}" for v in versions if not Path(os.getenv(f"FERN_{v}", "")).is_file()]
        if missing:
            parser.error("Set historical executable paths: " + ", ".join(missing))
    try:
        tag = build_tag(args.version)
    except ValueError as error:
        parser.error(str(error))
    if not shutil.which("dotnet"):
        parser.error("Install the .NET 10 SDK and add dotnet to PATH")
    godot = shutil.which(os.environ.get("GODOT", "godot"))
    if not godot:
        parser.error("Set GODOT to the Godot 4.8 .NET editor executable")
    godot = str(Path(godot).resolve())
    engine = subprocess.check_output([godot, "--version"], text=True).strip()
    if not re.match(r"4\.8(?:\.\d+)?\.stable\.mono\b", engine):
        parser.error(f"Expected Godot 4.8 stable .NET, found {engine}. Set GODOT to the editor executable")
    os.environ["GODOT"] = godot
    os.environ.pop("PYTHONOPTIMIZE", None)  # Scenario checks use Python assertions.
    run("dotnet", "build", "Fernshore.sln")
    run(godot, "--headless", "--import")
    verify(godot, args.migration_tests)
    if args.menu_test:
        with tempfile.TemporaryDirectory() as save:
            run(godot, "--resolution", "1440x810", "--fixed-fps", "60",
                "--", "--loopback", f"--save-dir={save}", "--menu-test")
    package(godot, tag)
    if os.getenv("GITHUB_OUTPUT"):
        with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
            print(f"directory=Builds/{tag}", file=output)


if __name__ == "__main__":
    try:
        main()
    except subprocess.CalledProcessError as error:
        sys.exit(f"Build failed: {error}")
