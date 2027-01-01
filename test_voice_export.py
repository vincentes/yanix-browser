"""Audit both school eras against a release export. Pass --browser for a silent decode test."""
import argparse
from collections import Counter
import gzip
import json
from pathlib import Path


def audit(root):
    table = json.loads((root / 'index.json').read_bytes())

    def read(entry):
        data = (root / 'blobs' / entry['sha256']).read_bytes()
        if entry['encoding']:
            data = gzip.decompress(data)
        assert len(data) == entry['raw']
        return data

    scene = json.loads(read(table['/runtime/scene']))
    clips = scene['dialogue']['SchoolScene']['clips']
    recordings = {i for bank in scene['dialogue'].values() for i, seconds in bank['clips'].values()
                  if i > 0 and seconds > 0}
    files = {i: table['/runtime/voice/' + str(i)] for i in recordings}
    assert all(read(info).startswith(b'OggS') for info in files.values())
    print(f'PASS {len(files)} dialogue files, {len(clips)} school references', flush=True)
    track = next(row['fields'] for row in scene['data']['SchoolScene'].values()
                 if row['type'] == 'SubtitleScript')
    for title, classic in [('2026 task pairs', False), ('1989 fields', True), ('Untagged fields', None)]:
        counts = Counter()
        for name, refs in track.items():
            if 'Clips' not in name or not isinstance(refs, list):
                continue
            # Only explicitly era-specific task pairs are counted separately.
            era = True if 'Eighties' in name else False if name.startswith('Task') and (
                name + 'Eighties' in track or 'TaskEighties' + name[4:] in track) else None
            if era != classic:
                continue
            for ref in refs:
                key = f"{ref['m_FileID']}-{ref['m_PathID']}"
                if key in clips:
                    assert clips[key][0] in files
                    counts['recorded'] += 1
                elif ref['m_PathID']:
                    counts['unvoiced'] += 1
                else:
                    counts['empty'] += 1
        print(title, dict(counts), flush=True)
    # Tasks speak their first response at phase 1. Exercise both eras
    # through the real player after checking the complete decoder corpus.
    examples = []
    for person, field in [(22, 'Task22Clips'), (79, 'Task79ClipsEighties')]:
        ref = track[field][1]
        examples.append([person, *clips[f"{ref['m_FileID']}-{ref['m_PathID']}"]])
    return files, read, examples


def decode(browser, files, read, examples):
    # Serve via request interception only, with no network or audio output.
    page = browser.new_page()
    base = 'http://voices.test/'

    def respond(route):
        url = route.request.url
        if url == base:
            return route.fulfill(content_type='text/html', body='<!doctype html><button>Play</button>')
        if url == base + 'dialogue.js':
            source = Path(__file__).parent / 'BrowserCheck/wwwroot/dialogue.js'
            return route.fulfill(content_type='text/javascript', body=source.read_text())
        if url.startswith(base) and url[len(base):].isdigit():
            entry = files[int(url[len(base):])]
            return route.fulfill(content_type=entry['mime'], body=read(entry))
        route.abort()

    page.route('**/*', respond)
    page.goto(base)
    result = page.evaluate("""async ids=>{
      const ctx=new OfflineAudioContext(1,1,44100)
      const failed=[]
      async function decode(){
        while(ids.length){
          const id=ids.pop()
          try{
            const response=await fetch('/'+id)
            const sample=await ctx.decodeAudioData(await response.arrayBuffer())
            if(!sample.length||!sample.numberOfChannels)failed.push(id)
          }catch(e){failed.push([id,e.name])}
        }
      }
      await Promise.all([decode(),decode(),decode()])
      return failed
    }""", sorted(files))
    assert not result, result[:10]
    print('PASS', browser.browser_type.name, len(files), 'silent decodes', flush=True)
    page.evaluate("""async examples=>{
      const {installDialogue,scheduleDialogue,speechMotion,speechBrightness}=await import('./dialogue.js')
      const tick=()=>new Promise(requestAnimationFrame)
      async function listen(){
        const ctx=new AudioContext()
        const master=ctx.createGain()
        master.gain.value=0
        master.connect(ctx.destination)
        await ctx.resume()
        let lines=[]
        installDialogue(key=>fetch('/'+key.slice(6)),()=>lines,()=>({ctx,master}))
        try{
          for(const [speaker,id,duration] of examples){
            lines=[{channel:'subtitle',serial:id,clock:false,pitch:1,time:0,pan:0,gain:1,speaker,id,duration}]
            scheduleDialogue()
            const start=performance.now()
            let jaw=0,bright=0
            while(jaw<.08||bright<.01){
              await tick()
              if(performance.now()-start>5000)throw Error('Missing speech signal for '+speaker)
              jaw=Math.max(jaw,speechMotion(speaker))
              bright=Math.max(bright,speechBrightness(speaker))
              if(speechMotion(0))throw Error('Player lip motion during student response')
            }
            lines=[]
            scheduleDialogue()
            await tick()
            if(speechMotion(speaker))throw Error('Stale speech after reply')
          }
        }finally{await ctx.close()}
      }
      document.querySelector('button').onclick=()=>{window.playback=listen()}
    }""", examples)
    page.click('button')
    page.evaluate('window.playback')
    page.close()
    print('PASS 2026 and 1989 student recording playback and speaker motion', flush=True)


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('export', type=Path)
    cli.add_argument('--browser', choices=['chromium', 'webkit'])
    cli.add_argument('--executable')
    args = cli.parse_args()
    files, read, examples = audit(args.export)
    if args.browser:
        from playwright.sync_api import sync_playwright
        options = {'executable_path': args.executable} if args.executable else (
            {'channel': 'chrome'} if args.browser == 'chromium' else {})
        with sync_playwright() as pw:
            browser = getattr(pw, args.browser).launch(**options)
            try:
                decode(browser, files, read, examples)
            finally:
                browser.close()
