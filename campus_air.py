"""Ambient particle systems on the school grounds.

Read only emitters controlled by the gameplay quality manager. Cutscenes,
events, and one-time gameplay effects have independent lifetimes.
"""
import numpy as np


def span(value):
    return [value.minScalar if value.minMaxState == 3 else value.scalar, value.scalar]


def velocity_at(curve, t):
    keys = curve.maxCurve.m_Curve
    if t <= keys[0].time:
        return keys[0].value * curve.scalar
    for a, b in zip(keys, keys[1:]):
        if t > b.time:
            continue
        h = b.time - a.time
        if h <= 0:
            return b.value * curve.scalar
        u = (t - a.time) / h
        v = 1 - u
        return curve.scalar * (
            (1 + 2*u) * v*v * a.value + (1 + 2*v) * u*u * b.value +
            h*u*v*(v*a.outSlope - u*b.inSlope)
        )
    return keys[-1].value * curve.scalar


def trajectory(curves):
    # Integrate velocity over normalized time once. The shader scales by
    # the lifetime of each instance and interpolates displacements.
    n = 32
    travel = np.zeros((n+1, 3))
    for j, curve in enumerate(curves):
        if curve.minMaxState != 1 or not curve.maxCurve.m_Curve:
            continue
        for i in range(n):
            step = sum(velocity_at(curve, (i+(k+.5)/4)/n) for k in range(4))/(4*n)
            travel[i+1, j] = travel[i, j] + step
    return travel.round(6).ravel().tolist() if travel.any() else None


def collect(world, names, transforms, by_object, matrix):
    from world import xyz
    def position(go):
        node = by_object[go]
        m = np.identity(4)
        while node in transforms:
            tr = transforms[node]
            m = matrix(tr) @ m
            node = tr.m_Father.path_id
        return m[:3, 3].round(4).tolist()

    # QualityManagerScript.UpdateParticles raises the serialized spawn
    # rates on entry. Medium uses one tenth of these rates. Low stops them.
    rates = {"CorridorBlossoms": 1000, "PlazaBlossoms": 400, "MythBlossoms": 100,
             "EastRomanceBlossoms": 100, "WestRomanceBlossoms": 100}
    for side in ("East", "West"):
        for i in range(1, 5):
            rates[f"{side} Garden Blossoms {i}"] = 100
    petals = []
    for go, (name, active, _) in names.items():
        if name == "CloudSystem" and active:
            world.out["cloudOrigin"] = position(go)
        if name not in rates or not active:
            continue
        obj = world.scene.objects[go].read()
        components = [world.scene.objects[ref.component.path_id] for ref in obj.m_Component]
        parts = {c.type.name: c for c in components}
        if not {"ParticleSystem", "ParticleSystemRenderer"} <= parts.keys():
            continue
        emitter = parts["ParticleSystem"].read()
        renderer = parts["ParticleSystemRenderer"].read()
        slot = world.material(renderer.m_Materials[0])
        image = world.out["materials"][slot][0]
        if image < 0:
            continue
        world.out["blossom"] = image
        curves = [getattr(emitter.VelocityModule, k) for k in "xyz"]
        petals.append(dict(seed=go, name=name, origin=position(go),
                           box=xyz(emitter.ShapeModule.m_Scale),
                           duration=span(emitter.InitialModule.startLifetime),
                           size=span(emitter.InitialModule.startSize),
                           rate=rates[name], travel=trajectory(curves),
                           velocity=[[0, 0] if v.minMaxState == 1 else span(v) for v in curves]))
    world.out["petals"] = petals

