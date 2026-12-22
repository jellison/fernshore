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

The bundle contains the entire Git history through this handoff, including the editable models. It has no connection to a hosting account. To move the clone to GitHub later, create an empty private repository without an initial README or license. In the new clone, substitute the actual repository URL for the placeholder below. These commands publish the branch and the milestone tags.

```sh
git remote add origin YOUR_PRIVATE_REPOSITORY_URL
git push -u origin main
git push origin --tags
```

Once that succeeds, use the hosted repository on both machines. Commit changes on a development branch and test the same commit on the gaming PC. Use a new tag for each playable milestone. Keep playtest feedback, selected performance measurements and design decisions in text. The [milestone list](MILESTONES.md) records the recovery sources.

## Files and assets

| Location | Purpose |
| --- | --- |
| `Game/` | C#, shaders, scenes, fonts, sound, runtime assets, import settings, resource identifiers and export presets. Keep `Game/Build/` as source. |
| `Models/` | Editable Blender files for Bracken, Hunter, Traveler, equipment and gathering sites. Pair changes with the corresponding `Game/Art/*.glb` or `Game/World/Forage.glb` in the same commit. |
| `Tools/` | Python checks and asset generation scripts. The optional gear and audio helpers have separate dependencies. |
| `docs/`, `Notices/` | Design, handoff notes, visual direction and third-party notices. |
| `Builds/`, `Results/` | Local deliverables, media and raw test output. These directories are ignored. |

The [Alderfall art guide](ART-DIRECTION.md) covers the current Blender 4.3.2 sources, staged export with all actions at 60 fps and repeatable in-game review. Keep the seven GLBs so running the game does not require Blender. `Tools/MakeTrailGear.py` builds or exports the three equipment GLBs from Blender. `Tools/MakeForage.py` exports the resources as one GLB. Keep both the authoring file and runtime export for future assets. All current binaries are stored directly in Git. If the team starts revising large binary files frequently, review Git LFS before importing the next batch. With LFS, back up the separate objects as well as Git.

## Proposed release routine

1. Playtest a clean commit. Record the seed, platform, test outcomes and any issues. The [playtest template](Playtest-Log.md) provides a starting point.
2. Tag the tested commit. Use [desktop exports](../README.md#export-desktop-builds) to produce an Apple silicon ZIP and a Windows x64 ZIP. Keep the runtime data, instructions and notices with each build.
3. Attach the ZIPs, checksums and short release notes to the matching GitHub Release. Keep the repository private. Friends who only need a build can use a separate private download. No publishing workflow is enabled here.
4. Back up player worlds, the private profile and signing credentials separately. Keep an independent copy of the project. A new `git bundle create ../Fernshore-backup.bundle --all` captures committed Git history. It omits uncommitted edits, ignored files, hosted release uploads and externally stored LFS objects.
