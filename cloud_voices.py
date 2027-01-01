"""ElevenLabs playback for turns with no recording in the installed game.

The key comes from ELEVENLABS_API_KEY or the macOS Keychain and stays in this
process. Only the line, the line before it, an acting direction and a stock voice id
leave the Mac. Each finished
line is cached under a hash, so replaying it costs no credits. Any failure
falls back to the on-device voice.
"""
from hashlib import sha256
import http.client
import io
import json
import os
import subprocess
import sys
import tempfile
import time
import wave

from spoken_lines import HOME, Voices
from voice_direction import direct

SERVICE = "yanix-elevenlabs"
SERVER = "api.elevenlabs.io"
MODEL_ID = os.environ.get("YANIX_ELEVENLABS_MODEL", "eleven_v4_turbo")
RATE = 24000
# ElevenLabs' own stock voices. None is modelled on the game's cast.
WOMEN = ("EXAVITQu4vr4xnSDxMaL", "FGY2WhTYpPnrIDTdsKH5", "cgSgspJ2msm6clMCkdW9",
         "Xb7hH8MSUJpSbSDYk0k2", "XrExE9yKIg1WjnnlVkGX", "pFZP5JQG7iQjIQuC4Bku")
MEN = ("TX3LPaxmHKxFdv7VOQHJ", "bIHbv24MWmeRgasZH58o", "IKne3meq5aSn9XLyUdCD",
       "iP95p4xoKVk53GoZ742B", "cjVigY5qzO86Huf0OWal")
def api_key():
    value = os.environ.get("ELEVENLABS_API_KEY", "").strip()
    if not value and sys.platform == "darwin":
        try:
            found = subprocess.run(["/usr/bin/security", "find-generic-password", "-s", SERVICE, "-w"],
                                   capture_output=True, text=True, timeout=10)
            value = found.stdout.strip() if found.returncode == 0 else ""
        except (OSError, subprocess.SubprocessError):
            value = ""
    return value


def request_for(key):
    """Voice id and request body. A speaker keeps one voice through every mood."""
    _, person, male, classic, _, _, _, before, _ = key
    cast = MEN if male else WOMEN
    voice = cast[(person * 7 + (3 if classic else 0)) % len(cast)]
    text, stability, speed = direct(key)
    speed += (person % 5 - 2) * .012
    body = dict(text=text, model_id=MODEL_ID, voice_settings=dict(
        stability=stability, similarity_boost=.75, speed=round(speed, 3)))
    if before:
        body["previous_text"] = before
    return voice, body


class Refused(OSError):
    pass


class CloudVoices(Voices):
    def __init__(self, key, home=HOME, cache=None, find=None):
        super().__init__(home)
        self.key = key
        self.local = self.available
        self.available = bool(key) or self.local
        self.find = find
        self.refused = None
        self.refused_at = 0
        self.checked = time.monotonic()
        self.cache = cache or home / "elevenlabs"

    def cache_key(self, key):
        # This provider also uses character direction and prior dialogue.
        return key

    def warm(self, text):
        """Nothing to load, and a warm-up request would spend credits."""

    def _look(self):
        """Pick up a key added while the game is running."""
        if self.key or not self.find or time.monotonic() - self.checked < 5:
            return
        self.checked = time.monotonic()
        found = self.find()
        if found and (found != self.refused or time.monotonic() - self.refused_at > 60):
            self.key = found
            print("Unrecorded lines: ElevenLabs", flush=True)

    def _post(self, voice, body):
        # http.client never follows redirects, so the key only reaches SERVER.
        link = http.client.HTTPSConnection(SERVER, timeout=12)
        try:
            link.request("POST", f"/v1/text-to-speech/{voice}?output_format=pcm_{RATE}",
                         json.dumps(body).encode(),
                         {"xi-api-key": self.key, "Content-Type": "application/json"})
            reply = link.getresponse()
            data = reply.read(2 * 1024 * 1024)
            if reply.status in (401, 402, 403):
                raise Refused(f"ElevenLabs refused the key or quota ({reply.status})")
            if reply.status != 200:
                raise OSError(f"ElevenLabs returned {reply.status}")
            return data
        except http.client.HTTPException as exc:
            raise OSError("ElevenLabs connection failed") from exc
        finally:
            link.close()

    def _render(self, key):
        self._look()
        if self.key:
            voice, body = request_for(key)
            name = sha256(json.dumps([voice, RATE, body], sort_keys=True).encode()).hexdigest()
            file = self.cache / (name + ".wav")
            try:
                return file.read_bytes()
            except OSError:
                pass
            try:
                pcm = self._post(voice, body)
                if len(pcm) < 480:
                    raise OSError("ElevenLabs returned no audio")
                buf = io.BytesIO()
                with wave.open(buf, "wb") as out:
                    out.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
                    out.writeframes(pcm[:len(pcm) // 2 * 2])
                self._keep(file, buf.getvalue())
                return buf.getvalue()
            except OSError as exc:
                # No dialogue and no key in logs.
                print(exc if isinstance(exc, Refused) else f"ElevenLabs skipped ({type(exc).__name__}: {exc})",
                      file=sys.stderr)
                if isinstance(exc, Refused):
                    self.refused, self.key = self.key, ""
                    self.refused_at = time.monotonic()
        if not self.local:
            raise OSError("No local voice installed")
        return super()._render(key)

    def _keep(self, file, wav):
        try:
            self.cache.mkdir(parents=True, exist_ok=True, mode=0o700)
            with tempfile.NamedTemporaryFile(dir=self.cache, delete=False) as out:
                out.write(wav)
            os.replace(out.name, file)
        except OSError:
            print("Voice cache unavailable", file=sys.stderr)


def voices():
    key = api_key()
    print("Unrecorded lines:", "ElevenLabs" if key else "local voice", flush=True)
    return CloudVoices(key, find=api_key)
