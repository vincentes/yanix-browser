"""Installed vending prefabs, native fountain targets and held snack meshes."""

from pathlib import Path
from types import SimpleNamespace
import numpy as np

from asset_io import asset_file
from school_props import mesh, pid
from school_sparring import pose
from school_equipment import rest_pose
from world import geometry


def catalog(root, level, controllers, coords, files, script_for, schema_for):
    stock = {}
    water = None
    for row in controllers.values():
        fields = row["fields"]
        if row["type"] == "DrinkingFountainScript":
            coords.point(pid(fields["DrinkPosition"]))
            water = pid(fields["WaterStream"])
        if row["type"] != "VendingMachineScript":
            continue
        coords.point(pid(fields["CanSpawn"]))
        for ref in fields["Cans"]:
            key = str(pid(ref))
            if key in stock:
                continue
            name = Path(level.externals[ref["m_FileID"]-1].path).name
            if name not in files:
                files[name] = asset_file(root/name)
            source = files[name]
            go = source.objects[pid(ref)].read()
            item = stock[key] = dict(source=name, ref=ref, name=go.m_Name)
            # Scene pointers and prefab pointers use different file tables.
            # Each purchase creates its own components in the local table.
            for component in go.m_Component:
                part = source.objects[component.component.path_id]
                if part.type.name != "MonoBehaviour":
                    continue
                script = script_for(part)
                if not script or script.m_ClassName not in ("PromptScript", "PickUpScript", "SodaScript"):
                    continue
                values = part.read_typetree(nodes=schema_for(script), check_read=True)
                if script.m_ClassName == "PromptScript":
                    item["prompt"] = {k: values[k] for k in ("ButtonActive", "HideButton", "Text", "OffsetY", "MinimumDistance")}
                else:
                    item["type"] = script.m_ClassName
                    item["fields"] = {k: v for k, v in values.items()
                                      if isinstance(v, (int, float)) or k in ("HoldPosition", "HoldRotation")
                                      or isinstance(v, dict) and v.get("m_PathID") == 0}
    manager = next(row["fields"] for row in controllers.values() if row["type"] == "StudentManagerScript")
    return dict(stock=stock, opened=manager["OpenChipBag"], water=water)


def art(world, data, templates):
    def prepare(part):
        offset, size = part["vertices"]
        points = np.frombuffer(world.buf, "<f4", size // 4, offset).reshape(-1, 8)[:, :3]
        part["rest"] = rest_pose(points * part["local"][3])
        return part

    stock = {}
    for key, item in data["stock"].items():
        part = stock[key] = prepare(mesh(world, world.load(item["source"]), int(key)))
        if item["type"] != "PickUpScript":
            continue
        ref = data["opened"]
        opened = world.resolve(world.scene, SimpleNamespace(file_id=ref["m_FileID"], path_id=pid(ref)))
        verts, faces, groups = geometry(opened.read())
        stock["opened"] = dict(part, vertices=world.add(verts.tobytes()),
                               indices=world.add(faces.tobytes()), groups=groups)

    hands = []
    for t in templates:
        source = world.load(t["source"])
        tr = source.objects[pid(t["StudentScript"]["LeftItemParent"])].read()
        parent = source.objects[tr.m_Father.path_id].read()
        hands.append(dict(joint=source.objects[parent.m_GameObject.path_id].read().m_Name,
                          pose=pose(tr)))
    from arcade_particles import emitter
    from school_props import transform
    water = world.scene.objects[data["water"]]
    spec = emitter(world, world.scene, water, {})
    stream = transform(world.scene, water.read().m_GameObject.path_id)
    return dict(stock=stock, hands=hands, stream=pose(stream), particle=water.path_id, particles={water.path_id: spec})
