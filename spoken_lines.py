"""Optional on-device playback for unrecorded turns. No network at runtime.

The private game process runs the voice model in a separate Python environment.
Only short normalized lines and speaker settings cross the pipe. Audio is
returned directly as PCM WAV. No transcripts or generated files are saved.
"""
from collections import OrderedDict
from concurrent.futures import Future
from pathlib import Path
import io
import json
import os
import re
import select
import struct
import subprocess
import sys
import threading
import time
import unicodedata
import wave


HOME = Path(os.environ.get("YANIX_SPEECH_HOME", Path.home() / "Library/Caches/YanixPlayer/Speech"))
MODEL = "kokoro-v1.0.int8.onnx"
STYLES = "voices-v1.0.bin"
MOODS = {"happy", "normal", "doubt", "shy", "upset", "alert", "neutral", "calm"}
STORAGE = 16 * 1024 * 1024


def spoken_text(value):
    if not isinstance(value,str) or len(value)>480:
        raise ValueError("Invalid line")
    value = unicodedata.normalize("NFKC",value).translate(str.maketrans("’‘“”–—", "''\"\"--"))
    value = re.sub(r"\[(?:[\da-fA-F]{6,8}|-|/?[bius])\]|<[^<>]{1,70}>", " ", value)
    value = re.sub(r"\.{2,}", ", ", value)
    value = re.sub(r"[\[\]{}<>*^|#\\/\x00-\x1f]", " ", value)
    value = re.sub(r"([?!.,])[,!?\.]+", r"\1", value)
    value = re.sub(r"\s+([,.!?])", r"\1", " ".join(value.split()).strip(", "))
    if not value or len(value)>480 or not any(c.isalpha() for c in value):
        raise ValueError("No words")
    return value


def script_text(value):
    """The line as written, for a voice that can act on ellipses and emphasis.

    Square brackets are removed so that no dialogue can pass as a direction.
    """
    value = unicodedata.normalize("NFKC",value).translate(str.maketrans("’‘“”–—", "''\"\"--"))
    value = re.sub(r"\[(?:[\da-fA-F]{6,8}|-|/?[bius])\]|<[^<>]{1,70}>", " ", value)
    value = re.sub(r"[\[\]{}<>*^|#\\/\x00-\x1f]", " ", value)
    return re.sub(r"\s+([,.!?])", r"\1", " ".join(value.split()))


def request_key(data):
    if type(data) is not dict:
        raise ValueError("Invalid request")
    person = data.get("person")
    male, classic, mood = data.get("male"),data.get("classic"),data.get("mood")
    if type(person) is not int or not 0<=person<=100 or type(male) is not bool or type(classic) is not bool:
        raise ValueError("Invalid speaker")
    if not isinstance(mood,str) or mood not in MOODS:
        raise ValueError("Invalid inflection")
    cue, before, timed = data.get("cue") or "", data.get("before"), data.get("timed") or False
    if not isinstance(cue,str) or not re.fullmatch(r"[A-Za-z0-9]{0,60}",cue) or type(timed) is not bool:
        raise ValueError("Invalid cue")
    if before is not None and (not isinstance(before,str) or len(before)>480):
        raise ValueError("Invalid context")
    return (spoken_text(data["text"] if "text" in data else None), person, male, classic, mood,
            script_text(data["text"]), cue, script_text(before) if before else "", timed)


class VoiceQueueFull(BlockingIOError):
    """The request has not been submitted. Only this outcome can be retried."""


