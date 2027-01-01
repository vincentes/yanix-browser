"""Exercise Wine input mappings, voiced exchanges and phone save/load in Chrome.

A temporary localhost profile is required. The test moves time and positions via
a local Playwright route. No diagnostic commands are shipped to players.
"""
import threading
from urllib.parse import urlsplit
from playwright.sync_api import sync_playwright
from serve import create

WORLD = """
      if(school) {
        window.schoolCheck={
          get stance(){return stance},
          get vision(){return !!vision?.active},
          get speaker(){return speaker?.info?.id},
          async approach(id=21,d=1.7){
            const p=crowd.people.find(v=>v.info.id===id)
            // Streaming a cold cell can take seconds. Let the target walk
            // during loading, then approach their current position.
            await active.refresh(new T.Vector3(p.x,p.y,p.z))
            pos.set(p.x+Math.sin(p.angle)*d,p.y,p.z+Math.cos(p.angle)*d)
            look=p.angle+Math.PI
            pitch=-.14
            actor.root.position.copy(pos)
            actor.root.rotation.y=idleFacing=look
            moving=undefined
            dirty=true
            await new Promise(requestAnimationFrame)
          },
          async afterMeeting(){
            // Let both original actors finish. Save is disabled during this event.
            for(let i=0;i<900;i++){
              call('Clock',6)
              call('Advance',.2)
              if(!(i%100))await new Promise(requestAnimationFrame)
            }
          },
          async monitor(){
            const {ctx,mixer}=(await import('./sound.js')).soundGraph()
            const {speechMotion}=await import('./dialogue.js')
            const probe=ctx.createAnalyser()
            mixer.dialogue.connect(probe)
            const data=new Float32Array(probe.fftSize)
            this.heard=new Set()
            this.compliment=[]
            this.motion=new Set()
            this.reactions=new Set()
            const timer=setInterval(()=>{
              probe.getFloatTimeDomainData(data)
              if(!data.some(n=>Math.abs(n)>.005))return
              const cue=window.spokenCue
              if(cue?.fill?.lead&&speaker){
                const who=speechMotion(0)>.015?0:speechMotion(speaker.info.id)>.015?speaker.info.id:null
                if(who!==null&&this.compliment.at(-1)!==who)this.compliment.push(who)
              }
              const id=cue?.speaker
              if(id==null||speechMotion(id)<.015)return
              this.heard.add(id)
              if(!speaker&&id>0&&window.spokenCue.fill?.cue?.endsWith('Reaction'))
                this.reactions.add(id)
              if(speaker?.rig&&id===speaker.info.id){
                const jaw=speaker.proto.bones.findIndex(r=>r[1].endsWith('/jaw'))
                const b=speaker.rig.bones[jaw]
                if(b)this.motion.add(b.rotation.z.toFixed(3))
              }
            },24)
            abort.signal.addEventListener('abort',()=>clearInterval(timer),{once:true})
          }
        }
      }
"""
TRACE = """
  if(name==='SchoolResume'&&state.loaded)window.restored=state.view
  if(name==='SchoolPhone'||name==='Bedroom'&&state?.homePhone)window.phoneCheck=state
  if(name==='Dialogue'){
    for(const c of (state?.shots?state.lines:state)??[]){
      if(c.channel==='subtitle')window.spokenCue=c
    }
  }
"""

