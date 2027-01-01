"""Read the endpoint time of legacy animation tracks in the installed build."""

import struct


def duration(obj, *, scale=True):
    # The game only needs the last key on each track when it creates the
    # schedule. Skip the tangent and weight arrays here. Actual animation
    # playback still reads every sample from the full animation clip.
    if (obj.type.name == "AnimationClip" and obj.reader.endian == "<" and
            str(obj.assets_file.unity_version).startswith("6000.2.")):
        try:
            return _last_time(obj.get_raw_data(), scale)
        except (ValueError, IndexError, struct.error):
            pass
    clip = obj.read_typetree()
    fields = ("m_RotationCurves", "m_PositionCurves")
    if scale:
        fields += ("m_ScaleCurves",)
    return max((keys[-1]["time"] for field in fields for curve in clip[field]
                if (keys := curve["curve"]["m_Curve"])), default=0)


def _last_time(data, scale):
    def count(index):
        return struct.unpack_from("<I", data, index)[0]

    at = (4 + count(0) + 3) & ~3
    if data[at] != 1 or data[at+1]:
        raise ValueError("Not an uncompressed legacy clip")
    at += 4  # legacy, compressed, high-quality, padding
    end = 0
    # The 6000.2 layout has time, value, two slopes, a mode and two
    # weights per key. The vector track also stores a path after its curve.
    for group, width in (("rotation", 88), ("compressed", 0), ("euler", 68),
                         ("position", 68), ("scale", 68)):
        if group == "scale" and not scale:
            break
        size = count(at)
        at += 4
        if size and not width:
            raise ValueError("Packed rotation curves")
        for _ in range(size):
            length = count(at)
            at += 4 + width*length
            if length and group != "euler":
                time = struct.unpack_from("<f", data, at-width)[0]
                if not 0 <= time < 86400:
                    raise ValueError("Invalid animation key")
                end = max(end, time)
            at += 12  # pre-infinity, post-infinity, rotation order
            at = (at + 4 + count(at) + 3) & ~3
            if at > len(data):
                raise ValueError("Truncated animation path")
    return end
