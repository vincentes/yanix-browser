"""Test the live touch controller in a miniature World with no game downloads."""
import os
from playwright.sync_api import sync_playwright
from test_touch_layout import local, SIZES


def check(browser):
    page = browser.new_page(viewport={"width":844, "height":390}, is_mobile=True, has_touch=True)
    page.set_default_timeout(6000)
    errors = []
    page.on("pageerror", lambda error: errors.append(str(error)))
    page.route("**/*", local)
    page.goto("http://touch.test/")
    page.evaluate("""async () => {
        const view=document.querySelector('#view')
        document.querySelector('#player').hidden=false
        view.dataset.scene='SchoolScene'
        view.dataset.touchMode='game'
        const {installTouch}=await import('/touch.js')
        const {bindTouchActions}=await import('/touch-actions.js')
        window.calls=[]
        window.select=(label,student=1)=>{
            window.target={label,target:student,social:label==='Talk'?{}:null}
        }
        select('Talk')
        bindTouchActions(view,()=>window.target,(row,key)=>calls.push(key||row.label),
            new AbortController().signal)
        installTouch()
    }""")
    main = page.locator(".touchMain")
    main.wait_for()
    main.tap()
    assert page.evaluate("calls") == ["Talk"]
    # The previous label may still be painted when the nearest target changes.
    page.evaluate("""window.addEventListener('pointerdown',()=>select('Open door', 5),
                    {capture:true, once:true})""")
    main.tap()
    assert page.evaluate("calls") == ["Talk"]
    page.evaluate("select('Talk')")
    page.wait_for_function("document.querySelector('.touchMain').textContent==='Talk'")

    def center(el):
        box = el.bounding_box()
        return box["x"]+box["width"]/2, box["y"]+box["height"]/2

    page.mouse.move(*center(main))
    page.mouse.down()
    page.evaluate("select('Talk',2)")
    page.mouse.up()
    assert page.evaluate("calls") == ["Talk"]
    # Let the new student become the displayed target before the next gesture.
    page.evaluate("new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))")
    page.mouse.down()
    page.locator(".touchShortcuts").wait_for()
    page.mouse.up()
    page.locator(".touchShortcuts").get_by_text("Wave", exact=True).tap()
    assert page.evaluate("calls") == ["Talk","KeyU"]
    page.evaluate("select('Attack')")
    page.locator(".touchMain.hold").wait_for()
    main.tap()
    assert page.evaluate("calls") == ["Talk","KeyU"]
    page.mouse.down()
    page.mouse.move(300, 180)
    page.wait_for_timeout(600)
    page.mouse.up()
    assert page.evaluate("calls") == ["Talk","KeyU"]
    page.mouse.move(*center(main))
    page.mouse.down()
    page.wait_for_function("calls.length===3")
    page.mouse.up()
    assert page.evaluate("calls") == ["Talk","KeyU","Attack"]
    page.evaluate("select('Talk',3)")
    edit = page.locator("#touchLayout")

    def start():
        page.evaluate("document.querySelector('#toolmenu').hidden=false")
        edit.tap()
        page.evaluate("document.querySelector('#toolmenu').hidden=true")
        page.locator("dialog.editTouch").wait_for()

    def finish(save):
        page.locator(".touchSettings [data-" + ("save" if save else "cancel") + "]").tap()
        page.locator("dialog.editTouch").wait_for(state="hidden")
        page.locator(".touchDeck[data-mode=game]").wait_for()

    start()
    page.locator("[data-hand]").tap()
    left = center(main)
    assert left[0] < 180
    page.mouse.move(*left)
    page.mouse.down()
    page.mouse.move(280,265,steps=5)
    page.mouse.up()
    assert abs(center(main)[0]-280)<1
    finish(True)
    page.wait_for_function("document.documentElement.classList.contains('leftTouch')")
    assert abs(center(main)[0]-280)<1
    assert page.evaluate("JSON.parse(localStorage.getItem('yanix.touch.layout.1')).left")
    page.set_viewport_size({"width":390, "height":844})
    page.wait_for_function("document.querySelector('.touchMain').getBoundingClientRect().left<90")
    start()
    page.locator("[data-style]").tap()
    page.locator(".touchFace").wait_for()
    finish(False)
    main.wait_for()
    assert page.evaluate("calls") == ["Talk","KeyU","Attack"]
    start()
    page.locator("[data-reset]").tap()
    finish(True)
    page.wait_for_function("!document.documentElement.classList.contains('leftTouch')")

    for left in (False,True):
        if left:
            start()
            page.locator("[data-hand]").tap()
            finish(True)
        for w,h in SIZES:
            page.set_viewport_size({"width":w, "height":h})
            covered = page.evaluate("""async () => {
                await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))
                const deck=document.querySelector('.touchDeck')
                return [...deck.querySelectorAll('[data-code]')].filter(el=>{
                    const {left,top,width,height}=el.getBoundingClientRect()
                    if(!width)return false
                    return !el.contains(document.elementFromPoint(left+width/2,top+height/2))
                }).map(el=>el.dataset.code)
            }""")
            assert not covered, (w,h,left,covered)
        # Test the largest set of mode-specific camera actions. The stick
        # and shutter move to opposite sides without overlapping the toolbar.
        page.evaluate("""()=>{
            const canvas=document.createElement('canvas')
            canvas.className='world'
            canvas.dataset.camera='selfie'
            canvas.dataset.cameraTools=JSON.stringify([['KeyE','Flip'],['KeyQ','Guide',false],
              ['KeyZ','Pose'],['Tab','Zoom in'],['TouchZoomOut','Zoom out']])
            document.getElementById('view').append(canvas)
        }""")
        page.locator('.touchCameraTools').wait_for()
        for w,h in SIZES:
            page.set_viewport_size({"width":w, "height":h})
            targets = page.evaluate("""async ()=>{
                await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))
                const deck=document.querySelector('.touchDeck')
                return [...deck.querySelectorAll('[data-code]')].filter(b=>b.offsetWidth).map(b=>{
                  const r=b.getBoundingClientRect()
                  return [b.dataset.code,r.left>=0&&r.top>=0&&r.right<=innerWidth&&r.bottom<=innerHeight&&
                    b.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2))]
                })
            }""")
            assert len(targets)==8 and all(ok for _,ok in targets), (w,h,left,targets)
        # A crafted throwable shares the camera buttons. Keep the useful
        # range toggle on simple layouts and restore the photo controls.
        page.evaluate("""() => {
            const world=document.querySelector('canvas.world')
            delete world.dataset.camera
            world.dataset.throwable=''
            world.dataset.throwing='short'
        }""")
        page.locator('.touchShoot[aria-label="Throw"]').wait_for()
        page.locator('[aria-label="Switch to long throw"]').wait_for()
        assert page.locator('.touchFace button:visible').all_text_contents()==['Long']
        page.evaluate("document.querySelector('canvas.world').dataset.throwing='long'")
        page.locator('[aria-label="Switch to short throw"]').wait_for()
        assert page.locator('.touchFace button:visible').all_text_contents()==['Short']
        page.evaluate("""() => {
            const world=document.querySelector('canvas.world')
            delete world.dataset.throwable
            delete world.dataset.throwing
            world.dataset.camera='aim'
        }""")
        page.locator('.touchShoot[aria-label="Take photo"]').wait_for()
        assert page.locator('.touchCameraTools').is_visible()
        assert not page.locator('.touchFace button:visible').count()
        page.evaluate("document.querySelector('canvas.world').remove()")
        page.locator('.touchCameraTools').wait_for(state='detached')
    start()
    page.locator("[data-style]").tap()
    finish(True)
    page.locator(".touchFace").wait_for()
    assert not main.count()
    assert not errors, errors
    page.close()
    print("PASS contextual taps, hold, cancellation, moving targets, layout editor, rotation, classic and left-handed controls")


if __name__ == "__main__":
    with sync_playwright() as pw:
        for engine in (pw.chromium, pw.webkit):
            browser = engine.launch(**({"channel": "chrome"} if engine.name == 'chromium' else
                                       {"executable_path": os.environ.get('WEBKIT_PATH')}))
            try:
                check(browser)
            finally:
                browser.close()
