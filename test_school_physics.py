"""Integrated browser checks, using an isolated profile and the actual WASM engine.
Only the test response contains the observation and repositioning helpers.
"""
import threading

from playwright.sync_api import sync_playwright
from serve import create


INSTRUMENT = """
      if(school)window.phys={
        get classic(){return classic},
        get position(){return pos.toArray()},
        get stance(){return stance},
        get clip(){return canvas.dataset.clip},
        get view(){return canvas.dataset.camera},
        get looking(){return look},
        get yaw(){return actor.root.rotation.y},
        get station(){const item=nearest();return item?.caption??item?.label},
        get contact(){return !!contact?.freeze},
        get eyes(){return camera.position.y-pos.y},
        get passage(){return doorSet.nearest(pos)?.caption},
        get grade(){return bodyShape().top},
        get weaponCase(){return call("Carry","List",0).weaponCase},
        get solid(){return !canOccupy(pos,boxes,schoolShapes[0],height)},
        get closed(){return sight.obscured({x:4,y:5.34,z:21.1},4,5.34,22.9)},
        async place(x,y,z,facing=0){
          const p=new T.Vector3(x,y,z)
          clearGuide()
          keys.clear()
          clearLook()
          await active.refresh(p)
          pos.copy(p)
          lastPlayer.copy(pos)
          actor.root.position.copy(pos)
          actor.root.rotation.y=look=idleFacing=facing
          moving=undefined
          dirty=true
          await new Promise(requestAnimationFrame)
        },
        async frames(n){
          for(let k=0;k<n;k++)await new Promise(requestAnimationFrame)
        },
        snapshot(){return call('SchoolSnapshot',1,JSON.stringify(currentView()))},
        async reload(data){await restore(call('SchoolResume',1,data))},
      }
"""


