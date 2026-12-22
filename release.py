#!/usr/bin/env python3
"""Prepare a version commit and annotated local tag, or verify a release."""

import argparse
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parent
NUMBER = r"(?:0|[1-9][0-9]*)"
TAG = rf"v{NUMBER}\.{NUMBER}\.{NUMBER}"
PROJECT = "Game/project.godot"
FIELDS = {
    PROJECT: ['config/version="{}"'],
    "Game/Fernshore.csproj": ["<Version>{}</Version>"],
    "Game/export_presets.cfg": ['application/short_version="{}"', 'application/version="{}"'],
    "README.md": ["**Desktop prototype {}**"],
}


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT, text=True).strip()


def version(tag):
    if not re.fullmatch(TAG, tag):
        raise ValueError(f"Expected a tag like v0.1.13, got {tag!r}")
    return tag[1:]


def current_tag():
    text = (ROOT / PROJECT).read_text(encoding="utf-8")
    match = re.search(r'^config/version="([^"]+)"$', text, re.M)
    if not match:
        raise ValueError(f"Missing version in {PROJECT}")
    return "v" + match[1]


def version_files(old, new):
    """Validate every current field before writing any changes."""
    before, after = version(old), version(new)
    result = {}
    for name, fields in FIELDS.items():
        text = (ROOT / name).read_text(encoding="utf-8")
        for field in fields:
            expected = field.format(before)
            if text.count(expected) != 1:
                raise ValueError(f"{name}: expected exactly one {expected!r}")
            text = text.replace(expected, field.format(after))
        result[name] = text
    for name in ("PLAY.txt", "HOSTING.txt"):
        text = (ROOT / name).read_text(encoding="utf-8")
        header, separator, body = text.partition("\n")
        if not header.endswith(" " + before):
            raise ValueError(f"{name}: expected {before} in the header")
        result[name] = header.removesuffix(before) + after + separator + body
    return result


def check(tag):
    version_files(tag, tag)
    print(f"Verified Fernshore {tag}")


def prepare(tag, commit_only):
    old = current_tag()
    files = version_files(old, tag)
    if git("status", "--porcelain"):
        raise ValueError("Commit or stash pending changes before preparing a release")
    if git("tag", "--list", tag):
        raise ValueError(f"{tag} already exists. Existing tags are never replaced.")
    if tuple(map(int, version(tag).split("."))) < tuple(map(int, version(old).split("."))):
        raise ValueError(f"Cannot go backwards from {old} to {tag}")
    if old != tag:
        for name, text in files.items():
            (ROOT / name).write_text(text, encoding="utf-8", newline="\n")
        check(tag)
        print(git("commit", "-m", f"Release Fernshore {tag}", "--", *files))
    check(tag)
    if not commit_only:
        git("tag", "-a", tag, "-m", f"Fernshore {tag}", "HEAD")
        print(f"Created local tag {tag} on {git('rev-parse', '--short', 'HEAD')}. Nothing pushed.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("tag", help="Version tag, e.g. v0.1.13")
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