class Voices:
    """One serial renderer and a bounded short-term cache per game process."""

    def __init__(self, home=HOME):
        self.home = home
        self.python = home/"runtime/bin/python"
        self.available = all(p.is_file() for p in (self.python,home/MODEL,home/STYLES))
        self.lock = threading.Lock()
        self.index_lock = threading.Lock()
        self.rendering = {}
        self.recent = OrderedDict()
        self.total = 0
        self.closed = False
        self.worker = None

    def _stop(self):
        proc,self.worker = self.worker,None
        if proc is None:
            return
        try:
            proc.stdin.close()
        except OSError:
            pass
        try:
            proc.wait(timeout=.65)
        except subprocess.TimeoutExpired:
            proc.kill()
            proc.wait()
        proc.stdout.close()

    def close(self):
        with self.index_lock:
            self.closed = True
            self.recent.clear()
            self.total=0
        with self.lock:
            self._stop()

    def warm(self, text):
        if not self.available or self.closed or not text:
            return
        try:
            self.line(dict(text=text,person=0,male=False,classic=False,mood="happy"))
        except (OSError,ValueError,subprocess.SubprocessError):
            print("Local voice warm-up deferred",file=sys.stderr)

    def _render(self, key):
        if self.worker is None or self.worker.poll() is not None:
            self._stop()
            self.worker = subprocess.Popen(
                [str(self.python), "-I", "-B", "-u", str(Path(__file__).resolve()), "--render"],
                cwd=self.home, stdin=subprocess.PIPE, stdout=subprocess.PIPE, bufsize=0,
                env={k:v for k,v in os.environ.items() if k in ("HOME","TMPDIR","PATH","LANG","LC_ALL")})
        proc = self.worker
        if not proc.stdin.write(json.dumps(key[:5],ensure_ascii=True).encode()+b"\n"):
            raise OSError("Voice worker pipe closed")
        deadline = time.monotonic()+20
        def read(size):
            chunks=bytearray()
            while len(chunks)<size:
                left=deadline-time.monotonic()
                if left<=0 or not select.select([proc.stdout],[],[],left)[0]:
                    raise TimeoutError("Voice worker busy")
                packet=os.read(proc.stdout.fileno(),size-len(chunks))
                if not packet:
                    raise OSError("Voice worker stopped")
                chunks.extend(packet)
            return bytes(chunks)
        size=struct.unpack("<I", read(4))[0]
        if size==0:
            raise ValueError("Unrenderable line")
        if not 44<size<2*1024*1024:
            raise OSError("Invalid voice frame")
        return read(size)

    def cache_key(self, key):
        # Only these five fields are used by the offline renderer. Reuse a
        # greeting across warm-up, a student approach and the dialogue wheel.
        return key[:5]

    def line(self,data):
        key=request_key(data)
        cache_key=self.cache_key(key)
        # A tab arriving mid-render shares that particular request. Neither
        # completed hits nor duplicates wait behind other students' turns.
        with self.index_lock:
            if self.closed or not self.available:
                raise BlockingIOError("Local voices unavailable")
            if cache_key in self.recent:
                self.recent.move_to_end(cache_key)
                return self.recent[cache_key]
            result=self.rendering.get(cache_key)
            first=result is None
            if first:
                if len(self.rendering)>=5:
                    raise VoiceQueueFull("Voice renderer busy")
                result=self.rendering[cache_key]=Future()
        if not first:
            return result.result()
        try:
            with self.lock:
                if self.closed:
                    raise OSError("Voice worker closed")
                try:
                    wav=self._render(key)
                except (OSError,subprocess.SubprocessError):
                    self._stop()
                    raise
            with self.index_lock:
                if not self.closed and len(wav)<=STORAGE:
                    while self.recent and self.total+len(wav)>STORAGE:
                        self.total-=len(self.recent.popitem(last=False)[1])
                    self.recent[cache_key]=wav
                    self.total+=len(wav)
            result.set_result(wav)
            return wav
        except BaseException as error:
            result.set_exception(error)
            raise
        finally:
            with self.index_lock:
                self.rendering.pop(cache_key,None)


def render_worker():
    # A small thread budget keeps animation and spatial audio running while
    # a turn is synthesized. Sleeping workers consume no CPU between lines.
    import numpy as np
    import onnxruntime as ort
    from kokoro_onnx import Kokoro
    options=ort.SessionOptions()
    options.inter_op_num_threads=1
    options.intra_op_num_threads=min(4,max(1,(os.cpu_count() or 4)//2))
    for mode in ("intra_op","inter_op"):
        options.add_session_config_entry("session."+mode+".allow_spinning","0")
    options.log_severity_level=3
    session=ort.InferenceSession(MODEL,sess_options=options,providers=["CPUExecutionProvider"])
    model=Kokoro.from_session(session,STYLES)
    # Stable blends of independent stock styles. No actor audio or reference
    # samples are supplied to the model. Keep the voice through mood changes.
    women=("af_heart","af_bella","af_sky","af_sarah","af_nova","af_kore","af_alloy","af_aoede","af_river")
    men=("am_michael","am_puck","am_eric","am_fenrir","am_liam","am_echo","am_onyx")
    styles={name:model.get_voice_style(name) for name in (*women,*men)}
    def render(text,person,male,classic,mood):
        voices=men if male else women
        seed=(person*37+(419 if classic else 0))
        first=seed%len(voices)
        next_index=(first+1+seed//len(voices)%(len(voices)-1))%len(voices)
        mix=.14+.05*(seed%6)
        speed=1.035+(seed%9-4)*.011
        if person==0:
            a,b=("af_sarah","af_kore") if classic else ("af_heart","af_sky")
            mix=.32
            speed=1.025
        else:
            a,b=voices[first],voices[next_index]
        voice=styles[a]*(1-mix)+styles[b]*mix
        speed+=dict(alert=.083,shy=-.064,happy=.04,upset=.048,doubt=-.03).get(mood,0)
        samples,rate=model.create(text,voice=voice,lang="en-us",speed=speed)
        x=np.asarray(samples,dtype=np.float32).reshape(-1)
        if len(x)<240 or len(x)>rate*40 or not np.isfinite(x).all():
            raise ValueError("Unusable voice")
        on=np.flatnonzero(np.abs(x)>.006)
        if not on.size:
            raise ValueError("Silent output")
        x=x[max(0,on[0]-int(.03*rate)):on[-1]+int(.09*rate)].copy()
        edge=min(int(rate*.005),len(x)//2)
        ramp=np.linspace(0,1,edge,dtype=np.float32)
        x[:edge]*=ramp
        x[-edge:]*=ramp[::-1]
        buf=io.BytesIO()
        with wave.open(buf,"wb") as out:
            out.setparams((1,2,int(rate),0,"NONE","not compressed"))
            out.writeframes((np.clip(x,-1,1)*32767).astype("<i2").tobytes())
        return buf.getvalue()
    for packet in sys.stdin.buffer:
        try:
            wav=render(*json.loads(packet))
        except Exception as e:
            # No dialogue, names or paths in logs.
            print("Local voice skipped",type(e).__name__,file=sys.stderr)
            wav=b""
        sys.stdout.buffer.write(struct.pack("<I",len(wav))+wav)
        sys.stdout.buffer.flush()


if __name__=="__main__" and sys.argv[1:]==["--render"]:
    render_worker()
