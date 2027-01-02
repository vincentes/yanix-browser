"""Attach the school's optional vehicle, locked cover and authored key locations."""
from pathlib import Path

import numpy as np

from asset_io import asset_file
from school import Coordinates, path_id


def attach(root, level, records, libraries, locations, script_for, schema_for, fixtures, grid):
    def find(name):
        return next(int(k) for k, row in records.items() if row["type"] == name)

    def fields(key):
        return records[str(key)]["fields"]

    def owner(tid):
        return level.objects[tid].read().m_GameObject.path_id

    def transform(go):
        return level.objects[go].read().m_Component[0].component.path_id

    def children(go):
        return level.objects[transform(go)].read().m_Children

    coords = Coordinates(level)
    moving = set(grid["movingObjects"])
    portable = set(grid["portableObjects"])
    events = set(grid.get("eventObjects", ()))

    def fixture(tid, *, hidden=False, mobile=False, extra=()):
        coords.point(tid)
        ids = [owner(tid), *extra]
        fixtures[tid] = dict(ids=ids, at=coords.points[tid][:4], hidden=hidden)
        moving.update(ids)
        if mobile:
            portable.update(ids)
        if hidden:
            events.update(ids)
        return tid

    def local_point(tid):
        matrix = reference @ coords.transform(tid)
        return np.round(matrix[:3, 3], 5).tolist()

    def site(key):
        place = locations[str(key)]
        prompt = level.objects[path_id(fields(key)["Prompt"])]
        params = prompt.read_typetree(nodes=schema_for(script_for(prompt)), check_read=True)
        return dict(id=key, tid=place["tid"], at=place["at"], label=params["Text"][0].strip(),
                    distance=params["MinimumDistance"])

    console = find("ConsoleLogScript")
    debug = path_id(fields(console)["debug"])
    key_group = path_id(fields(debug)["Keys"])
    # Export the initially hidden holders. The original modern-mode
    # controller decides when the keys first appear and which remain.
    grid["eraObjects"][key_group] = 1
    key_nodes = {node.path_id for node in children(key_group)}
    keys = []
    for key, place in locations.items():
        if place["type"] != "CollectibleScript" or place["tid"] not in key_nodes:
            continue
        key = int(key)
        data = site(key)
        fixture(data["tid"], hidden=True)
        grid["eraObjects"][owner(data["tid"])] = 1
        # The tiny key meshes have a low pivot. Point the prompt at their authored marker.
        marker = children(owner(data["tid"]))[0].path_id
        coords.point(marker)
        data["target"] = coords.points[marker][:3]
        keys.append(data)

    lock = find("ChainScript")
    tarp = path_id(fields(lock)["Tarp"])
    vehicle = path_id(fields(tarp)["Mecha"])
    controller = fields(vehicle)
    chains = [fixture(transform(path_id(v))) for v in fields(lock)["Chains"] if path_id(v)]
    fixture(locations[str(tarp)]["tid"])
    tid = locations[str(vehicle)]["tid"]
    reference = np.linalg.inv(coords.transform(tid))
    wheels = [fixture(path_id(w), mobile=True) for w in controller["Wheels"]]
    body_ids = [owner(node.path_id) for node in children(owner(tid))
                if node.path_id not in wheels and any(c.component.type.name == "MeshRenderer"
                   for c in level.objects[owner(node.path_id)].read().m_Component)]
    fixture(tid, mobile=True, extra=body_ids)
    crusher = find("StudentCrusherScript")
    trigger_tid = locations[str(crusher)]["tid"]
    trigger_go = level.objects[owner(trigger_tid)].read()
    shape = next(level.objects[c.component.path_id].read() for c in trigger_go.m_Component
                 if c.component.type.name == "BoxCollider")
    basis = reference @ coords.transform(trigger_tid)
    half = np.abs(basis[:3, :3]) @ np.array([shape.m_Size.x, shape.m_Size.y, shape.m_Size.z]) * .5
    center = basis @ np.array([shape.m_Center.x, shape.m_Center.y, shape.m_Center.z, 1])

    def projectile(ref):
        name = Path(level.externals[ref["m_FileID"] - 1].path).name
        if name not in libraries:
            libraries[name] = asset_file(root / name)
        source = libraries[name]
        go = source.objects[ref["m_PathID"]].read()
        data = {}
        for c in go.m_Component:
            obj = source.objects[c.component.path_id]
            if obj.type.name == "SphereCollider":
                data["radius"] = obj.read().m_Radius
            elif obj.type.name == "Rigidbody":
                data["mass"] = obj.read().m_Mass
            elif obj.type.name == "MonoBehaviour":
                script = script_for(obj)
                if script.m_ClassName == "SM_destroyThisTimed":
                    data["life"] = obj.read_typetree(nodes=schema_for(script), check_read=True)["destroyTime"]
                elif script.m_ClassName == "FalconPunchScript":
                    desc = obj.read_typetree(nodes=schema_for(script), check_read=True)
                    data["controller"] = {k: v for k, v in desc.items() if isinstance(v, (int, float))}
        return data

    grid.update(movingObjects=sorted(moving), portableObjects=sorted(portable), eventObjects=sorted(events))
    return dict(console=console, debug=debug, keys=keys, lock=site(lock), chains=chains,
                tarp=site(tarp), vehicle=site(vehicle),
                wheels=[dict(tid=i, local=local_point(i)) for i in wheels],
                crusher=crusher, center=np.round(center[:3], 5).tolist(), half=np.round(half, 5).tolist(),
                offsets=[local_point(path_id(i)) for i in controller["SpawnPoints"] if path_id(i)],
                shells=[projectile(controller[k]) for k in ("MechaShell", "DestructiveShell")])
