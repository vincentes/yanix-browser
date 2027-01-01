"""Scalar keys carried alongside the transform tracks of a cinematic clip."""
import math


def keys(curve):
    result=[]
    source=curve.curve.m_Curve
    for i,key in enumerate(source):
        # Cameras often contain thousands of identical samples between cuts.
        # Only flat runs may be shortened without altering their tangents.
        if (i>0 and i+1<len(source) and source[i-1].value==key.value==source[i+1].value
                and key.inSlope==key.outSlope==source[i-1].outSlope==source[i+1].inSlope==0):
            continue
        result.append([key.time,key.value,key.inSlope if math.isfinite(key.inSlope) else None,
                       key.outSlope if math.isfinite(key.outSlope) else None])
    return result


def scalar(rig,name,attribute):
    for ref in rig.animation.m_Animations:
        if not ref.path_id:continue
        obj=rig.world.resolve(rig.source,ref)
        if obj.peek_name()!=name:continue
        for curve in obj.read().m_FloatCurves:
            if curve.attribute==attribute:return keys(curve)
    return []


def lens(rig,entry,camera):
    values=scalar(rig,entry['default'],'m_FocalLength')
    if not values:return
    physical=rig.read(camera)
    sensor=physical.m_SensorSize
    entry['lens']=[sensor.x,sensor.y,physical.m_GateFitMode,values]
