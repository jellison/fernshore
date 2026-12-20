#!/usr/bin/env python3
"""Prepare a Fernshore milestone commit and annotated local tag, or verify a tag."""

import argparse
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parent
TAG = r"P4\.(0|[1-9][0-9]*)"
PROJECT = "Game/project.godot"


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT, text=True).strip()


def desktop(tag):
    match = re.fullmatch(TAG, tag)
    if not match:
        raise ValueError("Expected a P4 milestone such as P4.14")
    return "0.5." + match[1]


def current():
    text = (ROOT / PROJECT).read_text(encoding="utf-8")
    match = re.search(r'^config/milestone="([^"]+)"$', text, re.M)
    if not match:
        raise ValueError(f"Missing milestone in {PROJECT}")
    return match[1]


def version_files(old, new):
    """Validate every current field before writing any changes."""
    before, after = desktop(old), desktop(new)
    fields = {
        PROJECT: [(f'config/milestone="{old}"', f'config/milestone="{new}"'),
                  (f'config/version="{before}"', f'config/version="{after}"')],
        "Game/export_presets.cfg": [
            (f'application/{key}="{before}"', f'application/{key}="{after}"')
            for key in ("short_version", "version")],
        "README.md": [(f"**{old} · Desktop prototype {before}**",
                       f"**{new} · Desktop prototype {after}**")],
        "PLAY.txt": [(f"{old}   {before}", f"{new}   {after}")],
        "HOSTING.txt": [(f"{old}   {before}", f"{new}   {after}")],
    }
    result = {}
    for name, replacements in fields.items():
        text = (ROOT / name).read_text(encoding="utf-8")
        for expected, replacement in replacements:
            if text.count(expected) != 1:
                raise ValueError(f"{name}: expected exactly one {expected!r}")
            text = text.replace(expected, replacement)
        result[name] = text
    return result


def check(tag):
    version_files(tag, tag)
    print(f"Verified Fernshore {tag} / {desktop(tag)}")


def prepare(tag, commit_only):
    old = current()
    files = version_files(old, tag)
    if git("status", "--porcelain"):
        raise ValueError("Commit or stash pending changes before preparing a release")
    if git("tag", "--list", tag):
        raise ValueError(f"{tag} already exists. Existing tags are never replaced.")
    if int(tag.split(".")[1]) < int(old.split(".")[1]):
        raise ValueError(f"Cannot go backwards from {old} to {tag}")
    if old != tag:
        for name, text in files.items():
            (ROOT / name).write_text(text, encoding="utf-8", newline="\n")
        check(tag)
        print(git("commit", "-m", f"Release Fernshore {tag} ({desktop(tag)})", "--", *files))
    check(tag)
    if not commit_only:
        git("tag", "-a", tag, "-m", f"Fernshore {tag} ({desktop(tag)})", "HEAD")
        print(f"Created local tag {tag} on {git('rev-parse', '--short', 'HEAD')}. Nothing pushed.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("tag", help="P4 milestone, e.g. P4.14")
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--check", action="store_true", help="Verify versions without making changes")
    modes.add_argument("--commit-only", action="store_true", help="Prepare a PR without tagging it")
    args = parser.parse_args()
    try:
        if args.check:
            check(args.tag)
        else:
            prepare(args.tag, args.commit_only)
    except (ValueError, OSError, subprocess.CalledProcessError) as error:
        parser.exit(1, f"Release failed: {error}\n")
