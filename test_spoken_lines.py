"""Voice fallback validation, bounded cache and optional real-device smoke test."""
from io import BytesIO
from pathlib import Path
import sys
import tempfile
import time
from threading import Event
import wave
from array import array
from concurrent.futures import ThreadPoolExecutor
from unittest.mock import patch

from spoken_lines import VoiceQueueFull, Voices, request_key, spoken_text

line = dict(text="Hello, are you all right?", person=21, male=True, classic=False, mood="normal")


def rejects(request):
    try:
        request_key(request)
    except ValueError:
        return
    raise AssertionError("Accepted a malformed cue")


def check():
    assert spoken_text(" [FF0000]You’re[-]   <i>late</i>...again?!") == "You're late, again?"
    for data in [None, [], {}, "hello"]:
        rejects(data)
    for change in [dict(person=-1), dict(person=101), dict(person=True), dict(text=".*"),
                   dict(text=0), dict(text="a"*481), dict(male=1), dict(classic=None),
                   dict(mood=[]), dict(mood="unrecognized")]:
        rejects({**line, **change})
    with tempfile.TemporaryDirectory() as d:
        v=Voices(Path(d))
        assert not v.available
        try:
            v.line(line)
        except BlockingIOError:
            pass
        else:
            raise AssertionError("Missing model was treated as available")
        v.available=True
        with patch.object(v, "_render", side_effect=lambda key:bytes([key[1]])*4) as render, \
                patch("spoken_lines.STORAGE",8):
            with ThreadPoolExecutor(max_workers=3) as requests:
                assert list(requests.map(v.line,[line]*3)) == [bytes([21])*4]*3
            assert render.call_count==1
            for person in [20,21,23]:
                assert v.line({**line, "person":person}) == bytes([person])*4
            assert render.call_count==3 and v.total==8
            assert [k[1] for k in v.recent]==[21,23]
        with patch.object(v,"_render",side_effect=TimeoutError("unavailable")):
            try:
                v.line({**line,"person":99})
            except TimeoutError:
                pass
            else:
                raise AssertionError("Failed request was cached")
        assert len(v.recent)==2
        v.close()
        assert v.total==0 and not v.recent
    print("PASS cue validation, concurrent requests, speaker cache, eviction and worker shutdown")


def backlog():
    with tempfile.TemporaryDirectory() as d:
        v=Voices(Path(d))
        v.available=True
        gate=Event()
        def wait(key):
            assert gate.wait(5)
            return bytes([key[1]])*4
        with patch.object(v,"_render",return_value=b"warm"):
            v.warm(line["text"])
        with patch.object(v,"_render",side_effect=wait) as render, ThreadPoolExecutor(max_workers=12) as pool:
            try:
                unique=[pool.submit(v.line,{**line,"person":person}) for person in range(21,26)]
                deadline=time.monotonic()+2
                while len(v.rendering)!=5 and time.monotonic()<deadline:
                    time.sleep(.01)
                assert len(v.rendering)==5
                try:
                    v.line({**line,"person":26})
                except VoiceQueueFull:
                    pass
                else:
                    raise AssertionError("Unbounded voice backlog")
                duplicates=[pool.submit(v.line,{**line,"cue":"Greeting","before":"Welcome"}) for _ in range(4)]
                # A dialogue-wheel greeting reuses its warmed audio while all
                # render slots are occupied, even though the cue label differs.
                hit=pool.submit(v.line,{**line,"person":0,"male":False,"cue":"Greeting","mood":"happy"})
                assert hit.result(timeout=1)==b"warm"
            finally:
                gate.set()
            assert [task.result() for task in unique]==[bytes([n])*4 for n in range(21,26)]
            assert all(task.result()==bytes([21])*4 for task in duplicates)
            assert render.call_count==5 and not v.rendering
        v.close()
    print("PASS warm greeting, concurrent voice sharing and bounded backlog")


def smoke():
    v=Voices()
    try:
        assert v.available
        seen=set()
        for who,male,classic,mood in [(0,False,False,"happy"),(21,True,False,"normal"),
                                      (21,False,True,"alert"),(95,False,True,"upset")]:
            data={**line,"person":who,"male":male,"classic":classic,"mood":mood}
            audio=v.line(data)
            assert v.line(data)==audio and audio not in seen
            seen.add(audio)
            with wave.open(BytesIO(audio)) as w:
                assert w.getnchannels()==1 and w.getsampwidth()==2
                assert .4 < w.getnframes()/w.getframerate() < 8
                pcm=array("h",w.readframes(w.getnframes()))
                assert max(map(abs,pcm))>1000 and pcm[0]==pcm[-1]==0
        assert v.worker and v.worker.poll() is None
        old=v.worker
    finally:
        v.close()
    assert old.poll() is not None
    print("PASS four distinct local replies in both eras, WAV duration, signal, edge fades and cache reuse")


if __name__=='__main__':
    check()
    backlog()
    if '--smoke' in sys.argv:
        smoke()
