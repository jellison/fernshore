"""Run against freshly built pages at a project subpath, using system Chrome."""
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import shutil
from threading import Thread

from playwright.sync_api import sync_playwright

SITE = Path(__file__).resolve().parents[1] / "Builds/wiki"


class ProjectPages(SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=str(SITE), **kwargs)

    def do_GET(self):
        if not self.path.startswith("/fernshore/"):
            self.send_error(404)
            return
        self.path = self.path.removeprefix("/fernshore")
        super().do_GET()

    def log_message(self, *args):
        pass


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
            assert page.locator("h1").count() == 1, file
            assert page.evaluate("document.documentElement.scrollWidth <= innerWidth"), (width,file)
            assert page.locator("search").is_visible(), file
        page.goto(base)
        page.keyboard.press("/")
        box = page.get_by_role("searchbox")
        assert box.evaluate("e => e === document.activeElement")
        box.fill("nonexistent quarry")
        assert "No matches" in page.locator("#results").inner_text()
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
        assert page.locator(".coats img").count() > 0
        page.locator("nav").get_by_text("Items").click()
        page.get_by_role("button", name="Craftable").click()
        assert page.locator(".card:visible").count() == page.locator('.card[data-tags~="Craftable"]').count() > 0
        page.get_by_role("button", name="All").click()
        assert not page.locator(".card[hidden]").count()
    assert not errors, errors
    print("PASS  Desktop and mobile layout, search, recipes, reverse links and filters")


if __name__ == "__main__":
    chrome = shutil.which("google-chrome") or shutil.which("chromium")
    with ThreadingHTTPServer(("127.0.0.1",0), ProjectPages) as server, sync_playwright() as pw:
        Thread(target=server.serve_forever,daemon=True).start()
        try:
            with pw.chromium.launch(executable_path=chrome) as browser:
                check(browser, f"http://127.0.0.1:{server.server_port}/fernshore/")
        finally:
            server.shutdown()
