"""Test an unauthenticated browser session against the hosted build."""
import argparse
from time import monotonic
from urllib.parse import urlsplit
from playwright.sync_api import sync_playwright


def verify_files(page, base):
    """Reopen the profile created by Quick Start in this temporary browser."""
    page.goto(base)
    page.locator('#splash').wait_for(state='hidden', timeout=120000)
    page.locator('.eras button').first.wait_for()
    page.keyboard.press('e')
    page.keyboard.press('e')
    rows = page.locator('.nativeFiles button')
    rows.first.wait_for()
    assert rows.count() == 3
    assert 'Week 1' in rows.first.inner_text()
    assert rows.first.get_attribute('aria-pressed') == 'true'
    details = page.locator('#saveDetails')
    toggle = page.locator('button[aria-controls=saveDetails]')
    assert details.is_hidden()
    before = rows.last.bounding_box()
    page.keyboard.press('r')
    assert details.is_visible() and 'Reputation' in details.inner_text()
    assert toggle.get_attribute('aria-expanded') == 'true'
    assert rows.last.bounding_box() == before
    toggle.click()
    assert details.is_hidden()
    page.keyboard.press('ArrowDown')
    assert rows.nth(1).get_attribute('aria-pressed') == 'true'
    assert toggle.count() == 0
    assert rows.last.bounding_box() == before
    page.keyboard.press('ArrowUp')
    assert rows.first.get_attribute('aria-pressed') == 'true'
    assert details.is_hidden()
    assert 'Week 1' in rows.first.inner_text()


def verify_restore(page, log):
    """Save a moved character, reload and restore the school file through the phone."""
    def press(*keys):
        for key in keys:
            page.keyboard.press(key)
            page.wait_for_timeout(220)

    def record():
        return page.evaluate("""() => new Promise((resolve, reject) => {
          const req = indexedDB.open('yanix-web')
          req.onerror = () => reject(req.error)
          req.onsuccess = () => {
            const db = req.result
            const read = db.transaction('saves').objectStore('saves').get('school/1/1')
            read.onsuccess = () => {
              const row = read.result
              db.close()
              resolve(row && [row.revision, row.values.state.length, row.values.thumbnail.length])
            }
            read.onerror = () => reject(read.error)
          }
        })""")

    world = page.locator('canvas.world')
    page.keyboard.down('w')
    try:
        page.wait_for_function("() => Number(document.querySelector('canvas.world').dataset.position.split(',')[1]) > -70")
    finally:
        page.keyboard.up('w')
    # Saving is disabled during the opening rival event. Let the school clock
    # advance naturally so the test needs no private game hooks or debug flags.
    page.wait_for_function(r"""() => /7:1\d AM/.test(document.querySelector('.hud')?.innerText)""", timeout=300000)
    position = world.get_attribute('data-position')
    press('Enter')
    page.wait_for_selector('dialog.sheet[open]')
    page.wait_for_timeout(1100)
    press('ArrowRight', 'ArrowDown', 'e')
    page.wait_for_selector('dialog.sheet[open][data-panel*="SaveLoad"]')
    page.wait_for_timeout(1300)
    for _ in range(3):
        press('e')
        page.wait_for_timeout(750)
        if record():
            break
    saved = record()
    assert saved and saved[1] > 10000 and saved[2] > 500, saved
    log("PASS school save and thumbnail")
    page.reload(wait_until='domcontentloaded')
    page.wait_for_selector('#view[data-scene="HomeScene"] canvas.world[data-triangles]', timeout=150000)
    page.locator('#splash').wait_for(state='hidden')
    assert record() == saved
    press('Enter')
    page.wait_for_timeout(1350)
    press('ArrowLeft', 'ArrowDown', 'e')
    page.wait_for_selector('.roomPanel[data-page="SaveLoad"]')
    page.wait_for_timeout(1300)
    for _ in range(3):
        press('e')
        page.wait_for_timeout(650)
        if page.locator('#view').get_attribute('data-scene') != 'HomeScene':
            break
    page.wait_for_selector('#view[data-scene="SchoolScene"] canvas.world[data-triangles]', timeout=180000)
    restored = world.get_attribute('data-position')
    assert max(abs(float(a) - float(b)) for a, b in zip(position.split(','), restored.split(','))) < .22, (position, restored)
    assert 'BEFORE CLASS' in page.locator('.hud').inner_text()
    log("PASS school position and morning restored after reload", restored)


