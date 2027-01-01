"""Stream the original nearby hair and face maps without retaining an asset reader."""

from collections import OrderedDict
from functools import partial
from io import BytesIO
import json
from pathlib import Path
from threading import Lock


def write_index(world, output, era):
    """Worker-only line before the packet. Never expose stream paths or offsets."""
    wanted = {v["atlas"] for t in world.out["students"] for v in t["variants"].values()}
    wanted.update(v["atlas"] for t in world.out["students"] for v in t.get("senpai", {}).values())
    descriptors = {}
    for (source, ref), i in world.textures.items():
        if i < 0 or i not in wanted:
            continue
        try:
            obj = world.files[source].objects[ref]
            tex = obj.read()
            stream = tex.m_StreamData
            if not stream or not stream.path or tex.image_data:
                continue
            if not 512 < max(tex.m_Width, tex.m_Height) <= 4096:
                continue
            descriptors[i] = (
                Path(stream.path).name, stream.offset, stream.size, tex.m_Width,
                tex.m_Height, tex.m_TextureFormat, [obj.version[k] for k in range(4)],
                int(obj.platform), tex.m_PlatformBlob,
            )
        except (KeyError, IndexError, AttributeError, ValueError, TypeError) as exc:
            world.log("face atlas", exc)
    world.out["details"] = {i: f"{era}/{i}" for i in descriptors}
    output.write(json.dumps(descriptors, separators=(",", ":")).encode() + b"\n")


class AtlasCache:
    """Bound the session cache and serialize full-size texture decodes."""

    limit = 12 * 1024 * 1024

    def __init__(self, root):
        self.root = root
        self.lock = Lock()
        self.entries = OrderedDict()
        self.used = 0

    def read(self, descriptor):
        name, offset, size, *format_info = descriptor
        key = name, offset, size
        with self.lock:
            if key in self.entries:
                self.entries.move_to_end(key)
                return self.entries[key]
            try:
                from UnityPy.export.Texture2DConverter import parse_image_data
                with (self.root / name).open("rb") as source:
                    source.seek(offset)
                    image = parse_image_data(source.read(size), *format_info)
                factor = (max(image.size) + 1023) // 1024
                if factor > 1:
                    image = image.reduce(factor)
                output = BytesIO()
                image.save(output, "PNG", compress_level=1)
                data = output.getvalue()
            except Exception as exc:
                raise OSError("Failed to decode actor texture") from exc
            self.entries[key] = data
            self.used += len(data)
            while self.used > self.limit:
                self.used -= len(self.entries.popitem(last=False)[1])
            return data


def register(resources, root, worker_type, payload):
    cache = AtlasCache(root)

    def packet(era, *args):
        # The same worker that reads the original textures for the small mips
        # already owns the full asset index. Keep just the necessary references.
        worker = worker_type("student_assets.py", payload, "--detail", *args)
        lock = Lock()
        value = None

        def load():
            nonlocal worker, value
            with lock:
                if value is None:
                    index, _, data = worker().partition(b"\n")
                    for i, descriptor in json.loads(index).items():
                        route = f"/runtime/actor-detail/{era}/{i}"
                        resources[route] = ("image/png", partial(cache.read, descriptor))
                    value = data
                    worker = None
                return value

        return "application/octet-stream", load

    resources["/runtime/students"] = packet("modern")
    resources["/runtime/classic"] = packet("classic", "--classic")
