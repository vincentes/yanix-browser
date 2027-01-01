"""Check live edits in Chrome without touching source files or persistent saves."""

import shutil
import threading
from pathlib import Path
from tempfile import TemporaryDirectory

from playwright.sync_api import sync_playwright, expect
from serve import HERE, create


def check(page, url, source):
    page.goto(url)
    assert page.request.get(url.split("?")[0] + "runtime/reload").status == 403
    canvas = page.locator('#view[data-scene="HomeScene"] canvas.world[data-triangles]')
    canvas.wait_for(timeout=150000)
    original = canvas.element_handle()
    position = canvas.get_attribute("data-position")

    with (source / "skin.css").open("a") as css:
        css.write("\nbody { --test-reload: updated }\n")
    expect(page.locator("body")).to_have_css("--test-reload", "updated", timeout=10000)
    assert original.evaluate("element => element === document.querySelector('canvas.world')")
    assert position == canvas.get_attribute("data-position")
    print("PASS imported CSS updated on the existing game canvas")

    with (source / "player.js").open("a") as js:
        js.write("\ndocument.body.dataset.reloaded = 'true'\n")
    expect(page.locator("body")).to_have_attribute("data-reloaded", "true", timeout=20000)
    assert page.url == url
    canvas.wait_for(timeout=150000)
    print("PASS JavaScript reloaded and returned to Quick Start in the same session")

    index = source / "index.html"
    index.write_text(index.read_text().replace("<body>", '<body data-edited="yes">'))
    expect(page.locator("body")).to_have_attribute("data-edited", "yes", timeout=10000)
    assert page.url == url
    canvas.wait_for(timeout=150000)
    print("PASS HTML refreshed with session and launch options intact")


if __name__ == "__main__":
    with TemporaryDirectory() as tmp, create() as server, sync_playwright() as pw:
        source = shutil.copytree(HERE / "BrowserCheck/wwwroot", Path(tmp) / "wwwroot")
        server.enable_live_reload(source)
        threading.Thread(target=server.serve_forever, daemon=True).start()
        try:
            browser = pw.chromium.launch(channel="chrome", args=["--enable-unsafe-swiftshader"])
            check(browser.new_page(), server.url.replace("/#", "/?play=1#"), source)
            browser.close()
        finally:
            server.shutdown()
