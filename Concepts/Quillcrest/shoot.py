"""Photograph the Quillcrest in a disposable copy of the game.

    python3 -B Concepts/Quillcrest/shoot.py key face hush@2.4
    python3 -B Concepts/Quillcrest/shoot.py --film graze scatter

Set GODOT to the Godot 4.8 .NET editor. A display is required. On Linux use
xvfb-run -a -s "-screen 0 2560x1440x24". Frames go to Builds/Quillcrest/shots.
Game/ is copied, never changed, so the creature stays out of every build.
"""
import argparse
import os
from pathlib import Path
import shutil
import subprocess

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
STAGE = ROOT / "Builds" / "Quillcrest"
HOOK = 'if(OS.GetCmdlineUserArgs().Contains("--woodland-art"))'


def prepare(godot):
    project = STAGE / "project"
    if project.exists():
        shutil.rmtree(project)
    shutil.copytree(ROOT / "Game", project, ignore=shutil.ignore_patterns(
        ".godot", ".mono", "bin", "obj", "coasts", "saves", "server", "export_credentials.cfg"))
    for source in [*(HERE / "capture").glob("*.cs"), *HERE.glob("*.glb")]:
        shutil.copy(source, project)
    check = project / "FieldCheck.cs"
    text = check.read_text(encoding="utf-8")
    if text.count(HOOK) != 1:
        raise SystemExit("FieldCheck.Shoot changed. Update HOOK in shoot.py")
    check.write_text(text.replace(HOOK, 'if(OS.GetCmdlineUserArgs().Any(a=>a.StartsWith("--quillcrest="))){await Game.QuillcrestShow(folder);return;}\n        ' + HOOK),
                     encoding="utf-8")
    subprocess.run(["dotnet", "build", "Fernshore.sln", "-v", "q", "--nologo"], cwd=project, check=True)
    subprocess.run([godot, "--headless", "--import"], cwd=project, check=True, stdout=subprocess.DEVNULL)
    return project


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("takes", nargs="*", default=[])
    parser.add_argument("--film", action="store_true", help="Render every frame at 30 Hz")
    parser.add_argument("--size", default="2560x1440")
    parser.add_argument("--reuse", action="store_true", help="Skip the copy and import")
    parser.add_argument("--out", type=Path, default=STAGE / "shots")
    args = parser.parse_args()
    godot = shutil.which(os.environ.get("GODOT", "godot"))
    if not godot:
        parser.error("Set GODOT to the Godot 4.8 .NET executable")
    project = STAGE / "project" if args.reuse else prepare(godot)
    if not args.takes:
        return
    args.out.mkdir(parents=True, exist_ok=True)
    command = [godot, "--resolution", args.size, "--fixed-fps", "30", "--disable-vsync", "--audio-driver", "Dummy", "--",
               "--shoot", "--quillcrest=" + ",".join(args.takes), f"--save-dir={args.out / 'save'}"] + ["--film"] * args.film
    subprocess.run(command, cwd=project, env=dict(os.environ, FERNSHORE_SHOTS=str(args.out.resolve())), check=True)


if __name__ == "__main__":
    main()
