"""Installed pool closure trigger and the two authored warning signs."""
import math

from actors import ptr
from school_props import mesh, pid, texture
from world import geometry, xyz


def trigger(scene, coords, item, script_for, schema_for):
    import numpy as np

    sign = scene.objects[pid(item["PoolSign"])]
    fields = sign.read_typetree(nodes=schema_for(script_for(sign)), check_read=True)
    box = scene.objects[pid(item["PoolClosureCollider"])].read()
    obj = scene.objects[box.m_GameObject.path_id].read()
    tid = obj.m_Component[0].component.path_id
    matrix = coords.transform(tid)
    center = matrix[:3] @ np.array([*xyz(box.m_Center), 1.])
    extent = np.abs(matrix[:3,:3]) @ np.array(xyz(box.m_Size)) * .5
    yaw = math.atan2(matrix[0,2],matrix[2,2])
    return dict(tid=tid, at=[*matrix[:3,3].tolist(),yaw], fields=fields,
                lower=(center-extent).tolist(), upper=(center+extent).tolist())


def art(world, item):
    scene = world.scene
    modern = mesh(world, scene, pid(item["m_GameObject"]))
    verts, indices, groups = geometry(world.resolve(scene, ptr(item["EightiesMesh"])).read())
    # PickUpScript.Start replaces the second material's texture on the sign.
    materials = list(modern["materials"])
    surface = list(world.out["materials"][materials[1]])
    surface[0] = texture(world, scene, item["EightiesTexture"])
    materials[1] = len(world.out["materials"])
    world.out["materials"].append(surface)
    classic = dict(modern, vertices=world.add(verts.tobytes()), indices=world.add(indices.tobytes()),
                   groups=groups, materials=materials)
    return dict(modern=modern, classic=classic)
