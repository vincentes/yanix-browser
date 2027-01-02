"""Local, read-only bridge for the installed Windows build and a private WASM tab."""

import argparse, sys, threading, time, json, re
import functools
import hashlib
import os
import secrets
import struct
import subprocess
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import scene_cache, profiles, school_store, custom_store, photo_store
from spoken_lines import VoiceQueueFull

HERE = Path(__file__).resolve().parent
DATA = (
    Path.home()
    / "Applications/Yandere Simulator.app/Contents/SharedSupport/prefix/drive_c/YandereSimulator/YandereSimulator_Data"
)
PATCH = HERE.parent / "DisplayPatch"
WEB = HERE / "BrowserCheck/bin/Release/net10.0/publish/wwwroot"


class LocalServer(ThreadingHTTPServer):
    request_queue_size = 64
    source = None

    def enable_live_reload(self, source):
        self.source = source.resolve()
        self.blazor = next((WEB / "_framework").glob("blazor.webassembly.*.js")).name
        self.resources["/runtime/reload"] = ("application/json", self.web_versions)

    def web_versions(self):
        # Treat imported stylesheets as part of the same CSS update.
        css, page = hashlib.sha256(), hashlib.sha256()
        for path in sorted(self.source.rglob("*")):
            if path.suffix not in {".css", ".html", ".js", ".svg", ".ico", ".mp3"}:
                continue
            try:
                stat = path.stat()
            except FileNotFoundError:  # An editor replaced the file during the scan.
                continue
            group = css if path.suffix == ".css" else page
            group.update(f"{path.relative_to(self.source)}:{stat.st_mtime_ns}:{stat.st_size}\n".encode())
        return json.dumps({"css": css.hexdigest(), "page": page.hexdigest()}).encode()

    def prepare_title(self):
        # Load the garden and fonts while the browser brings up WebAssembly.
        # Other worlds stay lazy so they do not compete with the first frame.
        def prepare(key):
            try:
                self.resources["/runtime/"+key][1]()
            except (OSError,subprocess.SubprocessError) as exc:
                print("Deferred",key,exc,file=sys.stderr)
        if self.voices is not None and self.voices.available:
            threading.Thread(target=self.voices.warm,args=(self.greeting,),daemon=True).start()
        for key in ("interface","stage/NewTitleScene"):
            threading.Thread(target=prepare,args=(key,),daemon=True).start()

    def server_close(self):
        if hasattr(self,"frames"):
            self.frames.close()
        if getattr(self,"voices",None) is not None:
            self.voices.close()
        super().server_close()


class Worker:
    """Compute an in-memory game resource at most once per server instance."""

    def __init__(self, script, payload, *args):
        self.args=args
        self.script, self.payload = script, payload
        self.lock = threading.Lock()
        self.value = None

    def __call__(self):
        with self.lock:
            if self.value is None:
                started = time.monotonic()
                self.value = subprocess.run(
                    [sys.executable, str(HERE / self.script), str(DATA), *self.args],
                    input=self.payload, stdout=subprocess.PIPE, check=True, timeout=180
                ).stdout
                print("Ready", self.script, len(self.value), round(time.monotonic()-started,1), flush=True)
            return self.value


class FrameCache:
    """One native scene reader per private session. Serialize access to its file cursor."""

    def __init__(self,grid,home):
        self.grid=grid
        self.home=Worker("world.py",home,"10","--home")
        self.lock=threading.Lock()
        self.proc=None
        self.index=None
        self.closed=False

    def close(self):
        self.closed=True
        proc=self.proc
        if proc is not None:
            if proc.poll() is None:
                proc.terminate()
                try:
                    proc.wait(timeout=3)
                except subprocess.TimeoutExpired:
                    proc.kill()
                    proc.wait()
            proc.stdin.close()
            proc.stdout.close()
            self.proc=None

    def fetch(self,op,ids=()):
        if op=="home":
            return self.home()
        with self.lock:
            if self.closed: raise OSError("Server closed")
            if op=="index" and self.index is not None:
                return self.index
            if self.proc is None or self.proc.poll() is not None:
                self.proc=subprocess.Popen(
                    [sys.executable,str(HERE/"campus.py"),str(DATA)],
                    stdin=subprocess.PIPE,stdout=subprocess.PIPE
                )
                self.proc.stdin.write(json.dumps(self.grid).encode()+b"\n")
            child=self.proc
            child.stdin.write(json.dumps([op,ids]).encode()+b"\n")
            child.stdin.flush()
            prefix=child.stdout.read(4)
            if len(prefix)!=4:raise OSError("Campus worker stopped")
            size=struct.unpack("<I",prefix)[0]
            if not 0<size<=512*1024*1024:raise OSError("Invalid campus response")
            result=child.stdout.read(size)
            if len(result)!=size:raise OSError("Incomplete campus response")
            if op=="index":self.index=result
            return result

    def prepare(self):
        try:
            threading.Thread(target=self.home,daemon=True).start()
            self.fetch("index")
            self.fetch("warm")
            print("Campus entrance ready",flush=True)
        except (subprocess.SubprocessError,OSError) as exc:
            if not self.closed:print("Warm-up stopped", exc, file=sys.stderr)