def check(page, url, classic=False):
    errors = []
    page.on('pageerror', lambda err: errors.append(str(err)))

    def instrument(route):
        response=route.fetch()
        anchor="      safeDraw(performance.now())"
        source=response.text()
        assert source.count(anchor)==1
        route.fulfill(response=response,body=source.replace(anchor,INSTRUMENT+anchor))

    def observe(route):
        response=route.fetch()
        source=response.text()
        anchor="  if(name!=='Dialogue')scheduleDialogue()"
        assert source.count(anchor)==1
        source=source.replace(anchor,"""  if(name==='SchoolWorkbench')window.bench=state
  if((name==='CarryInput'||name==='Carry')&&args[0]==='Take')window.taken=args[1]
"""+anchor)
        if classic:
            start=source.index("      send('A','A')",source.index("$('#walk').onclick"))
            end=source.index("    })",start)
            # Advance the longer chapter transitions the same way as EngineTests.
            source=source[:start]+"""      tick('',120)
      for(const key of ['Right','A','A','A','A','Y','A','X','A']){
        tick(key,2)
        tick('',130)
      }
      tick()
      render()
"""+source[end:]
        route.fulfill(response=response,body=source)

    page.route("**/player.js*",observe)
    page.route("**/world.js*",instrument)

    def until(test,timeout=25000):
        try:
            page.wait_for_function("()=>"+test,timeout=timeout)
        except Exception as exc:
            state=page.evaluate("""()=>({
                scene:document.querySelector('#view')?.dataset.scene,
                at:window.phys?.position,station:window.phys?.station,
                taken:window.taken,bench:window.bench
            })""")
            raise AssertionError((test,state,errors)) from exc

    def keys(*codes):
        for code in codes:
            page.keyboard.press(code)

    def hold(code,test):
        page.keyboard.down(code)
        try:
            until(test)
        finally:
            page.keyboard.up(code)

    def frames(n):
        page.evaluate("n=>phys.frames(n)",n)

    def place(x,y,z,bearing=0):
        page.evaluate("args=>phys.place(...args)",[x,y,z,bearing])
        frames(2)

    def xyz():
        return page.evaluate('phys.position')

    page.goto(url.replace('/#','/?play=1#'))
    until("""window.phys!=null || !!document.querySelector('#view[data-scene="HomeScene"] canvas[data-triangles]')""",180000)
    if not page.evaluate("!!window.phys"):
        home="document.querySelector('canvas.world').dataset.position.split(',').map(Number)"
        hold('w',home+"[1]<-2.20")
        hold('d',"document.querySelector('.context[data-target=Exit]:not([hidden]):enabled')")
        for name in ('Exit','BringItem'):
            keys('e')
            page.wait_for_selector(f'.roomPanel[data-tag="{name}"][data-widgets]',timeout=20000)
        keys('f')
        until('window.phys!=null',180000)
    assert page.evaluate('!!phys.classic')==classic
    print("PASS  Entered school",1989 if classic else 2026,flush=True)
    if classic:
        place(.154,8,-32.8075,.322)
        until("phys.station==='Steal Weapon Case Key'")
        hold('e',"phys.weaponCase.unlocked")
        assert not page.evaluate("phys.weaponCase.visible")
        place(-4.862,8,-32.2,-1.570796327)
        until("phys.station==='Open Case'")
        hold('e',"phys.weaponCase.open")
        page.evaluate("async()=>{const data=phys.snapshot();await phys.reload(data)}")
        frames(5)
        assert page.evaluate("phys.weaponCase.open && !phys.weaponCase.visible")
        print("PASS  1989 case key, latch prompt and checkpoint",flush=True)
        assert not errors,errors
        return

    # Aiming should retain posture and permit camera-relative strafing.
    # The old starting point (-8, -70) was inside a spherical hedge.
    place(-4,0,-70)
    assert not page.evaluate("phys.solid")
    keys('c')
    until('phys.stance===1')
    page.mouse.move(610,384)
    page.mouse.down(button='right')
    until("phys.view==='aim'")
    assert page.evaluate('phys.stance===1 && phys.eyes<1.12')
    hold('d',"phys.position[0]>-3.65")
    x,y,z=xyz()
    assert abs(z+70)<.04 and abs(y)<.1
    assert page.evaluate("Math.abs(phys.yaw-phys.looking)<.01")
    keys('e')
    until("phys.view==='selfie'")
    hold('d',f"phys.position[0]<{x-.15}")
    page.mouse.up(button='right')
    until("!phys.view")
    keys('c')
    until("phys.stance===0")
    print("PASS  Crouched camera movement, direction and selfie reversal",flush=True)

    # This fountain is high enough to crawl underneath. Verify both the
    # collision and the controller after loading while under the fixture.
    place(18.349,0,-17)
    hold('w',"phys.position[2]>-16.51")
    frames(3)
    assert -16.53<xyz()[2]<-16.37,xyz()
    hold('c','phys.stance===2')
    hold('w',"phys.position[2]>-16.07")
    frames(2)
    assert page.evaluate("phys.solid && phys.stance===2")
    page.evaluate("async()=>{const data=phys.snapshot();await phys.reload(data)}")
    frames(3)
    assert page.evaluate("phys.solid && phys.stance===2")
    keys('c')
    frames(3)
    assert page.evaluate("phys.stance===2 && phys.grade<.59")
    page.keyboard.down('Shift')
    page.keyboard.down('w')
    frames(2)
    page.keyboard.up('w')
    page.keyboard.up('Shift')
    assert page.evaluate("phys.stance===2")
    hold('s',"phys.position[2]<-16.6")
    page.keyboard.down('Shift')
    hold('s',"phys.stance===1")
    page.keyboard.up('Shift')
    keys('c')
    until("phys.stance===0")
    print("PASS  Fountain clearance and rising from a crawl",flush=True)

    # The original panel opens in response to E. Both the visual ray and
    # avatar must clear the moving leaf, including after it closes again.
    place(4,4,21.32)
    until("phys.passage==='Open' && phys.closed")
    hold('w','phys.position[2]>21.68')
    frames(3)
    assert xyz()[2]<21.82,xyz()
    hold('e',"phys.passage==='Close'")
    until('!phys.closed')
    hold('w','phys.position[2]>22.45')
    hold('e',"phys.passage==='Open'")
    until('phys.closed')
    print("PASS  Live doorway, panel occlusion and traversal",flush=True)

    # Test the same surfaces as the released school, not substitute cubes.
    # Keep walking for several frames beyond first contact to catch tunneling.
    def blocked(start,axis,limit):
        place(*start)
        assert not page.evaluate("phys.solid"),start
        page.keyboard.down('w')
        try:
            until(f"Math.abs(phys.position[{axis}]-({limit}))<.03")
            frames(8)
            assert abs(xyz()[axis]-limit)<.03,xyz()
            assert not page.evaluate("phys.solid")
        finally:
            page.keyboard.up('w')

    blocked((-14,0,-25.22),2,-25.045)                 # Classroom desk
    blocked((-16,4,-27),2,-26.56)                      # Z-up podium
    blocked((7.5,0,-56.5),2,-55.95)                    # Round tree
    blocked((-12,4,-29.6,3.14159265),2,-29.8)         # Thin window wall
    blocked((68,0,16.55),2,17.03)                      # Tea house doors
    blocked((26.73,8,-3,-1.570796327),0,26.2)         # Freezer slider
    until("phys.passage==='Open'")
    page.evaluate("async()=>{const save=phys.snapshot();await phys.reload(save)}")
    frames(4)
    assert abs(xyz()[0]-26.2)<.03 and page.evaluate("phys.passage==='Open'")
    hold('e',"phys.passage==='Close'")
    hold('w','phys.position[0]<25.7')
    print("PASS  Desks, podiums, trunks, thin panels and restored freezer slider",flush=True)

    # Both surfaces physically overlap the flat terrain. No floor jump
    # or passage beneath the staircase should occur.
    place(52.32,0,59.75,-1.570796327)
    page.keyboard.down('Shift')
    hold('w','phys.position[0]<45.1')
    page.keyboard.up('Shift')
    assert 4.19<xyz()[1]<4.32,xyz()
    place(59,0,24,1.570796327)
    hold('w',"phys.position[0]>61.15")
    assert .30<xyz()[1]<.48,xyz()
    hold('w',"phys.position[0]>63.6")
    assert abs(xyz()[1])<.08,xyz()
    print("PASS  Gym staircase, arched garden bridge and landing",flush=True)

    # Use the real prompts and crafting interface. Neither ingredient
    # disappears when picked up, so check the selected prop and the outcome.
    place(-4.5165,0,28.2,-1.570796327)
    hold('e',"window.taken===275142")
    place(-27.2,0,-4.2575,3.141592654)
    hold('e',"window.taken===275559")
    print("PASS  Collected hairpins and paper clips",flush=True)
    place(26,4,4.82)
    until("window.bench?.available")
    hold('e',"window.bench?.show")
    until("bench.selection===1")
    # Rapid presses must keep their order even at low frame rates.
    for row,count in ((5,4),(8,3)):
        keys(*(['ArrowDown']*count),'e')
        until(f"bench.selection==={row} && bench.models[{row}]")
    keys('f')
    until("bench.confirm && bench.outcome===2")
    keys('e')
    until("bench.result!=null && bench.darkness>=.49")
    keys('e')
    until("bench.result==null && bench.darkness<.01")
    keys('q')
    until("!bench.show && phys.weaponCase.pick")
    print("PASS  Crafted a lockpick at the workbench",flush=True)
    place(-4.862,8,-32.2,-1.570796327)
    until("phys.station==='Lockpick'")
    hold('f',"phys.weaponCase.open")
    page.evaluate("async()=>{const data=phys.snapshot();await phys.reload(data)}")
    frames(5)
    assert page.evaluate("phys.weaponCase.open && !phys.weaponCase.pick")
    print("PASS  Spent lockpick on case, reloaded checkpoint",flush=True)

    # In the modern era the headmaster reacts to a close approach.
    place(.154,8,-32.8075,.322)
    until("document.querySelector('canvas.world')?.dataset.loss==='Headmaster'")
    print("PASS  Headmaster enforces office boundary",flush=True)
    assert not errors,errors


def run(classic):
    with create() as server:
        threading.Thread(target=server.serve_forever,daemon=True).start()
        try:
            with sync_playwright() as pw:
                browser=pw.chromium.launch(channel='chrome',args=['--enable-unsafe-swiftshader'])
                try:
                    check(browser.new_page(viewport={'width':1366,'height':768}),server.url,classic)
                finally:
                    browser.close()
        finally:
            server.shutdown()


if __name__=='__main__':
    run(False)
    run(True)
