"""Build smaller texture mips for the same playable scenes on touch devices."""
import argparse
from functools import lru_cache
import gzip
import hashlib
from io import BytesIO
import json
from pathlib import Path
import struct

from PIL import Image


def edge(route):
    if route == "actor":
        return 512
    if route in {"students", "classic", "school-actions", "school-aftermath", "activities",
                 "school-office", "arcade/SchoolAugmented"}:
        return 256
    if route.startswith(("stage/", "world/", "editor/", "campus/maps/")):
        return 256


@lru_cache(maxsize=48)
def mip(png, limit):
    with Image.open(BytesIO(png), formats=["PNG"]) as image:
        w, h = image.size
        if max(w, h) <= limit:
            return None
        size = tuple(max(1, round(d * limit / max(w, h))) for d in (w, h))
        # Alpha can be a material mask. Keep RGB even where alpha is zero.
        if image.mode not in ("RGB", "RGBA"):
            image = image.convert("RGBA")
        scaled = Image.merge(image.mode, [
            band.resize(size, Image.Resampling.LANCZOS) for band in image.split()
        ])
        output = BytesIO()
        scaled.save(output, format="PNG", compress_level=4)
        return output.getvalue()


def compact(raw, limit):
    length, = struct.unpack_from("<I", raw)
    meta = json.loads(raw[4:4+length])
    body = memoryview(raw)[4+length:]
    # Mesh, animation and collision buffers are interleaved with the images.
    # Keep their original offsets in the metadata. Only the packet reader
    # needs to account for the removed bytes before each buffer.
    refs = {}
    for ref in meta["textures"]:
        if ref:
            refs.setdefault(tuple(ref), []).append(ref)
    result = bytearray()
    skips = []
    tail = 0
    for (offset, size), copies in sorted(refs.items()):
        end = (offset + size + 3) & ~3
        if offset % 4 or offset < tail or end > len(body):
            raise ValueError("Invalid texture span")
        png = mip(bytes(body[offset:offset+size]), limit)
        if png is None:
            continue
        result.extend(body[tail:offset])
        result.extend(png)
        result.extend(bytes(-len(png) % 4))
        for ref in copies:
            ref[1] = len(png)
        skips.append((end, end - len(result)))
        tail = end
    if not skips:
        return None
    result.extend(body[tail:])
    meta["textureSkips"] = skips
    header = json.dumps(meta, separators=(",", ":")).encode()
    header += b" " * (-len(header) % 4)
    return struct.pack("<I", len(header)) + header + result


def prepare(root):
    index = root / "index.json"
    entries = {k: v for k, v in json.loads(index.read_text()).items()
               if not k.startswith("/runtime/mobile/")}
    variants = {}
    for name, info in entries.items():
        route = name.removeprefix("/runtime/")
        limit = edge(route)
        if not limit or info.get("missing"):
            continue
        data = (root / "blobs" / info["sha256"]).read_bytes()
        if hashlib.sha256(data).hexdigest() != info["sha256"]:
            raise ValueError("Incomplete source " + name)
        if info["encoding"]:
            data = gzip.decompress(data)
        campus = route.startswith("campus/maps/")
        raw = mip(data, limit) if campus else compact(data, limit)
        if raw is None:
            continue
        packed = raw if campus else gzip.compress(raw, compresslevel=4, mtime=0)
        digest = hashlib.sha256(packed).hexdigest()
        (root / "blobs" / digest).write_bytes(packed)
        variants["/runtime/mobile/" + route] = dict(mime=info["mime"], raw=len(raw),
            size=len(packed), sha256=digest, encoding=None if campus else "gzip")
    mip.cache_clear()
    entries.update(variants)
    temp = index.with_suffix(".tmp")
    temp.write_text(json.dumps(entries, sort_keys=True, separators=(",", ":")))
    temp.replace(index)
    print(f"Built {len(variants)} mobile resources.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dest", type=Path)
    prepare(parser.parse_args().dest)
