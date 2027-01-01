"""Run the browser simulation with the installed game's school data.

From the repository root run python EngineTests/run.py for both eras or pass
one scenario, e.g. python EngineTests/run.py routes flow player --classic.
"""
import base64
import json
import struct
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SMOKE = (
    ("locomotion",), ("routes", "flow", "player"), ("witnesses", "wall", "direct"),
    ("hearing", "floor"), ("bodies",), ("weaponmenu", "physics"), ("schoolphotos",),
    ("schooltasks", "--all"), ("schoollife",),
)


def school_data():
    sys.path.insert(0, str(ROOT))
    import scene_cache
    from serve import DATA, FrameCache

    raw, _ = scene_cache.read(DATA)
    scene = json.loads(raw)
    for key in ("effects", "acoustics", "recordings"):
        scene.pop(key, None)
    cache = FrameCache(scene["school"]["grid"], b"")
    try:
        batch = cache.fetch("index")
    finally:
        cache.close()
    size, = struct.unpack_from("<I", batch)
    meta = json.loads(batch[4:4 + size])
    return scene, meta, memoryview(batch)[4 + size:]


def main(args):
    subprocess.run(["dotnet", "build", "EngineTests", "--verbosity", "quiet"], cwd=ROOT, check=True)
    dll = ROOT / "EngineTests/bin/Debug/net10.0/EngineTests.dll"
    scene, meta, payload = school_data()
    eras = ["--classic" in args] if args else [False, True]
    for classic in eras:
        offset, size = meta.get("classicGrid", meta["grid"]) if classic else meta["grid"]
        scene["scan"] = base64.b64encode(payload[offset:offset + size]).decode("ascii")
        data = json.dumps(scene, separators=(",", ":")).encode()
        cases = [args] if args else [list(row) + (["--classic"] if classic else []) for row in SMOKE]
        for case in cases:
            print("Running", *case, flush=True)
            subprocess.run(["dotnet", dll, *case], cwd=ROOT, input=data, check=True)


if __name__ == "__main__":
    main(sys.argv[1:])