def check(page, url):
    errors=[]
    page.on("pageerror",lambda error:errors.append(str(error)))
    page.on("response",lambda r:errors.append((urlsplit(r.url).path, r.status)) if r.status>=400 else None)

    def instrument(route):
        response=route.fetch()
        source=response.text()
        if urlsplit(route.request.url).path.endswith('/world.js'):
            anchor='      safeDraw(performance.now())'
            injection=WORLD
        else:
            anchor="  if(name!=='Dialogue')scheduleDialogue()"
            injection=TRACE
        assert source.count(anchor)==1
        route.fulfill(response=response,body=source.replace(anchor,injection+anchor))
    for name in ('world','player'):
        page.route('**/'+name+'.js*',instrument)

    def until(condition,timeout=15000):
        page.wait_for_function('()=>'+condition,timeout=timeout)

    def press(*keys):
        for key in keys:
            page.keyboard.press(key)
            page.wait_for_timeout(130)

    def travel(key,axis,limit):
        page.keyboard.down(key)
        try:
            until(f"Number(document.querySelector('canvas.world').dataset.position.split(',')[{axis}])<{limit}",30000)
        finally:
            page.keyboard.up(key)

    def home():
        page.goto("about:blank")
        page.goto(url.replace('/#','/?play=1#'))
        page.wait_for_selector('#view[data-scene="HomeScene"] canvas[data-triangles]',timeout=150000)
        page.wait_for_timeout(450)

    def active(panel):
        page.wait_for_selector(f'dialog.sheet[open][data-panel*="{panel}"]',timeout=16000)

    home()
    press('Escape')
    until("window.phoneCheck?.page==='Quit'")
    press('q','q')
    travel('w',1,-1.62)
    travel('d',0,-1.9)
    for name in ('Exit','BringItem'):
        press('e')
        page.wait_for_selector(f'.roomPanel[data-tag="{name}"][data-widgets]',timeout=20000)
    press('f')
    until('window.schoolCheck!=null',180000)
    print('PASS  Home phone and school entrance',flush=True)
    mini=page.locator("canvas.schoolMinimap")
    mini.wait_for(state='visible',timeout=20000)
    assert mini.get_attribute("data-floor")=="1"
    assert mini.evaluate("""c=>{
      const box=c.getBoundingClientRect()
      return box.left>0&&box.left<innerWidth*.06&&box.width<innerWidth*.3&&
        box.bottom<=innerHeight*.9&&box.bottom>innerHeight*.78&&
        getComputedStyle(c).pointerEvents==='auto'&&
        new Set(new Uint32Array(c.getContext('2d').getImageData(0,0,c.width,c.height).data.buffer)).size>100
    }""")
    # Paint a notice with the same font and scale as the active clock. Read
    # the transparent HUD layer directly so the scene cannot skew the edges.
    page.wait_for_function("()=>document.querySelector('canvas.campusHud')?.panel?.entries.some(e=>e.node.id===134290)")
    assert mini.evaluate("""async m=>{
      const {hudFrame,paintNotices}=await import('./school-hud.js')
      const frame=hudFrame(innerWidth,innerHeight)
      const panel=document.querySelector('canvas.campusHud').panel
      const font=panel.bank.fonts.get(panel.entries.find(e=>e.node.id===134290).widget.font)
      const c=document.createElement('canvas')
      c.width=innerWidth
      c.height=Math.ceil(innerHeight*.2)
      paintNotices(c,[{kind:'Intrude',text:'Intruding',y:.55375,alpha:1}],frame,font,0,false,false)
      const pixels=c.getContext('2d').getImageData(0,0,c.width,c.height).data
      let left=c.width,right=0,top=c.height
      for(let i=3;i<pixels.length;i+=4){
        if(pixels[i]<160)continue
        const x=(i>>2)%c.width
        left=Math.min(x,left);right=Math.max(x,right)
        top=Math.min(top,Math.floor((i>>2)/c.width))
      }
      return !!font&&Math.abs(m.getBoundingClientRect().left-frame.marginX)<1&&
        left>c.width*.34&&left<c.width*.48&&Math.abs(left+right-c.width)<6&&
        Math.abs(top-frame.marginY)<5
    }"""),"Top notice or minimap left the clock's margins"
    print('PASS  Top indicator and minimap use the clock margins',flush=True)
    page.locator('#tools').click()
    page.locator('#minimap').click()
    mini.wait_for(state='hidden')
    page.locator('#minimap').click()
    mini.wait_for(state='visible')
    page.locator('#tools').click()
    press('t')
    until("document.querySelector('canvas.schoolMinimap')?.dataset.route==='trail'")
    press('g')
    until("document.querySelector('canvas.schoolMinimap')?.dataset.route==='walk'")
    press('g')
    print("PASS  School minimap, visibility switch and both navigation paths",flush=True)
    page.mouse.move(620,382)
    page.mouse.wheel(0,-400)
    until("Number(document.querySelector('canvas.world').dataset.distance)<.72")
    page.mouse.wheel(0,400)
    until("Number(document.querySelector('canvas.world').dataset.distance)>1.94")
    press('c')
    until("schoolCheck.stance===1")
    press('c')
    until("schoolCheck.stance===0")
    page.keyboard.down('c')
    until("schoolCheck.stance===2")
    page.keyboard.up('c')
    press('c','c')
    until("schoolCheck.stance===0")
    page.keyboard.down("ControlLeft")
    until("schoolCheck.vision")
    page.keyboard.up("ControlLeft")
    until("!schoolCheck.vision")
    press('Space')
    page.wait_for_selector("canvas.schoolMap:visible")
    mini.wait_for(state='hidden')
    press('q')
    page.wait_for_selector("canvas.schoolMap:visible",state="hidden")
    mini.wait_for(state='visible')
    page.mouse.down(button='right')
    until("document.querySelector('canvas.world').dataset.camera==='aim'")
    mini.wait_for(state='hidden')
    press('e','z')
    until("document.querySelector('canvas.world').dataset.camera==='selfie'")
    page.mouse.click(620,382)
    page.mouse.up(button='right')
    until("document.querySelector('canvas.world').dataset.camera==='review'")
    press('q')
    until("!document.querySelector('canvas.world').dataset.camera")
    print('PASS  Zoom, stance, vision, map, selfie and photo review',flush=True)

    # Run the native dialogue wheel first. Read a real audio bus when the
    # optional local voice service is installed on this machine.
    mini.wait_for(state='visible')
    page.evaluate("schoolCheck.monitor()")
    page.mouse.click(620,382)
    until("document.pointerLockElement?.matches('canvas.world')")
    page.evaluate("schoolCheck.approach()")
    until("document.querySelector('.context:not([hidden])')?.getAttribute('aria-label')?.startsWith('E Talk to ')")
    page.keyboard.down('e')
    try:
        active('Wheel')
    finally:
        page.keyboard.up('e')
    mini.wait_for(state='hidden')
    page.wait_for_timeout(750)
    page.mouse.move(758,339,steps=3)
    until("document.querySelector('[data-mode=Wheel]')?.dataset.selected==='2'")
    assert page.evaluate("document.pointerLockElement?.matches('canvas.world')")
    page.mouse.move(528,528,steps=4)
    until("document.querySelector('[data-mode=Wheel]')?.dataset.selected==='5'")
    print("PASS  Captured mouse chooses both diagonal sectors",flush=True)
    page.keyboard.down('w')
    page.keyboard.down('d')
    try:
        press('e')
    finally:
        page.keyboard.up('d')
        page.keyboard.up('w')
    active("Social")
    page.wait_for_timeout(2400)
    press('ArrowDown','ArrowDown','e')
    until("!!document.querySelector('[data-mode=Compliment]')")
    press('ArrowRight','e')
    until("!!document.querySelector('[data-mode=Social]')")
    if page.evaluate("""document.querySelector('select[aria-label="Student voices"]')?.value==='all'"""):
        until("schoolCheck.compliment[0]===0&&schoolCheck.compliment[1]===schoolCheck.speaker",16000)
        print("PASS  The chosen compliment plays before the student's reply",flush=True)
    press('ArrowUp','e')
    active("Topics")
    press('e')
    if page.evaluate("document.querySelector('select[aria-label=\\\"Student voices\\\"]')?.value==='all'"):
        until("schoolCheck.heard.has(0)&&schoolCheck.heard.has(schoolCheck.speaker)&&schoolCheck.motion.size>3",14000)
        print("PASS  Actual voice output for player and student, with animated jaw",flush=True)
    page.wait_for_timeout(9000)
    for _ in range(7):
        if not page.evaluate("!!schoolCheck.speaker"):break
        press('q')
        page.wait_for_timeout(260)
    until("!schoolCheck.speaker")
    print('PASS  Hold to talk, diagonal selection, Socialize and leave',flush=True)
    if page.evaluate("""document.querySelector('select[aria-label="Student voices"]')?.value==='all'"""):
        # Native perception, a student response and a live source must all
        # fire. A distant scripted conversation on the same bus is insufficient.
        page.evaluate("schoolCheck.approach(26,2.32)")
        page.keyboard.down('c')
        try:
            until("schoolCheck.stance===2")
        finally:
            page.keyboard.up('c')
        until("schoolCheck.reactions.size>0",20000)
        press('c','c')
        until("schoolCheck.stance===0")
        print('PASS  Nearby witness reacted out loud through the dialogue mixer',flush=True)
    page.evaluate('schoolCheck.afterMeeting()')
    press('Enter','ArrowRight','ArrowDown')
    until('window.phoneCheck?.selected===9')
    mini.wait_for(state='hidden')
    press('e')
    until("phoneCheck.page==='SaveLoad'")
    if page.evaluate('phoneCheck.files.warning'):press('e')
    press('e')
    until('phoneCheck.files.confirm')
    with page.expect_response(lambda r:r.request.method=='POST' and urlsplit(r.url).path=='/runtime/school/1/1', timeout=25000) as request:
        press('e')
    assert request.value.ok
    page.wait_for_timeout(800)
    press('q','q')
    home()
    press('Enter','ArrowLeft','ArrowDown','e')
    until("window.phoneCheck?.page==='SaveLoad'&&phoneCheck.files.label")
    if page.evaluate('phoneCheck.files.warning'):press('e')
    press('e')
    until("phoneCheck.files.confirm")
    press('e')
    until('window.restored?.length===8',120000)
    assert page.evaluate('restored[2]>-74'), 'Saved position missing'
    assert not errors,errors
    mini.wait_for(state='visible',timeout=18000)
    assert mini.count()==1
    print('PASS  Saved from school and restored via the home phone',flush=True)

if __name__=='__main__':
    with create(live_reload=True) as server, sync_playwright() as pw:
        threading.Thread(target=server.serve_forever,daemon=True).start()
        try:
            browser=pw.chromium.launch(channel='chrome',args=['--enable-unsafe-swiftshader'])
            check(browser.new_page(viewport={'width':1366,'height':768}),server.url)
            browser.close()
        finally:
            server.shutdown()
