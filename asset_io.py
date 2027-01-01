"""Read installed, uncompressed serialized files without extra full-file copies."""

from pathlib import Path
import mmap
import UnityPy


def asset_file(path):
    # UnityPy can walk a memoryview directly rather than making a separate
    # file-system call for every keyframe component. The reader keeps the
    # read-only mapping alive. Unused pages remain reclaimable by the OS.
    path = Path(path)
    try:
        with path.open("rb") as handle:
            buffer = memoryview(mmap.mmap(handle.fileno(), 0, access=mmap.ACCESS_READ))
    except (OSError, ValueError, OverflowError):
        return UnityPy.load(str(path)).file
    env = UnityPy.Environment(path=str(path.parent))
    result = env.load_file(buffer, name=str(path))
    # MeshHelper looks up streamed vertices by basename. Register the exact
    # sibling instead of resolving every dependency in the install directory.
    stream = path.with_name(path.name + ".resS")
    if stream.is_file() and stream.stat().st_size:
        from UnityPy.streams import EndianBinaryReader
        with stream.open("rb") as handle:
            raw = memoryview(mmap.mmap(handle.fileno(), 0, access=mmap.ACCESS_READ))
        env.register_cab(stream.name, EndianBinaryReader(raw))
    return result
