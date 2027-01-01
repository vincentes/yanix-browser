"""One-time modern Week 3 prompt and save preservation in Chrome."""
import json
import tempfile
import threading
from pathlib import Path

from playwright.sync_api import sync_playwright
from profiles import Profiles
from serve import create


def check(page, url, screenshot=None):
    errors=[]
    page.on("pageerror",lambda error:errors.append(str(error)))
    page.goto(url)
    page.wait_for_selector('canvas.gamePanel[data-scene="NewTitleScene"][data-widgets]',timeout=90000)
    page.wait_for_selector('canvas.set[data-triangles]',timeout=100000)
    view=page.locator("#view")
    assert view.get_attribute("data-phase")=="0",view.inner_text()
    if screenshot:
        page.screenshot(path=screenshot)
    page.keyboard.press("q")
    assert view.get_attribute("data-phase")=="0"
    with page.expect_response(lambda r:r.url.endswith('/runtime/profiles/1') and r.request.method=='POST') as saved:
        page.keyboard.press("e")
    assert saved.value.ok
    assert view.get_attribute("data-phase")=="0"
    page.keyboard.press("Enter")
    page.wait_for_selector(".eras button")
    page.reload()
    page.wait_for_selector(".eras button",timeout=90000)
    assert view.get_attribute("data-phase")=="1"
    assert not errors,errors
    print("PASS Week 3 dismissal, Enter and reload",flush=True)


if __name__=="__main__":
    with tempfile.TemporaryDirectory() as root:
        folder=Path(root)
        previous={"Profile_1_Week":3,"Profile_1_Weekday":1,"Profile_1_Money":73,"Profile_1_Tasks_4":2}
        store=Profiles(folder)
        store.write(1,"",previous)
        with create(folder) as server, sync_playwright() as pw:
            threading.Thread(target=server.serve_forever,daemon=True).start()
            try:
                browser=pw.chromium.launch(channel="chrome",args=["--enable-unsafe-swiftshader"])
                check(browser.new_page(viewport={"width":1366,"height":768}),server.url)
                browser.close()
            finally:
                server.shutdown()
        saved=json.loads(store.snapshot())['slots']['1']['values']
        assert saved=={**previous,"Profile_1_PlayerHasBeatenDemo":1}
        print("PASS Only the original completion flag changed in the save")