def verify_checkpoint(page, base, log):
    """A checkpoint belongs to its current playthrough and stays off the bedroom HUD."""
    view = page.locator("#view[data-recovered-at]")
    view.wait_for(state="attached", timeout=180000)
    stamp = view.get_attribute("data-recovered-at")
    position = page.locator("canvas.world").get_attribute("data-position")
    page.goto(base + "?play=1")
    page.wait_for_selector('#view[data-scene="HomeScene"] canvas.world[data-triangles]', timeout=180000)
    page.locator('#splash').wait_for(state="hidden")
    assert not page.locator("#view .resumeSchool").count()
    assert not page.get_by_text("Resume school").is_visible()
    for attempt in range(2):
        page.locator("#tools").click()
        page.locator("#saveTools").click()
        resume = page.locator(".saveDesk .saveResume")
        resume.wait_for()
        assert stamp in resume.inner_text()
        if not attempt:
            page.keyboard.press("Escape")
            page.locator("dialog[open]").wait_for(state="hidden")
        else:
            resume.click()
    world = page.locator('#view[data-scene="SchoolScene"] canvas.world[data-triangles]')
    world.wait_for(timeout=180000)
    page.wait_for_selector("canvas.schoolMinimap", timeout=20000)
    restored = world.get_attribute("data-position")
    assert max(abs(float(a) - float(b)) for a, b in zip(position.split(","), restored.split(","))) < .22
    log("PASS checkpoint restored from Saves after reload", stamp, restored)


