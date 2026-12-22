"""Run against freshly built pages at a project subpath, using system Chrome."""
from contextlib import contextmanager
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import re
import shutil
from threading import Thread

from playwright.sync_api import sync_playwright

ROOT = Path(__file__).resolve().parents[1]
SITE = ROOT / "Builds/wiki"


def check_function_keys(game, rows):
    # The HUD's main key list omits contextual shortcuts. Check the actual
    # table headings, so mentioning a key in a paragraph cannot satisfy this.
    used = set()
    for path in game.rglob("*.cs"):
        if any(part in (".godot", "obj", "bin") for part in path.parts):
            continue
        used.update(re.findall(r"\bKey\.(F\d+)\b", path.read_text(encoding="utf-8")))
    listed = set(re.findall(r"\bF\d+\b", " ".join(rows)))
    assert not used - listed, f"Missing from Controls table: {sorted(used - listed)}"


class ProjectPages(SimpleHTTPRequestHandler):
    def do_GET(self):
        if not self.path.startswith("/fernshore/"):
            self.send_error(404)
            return
        self.path = self.path.removeprefix("/fernshore")
        super().do_GET()

    def log_message(self, *args):
        pass


@contextmanager
def serve(folder):
    handler = partial(ProjectPages, directory=str(folder))
    with ThreadingHTTPServer(("127.0.0.1",0), handler) as server:
        Thread(target=server.serve_forever,daemon=True).start()
        try:
            yield f"http://127.0.0.1:{server.server_port}/fernshore/"
        finally:
            server.shutdown()


def check(browser, base):
    page = browser.new_page()
    page.set_default_timeout(5000)
    errors = []
    page.on("pageerror", lambda error: errors.append(str(error)))
    page.on("response", lambda r: errors.append(r.url) if r.status >= 400 else None)
    for width in (1280, 360):
        page.set_viewport_size({"width":width, "height":850})
        for file in sorted(SITE.glob("*.html")):
            page.goto(base + file.name)
            page.evaluate("document.fonts.ready")
            # Include offscreen guide thumbnails and the lazy woodland photos.
            broken = page.locator("img").evaluate_all("""async images => {
                for (const img of images) img.loading = 'eager'
                const decoded = await Promise.allSettled(images.map(img => img.decode()))
                return images.filter((img, i) => decoded[i].status !== 'fulfilled' || !img.naturalWidth)
                             .map(img => img.src)
            }""")
            assert not broken, (width, file, broken)
            assert page.locator("h1").count() == 1, file
            assert page.evaluate("document.documentElement.scrollWidth <= innerWidth"), (width,file)
            assert page.locator("search").is_visible(), file
            if file.name == "controls.html":
                check_function_keys(ROOT / "Game", page.locator("table.controls th").all_inner_texts())
        page.goto(base)
        assert "assets/Glade.jpg" in page.locator(".hero").evaluate("el => getComputedStyle(el).backgroundImage")
        page.evaluate("""async () => {
            const cover = new Image()
            cover.src = 'assets/Glade.jpg'
            await cover.decode()
        }""")
        page.keyboard.press("/")
        box = page.get_by_role("searchbox")
        assert box.evaluate("e => e === document.activeElement")
        box.fill("nonexistent quarry")
        assert "No matches" in page.locator("#results").inner_text()
        box.fill("F3")
        page.locator('#results a[href="controls.html"]').click()
        page.wait_for_url(base + "controls.html")
        row = page.locator("table.controls tr").filter(has=page.get_by_role("rowheader", name="F3", exact=True))
        assert "flight" in row.inner_text().lower()
        box.fill("saddle")
        page.keyboard.press("ArrowDown")
        page.keyboard.press("Enter")
        page.wait_for_url(base + "parasaur-saddle.html")
        page.locator(".ingredients").get_by_text("Timber", exact=False).click()
        page.wait_for_url(base + "timber.html")
        page.locator(".uses").get_by_text("Parasaur saddle", exact=True).click()
        page.wait_for_url(base + "parasaur-saddle.html")
        page.get_by_role("searchbox").fill("gentle feeding")
        page.locator("#results").get_by_text("Parasaur", exact=False).first.click()
        page.wait_for_url(base + "parasaur.html")
        coats = page.locator(".coats img").evaluate_all("images => images.map(img => img.getAttribute('src'))")
        assert coats and sorted(coats) == sorted("assets/" + p.name for p in (SITE/"assets").glob("coat*.webp"))
        assert page.locator(".extras .photo").get_attribute("src") == "assets/grazer.jpg"
        page.locator("nav").get_by_text("Items").click()
        page.get_by_role("button", name="Craftable").click()
        assert page.locator(".card:visible").count() == page.locator('.card[data-tags~="Craftable"]').count() > 0
        page.get_by_role("button", name="All").click()
        assert not page.locator(".card[hidden]").count()
    assert not errors, errors
    print("PASS  Desktop and mobile layout, images, search, recipes, reverse links and filters")


if __name__ == "__main__":
    chrome = shutil.which("google-chrome") or shutil.which("chromium")
    with serve(SITE) as base, sync_playwright() as pw:
        with pw.chromium.launch(executable_path=chrome) as browser:
            check(browser, base)
