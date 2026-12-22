"""Compare a built base wiki with the current build, including shared artwork."""
import argparse
from difflib import unified_diff
from html import escape
from pathlib import Path
import shutil

from playwright.sync_api import sync_playwright

from .test_site import SITE, serve


def snapshot(page, url):
    page.goto(url)
    page.evaluate("document.fonts.ready")
    page.evaluate("""async () => {
        for (const img of document.images) img.loading = 'eager'
        await Promise.all(Array.from(document.images, img => img.decode()))
    }""")
    return page.locator("main").inner_text().splitlines(), page.screenshot(full_page=True)


def compare(browser, before, after, out):
    # Separate origins prevent Chrome reusing an old image under the same URL.
    pages = [set(p.name for p in folder.glob("*.html")) for folder in (before, after)]
    if not all(pages):
        raise ValueError("Build both wikis before comparing them")
    out.mkdir(parents=True, exist_ok=True)
    changes, same = [], []
    page = browser.new_page(viewport={"width": 1280, "height": 850})
    with serve(before) as old, serve(after) as new:
        for name in sorted(pages[0] | pages[1]):
            left, a = snapshot(page, old + name) if name in pages[0] else ([], None)
            right, b = snapshot(page, new + name) if name in pages[1] else ([], None)
            if left == right and a == b:
                same.append(name)
                continue
            changes.append(name)
            diff = unified_diff(left, right, "Base", "Proposed", n=1, lineterm="")
            text = "\n".join(diff) or "Visual change only"
            yield f"<details><summary>{escape(name)}</summary><pre>{escape(text)}</pre><div>"
            for label, image in (("Base", a), ("Proposed", b)):
                if image is None:
                    yield f"<p>{label} · Page absent</p>"
                    continue
                file = f"{label}-{len(changes)}.png"
                (out / file).write_bytes(image)
                yield f'<figure>{label}<a href="{file}"><img src="{file}" alt="{label}"></a></figure>'
            yield "</div></details>"
    page.close()
    print("### Wiki review")
    print(f"{len(changes)} changed pages and {len(same)} unchanged pages.")
    print("Changed pages", ", ".join(changes) or "None", sep=" · ")
    print("Open the wiki-review artifact to compare the rendered pages with the game changes.")
    yield f"<h2>Unchanged pages ({len(same)})</h2><p>{escape(', '.join(same))}</p>"


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path, help="Path to the base revision's built wiki")
    args = parser.parse_args()
    folder = SITE.parent / "wiki-review"
    chrome = shutil.which("google-chrome") or shutil.which("chromium")
    with sync_playwright() as pw, pw.chromium.launch(executable_path=chrome) as browser:
        report = "".join(compare(browser, args.base, SITE, folder))
    (folder / "index.html").write_text("""<!doctype html><meta charset="utf-8">
    <title>Fernshore wiki review</title><style>
    body{margin:4%;font:16px/1.6 system-ui;background:#0c1e1d;color:#f8f2df}
    details{border-top:1px solid #345850}summary{cursor:pointer;padding:.7em 0;color:#f5c77e}
    pre{white-space:pre-wrap;background:#142b29;padding:1em}div{display:flex;gap:2%}
    figure{width:49%;margin:0}img{display:block;width:100%;margin:1em 0}
    </style><h1>Fernshore wiki review</h1>
    <p>Compare each change with the game diff. Check unchanged pages for missing updates.
    Open a screenshot at full size to inspect details.</p>""" + report, encoding="utf-8")