def verify(base, school, restore=False, checkpoint=False):
    base = base.rstrip("/") + "/"
    assert urlsplit(base).scheme == "https" or base.startswith("http://127.0.0.1:")
    start = monotonic()
    def log(*message):
        print(round(monotonic() - start, 1), *message, flush=True)

    with sync_playwright() as pw:
        browser = pw.chromium.launch(channel="chrome")
        context = browser.new_context(viewport={"width": 1280, "height": 720})
        page = context.new_page()
        errors, requests = [], []
        def request(r):
            path = urlsplit(r.url).path
            if r.url.startswith(("blob:", "data:")): return
            if r.method != "GET" or not r.url.startswith(base) or path.startswith("/runtime/"):
                errors.append("Unexpected request " + path[:80])
            requests.append(path)
        def error(e):
            errors.append(str(e)[:250])
            log('Error', errors[-1])

        page.on("request", request)
        page.on("pageerror", error)
        page.on("response", lambda r: error((urlsplit(r.url).path, r.status)) if r.status >= 400 else None)
        page.on("console", lambda m: error(m.text) if m.type == 'error' else None)
        page.set_default_timeout(30000)
        try:
            page.goto(base)
            assert page.title() == 'Yandere Simulator Online — Play in Your Browser | Yanix'
            assert not page.locator('input[type="password"], #unlock, #lockGame').count()
            page.wait_for_selector("#splash[hidden], #retry:not([hidden])", state="attached", timeout=175000)
            assert page.locator("#splash").is_hidden(), page.inner_text("#issue")
            page.wait_for_selector('#view[data-scene="NewTitleScene"] .eras button')
            assert page.locator('.eras button small').all_text_contents() == ['2026', '1989']
            assert not page.locator('.eras img, footer:visible, .nativeStrip').count()
            assert page.locator('.eras button').evaluate_all("""buttons=>buttons.every(b=>{
              const css=getComputedStyle(b),bounds=b.getBoundingClientRect()
              // The selection arrows intentionally sit outside the buttons.
              const fits=Array.from(b.children).every(child=>{
                const r=child.getBoundingClientRect()
                return r.left>=bounds.left&&r.right<=bounds.right&&r.top>=bounds.top&&r.bottom<=bounds.bottom
              })
              return css.backgroundImage.startsWith('linear-gradient(')&&parseFloat(css.borderRadius)>0&&
                fits&&b.scrollHeight<=b.clientHeight+1
            })""")
            assert 'WebAssembly' not in page.locator('body').text_content()
            assert page.locator('link[rel=icon][href="favicon.svg"]').count() == 1
            assert page.locator('#wait img').evaluate('el => el.naturalWidth > 0')
            page.wait_for_selector('canvas.set[data-triangles]')
            assert page.evaluate("typeof DotNet.invokeMethod==='function'")
            assert any(p.endswith('.wasm') and 'BrowserCheck' in p for p in requests)
            log('PASS public .NET WebAssembly and title', page.locator('canvas.set').get_attribute('data-triangles'), 'triangles')
            page.keyboard.press("ArrowRight")
            page.keyboard.press("e")
            page.wait_for_selector('#view[data-phase="2"]')
            page.locator('.titleBack').click()
            page.wait_for_selector('#view[data-phase="1"]')
            page.locator('.eras button').first.click()
            page.wait_for_selector('#view[data-phase="2"]')
            page.keyboard.press("q")
            page.wait_for_selector('#view[data-phase="1"]')
            log('PASS menu selection and back')
            page.goto(base + "?play=1")
            page.wait_for_selector('#view[data-scene="HomeScene"] canvas.world[data-triangles]', timeout=180000)
            page.locator('#splash').wait_for(state='hidden',timeout=30000)
            canvas = page.locator("canvas.world")
            assert int(canvas.get_attribute("data-triangles")) > 1000
            assert "MONDAY" in page.inner_text("#view")
            log('PASS direct quick start and room', canvas.get_attribute('data-triangles'), 'triangles')
            if school or restore or checkpoint:
                def travel(key, condition):
                    page.keyboard.down(key)
                    try:
                        page.wait_for_function("() => " + condition)
                    finally:
                        page.keyboard.up(key)
                page.wait_for_timeout(550)
                # The bedroom camera turns as the player crosses the room.
                # Clear the dresser, then walk until the door prompt is active.
                travel("w", "Number(document.querySelector('canvas.world').dataset.position.split(',')[1]) < -2.20")
                travel("d", "document.querySelector('.context[data-target=Exit]:not([hidden]):enabled')")
                for tag in ("Exit","BringItem"):
                    page.keyboard.press("e")
                    page.wait_for_selector('.roomPanel[data-tag="'+tag+'"][data-widgets]', timeout=45000)
                    if tag == "Exit":
                        # F must only depart after School opens the bag.
                        page.keyboard.press("f")
                        assert page.locator('.roomPanel[data-tag="Exit"]').is_visible()
                page.keyboard.press("f")
                page.wait_for_selector('canvas.loadingPanel[data-guide="Keyboard"]', timeout=60000)
                log("PASS walking, exit and keyboard loading guide")
                # Start walking while the school is still loading. Playwright sends
                # a single keydown, so this cannot be rescued by OS key repeat.
                page.wait_for_selector('#view[data-scene="SchoolScene"] canvas.world', state="attached", timeout=60000)
                page.keyboard.press("d")  # Released directions must not stick.
                page.keyboard.down("w")
                try:
                    page.wait_for_selector('#view[data-scene="SchoolScene"] canvas.world[data-triangles]', timeout=270000)
                    page.wait_for_function(
                        "() => Number(document.querySelector('canvas.world').dataset.position.split(',')[1]) > -74",
                        timeout=20000,
                    )
                finally:
                    page.keyboard.up("w")
                assert abs(float(canvas.get_attribute("data-position").split(",")[0])) < .1
                log("PASS held movement across school loading without talking")
                page.wait_for_selector("canvas.schoolMinimap", timeout=20000)
                stats = canvas.evaluate("c=>Object.fromEntries(['students','cells','maps','triangles'].map(k=>[k,Number(c.dataset[k])]))")
                assert stats['students'] > 75 and min(stats.values()) > 0
                log('PASS school rendering and minimap', stats)
                page.keyboard.down("ControlLeft")
                try:
                    page.wait_for_selector('canvas.world[data-vision="slow"]')
                    page.wait_for_timeout(350)  # Vision fades in before accepting the toggle.
                    page.keyboard.press("e")
                    page.wait_for_selector('canvas.world[data-vision="fast"]', timeout=8000)
                finally:
                    page.keyboard.up("ControlLeft")
                page.wait_for_selector('canvas.world[data-vision=""]')
                log("PASS speed up time before taking any photos")
                if checkpoint:
                    verify_checkpoint(page, base, log)
                if restore:
                    verify_restore(page, log)
            records = page.evaluate("""()=>new Promise((resolve,reject)=>{
              const db=indexedDB.open('yanix-web')
              db.onerror=()=>reject(db.error)
              db.onsuccess=()=>{
                const read=db.result.transaction('saves').objectStore('saves').getAllKeys()
                read.onsuccess=()=>{ db.result.close(); resolve(read.result) }
              }
            })""")
            assert 'profiles/1' in records, records
            log('PASS browser save and zero off-site or write requests', len(requests), 'requests')
            verify_files(page, base)
            log('PASS saved and empty slots, details toggle and navigation')
            assert not errors, errors[:5]
        finally:
            log('End state', page.locator('#view').get_attribute('data-scene'), page.locator('#issue').text_content(),
                page.locator('#activity').text_content())
            browser.close()


if __name__ == "__main__":
    cli = argparse.ArgumentParser()
    cli.add_argument('site')
    cli.add_argument('--school', action="store_true")
    cli.add_argument('--restore', action="store_true", help="Also save at school and restore after a full reload (about four minutes)")
    cli.add_argument('--checkpoint', action="store_true", help="Restore a real school checkpoint from the bedroom Saves menu")
    opts = cli.parse_args()
    verify(opts.site, opts.school, opts.restore, opts.checkpoint)