class Handler(SimpleHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        self.send_header("Referrer-Policy", "no-referrer")
        self.send_header("Cross-Origin-Resource-Policy", "same-origin")
        self.send_header("X-Frame-Options", "DENY")
        super().end_headers()

    def list_directory(self, path):
        self.send_error(403)

    def do_HEAD(self):
        self.send_error(405)

    def do_POST(self):
        if self.headers.get("Host") != f"127.0.0.1:{self.server.server_port}" or not secrets.compare_digest(
                self.headers.get("X-Session", "").encode(), self.server.token.encode()):
            return self.send_error(403)
        if self.headers.get("Origin") != f"http://127.0.0.1:{self.server.server_port}":
            return self.send_error(403)
        if self.path=="/runtime/spoken":
            if self.server.voices is None or not self.server.voices.available:
                return self.send_error(404)
            if self.headers.get_content_type()!="application/json" or "Transfer-Encoding" in self.headers:
                return self.send_error(415)
            try:
                size=int(self.headers.get("Content-Length",""))
                if not 0<size<=4096:
                    return self.send_error(413)
                audio=self.server.voices.line(json.loads(self.rfile.read(size)))
            except (ValueError,TypeError,RecursionError):
                return self.send_error(400,"Invalid speech cue")
            except VoiceQueueFull:
                return self.send_error(429,"Voice queue busy")
            except (OSError,subprocess.SubprocessError):
                return self.send_error(503,"Voice renderer unavailable")
            try:
                if audio is None:
                    self.send_response(204)
                    return self.end_headers()
                return self.send_bytes(getattr(self.server.voices,"mime","audio/wav"),audio)
            except (BrokenPipeError,ConnectionResetError):
                return
        match=re.fullmatch(r"/runtime/profiles/(0|1|2|3|11|12|13)",self.path)
        school=re.fullmatch(r"/runtime/school/(1|2|3|11|12|13)/(10|[1-9])",self.path)
        custom=self.path=="/runtime/custom"
        photo=re.fullmatch(r"/runtime/photos/(1|2|3|11|12|13)/([1-9]|1[0-9]|2[0-5])",self.path)
        if not match and not school and not photo and not custom:return self.send_error(404)
        if self.headers.get_content_type()!="application/json" or "Transfer-Encoding" in self.headers:
            return self.send_error(415)
        try:
            size=int(self.headers.get("Content-Length",""))
            store=self.server.custom if custom else self.server.photos if photo else self.server.school if school else self.server.profiles
            if not 0<size<=store.limit:return self.send_error(413)
            data=json.loads(self.rfile.read(size))
            slot=0 if custom else store.address(*map(int,(school or photo).groups())) if school or photo else int(match.group(1))
            revision=store.write(slot,data["revision"],data["values"])
        except profiles.Conflict:
            return self.send_error(409,"Newer save exists")
        except (ValueError,TypeError,KeyError,AttributeError,RecursionError):
            return self.send_error(400,"Invalid checkpoint")
        except OSError:
            return self.send_error(500,"Cannot write checkpoint")
        result=json.dumps({"revision":revision}).encode()
        self.send_response(200)
        self.send_header("Content-Type","application/json")
        self.send_header("Content-Length",str(len(result)))
        self.end_headers()
        self.wfile.write(result)

    def do_GET(self):
        try:
            self.serve_get()
        except (BrokenPipeError, ConnectionResetError):
            # A page refresh can cancel in-flight asset and runtime requests.
            pass

    def serve_get(self):
        if self.headers.get("Host") != f"127.0.0.1:{self.server.server_port}":
            return self.send_error(403)
        if self.path.startswith("/runtime/"):
            if not secrets.compare_digest(
                self.headers.get("X-Session", "").encode(), self.server.token.encode()
            ):
                return self.send_error(403)
            try:
                mime="application/octet-stream"
                if self.path in self.server.resources:
                    mime,value=self.server.resources[self.path]
                    if callable(value):value=value()
                elif match:=re.fullmatch(r"/runtime/(voice|effect)/([1-9][0-9]{0,5})",self.path):
                    try:
                        bank=self.server.recordings if match.group(1)=="voice" else self.server.effects
                        mime,value=bank.line(int(match.group(2)))
                    except KeyError:
                        return self.send_error(404)
                elif self.path in self.server.levels:
                    value=self.server.frames.fetch(self.server.levels[self.path])
                else:
                    match=re.fullmatch(r"/runtime/campus/(cells|maps)/([0-9]{1,4}(?:,[0-9]{1,4}){0,63})",self.path)
                    if not match:return self.send_error(404)
                    op=match.group(1)
                    ids=list(map(int,match.group(2).split(",")))
                    if len(ids)!=len(set(ids)) or (op=="cells" and len(ids)>12):return self.send_error(400)
                    value=self.server.frames.fetch(op,ids)
            except (OSError,subprocess.SubprocessError) as exc:
                print("Resource read failed",exc,file=sys.stderr)
                return self.send_error(500,"Local read failed")
            return self.send_bytes(mime, value)
        if self.server.source and not self.path.startswith("/_framework/"):
            self.directory = str(self.server.source)
            path = Path(self.translate_path(self.path)).resolve()
            if not path.is_relative_to(self.server.source):
                return self.send_error(403)
            if path in (self.server.source, self.server.source / "index.html"):
                return self.live_index()
            if path.suffix not in {".js", ".css", ".svg", ".ico", ".html", ".txt", ".mp3"} or not path.is_file():
                return self.send_error(404)
        if self.path == "/_framework/dotnet.js":
            if not (WEB / "_framework" / self.server.loader).is_file():
                current = next((WEB / "_framework").glob("dotnet.??????????.js"), None)
                if current is None:
                    return self.send_error(503, "Browser build unavailable")
                self.server.loader = current.name
            self.path = "/_framework/" + self.server.loader
        super().do_GET()

    def live_index(self):
        versions = self.server.web_versions().decode()
        html = (self.server.source / "index.html").read_text()
        # The normal publish step fills in the framework fingerprint.
        html = html.replace("blazor.webassembly#[.{fingerprint}].js", self.server.blazor)
        script = f"""<script defer src="/live-reload.js" data-versions='{versions}'></script>"""
        body = html.replace("</body>", script + "</body>").encode()
        self.send_bytes("text/html; charset=utf-8", body)

    def send_bytes(self, mime, body):
        self.send_response(200)
        self.send_header("Content-Type", mime)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)


