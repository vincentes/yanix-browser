"""Check the actual Web Audio signal in Chrome, without a game or speaker device."""
from pathlib import Path
from playwright.sync_api import sync_playwright

SOURCE = Path(__file__).parent / "BrowserCheck/wwwroot"


def check(browser):
    page = browser.new_page()

    def local(route):
        name = route.request.url.rsplit("/", 1)[-1]
        if not name:
            route.fulfill(body="<title>Audio test</title>", content_type="text/html")
        elif name in ("audio-space.js", "audio-mix.js", "audio-library.js",
                      "audio-environment.js", "audio-life.js"):
            route.fulfill(body=(SOURCE/name).read_text(), content_type="text/javascript")
        else:
            route.abort()

    page.route("**/*", local)
    page.goto("http://localhost/")
    page.mouse.click(1, 1)
    result = page.evaluate("""async()=>{
      const {createMixer,relative,falloff}=await import("./audio-mix.js")
      const {acousticSpace}=await import("./audio-space.js")
      const {createEnvironment}=await import("./audio-environment.js")
      const {takeSelector,soundLibrary}=await import("./audio-library.js")
      const assert=(check,label)=>{if(!check)throw Error(label)}
      const ear={x:0,y:1.5,z:0},feet={x:0,y:0,z:0}
      const door={x:0,y:1.5,z:2,w:4,d:.1,a:1,b:0,dy:1.5,r:4.4,
                  acousticDoor:{aperture:0,center:{x:0,y:1.5,z:2}}}
      const choose=takeSelector()
      let last=0
      for(let turn=0;turn<25;turn++){
        const group=Array.from({length:8},()=>choose("wood"))
        assert(new Set(group).size===8&&group[0]!==last,"Repeated take")
        last=group.at(-1)
      }
      assert(falloff(2,2,14)===1&&falloff(14,2,14)===0,"Hearing bounds")
      const point={x:3,y:1.5,z:1}
      assert(relative(ear,point,0)[0]>0&&relative(ear,point,Math.PI)[0]<0,"Camera axes")

      const hz=44100
      async function render({x=0,z=4,yaw=0,barrier=false,room=false,mute=false,headphones=false,
                             group="dialogue",facing=null}){
        const ctx=new OfflineAudioContext(2,hz,hz)
        const master=ctx.createGain()
        master.connect(ctx.destination)
        const mixer=createMixer(ctx,master,{headphones,[group]:mute?0:100})
        const boxes=barrier?[door]:[]
        if(room)boxes.push({...door,z:-3,name:'Wall',acousticDoor:null})
        const geometry={space:acousticSpace(boxes,room?'HomeScene':'SchoolScene'),surface:()=>'Wood'}
        mixer.update(geometry,ear,yaw,0,feet)
        const path=mixer.emitter(group,{x,y:1.5,z,facing},{near:2,far:15})
        const signal=ctx.createBuffer(1,hz*.25,hz)
        const samples=signal.getChannelData(0)
        // A deterministic wide-band probe. Do not use any game recording.
        let seed=9
        for(let i=0;i<samples.length;i++){
          seed=(Math.imul(seed,1664525)+1013904223)>>>0
          samples[i]=(seed/2147483648-1)*.15
        }
        const source=ctx.createBufferSource()
        source.buffer=signal
        source.connect(path.input)
        source.start(.135+path.travel)
        const result=await ctx.startRendering()
        const energy=(channel,from=.12,to=.29,diff=false)=>{
          const a=result.getChannelData(channel)
          const i0=Math.floor(hz*from),i1=Math.floor(hz*to)
          let power=0
          for(let i=i0;i<i1;i++)power+=(diff?a[i]-a[i-1]:a[i])**2
          return Math.sqrt(power/(i1-i0))
        }
        if(group==='dialogue'&&room&&!mute)assert(path.reflections>=2,"Missing source-dependent returns")
        path.dispose()
        assert(!mixer.stats.nodes&&!mixer.stats.hrtf&&!mixer.stats.images,"Leaked emitter")
        return [energy(0),energy(1),energy(0,.44,.68),energy(0,.12,.29,true)]
      }
      const right=await render({x:3,z:1})
      const left=await render({x:3,z:1,yaw:Math.PI})
      const open=await render({})
      const closed=await render({barrier:true})
      const indoor=await render({room:true})
      const muted=await render({mute:true,room:true})
      const close=await render({z:1.3})
      const phones=await render({x:3,z:1,headphones:true})
      const forward=await render({facing:Math.PI})
      // At perfect alignment the normalized dot product can exceed 1 by
      // a rounding error. That must never feed a NaN to Web Audio.
      const a=.05
      const aligned=await render({x:-1.55*Math.sin(a),z:-1.55*Math.cos(a),facing:a})
      assert(aligned.every(Number.isFinite)&&aligned[0]+aligned[1]>.01,"Face-to-face voice failed")
      const away=await render({facing:0})
      assert(away[0]<forward[0]*.8&&away[3]/away[0]<forward[3]/forward[0],"Voice direction")
      for(const group of ["footsteps","effects","ambience"]){
        const wet=await render({group,room:true})
        const silent=await render({group,room:true,mute:true})
        assert(wet[0]>.01&&Math.max(...silent)<.00006,"Bus isolation: "+group)
      }
      // Simulate a close, stationary source and a door opening, with
      // updates every 50 ms. This cadence used to starve acoustic traces.
      const dynamic=new OfflineAudioContext(2,hz,hz)
      const m=createMixer(dynamic,dynamic.destination,{headphones:false})
      const world={space:acousticSpace([door]),surface:()=>"Wood"}
      const refresh=()=>m.update(world,ear,0,0,feet)
      refresh()
      const loop=m.emitter("ambience",{x:0,y:1.5,z:4})
      assert(loop.trace.cut<2000,"Door not closed")
      const check=dynamic.suspend(.05)
      const check2=dynamic.suspend(.10)
      m.speaking("device",true,true)
      const rendered=dynamic.startRendering()
      await check
      door.acousticDoor.aperture=1
      refresh()
      await dynamic.resume()
      await check2
      refresh()
      const cleared=loop.trace.cut===20000
      await dynamic.resume()
      await rendered
      assert(cleared,"Stationary sound ignored opening door")
      refresh()
      assert(m.stats.ducking,"External device speech lost ducking mid-line")
      m.speaking("device",false)
      assert(!m.stats.ducking,"Device speech left the environment ducked")
      m.leave()
      let reads=0
      const library=soundLibrary(key=>{
        if(key==='acoustics')return Promise.resolve(new Response('{"clips":{"UI_Paper":[12,0.3]}}'))
        if(!reads++)throw Error('Dropped effect request')
        return Promise.resolve(new Response('paper'))
      })
      const fake={decodeAudioData:async()=>dynamic.createBuffer(1,4096,hz)}
      await library.ready
      assert(!await library.seek(fake,'UI_Paper'),'Unexpected effect')
      assert(!await library.seek(fake,'UI_Paper')&&reads===1,'No effect retry cooldown')
      await new Promise(resolve=>setTimeout(resolve,850))
      const copies=await Promise.all([library.seek(fake,'UI_Paper'),library.seek(fake,'UI_Paper')])
      assert(copies[0]?.buffer&&copies[1]===copies[0]&&reads===2,'Interrupted effect never recovered')
      // The crowd loop doubles as a short, separate whisper. Exercise
      // AudioBufferSourceNode excerpt timing without sending audio to speakers.
      const real=new AudioContext()
      try{
        await real.resume()
        const mutedBus=real.createGain()
        mutedBus.gain.value=0
        mutedBus.connect(real.destination)
        const live=createMixer(real,mutedBus,{headphones:false})
        const sample={buffer:real.createBuffer(1,real.sampleRate*6,real.sampleRate),trim:1,start:0}
        const bank={has:name=>name==='Walla',resident:()=>sample,seek:async()=>sample}
        const stage=createEnvironment('SchoolScene',false,{}, {boxes:[],doors:[]},{ctx:real,mixer:live},bank)
        const whisper=x=>stage.controller({name:'StudentWhisper',point:[x,1.45,1]})
        stage.frame(feet,0,0,0,true,7,1,[])
        whisper(1)
        stage.frame(feet,0,0,0,false,7,1,[])
        whisper(15)
        assert(!stage.preview().active,'Paused or distant whisper played')
        whisper(1)
        assert(stage.preview().active===1&&live.stats.nodes===1,'Nearby whisper was lost')
        await new Promise(resolve=>setTimeout(resolve,1500))
        assert(!stage.preview().active&&!live.stats.nodes,'Whisper kept playing the full crowd recording')
        stage.dispose()
      }finally{await real.close()}
      const values={right,left,open,closed,indoor,muted,close,phones}
      return values
    }""")
    print({k: [round(x, 7) for x in v] for k, v in result.items()})
    left, right = result['left'], result['right']
    assert left[0] > 4*left[1] and right[1] > 4*right[0]
    assert result['phones'][1] > result['phones'][0]
    assert result['close'][0] > result['open'][0] > 3*result['closed'][0] > 0
    assert result['closed'][3]/result['closed'][0] < .6*result['open'][3]/result['open'][0]
    assert result['indoor'][2] > result['open'][2]*2 and result['indoor'][2] > .000001
    assert max(result['muted']) < .00006
    print("PASS stereo, headphones, directivity, distance, doors, spectral loss, bus isolation, effect recovery and whispers")


if __name__ == "__main__":
    with sync_playwright() as p:
        browser = p.chromium.launch(channel="chrome")
        try:
            check(browser)
        finally:
            browser.close()
