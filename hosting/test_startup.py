"""Check browser startup edge cases with temporary profiles and simulated failures."""
import argparse
import gzip
import json
from urllib.parse import urlsplit

from playwright.sync_api import sync_playwright


def ready(page, scene="NewTitleScene"):
    page.wait_for_selector('#splash[hidden], #retry:not([hidden])', state='attached', timeout=90000)
    assert page.locator('#splash').is_hidden(), page.locator('#issue').inner_text()
    page.wait_for_selector(f'#view[data-scene="{scene}"]', state='attached', timeout=15000)
    page.wait_for_selector('canvas[data-triangles]', timeout=15000)


def verify(browser, base):
    base = base.rstrip("/") + "/"
    assert urlsplit(base).scheme == "https" or base.startswith("http://127.0.0.1:")
    context = browser.new_context()
    old = context.new_page()
    old.goto(base + "robots.txt")
    old.evaluate("""() => new Promise((resolve, reject) => {
        const r = indexedDB.open('yanix-web', 1)
        r.onupgradeneeded = () => {
          r.result.createObjectStore('saves')
          r.result.createObjectStore('access').put('retired', 'key')
        }
        r.onsuccess = () => { window.db = r.result; resolve() }
        r.onerror = () => reject(r.error)
    })""")
    page = context.new_page()
    page.goto(base)
    ready(page)
    assert page.locator('#temporarySaves').is_hidden()
    assert old.evaluate("""() => new Promise(resolve => {
        const r = db.transaction('access').objectStore('access').count()
        r.onsuccess = () => resolve(r.result)
    })""") == 0
    context.close()
    print('PASS title launches with a legacy tab open')

    page = browser.new_page()
    page.add_init_script("""Object.defineProperty(window, 'indexedDB', {
        get() { throw new DOMException('Storage is disabled', 'SecurityError') }
    })""")
    page.goto(base + "?play=1")
    ready(page, 'HomeScene')
    page.locator('#temporarySaves').wait_for()
    page.locator('#dismissNotice').click()
    assert page.locator('#temporarySaves').is_hidden()
    assert 'MONDAY' in page.locator('#view').inner_text()
    page.close()
    print('PASS temporary play when the browser denies site storage')

    page = browser.new_page()
    requests = []
    page.on("request", lambda request: requests.append(urlsplit(request.url).path))
    page.add_init_script("""{
        const get = HTMLCanvasElement.prototype.getContext
        HTMLCanvasElement.prototype.getContext = function (type, ...args) {
            return type === 'webgl2' ? null : get.call(this, type, ...args)
        }
    }""")
    page.goto(base)
    page.locator('#retry').wait_for()
    assert 'WebGL 2' in page.locator('#issue').inner_text()
    assert not any(path.endswith(('.bin', '.wasm')) for path in requests)
    page.close()
    print('PASS WebGL guidance before downloading game resources')

    page = browser.new_page()
    catalog = json.loads(gzip.decompress(page.request.get(base + 'catalog.bin').body()))
    for route, query, scene in [
        ('/runtime/stage/NewTitleScene', '', 'NewTitleScene'),
        ('/runtime/world/HomeScene', '?play=1', 'HomeScene'),
    ]:
        asset = base + catalog[route][3][0][0] + '.bin'
        attempts = []

        def interrupt(request):
            attempts.append(request.request.url)
            request.abort('failed')

        page.route(asset, interrupt)
        page.goto(base + query)
        page.locator('#retry').wait_for(timeout=55000)
        assert len(attempts) == 3, len(attempts)
        page.unroute(asset, interrupt)
        with page.expect_navigation(wait_until="domcontentloaded"):
            page.click('#retry')
        ready(page, scene)
        print('PASS retries and reload after interrupted download for', scene)
    page.close()


if __name__ == "__main__":
    cli = argparse.ArgumentParser()
    cli.add_argument("site")
    args = cli.parse_args()
    with sync_playwright() as pw:
        chrome = pw.chromium.launch(channel="chrome")
        try:
            verify(chrome, args.site)
        finally:
            chrome.close()
