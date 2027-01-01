"""Check control placement in the real player CSS without downloading a game.

Run python hosting/test_touch_layout.py with Playwright and Chrome installed.
"""
from pathlib import Path
from urllib.parse import urlsplit

from playwright.sync_api import sync_playwright


WEB = Path(__file__).resolve().parents[1] / "BrowserCheck" / "wwwroot"
PROFILES = [
    ("NewTitleScene", "menu"),
    ("HomeScene", "game"),
    ("StreetScene", "game"),
    ("SchoolScene", "game"),
    ("SchoolScene", "wheel"),
    ("BurazaTownScene", "stealth"),
    ("BurazaTownScene", "townMap"),
    ("RivalBakeryScene", "aimable"),
    ("StalkerHouseScene", "stealth"),
    ("YanvaniaScene", "arcade14"),
    ("MiyukiGameplayScene", "arcade21"),
    ("BeatEmUpScene", "arcade41"),
    ("HNSGameplay", "arcade62"),
    ("HNSGameplay", "resumeEscape"),
    ("AsylumScene", "resumeStart"),
]
SIZES = [(320, 568), (390, 844), (768, 1024), (1024, 768), (568, 320), (667, 375), (736, 414), (844, 390)]


def local(route):
    path = urlsplit(route.request.url).path
    if path == "/":
        html = (WEB / "index.html").read_text().split('<div id="legacy">', 1)[0]
        return route.fulfill(content_type="text/html", body=html + "</body></html>")
    file = (WEB / path[1:]).resolve()
    if file.is_relative_to(WEB) and file.suffix in (".css", ".js"):
        return route.fulfill(path=file)
    route.abort()


def check(browser):
    page = browser.new_page(viewport=dict(width=320, height=568), is_mobile=True, has_touch=True)
    errors = []
    page.on("pageerror", lambda e: errors.append(str(e)))
    page.route("**/*", local)
    page.goto("http://touch.test/")
    page.evaluate("""async () => {
        document.querySelector('#player').hidden=false
        const {installTouch}=await import('/touch.js')
        installTouch()
    }""")
    for width, height in SIZES:
        page.set_viewport_size(dict(width=width, height=height))
        covered = page.evaluate("""async profiles => {
            const view=document.querySelector('#view'),deck=document.querySelector('.touchDeck')
            const errors=[]
            for(const [scene,mode] of profiles){
                view.dataset.scene=scene
                view.dataset.phase=5
                view.dataset.touchMode=mode
                await new Promise(resolve=>requestAnimationFrame(resolve))
                if(deck.hidden||deck.dataset.mode!==mode||deck.dataset.scene!==scene){
                    errors.push([scene,mode,'missing controls'])
                    continue
                }
                // Bounds of the gauges within each arcade's 16:9 image.
                const width=Math.min(innerWidth,innerHeight*16/9),height=width*9/16
                const left=(innerWidth-width)/2,top=(innerHeight-height)/2
                const meters=mode==='arcade62'?[[.02,.025,.12,.16],[.025,.865,.078,.97]]:
                    mode==='arcade14'?[[.005,.01,.032,.54]]:
                    mode==='arcade41'?[[.02,.90,.49,.97],[.51,.04,.98,.065],[.66,.90,.89,.97]]:[]
                const active=[document.querySelector('#tools'),...deck.querySelectorAll('[data-code]')]
                for(const control of active){
                    if(!control.offsetWidth)continue
                    const box=control.getBoundingClientRect()
                    for(const [x1,y1,x2,y2] of meters){
                        if(box.left<left+width*x2&&box.right>left+width*x1&&
                           box.top<top+height*y2&&box.bottom>top+height*y1)
                            errors.push([scene,mode,'gauge',control.dataset.code||control.id,x1,y1])
                    }
                    const hit=document.elementFromPoint(box.left+box.width/2,box.top+box.height/2)
                    if(!control.contains(hit)||box.x<0||box.y<0||box.right>innerWidth||box.bottom>innerHeight)
                        errors.push([scene,mode,control.dataset.code||control.id,hit?.closest('button')?.dataset.code])
                }
            }
            return errors
        }""", PROFILES)
        assert not covered, (width, height, covered)
        print("PASS", width, height, len(PROFILES), "touch layouts")
    assert not errors, errors
    page.close()


if __name__ == "__main__":
    with sync_playwright() as pw:
        chrome = pw.chromium.launch(channel="chrome")
        try:
            check(chrome)
        finally:
            chrome.close()
