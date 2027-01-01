"""School wearables read directly from each prop controller and accessory rig."""
from actors import Rig, outfit_renderer, ptr
from school_props import mesh, pid, transform
from world import geometry


def metadata(scene, controllers, script_for, schema_for):
    def read(ref):
        obj = scene.objects[pid(ref)]
        return obj.read_typetree(nodes=schema_for(script_for(obj)), check_read=True)

    player = next(e['fields'] for e in controllers.values() if e['type']=='YandereScript')
    wear = {}
    for key, entry in controllers.items():
        kind, f = entry["type"], entry["fields"]
        if kind not in {"MaskScript", "GloveScript", "CardboardBoxScript"}:
            continue
        prompt = read(f["Prompt"])
        part = wear[key] = dict(kind=kind, game=pid(f["m_GameObject"]), heights=prompt["OffsetY"])
        if kind == "MaskScript":
            part.update(model=f["Meshes"][f["ID"]], texture=f["Textures"][f["ID"]])
    for field in ("GloveAttacher", "RaincoatAttacher"):
        source = read(player[field])
        wear[field] = dict(game=pid(source["accessory"]), material=source["accessoryMaterials"][0])
    return wear


def art(world, settings, hero):
    import numpy as np
    from actor_dynamics import dynamics
    from actor_materials import surface
    from school_equipment import rest_pose

    scene = world.scene

    def part_tree(game):
        part = mesh(world, scene, game)
        children = []
        for child in transform(scene, game).m_Children:
            node = part_tree(scene.objects[child.path_id].read().m_GameObject.path_id)
            if node.get("children") or node.get("vertices"):
                children.append(node)
        if children:
            part["children"] = children
        return part

    def accessory(game, material=None, blend=False):
        origin = scene.objects[game].read().m_Component[0].component.path_id
        rig = Rig(world, scene, origin, character=True)
        renderer = outfit_renderer(rig, game)
        part = rig.renderer(renderer, overrides={0:100} if blend else None)
        if material:
            ref = ptr(material)
            part["materials"] = [world.out["materials"][world.material(ref, scene)][:3]] * len(part["groups"])
            part["surfaces"] = [surface(rig, ref)] * len(part["groups"])
            return rig.describe()
        # The box flaps and each fringe have a private hierarchy.
        # Keep them independent of the player's uniform and ponytail.
        return dict(rig.describe(), dynamics=dynamics(rig, prop=True), noShadow=True)

    gear = {}
    for key, src in settings.items():
        if "kind" not in src:
            continue
        if src["kind"] == "CardboardBoxScript":
            part = accessory(src["game"])
            part["bones"][0][2:4] = [(0,0,0),(0,0,0,1)]
            gear[key] = dict(rig=part)
            continue
        part = gear[key] = part_tree(src["game"])
        if src["kind"] == "MaskScript":
            # MaskScript.Start picks a different mesh and texture per mask.
            verts, faces, groups = geometry(world.resolve(scene, ptr(src["model"])).read())
            part.update(vertices=world.add(verts.tobytes()), indices=world.add(faces.tobytes()),
                        groups=groups, texture=world.texture(scene, ptr(src["texture"])))
        if "vertices" in part:
            offset, size = part["vertices"]
            points = np.frombuffer(world.buf, "<f4", size//4, offset).reshape(-1, 8)[:, :3]
            part["rest"] = rest_pose(points * part["local"][3])
            del points

    # WearRaincoat hides the uniform and switches to HeadAndKnees.
    exposed = Rig(world, scene, pid(hero["CharacterAnimation"]), character=True)
    face, skin = ptr(hero["FaceTexture"]), ptr(hero["NudeTexture"])
    exposed.renderer(pid(hero["MyRenderer"]), mesh_ref=ptr(hero["HeadAndKnees"]), textures=[face, skin, skin])
    gloves, coat = settings["GloveAttacher"], settings["RaincoatAttacher"]
    return dict(parts=gear, gloves=accessory(**gloves), sleeves=accessory(**gloves, blend=True),
                coat=accessory(**coat), robe=accessory(coat["game"], hero["OccultRobeMaterial"]),
                exposed=exposed.describe(), hair=[accessory(pid(hero["Hairstyles"][id])) for id in (200, 204)])
