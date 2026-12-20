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
| `Models/` | Editable Blender files for Bracken, Hunter and Traveler. Change the rig and export the corresponding `Game/Art/*.glb` in the same commit. |
| `Tools/` | Python checks and asset generation scripts. The optional gear and audio helpers have separate dependencies. |
| `docs/`, `Notices/` | Design, handoff notes, visual direction and third-party notices. |
| `Builds/`, `Results/` | Local deliverables, media and raw test output. These directories are ignored. |

The recovered models use Blender 4.3.2. Export all actions at 60 fps. Keep the five GLBs so running the game does not require Blender. The reed pipe has only a runtime GLB in this collection. Trail gear also has a generator in `Tools/MakeTrailGear.py`. Keep both the authoring file and runtime export for future assets. All current binaries are stored directly in Git. If the team starts revising large binary files frequently, review Git LFS before importing the next batch. With LFS, back up the separate objects as well as Git.

## Desktop releases

The [Desktop release workflow](../.github/workflows/release.yml) runs on milestone tags like `P4.13` (capital P, digits, a dot and digits). Branch pushes do not publish. Keep the repository private and use a GitHub tag ruleset to restrict creation, changes and deletion of `P*` tags to trusted maintainers.

1. Update the game version and macOS version fields in `Game/export_presets.cfg` as appropriate. The tag names the release and downloads. It does not change the version inside the game.
2. After the workflow reaches the default branch, use **Actions → Desktop release → Run workflow** to test a branch. The manual run saves a `desktop` artifact for seven days and never publishes. Playtest the builds and record results in the [playtest log](Playtest-Log.md). The macOS app is ad hoc signed and unnotarized.
3. From the tested commit containing the workflow, push one fresh milestone tag. For example, if the next milestone is P4.13, run

   ```sh
   git tag -a P4.13 -m "Fernshore P4.13"
   git push origin refs/tags/P4.13
   ```

The workflow calls the same [build script](../README.md#build-a-release) as local releases. It runs the default headless checks and packages Windows x64 and Apple silicon builds. A separate job uses GitHub’s built-in token to publish generated notes, Windows x64 and Apple silicon ZIPs, and `SHA256SUMS.txt` to **Releases**. Each ZIP includes the instructions and notices. Release assets remain available after the Actions artifact expires. Download all three files together and run `shasum -a 256 -c SHA256SUMS.txt` to verify them.

If a build fails, inspect the Actions log. Retry transient failures on the same tag. For code changes, test a new commit and use a fresh tag. The workflow does not overwrite an existing release.

Back up player worlds, the private profile and signing credentials separately. Keep an independent copy of the project. A new `git bundle create ../Fernshore-backup.bundle --all` captures committed Git history. It omits uncommitted edits, ignored files, hosted release uploads and externally stored LFS objects.
