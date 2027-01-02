"""Run against the static site in an empty touch-enabled browser profile.

python hosting/test_touch.py http://127.0.0.1:8090/
python hosting/test_touch.py http://127.0.0.1:8090/ --webkit

Playwright exposes simultaneous touch points via Chrome's DevTools protocol.
WebKit runs the title, view and phone tests using native taps.
"""
import argparse
import os
from urllib.parse import urlsplit

from playwright.sync_api import sync_playwright

LANDSCAPE = {"width": 844, "height": 390}
PORTRAIT = {"width": 390, "height": 844}


def check(page, base, webkit):
    errors = []
    page.on("pageerror", lambda e: errors.append(str(e)))
    page.on("response", lambda r: errors.append((urlsplit(r.url).path, r.status)) if r.status >= 400 else None)

    def until(condition, timeout=30000):
        page.wait_for_function("() => " + condition, timeout=timeout)

    def button(code):
        return page.locator(f'.touchDeck:visible [data-code="{code}"]:visible').first

    def tap(code):
        button(code).tap(timeout=9000)

    def mode(name):
        page.wait_for_selector(f'.touchDeck[data-mode="{name}"]:visible', timeout=20000)

    def world(condition):
        until("document.querySelector('canvas.world').dataset." + condition)

    def clear_of_map():
        assert page.evaluate("""() => {
            const stick = document.querySelector('.touchStick').getBoundingClientRect()
            const map = document.querySelector('canvas.schoolMinimap').getBoundingClientRect()
            return map.bottom < stick.top && map.top > 0 && map.width > 0
        }""")

    def phase(number):
        page.wait_for_selector(f'#view[data-phase="{number}"]', timeout=150000 if number == 1 else 15000)
        page.wait_for_timeout(850)  # Wait for the menu transition to accept the next tap.

    page.goto(base)
    phase(1)
    page.set_viewport_size(PORTRAIT)
    assert not page.locator("footer:visible, .touchRail button:visible").count()
    page.locator(".eras button").first.tap()
    phase(2)
    page.set_viewport_size(LANDSCAPE)
    page.locator(".originalMenu button").first.tap()
    phase(3)
    tap("KeyQ")
    phase(2)
    print("PASS title, portrait selection, save slots and back", flush=True)

    page.goto(base + "?play=1")
    page.wait_for_selector('#view[data-scene="HomeScene"] canvas[data-triangles]', timeout=180000)
    mode("game")
    tap("KeyV")
    world("view==='first'")
    tap("KeyV")
    world("view!=='first'")
    tap("Enter")
    apps = page.locator(".homeHandset .phoneApps button")
    apps.last.wait_for()
    assert apps.count() == 18
    page.set_viewport_size(PORTRAIT)
    apps.nth(6).tap()
    page.locator(".homeHandset .slotConfirm .slotPrimary").tap()
    slots = page.locator(".homeHandset .saveGrid button")
    slots.last.wait_for()
    assert slots.count() == 10
    slots.nth(8).tap()
    page.wait_for_selector('.saveGrid [data-slot="9"][aria-pressed="true"]')
    assert page.locator(".homeHandset .slotActions .slotPrimary").is_disabled()
    assert not page.locator(".homeHandset .slotActions button:not(.slotPrimary)").count()
    page.locator(".homeHandset .phoneBack").tap()
    apps.last.wait_for()
    page.set_viewport_size(LANDSCAPE)
    page.locator(".homeHandset .phoneBack").tap()
    mode("game")
    print("PASS home phone, load warning and selecting an empty slot on touch", flush=True)
    assert not errors, errors[:4]
    if webkit:
        return

    cdp = page.context.new_cdp_session(page)
    fingers = {}

    def contact(kind, i, x, y):
        fingers[i] = {"id": i, "x": x, "y": y, "radiusX": 4, "radiusY": 4, "force": 1}
        cdp.send("Input.dispatchTouchEvent", {"type": kind, "touchPoints": list(fingers.values())})

    def center(code):
        r = button(code).bounding_box()
        return r["x"] + r["width"] / 2, r["y"] + r["height"] / 2

    def down(i, x, y):
        contact("touchStart", i, x, y)

    def drag(i, x, y):
        contact("touchMove", i, x, y)

    def up(i):
        # End only the specified contact. The other thumb may still be moving.
        cdp.send("Input.dispatchTouchEvent", {"type": "touchEnd", "touchPoints": [fingers.pop(i)]})

    def travel(dx, dy, condition):
        a, b = center("stick")
        down(0, a, b)
        drag(0, a + dx, b + dy)
        until(condition)
        up(0)

    def position():
        return list(map(float, page.locator("canvas.world").get_attribute("data-position").split(",")))

    def stopped():
        page.wait_for_timeout(400)
        resting = position()
        page.wait_for_timeout(500)
        assert position() == resting

    z = "Number(document.querySelector('canvas.world').dataset.position.split(',')[1])"
    x = z.replace("[1]", "[0]")
    # Leave space for the turn as the bedroom camera follows the player.
    travel(0, -48, z + " < -2.20")
    travel(48, 0, "document.querySelector('.context[data-target=Exit]:not([hidden]):enabled')")
    for name in ("Exit", "BringItem"):
        tap("KeyE")
        page.wait_for_selector(f'.roomPanel[data-tag="{name}"][data-widgets]', timeout=23000)
        mode("menu")
    tap("KeyF")
    page.wait_for_selector('#view[data-scene="SchoolScene"] canvas[data-triangles]', timeout=250000)
    mode("game")
    page.wait_for_selector("canvas.schoolMinimap:visible", timeout=37000)
    clear_of_map()
    until("document.querySelector('canvas.schoolMinimap').getAttribute('aria-description')?.length > 0")
    print("PASS walking to school, landmark icons and minimap placement", flush=True)

    wheel = page.locator(".gearWheel")
    before_wheel = position()
    tap("Tab")
    wheel.wait_for()
    assert wheel.locator("button[data-slot]").count() == 4
    assert wheel.locator('[data-slot="1"] canvas:visible').count() == 1
    assert wheel.get_attribute("data-mode") == "open"
    page.keyboard.press("ArrowRight")
    assert wheel.get_attribute("data-selected") == "3"
    # An empty slot cannot silently empty the player's hands.
    page.keyboard.press("e")
    assert wheel.is_visible()
    wheel.locator('[data-slot="1"]').tap()
    wheel.wait_for(state="hidden")
    mode("game")
    assert position() == before_wheel
    tap("Tools")
    tap("ShowKeys")
    tap("Digit2")
    until("document.querySelector('.gearWheel[data-mode=preview]')?.dataset.selected==='2'")
    wheel.wait_for(state="hidden")
    assert page.locator("canvas.schoolMap").is_hidden()
    page.set_viewport_size(PORTRAIT)
    tap("Tab")
    wheel.locator(".gearCenter").tap()
    wheel.wait_for(state="hidden")
    page.set_viewport_size(LANDSCAPE)
    mode("game")
    page.keyboard.down("Tab")
    page.keyboard.press("ArrowLeft")
    assert wheel.get_attribute("data-selected") == "2"
    page.keyboard.press("ArrowUp")
    page.keyboard.up("Tab")
    wheel.wait_for(state="hidden")
    mode("game")
    for key in ("5", "6"):
        page.keyboard.press(key)
        assert wheel.is_hidden()
    print("PASS four weapon positions, touch and keyboard selection, instant shortcuts and cancel", flush=True)
    page.locator("#tools").tap()
    page.locator("#mapKey").tap()
    key = page.locator("dialog.keyOpen[open]")
    key.wait_for()
    assert key.locator(".keyPreview").is_visible()
    nearby = page.locator("canvas.schoolMinimap").get_attribute("aria-description")
    assert ", ".join(key.locator("ul").first.locator("span").all_text_contents()) == nearby
    key.get_by_role("button", name="3F", exact=True).tap()
    names = key.locator("li span").all_text_contents()
    assert {"Interview Room", "Announcement Room", "Biology Lab", "Freezer Room"} <= set(names)
    page.set_viewport_size(PORTRAIT)
    key.get_by_role("button", name="Grounds").tap()
    assert {"Sports Club", "West drink machine", "East drink machines", "Swimming Pool"} <= set(
        key.locator("li span").all_text_contents())
    key.get_by_role("button", name="2F", exact=True).tap()
    assert {"Drink machines", "Snack machine"} <= set(key.locator("li span").all_text_contents())
    assert key.evaluate("el => el.scrollWidth <= el.clientWidth")
    before_pin = position()
    key.get_by_role("button", name="Library", exact=True).tap()
    key.wait_for(state="hidden")
    mini = "document.querySelector('canvas.schoolMinimap').dataset"
    until(f"{mini}.pin==='Library' && {mini}.pinFloor==='2' && {mini}.route==='pin'")
    stopped()
    assert position() == before_pin
    page.set_viewport_size(LANDSCAPE)
    page.locator("#tools").tap()
    page.locator("#mapKey").tap()
    assert key.get_by_role("button", name="Library (2F)", exact=True).get_attribute("aria-pressed") == "true"
    key.get_by_role("button", name="Clear pin", exact=True).tap()
    until(f"!{mini}.pin && !{mini}.route")
    page.locator("#tools").tap()
    page.locator("#mapKey").tap()
    key.get_by_role("button", name="3F", exact=True).tap()
    key.get_by_role("button", name="Photography Club", exact=True).tap()
    until(f"{mini}.pin==='Photography Club' && {mini}.pinFloor==='3' && {mini}.route==='pin'")
    print("PASS pinning rooms across floors, clearing a pin and staying still", flush=True)
    mode("game")
    print("PASS nearby symbols, 3F rooms, grounds and return to play", flush=True)

    tap("KeyC")
    world("stance==='1'")
    down(0, *center("KeyC"))
    world("stance==='2'")
    up(0)
    tap("KeyC")
    world("stance==='1'")
    tap("KeyC")
    world("stance==='0'")
    tap("Space")
    page.wait_for_selector("canvas.schoolMap:visible")
    mode("exclusive")
    # The map is a second camera with its own input and floor controller.
    map_canvas = page.locator("canvas.schoolMap")
    until("document.querySelector('canvas.schoolMap').width > 330")
    tap("KeyR")
    until("document.querySelector('canvas.schoolMap').dataset.floor === 'Floor 2'")
    tap("KeyF")
    until("document.querySelector('canvas.schoolMap').dataset.floor === 'Floor 1'")
    def pick(name):
        target = page.locator(f'.mapDestination[aria-label="{name}"]:visible')
        target.tap(timeout=15000)
        until(f"document.querySelector('canvas.schoolMap').dataset.pin==='{name}'")
        assert target.get_attribute('aria-pressed') == 'true'

    pick("Drama Club")
    tap("KeyR")
    pick("Library")
    page.get_by_role("button", name="Clear trail to Library").tap()
    until("!document.querySelector('canvas.schoolMap').dataset.pin")
    tap("KeyR")
    pick("Photography Club")
    tap("KeyF")
    until("document.querySelector('canvas.schoolMap').dataset.floor === 'Floor 2'")
    tap("KeyF")
    until("document.querySelector('canvas.schoolMap').dataset.floor === 'Floor 1'")
    print("PASS selecting map icons, changing floors and clearing the trail", flush=True)
    original = float(map_canvas.get_attribute("data-size"))
    down(0, 352, 195)
    down(1, 492, 195)
    drag(0, 282, 195)
    drag(1, 562, 195)
    until(f"Number(document.querySelector('canvas.schoolMap').dataset.size) < {original * .6}")
    up(1)
    # Lifting one finger must allow dragging immediately, with no jump.
    start = float(map_canvas.get_attribute("data-center").split(",")[0])
    drag(0, 210, 195)
    up(0)
    until(f"Number(document.querySelector('canvas.schoolMap').dataset.center.split(',')[0]) > {start + 2}")
    down(0, 282, 195)
    down(1, 562, 195)
    drag(0, 352, 195)
    drag(1, 492, 195)
    up(0)
    up(1)
    until(f"Number(document.querySelector('canvas.schoolMap').dataset.size) > {original * .9}")
    print("PASS map floors, pinch zoom and one-finger panning", flush=True)
    tap("KeyQ")
    mode("game")
    page.wait_for_selector("canvas.schoolMap:visible", state="hidden")
    until(f"{mini}.pin==='Photography Club' && {mini}.route==='pin'")
    world("trail==='Photography Club'")
    for code, route in (("KeyT", "trail"), ("KeyG", "walk")):
        tap("Tools")
        tap(code)
        until(f"document.querySelector('canvas.schoolMinimap')?.dataset.route==='{route}'")
        assert map_canvas.is_hidden(), "Closing the inventory tray also pressed the minimap"
    tap("Tools")
    tap("KeyG")
    tap("PadAim")
    world("camera==='aim'")
    page.keyboard.press("Tab")
    assert wheel.is_hidden(), "Camera zoom opened the equipment wheel"
    assert button("KeyE").inner_text() == "Selfie"
    tap("KeyE")
    world("camera==='selfie'")
    until("document.querySelector('.touchCameraTools [data-code=KeyQ]')?.textContent==='Guide'")
    tap("KeyQ")
    until("document.querySelector('.touchCameraTools [data-code=KeyQ]').getAttribute('aria-pressed')==='true'")
    tap("KeyZ")
    tap("PadShoot")
    world("camera==='review'")
    mode("menu")
    page.locator(".touchRail").get_by_role("button", name="Delete", exact=True).tap()
    mode("game")
    until("!document.querySelector('canvas.world').dataset.camera")
    print("PASS crouching, crawling, map, navigation, selfie and review", flush=True)

    for start, end, condition in ((310, 240, "< 1.2"), (240, 310, "> 1.94")):
        down(0, start, 175)
        down(1, 790 - start, 175)
        drag(0, end, 175)
        drag(1, 790 - end, 175)
        up(1)
        up(0)
        until("Number(document.querySelector('canvas.world').dataset.distance) " + condition)

    a, b = center("stick")
    sx, sz = position()
    down(0, a, b)
    drag(0, a, b - 46)
    until(f"{z} > {sz + .24}")
    down(1, 400, 180)
    for n in range(1, 6):
        drag(1, 400 + n * 23, 180)
    up(1)
    until(f"Math.abs({x} - ({sx})) > .32", 8000)
    up(0)
    assert position()[1] > sz + .4
    stopped()
    print("PASS pinch, simultaneous movement and look, independent release", flush=True)

    tap("TouchRun")
    assert button("TouchRun").get_attribute("aria-pressed") == "true"
    down(0, a, b)
    drag(0, a, b - 48)
    down(1, *center("Enter"))
    up(1)
    close_phone = page.locator(".phoneTouch .phoneBack")
    close_phone.wait_for()
    up(0)
    close_phone.tap()
    mode("game")
    assert button("TouchRun").get_attribute("aria-pressed") == "false"
    stopped()
    tap("TouchRun")
    down(0, a, b)
    drag(0, a, b - 48)
    page.set_viewport_size(PORTRAIT)
    until("document.querySelector('.touchRun').getAttribute('aria-pressed') === 'false'")
    up(0)
    stopped()
    page.wait_for_timeout(600)
    clear_of_map()
    tap("KeyC")
    world("stance==='1'")
    tap("KeyC")
    world("stance==='0'")
    assert not errors, errors[:4]
    print("PASS menu during sprint, no stuck inputs, portrait school controls", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("url")
    parser.add_argument("--webkit", action="store_true")
    args = parser.parse_args()
    with sync_playwright() as pw:
        if args.webkit:
            browser = pw.webkit.launch(executable_path=os.environ.get("WEBKIT_PATH"))
        else:
            browser = pw.chromium.launch(channel="chrome", args=["--enable-unsafe-swiftshader"])
        try:
            page = browser.new_page(viewport=LANDSCAPE, has_touch=True, is_mobile=True, device_scale_factor=2)
            check(page, args.url.rstrip("/") + "/", args.webkit)
        finally:
            browser.close()
