"""Cache the game's immutable controller tables. Saves and settings stay live."""
import contextlib
import fcntl
import hashlib
from importlib.metadata import version
import json
import os
from pathlib import Path
import signal
import struct
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
CACHE = Path.home() / "Library/Caches/YanixPlayer/Scenes"
MAXIMUM = 128 * 1024 * 1024
NATIVE_FAULTS = {-signal.SIGBUS, -signal.SIGSEGV, -signal.SIGABRT}


def revision(root):
    # Fingerprint the reader code by content, so republishing JS and C# can
    # reuse the tables, even in a different checkout of the same revision.
    tag=hashlib.sha256()
    tag.update(str((root.resolve(),sys.version_info[:3],
                    version("UnityPy"),version("TypeTreeGeneratorAPI"),version("numpy"))).encode())
    for source in sorted(HERE.glob("*.py")):
        if not source.name.startswith("test_"):
            tag.update(source.name.encode()+b"\0"+hashlib.sha256(source.read_bytes()).digest())
    streaming=root/"StreamingAssets"
    # These are the files read by scene_data. Streamed effects and high
    # resolution assets are opened separately when the browser requests them.
    files=[f for f in root.iterdir() if f.is_file()]
    files.extend((root/"Managed").glob("*.dll"))
    files.extend((streaming/"JSON").glob("*.json"))
    files.extend((streaming/"CustomMode").rglob("*.txt"))
    files.extend((streaming/"CustomMode"/"Cutscenes").rglob("*.png"))
    files.extend(streaming.glob("Fun.txt"))
    for file in sorted(files):
        st=file.lstat()
        tag.update(os.fsencode(file.relative_to(root))+b"\0")
        tag.update(str((st.st_mode,st.st_ino,st.st_size,st.st_mtime_ns,st.st_ctime_ns)).encode())
    return tag.digest()


def build(root):
    # The installed generator runs native code when loading managed types.
    # Isolate that work. Only retry crashes, never a validation failure.
    for attempt in range(2):
        try:
            return subprocess.run([sys.executable,str(HERE/"scene_cache.py"),str(root)],
                                  stdout=subprocess.PIPE,check=True,timeout=300).stdout
        except subprocess.CalledProcessError as exc:
            if attempt or exc.returncode not in NATIVE_FAULTS:
                raise
            print("Restarting scene reader after native fault",file=sys.stderr,flush=True)


def encode(scene,atlas):
    tables=json.dumps(atlas,separators=(",",":")).encode()
    return struct.pack("<I",len(tables))+tables+scene


def decode(payload):
    if not 6 <= len(payload) <= MAXIMUM:
        raise ValueError("Invalid scene table size")
    size=struct.unpack_from("<I",payload)[0]
    if size<2 or size+4>=len(payload) or payload[size+4:size+5]!=b"{":
        raise ValueError("Invalid scene table header")
    tables=json.loads(payload[4:4+size])
    if not isinstance(tables,dict):
        raise ValueError("Invalid atlas table")
    return payload[4+size:],tables


def read(root, folder=CACHE):
    # Keep one validated entry per install. Use a private atomic replacement
    # so readers cannot consume a half-written table after an interrupted run.
    root=Path(root)
    with contextlib.ExitStack() as stack:
        try:
            folder.mkdir(mode=0o700,parents=True,exist_ok=True)
            if folder.is_symlink() or folder.stat().st_uid!=os.getuid():
                raise OSError("Unsupported cache directory")
            key=hashlib.sha256(os.fsencode(root.resolve())).hexdigest()[:24]
            path=folder/(key+".tables")
            fd=os.open(folder/(key+".lock"),os.O_CREAT|os.O_RDWR|os.O_NOFOLLOW,0o600)
            stack.callback(os.close,fd)
            fcntl.flock(fd,fcntl.LOCK_EX)
            stamp=revision(root)
        except OSError:
            return decode(build(root))
        try:
            with os.fdopen(os.open(path,os.O_RDONLY|os.O_NOFOLLOW|os.O_NONBLOCK),"rb") as file:
                if file.read(32)==stamp:
                    expected=file.read(32)
                    payload=file.read(MAXIMUM+1)
                    if hashlib.sha256(payload).digest()==expected:
                        return decode(payload)
        except (OSError,ValueError):
            pass
        payload=build(root)
        result=decode(payload)
        try:
            if revision(root)==stamp:
                with tempfile.NamedTemporaryFile(dir=folder,delete=False) as out:
                    stack.callback(Path(out.name).unlink,missing_ok=True)
                    out.write(stamp+hashlib.sha256(payload).digest())
                    out.write(payload)
                os.replace(out.name,path)
        except OSError:
            pass
        return result


if __name__=="__main__":
    import scene_data
    schemas={}
    with contextlib.redirect_stdout(sys.stderr):
        raw=scene_data.read(Path(sys.argv[1]),panel_schemas=schemas)
    sys.stdout.buffer.write(encode(raw,schemas))
