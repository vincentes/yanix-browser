"""School bag meshes, attachment points and interactive lid transforms."""

from school_props import mesh, pid
from school_equipment import rest_pose
import numpy as np
from school_sparring import pose
from world import geometry


def build(world, hero, fields):
    scene = world.scene

    def node(tid):
        tr = scene.objects[tid].read()
        return mesh(world, scene, tr.m_GameObject.path_id)

    def anchor(key):
        tr = scene.objects[pid(hero[key])].read()
        parent = scene.objects[tr.m_Father.path_id].read()
        return dict(joint=scene.objects[parent.m_GameObject.path_id].read().m_Name,
                    pose=pose(tr))

    # BookbagScript.Start replaces both of these in 1989. The actor's
    # BookBagParent is a separate disabled reference renderer.
    from types import SimpleNamespace
    def ref(field):
        return SimpleNamespace(file_id=field["m_FileID"], path_id=pid(field))

    verts, indices, groups = geometry(world.resolve(scene, ref(fields["EightiesBookBag"])).read())
    modern = node(144218)
    retro = dict(modern, vertices=world.add(verts.tobytes()), indices=world.add(indices.tobytes()),
                 groups=groups)
    texture = world.texture(scene, ref(fields["EightiesBookBagTexture"]))

    data = dict(shoulder=anchor("BookBagParent"), back=anchor("Backpack"),
                book=modern, classic=retro, texture=texture,
                bag=node(114683), abc=node(118498), foil=node(136953),
                spot=node(179725), abcSpot=node(171766),
                case=node(152339), shell=node(152340), lid=node(152341), weaponSpot=node(152350))

    # Keep each carrier's actual scale. The cello is laid down in the
    # orientation of the obstacle detector when the player presses 4.
    for key in ("book", "classic", "bag", "abc", "foil"):
        part = data[key]
        offset, size = part["vertices"]
        points = np.frombuffer(world.buf, "<f4", size // 4, offset).reshape(-1, 8)[:, :3]
        part["rest"] = rest_pose(points * part["local"][3])
    return data

