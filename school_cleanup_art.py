"""Bucket-side controls and renderer data from the same school objects."""
from pathlib import Path

from motion_length import duration
from school_props import mesh, pid, transform
from school_sparring import pose
from world import xyz


def cleaning(root, level, records, school, libraries, locations, prompt, bucket, hero):
    def game(ref):
        return level.objects[pid(ref)].read().m_GameObject.path_id

    pickups = {pid(r["fields"]["m_GameObject"]): int(k)
               for k, r in records.items() if r["type"] == "PickUpScript"}
    art = dict(bucketSpark=pid(bucket["Sparkles"]), left=school["hands"][1],
               fluids={key: game(bucket[key]) for key in ("Blood", "Gas", "Brown")}, tools={})
    targets = []
    for key, place in locations.items():
        kind = place["type"]
        if not place["active"] or "Tutorial" in place["name"]:
            continue
        if kind not in ("MopScript", "PickUpScript", "FoldedUniformScript", "BloodCleanerScript", "WashingMachineScript"):
            continue
        fields = records[key]["fields"]
        go = pid(fields["m_GameObject"])
        entry = dict(key=int(key), kind=kind)
        if kind == "WashingMachineScript":
            if "washer" not in art:
                art["washer"] = {part: game(fields[part]) for part in ("Door", "Tumbler")}
            entry["ids"] = list(art["washer"].values())
        else:
            if kind == "PickUpScript":
                if not (fields["Bleach"] or fields["JerryCan"] or fields["BrownPaint"]):
                    continue
                model = "bleach" if fields["Bleach"] else "can" if fields["JerryCan"] else "paint"
            elif kind == "MopScript":
                model = "mop"
                if model not in art["tools"]:
                    hit = level.objects[pid(fields["HeadCollider"])].read()
                    art.update(mopSpark=pid(fields["Sparkles"]), center=xyz(hit.m_Center), size=xyz(hit.m_Size),
                               dip=pid(fields["Splash"]), head=game(fields["Head"]), blood=game(fields["Blood"]))
            elif kind == "FoldedUniformScript":
                model = "uniform"
                art["uniforms"] = [pid(v) for v in fields["Uniforms"]]
            else:
                model = "super" if fields["Super"] else "robot"
            item = pickups[go]
            data = school["props"][str(item)]
            art["tools"].setdefault(model, go)
            entry.update(item=item, ids=data["ids"], model=model)
            art.setdefault("pivots", {})[key] = data["pivot"]
        entry["prompt"] = prompt(fields["Prompt"])
        targets.append(entry)

    # Movable equipment has live trigger poses. A stale pole collider at
    # the starting point would block pickup rays and the follow camera.
    school["grid"]["movableCleanup"] = sorted({go for row in targets if "item" in row for go in row["ids"]})

    # Use the shipped clip, including when the player rig lives in another archive.
    animation = level.objects[pid(hero["CharacterAnimation"])].read()
    for ref in animation.m_Animations:
        if not ref.path_id:
            continue
        src = level
        if ref.file_id:
            name = Path(level.externals[ref.file_id - 1].path).name
            if name not in libraries:
                from asset_io import asset_file
                libraries[name] = asset_file(root / name)
            src = libraries[name]
        clip = src.objects[ref.path_id]
        if clip.peek_name() == "f02_dipping_00":
            return targets, art, duration(clip, scale=False)
    raise ValueError("Missing player dipping animation")


def cleaning_art(world, source, art, particles, cache):
    from arcade_particles import emitter
    scene = world.scene

    def branch(go):
        obj = mesh(world, scene, go)
        obj["name"] = scene.objects[go].peek_name()
        children = []
        for ref in transform(scene, go).m_Children:
            child = scene.objects[ref.path_id].read()
            if scene.objects[child.m_GameObject.path_id].peek_name() in ("Panel", "DoorOpener", "MopSparkles"):
                continue
            part = branch(child.m_GameObject.path_id)
            if "vertices" in part or part.get("children"):
                children.append(part)
        if children:
            obj["children"] = children
        return obj

    models = {key: art[key] for key in ("pivots", "center", "size", "head", "blood", "left", "uniforms")}
    models["tools"] = {key: branch(go) for key, go in art["tools"].items()}
    for section in ("washer", "fluids"):
        models[section] = {name: mesh(world, scene, go) for name, go in art[section].items()}
    for kind in ("mopSpark", "bucketSpark"):
        obj = scene.objects[art[kind]]
        spec = emitter(world, scene, obj, cache)
        if spec:
            particles[obj.path_id] = spec
            go = obj.read().m_GameObject.path_id
            models[kind] = [obj.path_id, pose(transform(scene, go))]
    dip = models["dip"] = []
    for part in source.objects[art["dip"]].read().m_Component:
        obj = source.objects[part.component.path_id]
        if obj.type.name == "ParticleSystem":
            spec = emitter(world, source, obj, cache)
            if spec:
                particles[obj.path_id] = spec
                dip.append(obj.path_id)
    return models
