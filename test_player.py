"""Regression test the real browser controls through loopback in Chrome."""

import threading
from urllib.request import urlopen
from urllib.error import HTTPError
from playwright.sync_api import sync_playwright
from serve import create, HERE

notes = []


def passed(text):
    notes.append("PASS  " + text)
    print(notes[-1], flush=True)


def check(p, url):
    origin = url.split("#")[0]
    errors = []
    p.on("pageerror", lambda error: errors.append(str(error)))
    def restrict(route):
        req=route.request
        if req.url.startswith(origin) and (req.method=="GET" or (req.method=="POST" and req.url.startswith(origin+"runtime/"))):
            return route.continue_()
        errors.append("Unexpected network request to "+req.url.split("#")[0].split("?")[0][:80])
        route.abort()
    p.route("**/*",restrict)
    p.goto(url)
    p.wait_for_selector(".eras button", timeout=105000)
    p.wait_for_selector("canvas.set[data-triangles]",timeout=120000)
    view = p.locator("#view")

    def attr(name):
        return view.get_attribute("data-" + name)

    def keys(seq):
        for key in seq.split():
            p.keyboard.press(key)
            assert "Controller paused" not in view.inner_text(), view.inner_text()[:500]

    def tool(action):
        p.locator("#tools").click()
        p.locator("#"+action).click()

    def reset():
        tool("restart")
        assert attr("scene") == "NewTitleScene" and attr("phase") == "1"

    def trace():
        return p.evaluate("JSON.parse(DotNet.invokeMethod('BrowserCheck','Trace'))")

    def selected():
        button=view.locator("[aria-pressed=true]").first
        return button.get_attribute("aria-label") or button.inner_text()

    assert p.locator(".eras button span").all_text_contents() == ["Ayano Aishi", "Ryoba Aishi"]
    assert p.locator(".eras button small").all_text_contents() == ["2026", "1989"]
    assert not p.locator(".eras img").count()
    assert not p.evaluate("document.body.scrollHeight>innerHeight")
    p.locator(".eras button").last.click()
    assert attr("phase") == "2"
    keys("ArrowUp")
    assert selected() == "Exit"
    keys("ArrowDown e ArrowUp")
    assert selected().startswith("File 3")
    keys("e e")
    assert attr("scene") == "EightiesCutsceneScene", view.inner_text()
    passed("Mouse era change, menu and file wrap, 1989 chapter")
    reset()
    keys("e e ArrowDown f ArrowRight e")
    assert selected().startswith("✓")
    keys("q e q ArrowDown ArrowRight")
    assert selected().endswith("On")
    keys("e")
    assert attr("scene") == "SenpaiScene", view.inner_text()
    keys("e ArrowRight ArrowDown ArrowRight ArrowDown ArrowRight")
    assert selected().endswith("Red"), view.inner_text()
    keys("e q")
    assert attr("phase") == "3"
    keys("e e ArrowRight")
    assert selected().endswith("2")
    keys("e e")
    assert attr("scene") == "NewIntroScene", view.inner_text()
    assert "CustomizationScript.UpdateMaleUniform" in trace()["visits"]
    passed("File 2, challenges, difficulty, customization, uniforms and opening scene")
    reset()
    keys("e e e e r e")
    assert attr("scene") == "CalendarScene", view.inner_text()
    calendar = 'canvas.gamePanel[data-scene="CalendarScene"]'
    p.wait_for_selector(calendar+'[data-motion="playing"]')
    p.wait_for_selector(calendar+'[data-motion="idle"][data-day="1"]')
    assert "Monday" in view.inner_text() and "WEEK 1" in view.inner_text()
    assert view.locator(".today strong").inner_text() == "6"
    keys("e")
    p.wait_for_selector('#view[data-scene="HomeScene"]', state="attached")
    assert attr("scene") == "HomeScene", view.inner_text()
    assert all(t in view.inner_text() for t in ("6:30 AM", "MONDAY, WEEK 1", "$10.00"))
    t = trace()
    assert t["route"] == ["NewTitleScene", "SenpaiScene", "CalendarScene", "HomeScene"]
    for method in [
        "Globals.DeleteAll",
        "TitleSaveFilesScript.StartNewGame",
        "CalendarScript.Update",
        "HomeClockScript.UpdateMoneyLabel",
    ]:
        assert method in t["visits"], method
    passed(
        "Quick start through calendar to the home HUD with the original day, time and money"
    )
    canvas = p.locator("canvas.world")

    def ready(name):
        p.wait_for_selector(
            '#view[data-scene="' + name + '"] canvas[data-triangles]', timeout=150000
        )
        assert int(canvas.get_attribute("data-triangles")) > 1000
        assert int(canvas.get_attribute("data-meshes")) > 25

    def travel(key, condition):
        p.keyboard.down(key)
        try:
            p.wait_for_function(
                "()=>{const [x,z]=document.querySelector('canvas.world').dataset.position.split(',').map(Number);return "
                + condition
                + "}",
                timeout=14000,
            )
        finally:
            p.keyboard.up(key)

    def room(tag):
        p.wait_for_selector('.roomPanel[data-tag="'+tag+'"][data-widgets]',timeout=50000)

    def hud(text):
        p.wait_for_function("s=>document.querySelector('.hud')?.innerText.includes(s)",arg=text,timeout=30000)

    def interact():
        p.keyboard.down("e")
        try:
            p.wait_for_selector('dialog.sheet[open]',timeout=10000)
        finally:
            p.keyboard.up("e")

    def guide():
        keys("g")
        p.wait_for_function("()=>!!document.querySelector('.world').dataset.route",timeout=8000)
        p.wait_for_function("()=>!document.querySelector('.world').dataset.route",timeout=140000)
        p.wait_for_selector('.context:visible',timeout=8000)

    ready("HomeScene")
    travel("w", "z < -2.20")
    travel("d", "document.querySelector('.context[data-target=Exit]:not([hidden]):enabled')")
    passed("Textured home, WebAssembly movement and the exit prompt")
    keys("e")
    room("Exit")
    keys("e")
    room("BringItem")
    keys("f")
    ready("SchoolScene")
    hud("MONDAY, WEEK 1")
    hud("BEFORE CLASS")
    assert trace()["route"][-2:] == ["LoadingScene", "SchoolScene"]
    assert int(canvas.get_attribute("data-students"))>75
    passed("Original home exit, bring-item panel, loading coroutine and school clock")
    travel("w", "z > -74.5")
    p.keyboard.down("Shift")
    try:
        travel("w", "z > -68")
    finally:
        p.keyboard.up("Shift")
    for method in [
        "HomeYandereScript.Update",
        "HomeExitScript.GoToSchool",
        "HomeDarknessScript.Update",
        "SceneLoader.Update",
        "YandereScript.UpdateMovement",
        "ClockScript.Update",
    ]:
        assert method in trace()["visits"], method
    passed("School geometry, walk and sprint inputs and managed method trace")
    guide()
    assert "Go To Class" in p.locator(".context").inner_text()
    assert float(canvas.get_attribute("data-height")) > 3.5
    interact()
    keys("ArrowDown ArrowRight f e")
    hud("LUNCH TIME")
    interact()
    keys("e q")
    keys("ArrowRight "*9+"e")
    hud("CLEANING TIME")
    passed("Guided route up the stairs, desk prompt and both class sessions")
    guide()
    interact()
    keys("e")
    ready("HomeScene")
    hud("8:00 PM")
    # The bedroom capsule stops at the bed face (z=1.31) minus its
    # .445 m radius. The sleep trigger is reachable from this side.
    travel("s","z >= .84")
    assert .84 <= float(canvas.get_attribute("data-position").split(",")[1]) <= .87
    assert float(canvas.get_attribute("data-distance")) > 1.4
    travel("a","x > 1.12")
    keys("e")
    room("Sleep")
    keys("e")
    p.wait_for_selector(calendar+'[data-motion="playing"]',timeout=15000)
    p.wait_for_selector(calendar+'[data-motion="idle"][data-day="2"]')
    assert "Tuesday" in view.inner_text()
    keys("e")
    ready("HomeScene")
    hud("TUESDAY, WEEK 1")
    hud("6:30 AM")
    passed("Gate, evening return, sleep, date rollover and the following morning")
    for seq, target in [
        ("e e ArrowUp r e", "WeekSelectScene"),
        ("ArrowRight e e Shift e", "CustomModeScene"),
        ("e ArrowDown ArrowDown e", "MissionModeScene"),
        ("e ArrowUp ArrowUp ArrowUp e", "CreditsScene"),
        ("e ArrowUp e", "Exit"),
    ]:
        reset()
        keys(seq)
        assert attr("next" if target=="Exit" else "scene") == target, (target,view.inner_text())
        passed("Controller transition to " + target)
    reset()
    keys("e ArrowDown e ArrowRight ArrowDown")
    assert "10 /" in view.inner_text()
    keys("q q")
    assert attr("phase") == "1"
    passed("Checklist cursor and both Back actions")
    tool("startup")
    keys("ArrowUp ArrowRight ArrowUp ArrowRight ArrowUp ArrowRight")
    # Chrome acknowledges the fullscreen setting asynchronously.
    p.wait_for_function("() => document.fullscreenElement && document.querySelector('#view').innerText.includes('On')", timeout=5000)
    assert "On" in view.inner_text(), view.inner_text()
    for n in range(14):
        if attr("scene") == "NewTitleScene":
            break
        keys("e")
    assert trace()["route"] == [
        "ResolutionScene",
        "DisclaimerScene",
        "YouTubeWarningScene",
        "WelcomeScene",
        "SponsorScene",
        "NewTitleScene",
    ], trace()["route"]
    keys("Enter")
    assert attr("phase") == "1"
    passed("Startup controllers and Enter to choose a story")
    tool("inspect")
    assert "NewTitleScreenScript.Update" in p.locator("dialog pre").inner_text()
    p.keyboard.press("Escape")
    p.set_viewport_size({"width": 390, "height": 844})
    assert p.evaluate("document.body.scrollWidth<=innerWidth")
    assert not errors, errors
    passed("Method trace, narrow layout and no page errors")


if __name__ == "__main__":
    with create() as server:
        threading.Thread(target=server.serve_forever, daemon=True).start()
        try:
            for endpoint in (
                "assembly",
                "scene",
                "era00",
                "world/SchoolScene",
                "world/HomeScene", "custom", "profiles", "students",
            ):
                try:
                    urlopen(server.url.split("#")[0] + "runtime/" + endpoint)
                    raise AssertionError("Unprotected resource")
                except HTTPError as exc:
                    assert exc.code == 403
            passed("Private resources reject missing session key")
            with sync_playwright() as pw:
                b = pw.chromium.launch(
                    executable_path="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
                    args=["--enable-unsafe-swiftshader"],
                )
                check(b.new_page(), server.url)
                b.close()
        finally:
            server.shutdown()
    (HERE / "browser-runtime-tests.txt").write_text("\n".join(notes) + "\n")
