# Maintaining the Fernshore Wiki

The [player wiki](https://jellison.github.io/fernshore/) follows the latest desktop release. Before the first release with these workflows, use the development artifact. Every pull request and push to main gets a fresh **player-wiki** download in Actions. Extract it and open `index.html`. Development previews carry a **Dev** label because main can change before its version number does.

## Build and check

Use Python 3.10+, the .NET 10 SDK and the Godot 4.8 stable .NET editor from the [game setup](../README.md#run-from-source). From the repository root with `GODOT` set to the editor executable, run

```sh
python3 -m wiki
```

The build needs a graphical display for the renders. On a Linux runner with Xvfb, xauth and Mesa, use `LIBGL_ALWAYS_SOFTWARE=1 xvfb-run -a python3 -m wiki`. Export templates and Blender are unnecessary. The builder checks the game version and assets, compiles a disposable copy of Game, imports it and renders the wiki scene. It never opens a save or adds wiki code to the shipped game. Only the validated static output replaces `Builds/wiki/`. Open its `index.html` directly or run `python3 -m http.server 3000 --directory Builds/wiki` for local review.

For browser checks, install `playwright==1.62.0` in a Python virtual environment with system Chrome or Chromium available. Run `python3 -m wiki.test_site` after building. The test serves the wiki at a temporary project subpath and checks desktop and mobile pages, search, filters and recipe navigation.

## Update in the same change as the game

1. **Check the rules.** [WikiCapture.cs](capture/WikiCapture.cs) reads the HUD, `CoastKit`, `Expedition.PlanFor` in woodland Survival, `Cargo` and `Site`. Keep it connected to the functions players use. For example, the playable saddle cost differs from the base recipe. Ingredient links, reverse uses, shortcuts, weights, building costs and many ranges and timers follow those sources automatically.
2. **Explain the behavior.** Update [entries.py](entries.py) for new content, interactions, edge cases and controls. Use `[itemId]` or `[guideId]` for cross-links and backticks for input keys. Add any new numeric facts to the capture where possible. Check hand-written details such as how many hits fell a tree, when a hunter drops pursuit and how to treat a tame against the simulation and PLAY.txt. These details still need human review.
3. **Check the art.** Keep item and construction icons in `Game/UI`. Render new models with the game's visual classes and add each new creature rig to the art checks and creature entries. Capture poses with the live shaders. The builder uses the title screen glade and panels from approved gameplay sheets under `docs/` for the landscape and guide scenes. Refresh affected screenshots and adjust `Screenshots()` for a changed sheet layout. Check the gallery and the article at phone and desktop widths.
4. **Inspect the artifact.** Review the relevant entries and links in the pull request build. Missing notes, actor coverage, icons, renders, bad recipes, version drift, broken references or unreachable pages fail the build. Update the tests when you deliberately change a URL or interaction. Never commit generated pages.

## Publishing

Select **GitHub Actions** in [Settings → Pages](https://github.com/jellison/fernshore/settings/pages). The [desktop workflow](../.github/workflows/release.yml) calls [Player wiki](../.github/workflows/wiki.yml) on the same revision. A pushed version tag must match the game and the wiki before GitHub Release creation. Manual desktop builds only produce test artifacts.

The [Pages workflow](../.github/workflows/pages.yml) runs on main after a successful tag-triggered desktop release. It checks the latest release commit, downloads the **player-wiki** artifact from that exact run and deploys only those static files. This works with a main-only Pages environment and releases created by the built-in Actions token. Ordinary pushes, pull requests and manual test runs do not publish. For a transient Pages failure, rerun **Publish player wiki** while the original seven-day artifact is available. A superseded build is skipped.
