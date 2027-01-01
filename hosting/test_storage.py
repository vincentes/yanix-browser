"""Exercise the hosted save API in two tabs and another browser profile."""
from pathlib import Path

from playwright.sync_api import sync_playwright


ORIGIN = "https://yanix.test/"
STORAGE = Path(__file__).with_name("storage.js").read_text()


def tab(context):
    page = context.new_page()
    page.route(ORIGIN, lambda route: route.fulfill(body="<!doctype html>", content_type="text/html"))
    page.route(ORIGIN + "storage.js", lambda route: route.fulfill(body=STORAGE, content_type="text/javascript"))
    page.route(ORIGIN + "transfer.js", lambda route: route.fulfill(
        path=Path(__file__).with_name("transfer.js"), content_type="text/javascript"))
    page.goto(ORIGIN)
    page.evaluate("""async () => {
        const {checkpoint} = await import('/storage.js')
        window.get = async name => (await checkpoint(name, {})).json()
        window.save = async (name, revision, values) => {
          const response = await checkpoint(name, { method: 'POST', body: JSON.stringify({revision, values}) })
          return response.ok ? (await response.json()).revision : response.status
        }
    }""")
    return page


def verify(browser):
    context = browser.new_context()
    old, a, b = tab(context), tab(context), tab(context)
    old.evaluate("""() => new Promise((resolve, reject) => {
        const r = indexedDB.open('yanix-web', 1)
        r.onupgradeneeded = () => {
          r.result.createObjectStore('saves').put({revision:'v1', values:{day:2}}, 'profiles/1')
          r.result.createObjectStore('access').put('old', 'key')
        }
        r.onerror = () => reject(r.error)
        r.onsuccess = () => { window.legacy = r.result; resolve() }
    })""")
    # A tab from the original release can keep its v1 connection open.
    profiles = a.evaluate("""() => Promise.race([
        get('profiles').then(x => x.slots),
        new Promise((_, reject) => setTimeout(() => reject(Error('Blocked by previous tab')), 3000))
    ])""")
    assert list(profiles) == ['0', '1', '2', '3', '11', '12', '13']
    assert profiles['1'] == {'revision': 'v1', 'values': {'day': 2}}
    assert old.evaluate("""() => new Promise(resolve => {
        const count = legacy.transaction('access').objectStore('access').count()
        count.onsuccess = () => resolve(count.result)
    })""") == 0
    old.close()
    assert a.evaluate("""async () => {
        const {exportFile,prepareImport}=await import('/transfer.js')
        const {load,replaceRows}=await import('/storage.js')
        const keys=['profiles/13','school/13/7','photos/13/1','recovery/13']
        const values=[{Profile_13_Week:3,Profile_13_PlaythroughID:6},
          {label:'Monday',state:'H4sIAAAA',thumbnail:'/9j/AAAA',owner:6},
          {image:'/9j/AAAA',flags:[1,0,0,0,0,0],owner:6},
          {label:'9:30 AM',state:'H4sIAAAA',day:'3/1/0',owner:6}]
        const rows=keys.map((key,i)=>({key,revision:'',values:values[i]}))
        const initial=await replaceRows(rows)
        const {file,info}=await exportFile(13)
        if(!info.recovery||info.slots!==1||info.photos!==1)throw Error('Missing records')
        const verify=(id,owner,slot,state)=>id===13&&owner===6&&[1,7].includes(slot)&&state==='H4sIAAAA'
        const reject=async fn=>{try{await fn()}catch{return}throw Error('Expected rejection')}
        await reject(()=>prepareImport(file.slice(0,-1),verify))
        await reject(()=>prepareImport(file,()=>false))
        const preview=await prepareImport(file,verify)
        if(!preview.replacing)throw Error('Missing replacement warning')
        await save(keys[2],initial[2].revision,{})
        await reject(()=>preview.commit())
        if((await load(keys))[0].revision!==initial[0].revision)throw Error('Partial write')
        await (await prepareImport(file,verify)).commit()
        return (await load(keys)).every((r,i)=>r.revision!==initial[i].revision&&
          JSON.stringify(r.values)===JSON.stringify(values[i]))
    }""")
    print("PASS transfer validation, fresh revisions, preview conflicts and atomic restore")
    assert a.evaluate("async () => Object.keys(await get('school/12')).length") == 10
    assert a.evaluate("async () => Object.keys(await get('photos/3')).length") == 25
    for path, values in [
        ('profiles/11', {'Profile_11_Week': 1}),
        ('custom', {'portraits': ['test']}),
        ('school/12/10', {'label': 'Monday', 'owner': 19, 'thumbnail': 'thumb', 'state': 'large'}),
        ('photos/3/25', {'image': 'photo', 'flags': [1, 0, 0, 0, 1, 2], 'owner': 10}),
    ]:
        rev = a.evaluate("([name, v]) => save(name, '', v)", [path, values])
        assert isinstance(rev, str) and len(rev) > 16
        assert b.evaluate("name => save(name, '', {})", path) == 409
        if path == 'profiles/11':
            record = b.evaluate("async () => (await get('profiles')).slots[11]")
        else:
            record = b.evaluate('name => get(name)', path)
        assert record['revision'] == rev
        if 'state' in values or 'image' in values:
            parent, slot = path.rsplit('/', 1)
            preview = b.evaluate('name => get(name)', parent)[slot]
            assert 'state' not in preview and 'image' not in preview
            assert record == dict(values, revision=rev)
        else:
            assert record['values'] == values
        assert isinstance(b.evaluate("([n, r]) => save(n, r, {})", [path, rev]), str)
    assert a.evaluate("""async () => {
        const results = await Promise.all([save("profiles/2", "", {a:1}), save("profiles/2", "", {a:2})])
        return results.filter(x => x === 409).length === 1
    }""")
    isolated = tab(browser.new_context())
    assert isolated.evaluate("async () => (await get('profiles')).slots[2]") == {'revision': '', 'values': {}}
    v2 = tab(browser.new_context())
    v2.evaluate("""() => new Promise((resolve, reject) => {
        const r = indexedDB.open('yanix-web', 2)
        r.onupgradeneeded = () => r.result.createObjectStore('saves').put(
          {revision:'v2', values:{day:3}}, 'profiles/2')
        r.onsuccess = () => { r.result.close(); resolve() }
        r.onerror = () => reject(r.error)
    })""")
    assert v2.evaluate("async () => (await get('profiles')).slots[2].revision") == 'v2'
    denied = browser.new_context()
    denied.add_init_script("""Object.defineProperty(window, 'indexedDB', {
        get() { throw new DOMException('Storage is disabled', 'SecurityError') }
    })""")
    first, second = tab(denied), tab(denied)
    assert not first.evaluate("async () => (await get('profiles')).persistent")
    revision = first.evaluate("() => save('profiles/1', '', {day: 4})")
    assert first.evaluate("async () => (await get('profiles')).slots[1].values.day") == 4
    assert first.evaluate("() => save('profiles/1', '', {})") == 409
    assert second.evaluate("async () => (await get('profiles')).slots[1].revision") == ''
    assert isinstance(first.evaluate("rev => save('profiles/1', rev, {})", revision), str)
    print("PASS legacy tabs, v2 saves, slot previews, conflicts, concurrent writes and temporary storage")


if __name__ == '__main__':
    with sync_playwright() as pw:
        chrome = pw.chromium.launch(channel='chrome')
        try:
            verify(chrome)
        finally:
            chrome.close()
