"""Exercise the school phone through real touch events in a fresh browser profile.

Run with python test_school_phone_touch.py http://127.0.0.1:PORT/ against
a local WASM build with school data. No test hooks are required in the game.
"""

import sys
from urllib.parse import urlsplit

from playwright.sync_api import expect, sync_playwright


def check_phone(page):
    def tap(selector):
        page.locator(selector).first.tap()

    def check_targets(selector):
        assert page.locator(selector).evaluate_all("""buttons=>buttons.length>0&&buttons.every(b=>{
          const r=b.getBoundingClientRect()
          return r.width>=44&&r.height>=44&&r.top>=0&&r.bottom<=innerHeight&&
            r.left>=0&&r.right<=innerWidth&&b.contains(document.elementFromPoint(
              r.x+r.width/2,r.y+r.height/2))
        })"""), selector

    opener = '.touchDeck button[data-code="Enter"]:visible'
    apps = page.locator(".phoneApps button")
    tap(opener)
    expect(apps).to_have_count(18)
    for w, h in [(390, 844), (568, 320)]:
        page.set_viewport_size(dict(width=w, height=h))
        expect(apps.last).to_be_in_viewport(ratio=0.99)
        check_targets(".phoneTouch button")
    apps.nth(12).tap()
    tabs = page.locator(".phoneCategories button")
    expect(tabs).to_have_count(4)
    check_targets(".phoneTouch button")
    for i in (3, 1, 2, 0):
        tabs.nth(i).tap()
        expect(tabs.nth(i)).to_have_attribute("aria-pressed", "true")
        expect(page.locator(".phoneItem").first).to_be_visible()
    tap(".phoneBack")
    expect(apps).to_have_count(18)
    apps.nth(12).tap()
    tap(".phoneNext")
    expect(page.locator(".propFinder button").first).to_be_visible()
    check_targets(".backpack .inventoryTabs button,.backpack .paperActions button")
    tap(".backpack .paperActions button")
    tap(opener)
    tap(".phoneNext")
    expect(page.locator("canvas.schoolMap")).to_be_visible()
    tap('.touchMapControls button[data-code="KeyQ"]')
    expect(page.locator("canvas.schoolMap")).to_be_hidden()
    tap(opener)
    tap(".phoneBack")
    expect(page.locator("dialog.sheet[open]")).to_have_count(0)


def check(page, url):
    errors = []
    page.on("pageerror", lambda error: errors.append(str(error)))
    local = urlsplit(url)
    assert local.hostname in ("127.0.0.1", "localhost", "::1")
    page.goto(local._replace(query="play=1").geturl())
    page.wait_for_selector("#view[data-scene=HomeScene] canvas.world[data-triangles]", timeout=120000)
    for key, condition in [
        ("w", '+canvas.dataset.position.split(",")[1]<-2.2'),
        ("d", 'document.querySelector(".context[data-target=Exit]:not([hidden]):enabled")'),
    ]:
        page.keyboard.down(key)
        try:
            page.wait_for_function(
                '()=>{const canvas=document.querySelector("canvas.world");return ' + condition + "}"
            )
        finally:
            page.keyboard.up(key)
    for panel in ("Exit", "BringItem"):
        page.keyboard.press("e")
        page.wait_for_selector(f'.roomPanel[data-tag="{panel}"][data-widgets]', timeout=30000)
    page.keyboard.press("f")
    page.wait_for_selector("canvas.schoolMinimap", timeout=150000)
    check_phone(page)
    assert not errors, errors
    print("PASS  School phone, inventory, item guide and map on touch")


if __name__ == "__main__":
    with sync_playwright() as pw:
        browser = pw.chromium.launch(channel="chrome", args=["--enable-unsafe-swiftshader"])
        try:
            check(
                browser.new_page(viewport={"width": 844, "height": 390}, has_touch=True, is_mobile=True),
                sys.argv[1],
            )
        finally:
            browser.close()
