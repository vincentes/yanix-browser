"""The legacy weight clips animate the object itself, with sparse tangent keys."""
import math

from school_props import mesh, pid


def art(world, item):
    scene = world.scene
    obj = mesh(world, scene, pid(item["m_GameObject"]))
    animation = scene.objects[pid(item["MyAnimation"])].read()
    clips = {}

    def channels(curves, axes):
        keys = next(value.curve.m_Curve for value in curves if not value.path)
        def value(vector, field):
            v = getattr(vector, field)
            return v if math.isfinite(v) else None
        return [[[k.time, value(k.value, axis), value(k.inSlope, axis), value(k.outSlope, axis)]
                 for k in keys] for axis in axes]

    for ref in animation.m_Animations:
        clip = world.resolve(scene, ref).read()
        clips[clip.m_Name] = channels(clip.m_PositionCurves, "xyz") + channels(clip.m_RotationCurves, "xyzw")
    return dict(model=obj, clips=clips)
