"""Scene references for pool spawners and the two installed display materials."""
from pathlib import Path

import UnityPy


def prototype(root, files, source, actor, script_for, schema_for):
    ragdoll = actor["RagdollScript"]
    emitter = source.objects[ragdoll["BloodPoolSpawner"]["m_PathID"]]
    spawner = emitter.read_typetree(nodes=schema_for(script_for(emitter)), check_read=True)
    sensor = source.objects[spawner["MyCollider"]["m_PathID"]].read()
    ref = spawner["BloodPool"]
    name = Path(source.externals[ref["m_FileID"] - 1].path).name
    if name not in files:
        files[name] = UnityPy.load(str(root / name)).file
    scene = files[name]
    game = scene.objects[ref["m_PathID"]].read()
    parts = [scene.objects[c.component.path_id] for c in game.m_Component]
    collider = next(p.read() for p in parts if p.type.name == "SphereCollider")
    obj = next(p for p in parts if p.type.name == "MonoBehaviour" and
               script_for(p).m_ClassName == "BloodPoolScript")
    fields = obj.read_typetree(nodes=schema_for(script_for(obj)), check_read=True)
    return dict(spawner=spawner, sensor=sensor.m_Radius, enabled=int(sensor.m_Enabled),
                source=name, fields=fields, name=game.m_Name, layer=game.m_Layer,
                radius=collider.m_Radius)


def footprints(level, controllers, source, script_for, schema_for):
    hero = next(row["fields"] for row in controllers.values() if row["type"] == "YandereScript")
    result = []
    for side in ("Left", "Right"):
        script = controllers[str(hero[side+"FootprintSpawner"]["m_PathID"])]["fields"]
        link = script["BloodyFootprint"]
        if Path(level.externals[link["m_FileID"] - 1].path).name != source.name:
            raise ValueError("Footprint prefab and student template have different asset files")
        game = source.objects[link["m_PathID"]].read()
        parts = [source.objects[c.component.path_id] for c in game.m_Component]
        size = next(p.read().m_Size for p in parts if p.type.name == "BoxCollider")
        child = source.objects[parts[0].read().m_Children[0].path_id].read()
        graphic = source.objects[child.m_GameObject.path_id].read()
        components = [source.objects[c.component.path_id] for c in graphic.m_Component]
        material = next(p.read().m_Materials[0] for p in components if p.type.name == "MeshRenderer")
        mark = next(p for p in components if p.type.name == "MonoBehaviour" and
                    script_for(p).m_ClassName == "FootprintScript")
        fields = mark.read_typetree(nodes=schema_for(script_for(mark)), check_read=True)
        rotation = child.m_LocalRotation
        scale = child.m_LocalScale
        result.append(dict(source=source.name, layer=game.m_Layer, name=game.m_Name,
                           dimensions=[size.x, size.y, size.z], scale=[scale.x, scale.y, scale.z],
                           rotation=[rotation.x, rotation.y, rotation.z, rotation.w],
                           material=material.path_id, bare=fields["Footprint"]))
    return result


def print_materials(world, settings):
    from types import SimpleNamespace

    entries = []
    for row in settings:
        file = world.load(row["source"])
        material = file.objects[row["material"]].read()
        shoe = dict(material.m_SavedProperties.m_TexEnvs)["_MainTex"].m_Texture
        bare = row["bare"]
        ref = SimpleNamespace(file_id=bare["m_FileID"], path_id=bare["m_PathID"])
        entries.append(dict(shoe=world.texture(file, shoe), bare=world.texture(file, ref),
                            rotation=row["rotation"]))
    return entries


def materials(world, template):
    scene = world.load(template["source"])
    fields = template["fields"]

    def props(name):
        return scene.objects[fields[name]["m_PathID"]].read().m_SavedProperties

    liquid = props("BloodPool")
    flower = props("Flower")
    floats = dict(liquid.m_Floats)
    colors = dict(liquid.m_Colors)

    def color(name):
        entry = colors[name]
        return [entry.r, entry.g, entry.b, entry.a]

    return dict(prints=print_materials(world, template["prints"]),
                noise=world.texture(scene, dict(liquid.m_TexEnvs)["_Noise"].m_Texture),
                flower=world.texture(scene, dict(flower.m_TexEnvs)["_MainTex"].m_Texture),
                inner=color("_InnerColor"), outline=color("_OutlineColor"),
                scale=floats["_Tiling"], bias=floats["_Bias"])
