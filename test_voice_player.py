"""Run the real dialogue mixer with the Chrome Web Audio clock and a test WAV.

No game data, existing browser profile, or audio device is required for this check.
"""
import base64
from io import BytesIO
from pathlib import Path
import wave
from playwright.sync_api import sync_playwright


def check(page):
    # A train of very short test impulses only. No assets in the test fixture.
    raw = BytesIO()
    with wave.open(raw, "wb") as out:
        out.setparams((1, 2, 16000, 0, "NONE", "NONE"))
        out.writeframes((b"\x00\x40" + bytes(1022)) * 280)
    sample = base64.b64encode(raw.getvalue()).decode("ascii")
    source = (Path(__file__).parent / "BrowserCheck/wwwroot/dialogue.js").read_text()
    page.set_content('<button>Play</button>')
    page.add_script_tag(type="module", content=source + """
      const data = Uint8Array.from(atob('""" + sample + """'),c=>c.charCodeAt(0))
      const tick = () => new Promise(resolve=>requestAnimationFrame(resolve))
      const check = (condition, why) => {if(!condition)throw Error(why)}
      const until = async predicate=>{
        const start=performance.now()
        while(!predicate()){
          if(performance.now()-start>5000)throw Error("Timed out: "+predicate)
          await tick()
        }
      }
      async function exercise(){
        const ctx=new AudioContext()
        await ctx.resume()
        try{
          const master=ctx.createGain()
          master.gain.value=0
          master.connect(ctx.destination)
          const listenerAt={x:0,y:0,z:0}
          const line={channel:'gate',serial:1,id:21,time:.5,gain:1,pan:0,clock:true,pitch:1,
                      duration:8.96,point:[24,1.5,0],near:5,far:10}
          let current=[line],requests=0
          const get=async key=>{
            check(key==="voice/21","Wrong clip requested")
            requests++
            await tick()
            return new Response(data)
          }
          const frame=async()=>{scheduleDialogue();await tick();await tick()}
          installDialogue(get,()=>current,()=>({ctx,master}))
          hearAt(listenerAt,0)
          await frame()
          check(!requests,"A distant voice was downloaded")
          listenerAt.x=22
          line.time=2.25
          await frame()
          await until(()=>voices.get('gate')?.source)
          let gate=voices.get('gate')
          check(gate.cursor===2.25&&gate.pan.pan.value>0,"Listener position or entry offset was ignored")
          const first=gate.source
          hearAt(listenerAt,0,false,true)
          check(!gate.source,"Phone did not pause the meeting")
          await frame()
          check(!gate.source,"A clock update unpaused the audio")
          hearAt(listenerAt,0)
          check(gate.source&&gate.source!==first&&gate.cursor===line.time,"Phone did not resume from script time")
          const old=gate.source
          current=[{...line,serial:2,time:4.2}]
          await frame()
          await until(()=>voices.get("gate").source)
          check(voices.get("gate").source!==old&&!gate.source,"Interrupted speech kept playing")
          check(requests===1,"Replacing a source decoded the same recording twice")
          current=[{...line,channel:'story',clock:false,point:null,time:0,serial:3}]
          await frame()
          await until(()=>voices.get("story")?.source)
          check(!voices.has("gate"),"A voice leaked across a scene change")
          holdStorySpeech(true)
          const story=voices.get("story")
          const position=story.cursor
          await frame()
          check(!story.source&&story.cursor===position,"Speech continued behind a modal")
          holdStorySpeech(false)
          await until(()=>story.source)
          check(story.cursor===position,"Opening a modal restarted the line")
          current=[]
          await frame()
          check(!voices.size&&!story.source,"Scene exit left an active voice")
          cache.clear()
          bytes=0
          current=['a','b'].map((channel,i)=>({...line,channel,clock:false,point:null,time:0,serial:4+i}))
          scheduleDialogue()
          await tick()
          check(waitingForStorySpeech(),"Waiting for the initial recording did not freeze the story clock")
          current=[]
          await frame()
          await until(()=>pending.size===0)
          check(requests===2&&!voices.size&&!waitingForStorySpeech(),"Stale or duplicated pending request")
          let buzzes=0,ducked=false
          const effects=ctx.createGain(),dialogue=ctx.createGain()
          effects.connect(master)
          // WebKit skips playback on a disconnected graph. Both buses feed the muted output.
          dialogue.connect(master)
          const mixer={effects,dialogue,speaking(source,on){if(on)ducked=true}}
          const bank={async seek(clock,key){
            check(clock===ctx&&key==='PhoneVibrate',"Event lost its original sound effect")
            buzzes++
            return {buffer:await ctx.decodeAudioData(data.buffer.slice(0)),trim:1}
          }}
          installDialogue(get,()=>current,()=>({ctx,master,mixer,bank}))
          current=[{...line,channel:'phone',id:0,effect:'PhoneVibrate',serial:6}]
          await frame()
          await until(()=>voices.get('phone')?.source)
          const phone=voices.get('phone')
          check(!ducked&&buzzes===1&&requests===2&&phone.cursor===line.time,"Phone buzz treated as dialogue")
          current=[]
          await frame()
          check(!voices.size&&!phone.source,"Phone buzz leaked past the end of its event")
          const spoken=[]
          let unlock
          const render=async line=>{
            spoken.push(line)
            if(line.text==='delayed'||line.text==='waiting')await new Promise(resolve=>unlock=resolve)
            const turn=data.slice(0,44+16*1024)
            const view=new DataView(turn.buffer)
            view.setUint32(4,turn.length-8,true)
            view.setUint32(40,turn.length-44,true)
            return new Response(turn)
          }
          installDialogue(get,()=>current,()=>({ctx,master,mixer,bank}),render)
          const blank={...line,channel:'subtitle',clock:false,time:0,duration:0,id:0,
            serial:7,speaker:22,fill:{text:'Answer',person:22,male:true,classic:false,mood:'normal',lead:'Question'}}
          current=[blank]
          localVoices(false)
          await frame()
          check(!spoken.length&&!voices.get('subtitle').source,'Original-only option read a caption')
          localVoices(true)
          await frame()
          check(!spoken.length,'Changing the preference replayed a stale cue')
          current=[{...blank,serial:8}]
          await frame()
          const exchange=voices.get('subtitle')
          await until(()=>exchange.source&&exchange.leading&&speechMotion(0)>.01)
          check(!speechMotion(22),'Student mouth moved during player question')
          check(spoken.length===2&&spoken[0].person===0&&spoken[0].text==='Question'&&
            spoken[1].person===22&&spoken[1].text==='Answer','Incorrect speaking order')
          await until(()=>exchange.source&&!exchange.leading&&speechMotion(22)>.01)
          check(!speechMotion(0),'Player continued to speak after question ended')
          localVoices(false)
          check(!exchange.source&&!speechMotion(22),'Disabling local voices did not stop the speaker')
          localVoices(true)
          current=[{...blank,serial:9,fill:{...blank.fill,text:'delayed',lead:null}}]
          await frame()
          await until(()=>unlock)
          const late=voices.get('subtitle')
          current=[{...line,channel:'subtitle',speaker:23,serial:10,time:0,clock:false}]
          await frame()
          unlock()
          await until(()=>!pending.size&&voices.get('subtitle').source)
          check(!late.source&&!speechMotion(22),'Late caption interrupted an original take')
          localVoices(false)
          check(voices.get('subtitle').source,'Original performance muted by synthetic voice setting')
          current=[]
          await frame()
          localVoices(true)
          unlock=null
          const timed={...blank,clock:true,serial:11,channel:'timed',duration:3,time:.03,
            fill:{...blank.fill,text:'waiting',lead:null},upcoming:{...blank.fill,text:'up next',lead:null}}
          current=[timed]
          await frame()
          await until(()=>unlock)
          current=[{...timed,time:.47}]
          await frame()
          unlock()
          const turn=voices.get("timed")
          await until(()=>turn.source)
          check(turn.cursor===0,'Rendering ate the start of a timed sentence')
          await until(()=>pending.size===0)
          check(spoken.filter(l=>l.text==='up next').length===1&&voices.size===1,'Next turn was not warmed silently')
          current=[{...timed,time:1.4,serial:12,fill:timed.upcoming,upcoming:null,duration:5}]
          await frame()
          await until(()=>voices.get('timed').finished)
          check(!voices.get('timed').source&&spoken.filter(l=>l.text==='up next').length===1,
            'Walking in late restarted the short line or regenerated a cached take')
          current=[]
          await frame()
          const response=(name,serial)=>({...blank,serial,point:null,fill:{...blank.fill,text:name,lead:null}})
          let tries=0
          installDialogue(get,()=>current,()=>({ctx,master,mixer,bank}),async line=>{
            ++tries
            if(line.text==='offline')throw Error("Permanent failure")
            if(tries<3||line.text==='departed')throw Object.assign(Error("Busy"),{busy:true})
            return render(line)
          })
          current=[response('repeat',13)]
          await frame()
          await until(()=>voices.get('subtitle')?.source)
          check(tries===3&&spoken.filter(j=>j.text==='repeat').length===1,'Live line was lost or replayed after backpressure')
          current=[response('departed',14)]
          await frame()
          await until(()=>voices.get('subtitle')?.retry)
          current=[response('offline',15)]
          await frame()
          await until(()=>voices.get('subtitle')?.finished)
          await new Promise(r=>setTimeout(r,180))
          check(tries===5,'Cancelled or permanent voice failures caused duplicate requests')
          current=[]
          await frame()
          const bus=ctx.createGain()
          bus.connect(master)
          localVoices(false)
          const hits=[]
          installDialogue(async key=>{
            hits.push(key)
            if(hits.length===1||key==='voice/26')return new Response(null,{status:503})
            return new Response(data)
          },()=>current,()=>({ctx,master:bus}))
          const recorded={...line,point:null,channel:'subtitle',serial:16,time:0,
            clock:false,id:24,nextRecording:25,speaker:13}
          current=[recorded]
          await frame()
          await until(()=>voices.get('subtitle')?.source)
          await frame()
          await until(()=>cache.has(25))
          check(voices.size===1&&hits.join(',')==='voice/24,voice/24,voice/25',
            'Failed original was lost, or its successor played early')
          current=[{...recorded,id:25,nextRecording:null,serial:17}]
          await frame()
          await until(()=>voices.get('subtitle')?.source)
          check(hits.length===3,'Preloaded recording was downloaded twice')
          current=[{...recorded,id:26,nextRecording:null,serial:18}]
          await frame()
          await until(()=>voices.get('subtitle')?.retry)
          current=[]
          await frame()
          await new Promise(r=>setTimeout(r,230))
          check(hits.length===4,'Cancelled recording was retried')
          let fromBank=0
          const bundle=async line=>{
            if(line.text==='unavailable')return null
            fromBank++
            return render(line)
          }
          bundle.key=line=>'take-'+line.text
          installDialogue(get,()=>current,()=>({ctx,master,mixer,bank}),bundle)
          localVoices(true)
          current=[{...blank,serial:19,fill:{...blank.fill,lead:'unavailable',text:'bundled answer'}}]
          await frame()
          await until(()=>voices.get('subtitle')?.source)
          check(!voices.get('subtitle').leading&&fromBank===1,'Missing lead suppressed the recorded reply')
          current=[{...blank,serial:20,fill:{...blank.fill,lead:null,text:'bundled answer',before:'other'}}]
          await frame()
          await until(()=>voices.get('subtitle')?.source)
          check(fromBank===1,'Same take was fetched twice for different contexts')
          current=[{...blank,serial:21,fill:{...blank.fill,lead:null,text:'unavailable'}}]
          await frame()
          await until(()=>voices.get('subtitle')?.finished)
          check(!voices.get('subtitle').source&&!pending.size,'Missing take blocked captions or started a source')
          const attempts={}
          const files=async line=>{
            const key=line.text
            attempts[key]=(attempts[key]??0)+1
            if(key==='gone')throw Object.assign(Error('Missing'),{status:404})
            if(key==='cut')throw TypeError('Connection interrupted')
            if(attempts[key]===1)throw Object.assign(Error('Unavailable'),{status:503})
            return render(line)
          }
          files.prerecorded=true
          installDialogue(get,()=>current,()=>({ctx,master,mixer,bank}),files)
          current=[response('recover',22)]
          await frame()
          await until(()=>voices.get('subtitle')?.source)
          check(attempts.recover===2,'Interrupted prerecorded audio did not recover')
          current=[response('gone',23)]
          await frame()
          await until(()=>voices.get('subtitle')?.finished)
          check(attempts.gone===1,'A missing file was requested again')
          current=[response('cut',24)]
          await frame()
          await until(()=>voices.get('subtitle')?.finished)
          check(attempts.cut===2,'Interrupted connection kept retrying')
          current=[response('disabled',25)]
          await frame()
          await until(()=>voices.get('subtitle')?.retry)
          localVoices(false)
          await new Promise(r=>setTimeout(r,160))
          check(attempts.disabled===1&&!voices.get('subtitle').source,'Retried after original-only mode')
          current=[]
          await frame()
          for(const rate of [24000,44100,48000]){
            const b=ctx.createBuffer(1,rate*.6,rate)
            const a=b.getChannelData(0)
            for(let i=0;i<a.length;i++)
              a[i]=(i>=rate*.4?.0001:.1)*Math.sin(Math.PI*2*(i<rate*.2?240:6000)*i/rate)
            const env=envelope(b)
            check(env===envelope(b)&&env.brightness[15]<.1&&env.brightness[35]>.65&&
              env.brightness[59]<.06&&env.curve[15]>.5,'Unstable speech shapes at '+rate+' Hz')
          }
          return "PASS dialogue range, seek, pause, cache, speaking order, jaw motion, brightness, cancellation, original and bundled retries, preloading"
        }finally{await ctx.close()}
      }
      document.querySelector('button').onclick=()=>{window.testResult=exercise()}
    """)
    page.wait_for_function("typeof document.querySelector('button').onclick === 'function'")
    page.click("button")
    print(page.evaluate("window.testResult"))


if __name__ == "__main__":
    with sync_playwright() as p:
        browser = p.chromium.launch(channel="chrome")
        try:
            check(browser.new_page())
        finally:
            browser.close()
