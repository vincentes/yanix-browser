"""Start a throwaway game using only visible touch targets, through school.

python hosting/test_mobile_start.py http://127.0.0.1:8090/ [--webkit] [--retro | --story]
"""

import argparse
import os

from playwright.sync_api import sync_playwright


def check(page, base, retro=False, story=False):
    errors = []
    page.on("pageerror", lambda e: errors.append(str(e)))
    page.set_default_timeout(16000)

    def tap(selector):
        page.locator(selector).tap()

    def do(label):
        page.locator(".touchRail").get_by_role("button", name=label, exact=True).tap()

    def scene(name, phase=None):
        extra = f'[data-phase="{phase}"]' if phase is not None else ""
        page.wait_for_selector(f'#view[data-scene="{name}"]{extra}', timeout=160000)
        page.wait_for_timeout(750)

    def check_bar():
        covered = page.locator(".touchRail button").evaluate_all("""buttons=>buttons.filter(b=>{
          const r=b.getBoundingClientRect()
          return r.width<43||r.height<43||r.y<0||r.right>innerWidth+1||r.bottom>innerHeight+1||
            !b.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2))
        }).map(b=>b.getAttribute('aria-label'))""")
        assert not covered, covered

    def walk(x, y, until):
        stick = page.locator(".touchStick").bounding_box()
        cx, cy = stick["x"] + stick["width"] / 2, stick["y"] + stick["height"] / 2
        page.mouse.move(cx, cy)
        page.mouse.down()
        try:
            page.mouse.move(cx + x, cy + y)
            page.wait_for_function("()=>" + until)
        finally:
            page.mouse.up()

    page.goto(base)
    scene("NewTitleScene", 1)
    assert not page.locator("footer:visible, .touchRail button:visible").count()
    page.locator(".eras button").nth(int(retro)).tap()
    scene("NewTitleScene", 2)
    for w, h in ((568, 320), (390, 844), (844, 390)):
        page.set_viewport_size(dict(width=w, height=h))
        page.wait_for_timeout(140)
        check_bar()
        assert page.locator(".originalMenu button").evaluate_all("""buttons=>buttons.length===8&&buttons.every(b=>{
          const r=b.getBoundingClientRect()
          return r.y>=0&&r.height>=30&&r.bottom<=innerHeight+1&&
            b.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2))
        })"""), (w, h)
    page.locator(".originalMenu button").first.tap()
    scene("NewTitleScene", 3)
    for w, h in ((320, 568), (390, 844), (568, 320), (844, 390)):
        page.set_viewport_size(dict(width=w, height=h))
        page.wait_for_timeout(135)
        check_bar()
    do("New game")
    do("Start")
    if retro:
        scene("EightiesCutsceneScene")
        do("Skip tutorial")
        page.locator(".touchRail").get_by_role("button", name="Keep playing").wait_for()
        do("Skip tutorial")
        do("Skip scene")
    elif story:
        scene("SenpaiScene")
        do("Skip")
        do("Continue")
        for stage in ("NewIntroScene", "KokonaTutorialScene"):
            scene(stage)
            page.wait_for_selector(f"#player[data-stage={stage}] canvas.set[data-triangles]", timeout=60000)
            check_bar()
            if stage == "KokonaTutorialScene" and page.context.browser.browser_type.name == "chromium":
                scene(stage, 5)
                page.touchscreen.tap(566, 248)  # No
                scene(stage, 9)
            else:
                do("Skip scene")
        scene("PhoneScene")
        do("Skip")
        board = '.roomPanel[data-tag="Scheme"]'
        page.wait_for_selector(board + '[data-widgets]', timeout=60000)
        do("Skip")
        page.wait_for_selector(board + '[data-phase="5"]')
        do("Okay")
        page.wait_for_selector(board + '[data-phase="7"]')
        check_bar()
        page.touchscreen.tap(247, 85)
        page.wait_for_selector(board + '[data-selected="2"]')
        do("Left")
        page.wait_for_selector(board + '[data-selected="1"]')
        do("Choose")
        page.wait_for_selector(board + '[data-choice="0"]')
        for target in (4, 7, 10, 13):
            do("Down")
            page.wait_for_selector(board + f'[data-selected="{target}"]')
        # Let the board slide two rows. The top middle tile is now 8, not 2.
        page.wait_for_timeout(750)
        page.touchscreen.tap(247, 75)
        page.wait_for_selector(board + '[data-selected="8"]')
        do("Choose")
        for _ in range(4):
            if not page.locator(board).count():
                break
            if page.locator(".touchRail").get_by_role("button", name="Next", exact=True).count():
                do("Next")
            page.wait_for_timeout(500)
        print("PASS tutorial, phone and scrolling corkboard by touch")
    else:
        scene("SenpaiScene")
        do("Quick start")
        do("Continue")
    scene("CalendarScene")
    do("Continue")
    page.wait_for_selector("#view[data-scene=HomeScene] canvas.world[data-triangles]", timeout=160000)
    page.wait_for_selector(".touchStick")
    print("PASS named controls from title to bedroom")
    walk(0, -46, "Number(document.querySelector('canvas.world').dataset.position.split(',')[1]) < -2.20")
    walk(
        46,
        0,
        "document.querySelector('.touchMain')?.textContent==='Exit'&&!document.querySelector('.touchMain').hidden",
    )
    tap(".touchMain")
    dest = page.locator(".touchDeparture")
    school = dest.get_by_role("button", name="School", exact=True)
    school.wait_for()
    page.locator(".touchRail").get_by_role("button", name="Go", exact=True).wait_for()
    assert page.locator(".touchRail [data-code=KeyF]").count() == 0
    assert dest.get_by_role("button", name="Shopping", exact=True).is_visible()
    check_bar()
    school.tap()
    page.locator(".touchDeparture[data-tag=BringItem]").wait_for()
    page.set_viewport_size(dict(width=390, height=844))
    page.locator(".touchRail").get_by_role("button", name="Go to school", exact=True).wait_for()
    check_bar()
    dest.get_by_role("button", name="Box Cutter").tap()
    do("Pack")
    page.locator(".departureNote span", has_text="Box Cutter").wait_for()
    assert dest.get_by_role("button", name="Box Cutter").get_attribute("aria-pressed") == "true"
    do("Remove")
    page.locator(".departureNote span", has_text="Nothing packed").wait_for()
    page.set_viewport_size(dict(width=844, height=390))
    do("Back")
    do("Go")
    page.locator(".touchDeparture[data-tag=BringItem]").wait_for()
    do("Go to school")
    page.wait_for_selector('canvas.loadingPanel[data-guide="Touch"]', timeout=60000)
    print("PASS walking, packing, removing and touch loading guide")
    page.wait_for_selector("#view[data-scene=SchoolScene] canvas.world[data-triangles]", timeout=200000)
    walk(0, -46, "Number(document.querySelector('canvas.world').dataset.position.split(',')[1]) > -74")
    print("PASS walking at school before any interactions")
    if page.context.browser.browser_type.name == "chromium":
        # Hold vision with one finger and use the simple action button with
        # another. No camera or photo gallery interaction precedes this.
        cdp = page.context.new_cdp_session(page)

        def finger(i, selector):
            b = page.locator(selector).bounding_box()
            return dict(id=i, x=b["x"] + b["width"] / 2, y=b["y"] + b["height"] / 2)

        def touches(event, *points):
            cdp.send("Input.dispatchTouchEvent", dict(type=event, touchPoints=list(points)))

        eye = finger(0, ".touchDeck .touchVision")
        touches("touchStart", eye)
        try:
            for label, speed in (("Speed up", "fast"), ("Slow down", "slow")):
                selector = f'.touchDeck .touchMain[aria-label="{label}"]'
                page.wait_for_selector(selector)
                action = finger(1, selector)
                touches("touchStart", eye, action)
                touches("touchEnd", action)
                page.wait_for_selector(f'canvas.world[data-vision="{speed}"]')
        finally:
            touches("touchEnd", eye)
            cdp.detach()
        page.wait_for_selector('canvas.world[data-vision=""]')
        print("PASS touch speed toggle with an empty gallery and release to normal time")
    tap(".touchDeck .touchMore")
    tap(".touchDeck [data-code=Find]")
    page.locator(".backpack .inventoryTabs").wait_for()
    page.locator(".backpack .paperActions button").first.tap()
    page.locator(".touchStick").wait_for()
    assert not errors, errors[:3]
    print("PASS school arrival and finding items from the backpack")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("url")
    cli.add_argument("--webkit", action="store_true")
    route = cli.add_mutually_exclusive_group()
    route.add_argument("--retro", action="store_true")
    route.add_argument("--story", action="store_true")
    args = cli.parse_args()
    with sync_playwright() as pw:
        browser = (
            pw.webkit.launch(executable_path=os.environ.get("WEBKIT_PATH"))
            if args.webkit
            else pw.chromium.launch(channel="chrome")
        )
        try:
            page = browser.new_page(
                viewport=dict(width=844, height=390),
                has_touch=True,
                is_mobile=True,
                device_scale_factor=2,
            )
            check(page, args.url, args.retro, args.story)
        finally:
            browser.close()
