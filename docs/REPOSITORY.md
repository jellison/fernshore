# Keeping Fernshore portable

## Starting from the recovery bundle

From the directory containing the downloaded bundle, run the following once. Pick an unused destination folder. Git uses the bundle as the initial remote, so remove that local reference in the new clone before connecting a hosted repository.

```sh
git clone --branch main ./Fernshore.bundle Fernshore
cd Fernshore
git remote remove origin
git tag --sort=version:refname
git fsck --full
```

The legacy P tags are historical identifiers. Keep those tags in the bundle only. The bundle contains the entire Git history through this handoff, including the editable models. It has no connection to a hosting account. To move the clone to GitHub later, create an empty private repository without an initial README or license. In the new clone, substitute the actual repository URL for the placeholder below. These commands publish the branch.

```sh
git remote add origin YOUR_PRIVATE_REPOSITORY_URL
git push -u origin main
```

Once that succeeds, use the hosted repository on both machines. Commit changes on a development branch and test the same commit on the gaming PC. Use a new version tag for each playable release. Keep playtest feedback, selected performance measurements and design decisions in text. The [milestone list](MILESTONES.md) records the recovery sources.

## Files and assets

| Location | Purpose |
| --- | --- |
| `Game/` | C#, shaders, scenes, fonts, sound, runtime assets, import settings, resource identifiers and export presets. Keep `Game/Build/` as source. |
| `Models/` | Editable Blender files for Bracken, Hunter, Traveler, equipment, recovery gear and gathering sites. Pair changes with the corresponding `Game/Art/*.glb` or `Game/World/Forage.glb` in the same commit. `Mosscrest.blend`, `Quillcrest.blend` and `Thorncrest.blend` belong to concepts and have no runtime files. |
| `Concepts/` | Creature studies that are not in the game. Each has its own notes, exports and capture scripts. Release builds do not read this folder. |
| `Tools/` | Python checks and asset generation scripts. The optional gear and audio helpers have separate dependencies. |
| `docs/`, `Notices/` | Design, handoff notes, visual direction and third-party notices. |
| `Builds/`, `Results/` | Local deliverables, media and raw test output. These directories are ignored. |

The [Alderfall art guide](ART-DIRECTION.md) covers the current Blender 4.3.2 sources, staged export with all actions at 60 fps and repeatable in-game review. Keep the eight GLBs so running the game does not require Blender. The [asset workflow](ASSET-WORKFLOW.md) covers scripted blockouts, manual refinement in Blender and export from the edited source. `Tools/MakeTrailGear.py` builds or exports the three equipment GLBs from Blender. `Tools/MakeForage.py` exports the resources as one GLB. `Tools/MakeRecovery.py` exports the loose pouch, gear marker, wounds and dressing. `Tools/check_art.py` verifies the runtime assets or staged replacements. Keep both the authoring file and runtime export for future assets. All current binaries are stored directly in Git. If the team starts revising large binary files frequently, review Git LFS before importing the next batch. With LFS, back up the separate objects as well as Git.

## Desktop releases

Release tags use `v{major}.{minor}.{build}`. For example, tag `v0.1.13` identifies game version `0.1.13`. The game reads `application/config/version` from `Game/project.godot`. From a clean checkout with current tags, use [release.py](../release.py) to update the project, .NET assembly, macOS preset, README and both player guides. It creates a local commit and annotated tag. It never pushes or replaces a tag.

For example, to prepare v0.1.14 on a release branch for review, run

```sh
git fetch origin --tags
python3 release.py --commit-only v0.1.14
```

Push the branch for review. Use **Actions → Desktop release → Run workflow** to test the branch. With **Publish** off, the run keeps a seven-day artifact and publishes nothing. Playtest the builds and record results in the [playtest log](Playtest-Log.md). The macOS app is ad hoc signed and unnotarized.

After merging, publish from GitHub or from a checkout. On GitHub, which also works on a phone, open **Actions → Desktop release → Run workflow**, keep the branch on main, turn on **Publish** and run it. The run repeats all checks, creates the version tag on that commit and publishes the release and the wiki. It stops before building if the branch isn't main or the tag already exists. Don't merge to main while it runs. If publishing is refused because main moved, start a new run.

From a checkout, use the tested main commit and run

```sh
python3 release.py v0.1.14
git push origin refs/tags/v0.1.14
```

If the versions already match, the script tags the current commit without creating another commit. For a local release without a separate review step, omit `--commit-only` to update and tag in one command. Push the version commit to the intended branch before publishing its tag.

The [Desktop release workflow](../.github/workflows/release.yml) runs `python3 release.py --check v0.1.14` with the actual tag before building. A mismatch stops publication. Keep the repository private and restrict changes to `v*` tags to trusted maintainers.

The workflow calls the same [build script](../README.md#build-a-release) as local releases. It runs the long headless suite and packages Windows x64 and Apple silicon builds. A separate job uses GitHub’s built-in token to publish generated notes, Windows x64 and Apple silicon ZIPs, and `SHA256SUMS.txt` to **Releases**. Each ZIP includes the instructions and notices. Release assets remain available after the Actions artifact expires. Download all three files together and run `shasum -a 256 -c SHA256SUMS.txt` to verify them.

The [player wiki](../wiki/README.md) builds alongside the desktops. Review its **player-wiki** artifact before tagging. A failed wiki check blocks release publication. After a successful release, **Publish player wiki** deploys that run’s site to [GitHub Pages](https://jellison.github.io/fernshore/). Trial builds keep both artifacts and skip publishing.

If a build fails, inspect the Actions log. Rerun the failed jobs after a transient failure. For code changes, test a new commit and use a fresh tag. The workflow does not overwrite an existing release.

Back up player worlds, the private profile and signing credentials separately. Keep an independent copy of the project. A new `git bundle create ../Fernshore-backup.bundle --all` captures committed Git history. It omits uncommitted edits, ignored files, hosted release uploads and externally stored LFS objects.
