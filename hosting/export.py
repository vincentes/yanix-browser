"""Materialize the read-only runtime API of one local build in a private staging area."""
import argparse
import concurrent.futures as futures
import gzip
import hashlib
import json
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
import traceback

if __package__:
    from .mobile_packs import prepare
else:
    from mobile_packs import prepare


def unpack(packet):
    size = struct.unpack_from("<I", packet)[0]
    return json.loads(packet[4:4+size]), memoryview(packet)[4+size:]


def sound(bank, index):
    # Only the player's existing speech/effect allowlists, never raw audio banks.
    _, data = bank.line(index)
    result = subprocess.run(
        ["ffmpeg", "-v", "error", "-i", "pipe:0", "-map_metadata", "-1",
         "-c:a", "libopus", "-b:a", "64k", "-f", "ogg", "pipe:1"],
        input=data, stdout=subprocess.PIPE, timeout=45, check=True)
    if not result.stdout.startswith(b"OggS"):
        raise ValueError("Invalid audio")
    return result.stdout


def export(source, dest, jobs, web=None):
    sys.path.insert(0, str(source))
    import serve
    import scene_cache
    if web is not None:
        serve.WEB = web.resolve()
    dest.mkdir(parents=True, exist_ok=True, mode=0o700)
    data_dir = dest / "blobs"
    data_dir.mkdir(exist_ok=True)
    stamp = hashlib.sha256(scene_cache.revision(serve.DATA) + Path(__file__).read_bytes())
    for file in sorted([serve.PATCH / "Backup/Assembly-CSharp.dll", serve.PATCH / "theme.ini",
                        *(serve.PATCH / "Art").glob("*.png")]):
        stamp.update(file.read_bytes())
    stamp_file = dest / "revision"
    if stamp_file.exists() and stamp_file.read_text() != stamp.hexdigest():
        raise ValueError("Different source or data. Use a fresh export directory.")
    stamp_file.write_text(stamp.hexdigest())
    progress = dest / "progress.jsonl"
    table = {}
    if progress.exists():
        for line in progress.read_text().splitlines():
            name, info = json.loads(line)
            file = data_dir / info["sha256"]
            if info.get("missing") or (file.is_file() and file.stat().st_size == info["size"]):
                table[name] = info
    failures = []

    def store(name, mime, data):
        if not re.fullmatch(r"(/runtime/|campus/)[\w/-]+", name) or not data:
            raise ValueError((name, "invalid or empty resource"))
        if mime == "application/json" and any(s in data for s in (b"/Users/", b"/private/", b"/Applications/")):
            raise ValueError((name, "local path found"))
        raw_size = len(data)
        encoding = None
        if raw_size > 512 and not mime.startswith(("audio/", "image/")) and not name.startswith("campus/maps/"):
            compressed = gzip.compress(data, compresslevel=5, mtime=0)
            if len(compressed) < raw_size * .99:
                data, encoding = compressed, "gzip"
        digest = hashlib.sha256(data).hexdigest()
        file = data_dir / digest
        if not file.exists():
            # The digest is over the final bytes, so duplicate writers agree.
            file.write_bytes(data)
        return dict(mime=mime, encoding=encoding, size=len(data), raw=raw_size, sha256=digest)

    def persist(name, info):
        table[name] = info
        with progress.open("a") as stream:
            print(json.dumps([name, info], separators=(",", ":")), file=stream)
        if len(table) % 100 == 0 or info["size"] >= 4_000_000:
            print("Exported", len(table), name, info["raw"], "->", info["size"], flush=True)

    # No persistent profiles or voice renderer need to be initialized in this process.
    with serve.create(None, live_reload=False, cloud=False) as server:
        def runtime(name):
            mime, provider = server.resources[name]
            data = provider() if callable(provider) else provider
            if name == "/runtime/scene":
                # Local speech synthesis and cloud credentials never leave the Mac.
                scene = json.loads(data)
                scene.pop("preparedVoices", None)
                scene.update(localVoices=False, cloudVoices=False)
                data = json.dumps(scene, separators=(",", ":")).encode()
            if isinstance(provider, serve.Worker):
                provider.value = None
            return store(name, mime, data)

        def campus():
            metadata = server.frames.fetch("index")
            info, _ = unpack(metadata)
            yield "/runtime/world/SchoolScene", store("/runtime/world/SchoolScene", "application/octet-stream", metadata)
            for category, count, batch in (("cells", len(info["cells"]), 8), ("maps", info["mapCount"], 24)):
                prefix = "campus/" + category + "/"
                for start in range(0, count, batch):
                    ids = [i for i in range(start, min(start+batch, count)) if prefix+str(i) not in table]
                    if not ids:
                        continue
                    header, body = unpack(server.frames.fetch(category, ids))
                    if category == "cells":
                        refs, offset = [], 0
                        for size in header["lengths"]:
                            refs.append([offset, size])
                            offset += size
                        assert offset == len(body)
                    else:
                        assert header["ids"] == ids
                        refs = header["textures"]
                    for i, ref in zip(ids, refs, strict=True):
                        name = prefix + str(i)
                        if ref is None:
                            yield name, dict(missing=True, size=0, raw=0, sha256="-")
                            continue
                        pos, length = ref
                        data = body[pos:pos+length]
                        assert len(data) == length
                        yield name, store(name, "application/octet-stream", data)

        def run_campus():
            result = {}
            for name, info in campus():
                result[name] = info
            return result

        def home():
            return store("/runtime/world/HomeScene", "application/octet-stream", server.frames.fetch("home"))

        def clip(name, bank, i):
            return store(name, "audio/ogg", sound(bank, i))

        def collect(pending):
            for job in futures.as_completed(pending):
                name = pending[job]
                try:
                    result = job.result()
                    if name == "campus":
                        for route, entry in result.items():
                            persist(route, entry)
                    else:
                        persist(name, result)
                except Exception:
                    failures.append(name)
                    print("Failed", name, file=sys.stderr)
                    traceback.print_exc()

        def include(path):
            return path.split("/")[2] not in {"profiles", "photos", "school", "custom", "reload", "spoken"}

        with futures.ThreadPoolExecutor(max_workers=jobs) as pool:
            pending = {pool.submit(run_campus): "campus"}
            if "/runtime/world/HomeScene" not in table:
                pending[pool.submit(home)] = "/runtime/world/HomeScene"
            # Both student workers register detail routes when first called.
            keys = sorted(list(server.resources), key=lambda name: name not in {
                "/runtime/students", "/runtime/classic", "/runtime/scene", "/runtime/stage/NewTitleScene"})
            for name in keys:
                if include(name) and (name not in table or name in ("/runtime/students", "/runtime/classic")):
                    pending[pool.submit(runtime, name)] = name
            collect(pending)
            collect({pool.submit(runtime, name): name for name in list(server.resources)
                     if name.startswith("/runtime/actor-detail/") and name not in table})
            pending = {}
            for category, bank in (("voice", server.recordings), ("effect", server.effects)):
                for i in range(1, len(bank.index)+1):
                    name = f"/runtime/{category}/{i}"
                    if name not in table:
                        pending[pool.submit(clip, name, bank, i)] = name
            collect(pending)
    if failures:
        raise RuntimeError(f"Incomplete export: {failures}")
    (dest / "index.json").write_text(json.dumps(table, sort_keys=True, separators=(",", ":")))
    prepare(dest)
    print(f"Completed {len(table)} base routes. {sum(x['size'] for x in table.values()) / 1e6:.1f} MB before deduplication.")


if __name__ == "__main__":
    os.umask(0o077)
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dest", type=Path)
    parser.add_argument("--source", type=Path, default=Path(__file__).resolve().parents[1])
    parser.add_argument("--web", type=Path, help="Path to a clean published wwwroot")
    parser.add_argument("--jobs", type=int, default=4, choices=range(1, 9))
    options = parser.parse_args()
    export(options.source.resolve(), options.dest.resolve(), options.jobs, options.web)
