# Maintaining the Fernshore Wiki

The [player wiki](https://jellison.github.io/fernshore/) follows the latest desktop release. Before the first release with these workflows, use the development artifact. Every pull request and push to main gets a fresh **player-wiki** download in Actions. Extract it and open `index.html`. Development previews carry a **Dev** label because main can change before its version number does.

## Build and check

Use Python 3.10+, the .NET 10 SDK and the Godot 4.8 stable .NET editor from the [game setup](../README.md#run-from-source). From the repository root with `GODOT` set to the editor executable, run

```sh
python3 -m wiki
```

The build needs a graphical display for the renders. On a Linux runner with Xvfb, xauth and Mesa, use `LIBGL_ALWAYS_SOFTWARE=1 xvfb-run -a python3 -m wiki`. Export templates and Blender are unnecessary. The builder checks the game version and assets, compiles a disposable copy of Game, imports it and renders the models and scenes from that copy. It never opens a save or adds wiki code to the shipped game. Only the validated static output replaces `Builds/wiki/`. Open its `index.html` directly or run `python3 -m http.server 3000 --directory Builds/wiki` for local review.

For browser checks, install `playwright==1.62.0` in a Python virtual environment with system Chrome or Chromium available. Run `python3 -m wiki.test_site` after building. The test serves the wiki at a temporary project subpath and checks desktop and mobile pages, image loading, search, filters and recipe navigation.

## Update in the same change as the game

Start with what a player would want to know. Find the answer through search, the relevant reference page and any guides that teach the task. Follow shared text and art to other pages. A change can leave a previously correct statement or picture out of date even when its source file never changed.

Use [WikiCapture.cs](capture/WikiCapture.cs) to read the game's rules and values. Check written advice in [entries.py](entries.py) against play and PLAY.txt. Use `[itemId]` or `[guideId]` for links and backticks for keys. Check [site.py](site.py) for how each page is assembled.

Run `python3 -m wiki` with a display and `python3 -m wiki.test_site`. Review the resulting pages on desktop and mobile. Follow the instructions in the game and compare affected artwork at full size. Report the verification and any gaps before handoff or merge. Keep generated pages out of Git and distinguish a development preview from the [published release](#publishing).

On pull requests, the **wiki-review** artifact compares the base and proposed builds. Open its `index.html` for text changes, side-by-side desktop screenshots and unchanged pages. Compare those results with the game diff to catch omissions. To run locally, use `python3 -m wiki.review /path/to/base/Builds/wiki` after building both revisions. The report is in `Builds/wiki-review/` and stays separate from the published site.

| Visual | Source and review |
| --- | --- |
| Models, coats and fitted gear | [WikiCapture.cs](capture/WikiCapture.cs) renders the game's rigs and shaders. Inspect every variant and any equipped views. |
| Creature and guide scenes | [STUDIES in the builder](__main__.py) selects named frames from the game's `--shoot` studies on each build. Add new scenes there. The contact sheets in `docs/` are historical references. |
| Home cover and menu | The wiki renders the cover with the menu camera. The game still ships a static `Game/UI/Glade.jpg`. Follow the [cover instructions](../docs/ART-DIRECTION.md#review-in-the-game) to refresh that file and compare the exported menu with the homepage. |
| First steps | The builder runs `--verify --continents-only` on seed 11209 and uses the new `Tide.png` as `CoastalStart.png`. Check the shoreline, plants and animals in the foreground and distance. |
| Mountains | `static/Mountains.jpg` is a kept picture from the game on seed 417, at 1024 × 576 like the other guide scenes. The builder does not renew it. Replace it by hand when the mountains look different. |
| Item and building icons | Check the SVGs in `Game/UI/Items` and `Game/UI/Build` against their models, recipe rows and search results. |

## Publishing

Select **GitHub Actions** in [Settings → Pages](https://github.com/jellison/fernshore/settings/pages). The [desktop workflow](../.github/workflows/release.yml) calls [Player wiki](../.github/workflows/wiki.yml) on the same revision. The version must match the game and the wiki before GitHub Release creation, whether it comes from a pushed tag or from **Publish** in a manual run. Manual runs without it only produce test artifacts.

The [Pages workflow](../.github/workflows/pages.yml) runs on main after a successful desktop release. It checks that the run published something and that it is the latest release, downloads the **player-wiki** artifact from that exact run and deploys only those static files. This works with a main-only Pages environment and releases created by the built-in Actions token. Ordinary pushes, pull requests and manual test runs do not publish. For a transient Pages failure, rerun **Publish player wiki** while the original seven-day artifact is available. A superseded build is skipped.
