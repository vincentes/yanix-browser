"""Exercise the school phone through real touch events in a fresh browser profile.

Run with python test_school_phone_touch.py http://127.0.0.1:PORT/ against
a local WASM build with school data. No test hooks are required in the game.
"""

import argparse
import os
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


def check_wait(page):
    page.locator(".touchMore").tap()
    page.locator(".touchQuick [data-code=Wait]").tap()
    page.set_viewport_size(dict(width=320, height=568))
    until = page.locator(".timeBody .slotPrimary")
    expect(until).to_be_disabled()
    page.get_by_role("button", name="Increase tens of minutes").tap()
    page.get_by_role("button", name="Increase minutes", exact=True).tap()
    page.get_by_role("button", name="Increase hours").tap()
    expect(until).to_have_text("Wait until 08:11 AM")
    page.get_by_role("button", name="Decrease hours").tap()
    expect(until).to_have_text("Wait until 07:11 AM")
    page.set_viewport_size(dict(width=568, height=320))
    until.tap()
    page.locator(".touchRail").get_by_role("button", name="Stop waiting").wait_for()
    page.locator(".touchDeck[data-mode=game] .touchStick").wait_for(timeout=45000)
    expect(page.locator(".hud")).to_contain_text("7:11 AM")
    print("PASS touch clock, digit adjustments and school time advance")


def check_save(page):
    def tap(selector):
        page.locator(selector).first.tap()

    def save_record():
        return page.evaluate("""()=>new Promise((resolve,reject)=>{
          const req=indexedDB.open('yanix-web')
          req.onerror=reject
          req.onsuccess=()=>{
            const db=req.result
            const get=db.transaction('saves').objectStore('saves').get('school/1/7')
            get.onerror=reject
            get.onsuccess=()=>{
              const row=get.result
              db.close()
              resolve(row && [row.revision,row.values.state.length,row.values.thumbnail.length])
            }
          }
        })""")

    page.set_viewport_size(dict(width=390, height=844))
    page.keyboard.down("w")
    try:
        page.wait_for_function(
            """()=>Number(document.querySelector('canvas.world').dataset.position.split(',')[1])>-70"""
        )
    finally:
        page.keyboard.up("w")
    world = page.locator("canvas.world")
    tap(".touchDeck .touchPhone")
    before = world.get_attribute("data-position")
    tap(".phoneApps button:nth-child(9)")
    tap(".slotConfirm .slotPrimary")
    tap('.saveGrid [data-slot="7"]')
    expect(page.locator('.saveGrid [data-slot="7"]')).to_have_attribute("aria-pressed", "true")
    assert not save_record()
    tap(".slotActions .slotPrimary")
    tap(".slotConfirm .slotPrimary")
    expect(page.locator(".slotConfirm")).to_have_count(0)
    saved = save_record()
    assert saved and saved[1] > 10000 and saved[2] > 500

    page.reload(wait_until="domcontentloaded")
    page.wait_for_selector("#view[data-scene=HomeScene] canvas.world[data-triangles]", timeout=120000)
    tap(".touchDeck .touchPhone")
    tap(".phoneApps button:nth-child(7)")
    tap(".slotConfirm .slotPrimary")
    tap('.saveGrid [data-slot="7"]')
    expect(page.locator('.saveGrid [data-slot="7"] canvas')).to_be_visible()
    tap(".slotActions button:not(.slotPrimary)")
    expect(page.locator(".slotConfirm")).to_contain_text("Delete slot 7?")
    page.locator(".slotConfirm").get_by_role("button", name="Cancel").tap()
    assert save_record() == saved
    tap(".slotActions .slotPrimary")
    tap(".slotConfirm .slotPrimary")
    page.wait_for_selector("#view[data-scene=SchoolScene] canvas.world[data-triangles]", timeout=160000)
    after = world.get_attribute("data-position")
    assert max(abs(float(x) - float(y)) for x, y in zip(before.split(","), after.split(","))) < 0.22, (
        before,
        after,
    )
    print(
        "PASS mobile slot selection, save confirmation, thumbnail, cancelled deletion and position after reload"
    )


def check(page, url, wait=False, restore=False):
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
    if wait or restore:
        check_wait(page)
    if restore:
        check_save(page)
    assert not errors, errors
    print("PASS  School phone, inventory, item guide and map on touch")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("url")
    cli.add_argument("--webkit", action="store_true")
    cli.add_argument("--wait", action="store_true")
    cli.add_argument("--restore", action="store_true", help="Pass time, save and reload a school slot")
    args = cli.parse_args()
    with sync_playwright() as pw:
        browser = (
            pw.webkit.launch(executable_path=os.environ.get("WEBKIT_PATH"))
            if args.webkit
            else pw.chromium.launch(channel="chrome", args=["--enable-unsafe-swiftshader"])
        )
        try:
            check(
                browser.new_page(viewport={"width": 844, "height": 390}, has_touch=True, is_mobile=True),
                args.url,
                args.wait,
                args.restore,
            )
        finally:
            browser.close()
