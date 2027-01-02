"""Exercise hosted voice controls without using a real system voice or a network."""
import argparse
from pathlib import Path
from playwright.sync_api import sync_playwright


def check(browser):
    source = Path(__file__).parent / "BrowserCheck/wwwroot"
    base = "http://school.test/"
    page = browser.new_page()
    blocked = []

    def respond(route):
        url = route.request.url
        if url == base:
            return route.fulfill(content_type="text/html", body="""
              <button id="sound"></button><input id="volume" type="range">
              <section id="soundMix"></section>""")
        name = url[len(base):]
        if url.startswith(base) and "/" not in name and name.endswith(".js") and (source/name).is_file():
            return route.fulfill(content_type="text/javascript", body=(source/name).read_text())
        blocked.append(url)
        route.abort()

    page.route("**/*", respond)
    page.goto(base)
    result = page.evaluate("""async()=>{
      const {installSound,voiceOptions}=await import('./sound.js')
      const {installDialogue,localVoices,scheduleDialogue,speechMotion,hearAt,subtitleActive}=
        await import('./dialogue.js')
      const check=(ok,why)=>{if(!ok)throw Error(why)}
      const synth=new EventTarget(),calls=[]
      const pool=[
        {name:'Online',lang:'en-US',localService:false,default:true},
        {name:'Unverified',lang:'en-GB'},
        {name:'Voice',lang:'de-DE',localService:true},
        {name:'Bubbles',lang:'en-US',localService:true}
      ]
      let active,ending=false,paused=false,rendered=0
      Object.assign(synth,{
        getVoices:()=>pool,
        speak(phrase){active=phrase; calls.push(phrase); phrase.onstart()},
        finish(){const current=active;active=null;ending=true;current.onend();ending=false},
        pause(){paused=true},resume(){paused=false},cancel(){active=null}
      })
      Object.defineProperty(synth,'speaking',{get:()=>ending||!!active})
      Object.defineProperty(window,'speechSynthesis',{value:synth})
      Object.defineProperty(window,'SpeechSynthesisUtterance',{value:class{constructor(text){this.text=text}}})
      const selector=()=>document.querySelector('[aria-label="Student voices"]')
      const emit=(input,value,event='input')=>{input.value=value;input.dispatchEvent(new Event(event))}
      const ducking=new Set()
      const graph={ctx:{state:'running'},master:{gain:{value:.65}},
        mixer:{speaking(token,on){if(on)ducking.add(token);else ducking.delete(token)}}}
      let current=[],serial=0
      const get=async url=>{if(url!=='acoustics')rendered++;return new Response('{}')}
      const frame=async lines=>{
        current=lines
        scheduleDialogue()
        await new Promise(requestAnimationFrame)
      }
      const line=(text,lead,where={})=>({
        channel:'subtitle',serial:++serial,speaker:22,id:0,time:0,pitch:1,gain:1,near:3,far:12,
        point:[0,1.5,1],fill:{text,lead,person:22,male:true,classic:false,mood:'normal'},...where})
      installSound(get)
      installDialogue(get,()=>current,()=>graph,()=>{rendered++;throw Error('Unexpected renderer')})
      localStorage.setItem('preview.studentVoices','original')
      voiceOptions({deviceVoices:true},localVoices)
      const listener={x:0,y:0,z:0}
      hearAt(listener,0)
      await frame([line('No local voice')])
      check(!active&&!selector(),'Online or unusual voices were offered')
      pool.push({name:'Samantha',lang:'en-US',localService:true},
                {name:'Daniel',lang:'en_GB',localService:true})
      localStorage.setItem('preview.studentVoices','all')
      voiceOptions({localVoices:false,cloudVoices:false},localVoices)
      synth.dispatchEvent(new Event('voiceschanged'))
      window.dispatchEvent(new Event('pointerup'))
      await frame([line('Caption only')])
      check(!active&&!selector()&&!rendered,'Old audio setting enabled extra voices')
      localStorage.setItem('preview.studentVoices','original')
      voiceOptions({deviceVoices:true},localVoices)
      window.dispatchEvent(new Event('pointerup'))
      check(selector()?.value==='original','Stored original-only preference ignored')
      await frame([line('No narration')])
      check(!active,'Original-only preference ignored')
      emit(selector(),'all','change')
      check(localStorage.getItem('preview.studentVoices')==='all','Preference was lost')
      await frame(current)
      check(!active,'Replayed old captions')
      await frame([line('[ff00CC]Answer[-]', '<b>Question</b>')])
      check(active?.voice.name==='Samantha'&&active.text==='Question'&&
        speechMotion(0)>0&&!speechMotion(22)&&subtitleActive(serial),'Player turn was lost')
      check(ducking.size===1&&active.volume===.65,'Ignored master or ducking')
      synth.finish()
      check(active?.voice.name==='Daniel'&&active.text==='Answer'&&
        speechMotion(22)>0&&!speechMotion(0),'Missing reply or wrong speaker')
      hearAt(listener,0,true)
      check(paused&&!speechMotion(22)&&!ducking.size,'Ignored pause')
      hearAt(listener,0)
      check(!paused&&speechMotion(22)>0&&ducking.size===1,'Ignored resume')
      await frame(current)
      check(calls.length===2,'Duplicate turn')
      emit(document.querySelector('[aria-label="Dialogue volume"]'),0)
      check(!active&&!subtitleActive(serial)&&!ducking.size,'Dialogue mute failed')
      emit(document.querySelector('[aria-label="Dialogue volume"]'),50)
      await frame([line('Next reply')])
      check(active?.volume===.325,'Ignored dialogue fader')
      emit(document.querySelector('#volume'),0)
      check(!active,'Master mute ignored')
      emit(document.querySelector('#volume'),80)
      await frame([line('Too far',null,{point:[22,1.5,0]})])
      await frame([line('Too late',null,{clock:true,time:4})])
      await frame([line('   <b>  </b>')])
      check(!active&&calls.length===3,'An inaudible line was spoken')
      const background=line('Distant line',null,{channel:'meeting',clock:true})
      await frame([background])
      check(active?.text==='Distant line','Missing timed line')
      await frame([background,line('Urgent reply')])
      check(active?.text==='Urgent reply'&&ducking.size===1,'Background speech blocked the player')
      emit(selector(),'original','change')
      check(!active&&!ducking.size,'Switching to originals failed to cancel live narration')
      emit(selector(),'all','change')
      await frame([line('Interrupted')])
      pool.splice(4)
      synth.dispatchEvent(new Event('voiceschanged'))
      check(!active&&!selector(),'Missing voice caused a remote fallback')
      await frame([])
      check(!ducking.size&&!rendered,'Scene cleanup or offline guarantee failed')
      return 'PASS device voice choice, speaker order, range, interruption, pause, mix, privacy and mute'
    }""")
    page.close()
    assert not blocked, blocked
    print(browser.browser_type.name, result)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--browser", choices=["chromium", "webkit"], default="chromium")
    parser.add_argument("--executable")
    args = parser.parse_args()
    options = {"executable_path": args.executable} if args.executable else (
        {"channel": "chrome"} if args.browser == "chromium" else {})
    with sync_playwright() as pw:
        browser = getattr(pw, args.browser).launch(**options)
        try:
            check(browser)
        finally:
            browser.close()
