"""Test mobile school entry, interrupted downloads and WebGL restoration."""
import argparse
import gzip
import json

from playwright.sync_api import sync_playwright


def check(browser, base):
    base = base.rstrip("/") + "/"
    page = browser.new_page(viewport={"width": 844, "height": 390},
                            has_touch=True, is_mobile=True, device_scale_factor=2)
    page.set_default_timeout(60000)
    errors = []
    page.on("pageerror", lambda e: errors.append(str(e)))
    page.on("crash", lambda _: errors.append("renderer crashed"))
    catalog = json.loads(gzip.decompress(page.request.get(base + "catalog.bin").body()))
    route = catalog["/runtime/mobile/students"][3][0][0]
    failed = base + route + ".bin"
    attempts = []

    def interrupt(request):
        attempts.append(request.request.url)
        request.abort("failed")

    def move(key, condition):
        page.keyboard.down(key)
        try:
            page.wait_for_function("""() => {
                const [x,z] = document.querySelector('canvas.world').dataset.position.split(',').map(Number)
                return """ + condition + "}")
        finally:
            page.keyboard.up(key)

    page.route(failed, interrupt)
    page.goto(base + "?play=1")
    page.locator("#splash").wait_for(state="hidden", timeout=120000)
    page.locator('#view[data-scene="HomeScene"] canvas.world[data-triangles]').wait_for()
    move("w", "z < -2.20")
    move("d", "document.querySelector('.context[data-target=Exit]:not([hidden]):enabled')")
    for name in ("Exit", "BringItem"):
        page.keyboard.press("e")
        page.locator(f'.roomPanel[data-tag="{name}"][data-widgets]').wait_for()
    page.keyboard.press("f")
    page.locator(".sceneRetry").wait_for(timeout=150000)
    assert len(attempts) == 3
    page.unroute(failed, interrupt)
    page.locator(".sceneRetry").tap()
    page.locator('#view[data-scene="SchoolScene"] canvas.world[data-triangles]').wait_for(timeout=180000)
    move("w", "z > -74")
    assert page.locator(".sceneRecovery, .loadingPanel").count() == 0
    print("PASS failed student pack, touch retry and player movement", flush=True)

    world = page.locator("canvas.world")
    world.evaluate("""canvas => {
        window.testGraphics = canvas.getContext('webgl2').getExtension('WEBGL_lose_context')
        window.testGraphics.loseContext()
    }""")
    page.locator(".worldStatus").wait_for()
    page.wait_for_timeout(500)
    page.evaluate("window.testGraphics.restoreContext()")
    page.locator(".worldStatus").wait_for(state="hidden")
    move("w", "z > -71")
    assert page.locator(".sceneRecovery").count() == 0
    assert not errors, errors
    page.close()
    print("PASS WebGL restoration and continued play in the same scene", flush=True)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("site")
    cli.add_argument("--webkit", action="store_true")
    args = cli.parse_args()
    with sync_playwright() as pw:
        browser = pw.webkit.launch() if args.webkit else pw.chromium.launch(channel="chrome")
        try:
            check(browser, args.site)
        finally:
            browser.close()