def create(profile_root=None, *, live_reload=False, cloud=False, local=False, voice_pack=None):
    loaders = list((WEB / "_framework").glob("dotnet.??????????.js"))
    if len(loaders) != 1:
        raise RuntimeError(
            "Run Play Browser.command to publish a clean browser build."
        )
    raw,panel_schemas=scene_cache.read(DATA)
    resources = {
        "/runtime/assembly": (
            "application/octet-stream",
            (PATCH / "Backup/Assembly-CSharp.dll").read_bytes(),
        ),
        "/runtime/scene": ("application/json", raw),
    }
    settings = json.loads(resources["/runtime/scene"][1])
    # Original recordings are always served separately. Only load a speech
    # provider when the developer explicitly asks to fill unrecorded lines.
    voices = None
    if voice_pack:
        from hosting.elevenlabs import VoicePack
        voices = VoicePack(Path(voice_pack))
        settings["preparedVoices"] = True
        cloud = False
    elif cloud:
        import cloud_voices
        voices=cloud_voices.voices()
    elif local:
        from spoken_lines import Voices
        voices=Voices()
        settings["deviceVoices"] = not voices.available
    settings["cloudVoices"]=cloud
    settings["localVoices"]=voices is not None and voices.available
    from speech_assets import Recordings
    recordings=Recordings(DATA,settings.pop("recordings",[]))
    effects=Recordings(DATA,settings.pop("effects",[]),limit=12*1024*1024)
    from school_map import resources as map_resources
    map_resources(resources,settings,Worker)
    resources["/runtime/acoustics"]=("application/json",json.dumps(settings.pop("acoustics",{}),separators=(",",":")).encode())
    resources["/runtime/scene"]=("application/json",json.dumps(settings,separators=(",",":")).encode())
    payload = json.dumps(settings["data"],separators=(",",":")).encode()
    editor=json.dumps(settings["data"]["CustomModeScene"],separators=(",",":")).encode()
    for role in ("protagonist","male","female"):
        resources["/runtime/editor/"+role]=("application/octet-stream",Worker("custom_assets.py",editor,role))
    resources["/runtime/actor"] = ("application/octet-stream", Worker("actors.py", payload))
    students=json.dumps(settings["school"],separators=(",",":")).encode()
    school_fields = {row["type"]:row["fields"] for row in settings["data"]["SchoolScene"].values()
                     if row["type"] in ("YandereScript","AttackManagerScript")}
    actions = dict(player=school_fields["YandereScript"],templates=settings["school"]["templates"],
                   effect=school_fields["AttackManagerScript"]["BloodEffect"])
    investigation=next(row["fields"] for row in settings["data"]["SchoolScene"].values() if row["type"]=="EndOfDayScript")
    evidence={k:v["tid"] for k,v in settings["locations"]["SchoolScene"].items() if v["type"]=="WeaponScript" and v["active"]}
    after=dict(actions,controller=investigation,weapons=evidence)
    resources["/runtime/school-aftermath"]=("application/octet-stream",Worker("school_aftermath.py",json.dumps(after).encode()))
    office=next(row["fields"] for row in settings["data"]["SchoolScene"].values() if row["type"]=="HeadmasterScript")
    resources["/runtime/school-office"]=("application/octet-stream",Worker("school_office.py",json.dumps(office).encode()))
    memorial=next(row["fields"] for row in settings["data"]["SchoolScene"].values() if row["type"]=="MemorialSceneScript")
    resources["/runtime/school-memorial"]=("application/octet-stream",Worker("school_memorial.py",json.dumps(memorial).encode()))
    from school_equipment import fixtures
    resources["/runtime/school-actions"]=("application/octet-stream",Worker("school_actions.py",json.dumps(dict(actions,tools=fixtures(settings),sign=settings["data"]["SchoolScene"]["279213"]["fields"],weight=settings["data"]["SchoolScene"]["279400"]["fields"],wear=settings["school"]["wear"],vending=settings["school"]["vending"],book=settings["data"]["SchoolScene"]["277854"]["fields"])).encode()))
    from actor_detail import register as student_packets
    student_packets(resources,DATA,Worker,students)
    from arcade import resources as arcade_resources
    arcade_resources(resources,settings,Worker)
    from weekday_assets import resources as weekday_resources
    weekday_resources(resources,settings["school"],Worker)
    club=next(row["fields"] for row in settings["data"]["SchoolScene"].values() if row["type"]=="ClubManagerScript")
    resources["/runtime/activities"]=("application/octet-stream",Worker("club_assets.py",json.dumps(club).encode()))
    from title_props import register as title_resources
    title_resources(resources,settings["data"]["NewTitleScene"],Worker)
    from stages import STAGES
    home=json.dumps({"HomeScene":settings["data"]["HomeScene"],"books":settings["bedroom"]["books"]},separators=(",",":")).encode()
    for name in STAGES:
        record=home if name=="HomeScene" else json.dumps({name:settings["data"][name]},separators=(",",":")).encode()
        resources["/runtime/stage/"+name]=("application/octet-stream",Worker("stages.py",record,name))
    for screen,graph in settings.get("panels",{}).items():
        refs={k:v for k,v in graph.items() if k not in ("nodes","groups")}
        groups=graph.get("groups",{"":refs["textures"]})
        for tag,keys in groups.items():
            name=screen+("/"+tag if tag else "")
            subset={**refs,"textures":keys,"atlasSchemas":panel_schemas}
            # The root bundle supplies shared fonts and sprites even when it also has textures.
            if not tag:subset.pop("textureSizes",None)
            resources["/runtime/panels/"+name]=("application/octet-stream",Worker("ngui.py",json.dumps(subset).encode()))
    resources["/runtime/interface"]=("application/octet-stream",Worker("interface.py",json.dumps(panel_schemas).encode(),"--schema"))
    resources["/runtime/theme"]=("text/plain; charset=utf-8",lambda: (PATCH / "theme.ini").read_bytes())
    for file in ("rail","wash","savesWash","slot0","slot1","empty0","empty1","left0","left1","right0","right1","newKeys","customKeys","loadKeys"):
        resources["/runtime/"+file]=("image/png",lambda file=file:(PATCH/"Art"/(file+".png")).read_bytes())
    for year,dirname in (("1989","Portraits1989"),("2026","Portraits")):
        directory=DATA/"StreamingAssets"/dirname
        for i in range(1,101):
            p=directory/f"Student_{i}.png"
            if p.is_file() and not p.is_symlink():
                resources[f"/runtime/portrait/{year}/{i}"]=("image/png",p.read_bytes)
    resources["/runtime/cafe"]=("application/octet-stream",Worker("cafe.py",b""))
    for week in ("1","2"):
        resources["/runtime/scene/Friday"+week]=("application/octet-stream",Worker("cinema.py",resources["/runtime/scene"][1],week))
    # Never resolve a file name or an object ID supplied in an HTTP request.
    for name,info in settings.get("media",{}).items():
        level=str(settings["scenes"].index(name))
        for ref in info["pictures"]:
            resources[f"/runtime/art/{name}/{ref}"]=("image/png",Worker("picture.py",b"",level,ref))
    for n in ("00", "01", "10", "11"):
        resources["/runtime/era" + n] = (
            "image/png",
            lambda n=n:(PATCH / "Art" / f"era{n}.png").read_bytes(),
        )
    server = LocalServer(
        ("127.0.0.1", 0), functools.partial(Handler, directory=str(WEB))
    )
    street=json.dumps({"StreetScene":settings["data"]["StreetScene"]},separators=(",",":")).encode()
    for era,era_args in (("",[]),("Eighties",["--classic"])):
        for time,night_args in (("",[]),("Night",["--night"])):
            resources[f"/runtime/world/{era}Street{time}"]=("application/octet-stream",Worker("world.py",street,"28","--street",*era_args,*night_args))
    server.frames = FrameCache(settings["school"]["grid"],home)
    resources["/runtime/world/EightiesHome"]=("application/octet-stream", Worker("world.py",home,"10","--home","--classic"))
    server.levels = {"/runtime/world/HomeScene":"home","/runtime/world/SchoolScene":"index"}
    server.loader = loaders[0].name
    server.custom=custom_store.CustomSaves(profile_root)
    resources['/runtime/custom']=('application/json',server.custom.snapshot)
    server.profiles=profiles.Profiles(profile_root)
    resources['/runtime/profiles']=('application/json',server.profiles.snapshot)
    server.school=school_store.SchoolSaves(profile_root)
    server.photos=photo_store.Photographs(profile_root)
    for store in (server.school,server.photos):
        for name,load in store.routes():
            resources[name]=('application/json',load)
    server.voices=voices
    server.greeting=next((x["fields"]["Greetings"][0] for x in settings["data"]["SchoolScene"].values()
                          if x["type"]=="SubtitleScript" and x["fields"].get("Greetings")),None)
    server.recordings=recordings
    server.effects=effects
    server.resources = resources
    if live_reload:
        server.enable_live_reload(HERE / "BrowserCheck/wwwroot")
    server.token = secrets.token_urlsafe(32)
    server.url = f"http://127.0.0.1:{server.server_port}/#{server.token}"
    return server


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--no-open", action="store_true")
    parser.add_argument(
        "--play", action="store_true", help="Launch directly into the modern 3D route"
    )
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--parallel",action="store_true",help="Use a separate persistent snapshot of the original browser saves")
    mode.add_argument("--temporary",action="store_true",help="Keep checkpoints only in this server's memory")
    parser.add_argument("--no-reload", action="store_true", help="Use the published browser files without live reload")
    speech = parser.add_mutually_exclusive_group()
    speech.add_argument("--local-voices", action="store_true", help="Read unrecorded lines using a local or device voice")
    speech.add_argument("--cloud-voices", action="store_true", help="Allow sending unrecorded lines to ElevenLabs with a configured key")
    args = parser.parse_args()
    root = profiles.parallel_profile() if args.parallel else profiles.DEFAULT
    with create(None if args.temporary else root, live_reload=not args.no_reload, cloud=args.cloud_voices,
                local=args.local_voices, voice_pack=os.environ.get("YANIX_VOICE_PACK")) as server:
        if args.play:
            server.url = server.url.replace("/#", "/?play=1#")
        server.prepare_title()
        print("Local game preview", server.url, flush=True)
        if not args.no_open:
            subprocess.Popen(["open", "-a", "Google Chrome", server.url])
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass
