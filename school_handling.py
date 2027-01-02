"""Authored prompt data, movement and attachment points for fallen students."""
from pathlib import Path
from asset_io import asset_file
from motion_length import duration
from school import Coordinates, path_id
from world import flat, xyz


def ragdoll(source, fields):
    """Rigid body order differs by prefab. Match each shape and joint by owner."""
    def vector(value):
        return [value[key] for key in "xyz"]

    coords = Coordinates(source)
    bodies = [path_id(v) for v in fields["AllRigidbodies"]]
    colliders = {path_id(v) for v in fields["AllColliders"]}
    parts = []
    for key in bodies:
        rigid = source.objects[key].read_typetree()
        go = source.objects[path_id(rigid["m_GameObject"])].read()
        objects = [source.objects[v.component.path_id] for v in go.m_Component]
        collider = next(c for c in objects if c.path_id in colliders)
        shape = collider.read_typetree()
        item = dict(name=go.m_Name, mass=rigid["m_Mass"], angularDrag=rigid["m_AngularDamping"],
                    center=vector(shape["m_Center"]), bind=flat(coords.transform(objects[0].path_id)))
        if collider.type.name == "BoxCollider":
            item["size"] = vector(shape["m_Size"])
        else:
            item["radius"] = shape["m_Radius"]
            if collider.type.name == "CapsuleCollider":
                item.update(height=shape["m_Height"], axis=shape["m_Direction"])
        joint = next((c.read_typetree() for c in objects if c.type.name == "CharacterJoint"), None)
        if joint:
            limits = [joint["m_" + name + "Limit"]["limit"]
                      for name in ("LowTwist", "HighTwist", "Swing1", "Swing2")]
            item.update(parent=bodies.index(path_id(joint["m_ConnectedBody"])),
                        pivot=vector(joint["m_Anchor"]), twist=vector(joint["m_Axis"]),
                        swing=vector(joint["m_SwingAxis"]), limits=limits)
        parts.append(item)
    return dict(parts=parts, handles=[bodies.index(path_id(v)) for v in fields["Rigidbodies"]])


def read(root, level, records, school, libraries, locations, script_for, schema_for):
    def prompt(source, ref):
        obj = source.objects[path_id(ref)]
        fields = obj.read_typetree(nodes=schema_for(script_for(obj)), check_read=True)
        return {k: fields[k] for k in ("ButtonActive", "MinimumDistance", "HideButton", "Text", "OffsetY")}

    def local(source, ref):
        if not ref.file_id:
            return source
        name = Path(source.externals[ref.file_id-1].path).name
        if name not in libraries:
            libraries[name] = asset_file(root / name)
        return libraries[name]

    def clips(source, actor, wanted, release=None):
        animation = source.objects[path_id(actor["CharacterAnimation"])].read()
        found = {}
        for ref in animation.m_Animations:
            if ref.path_id:
                obj = local(source, ref).objects[ref.path_id]
                name = obj.peek_name()
                if name in wanted:
                    found[name] = duration(obj, scale=False)
                    if release is not None and name.endswith("rooftopDumped_00"):
                        curve = next(c for c in obj.read().m_PositionCurves if c.path == "PelvisRoot/Hips")
                        # StopCarrying releases the body at frame 40 of 30 fps.
                        start, end = [p for p in curve.curve.m_Curve if p.time <= 1.33334][-2:]
                        release["offset"] = xyz(end.value)
                        release["velocity"] = [(b-a)/(end.time-start.time) for a, b in zip(xyz(start.value), xyz(end.value))]
        return found

    def name(source, ref):
        go = source.objects[path_id(ref)].read().m_GameObject
        return source.objects[go.path_id].peek_name()

    hero = next(v["fields"] for v in records.values() if v["type"] == "YandereScript")
    motions = {"f02_dragIdle_00", "f02_dragIdle_02", "f02_dragWalk_01", "f02_carryLiftA_00",
               "f02_carryDisposeA_00", "f02_rooftopDumping_00", "f02_shovelDig_00", "f02_shovelBury_00"}
    motions.update(hero[key] for key in ("CarryIdleAnim", "CarryWalkAnim", "CarryRunAnim"))
    joint = level.objects[path_id(hero["RagdollDragger"])].read_typetree()
    joint_go = level.objects[path_id(joint["m_GameObject"])].read()
    origin = level.objects[joint_go.m_Component[0].component.path_id].read()
    for i, template in enumerate(school["templates"]):
        source = libraries[template["source"]]
        rag = template["RagdollScript"]
        wanted = {v for k, v in rag.items() if k.endswith("Anim")}
        wanted.update(("f02_lockerPose_00", "f02_hidden_00"))
        mass = sum(source.objects[path_id(v)].read_typetree()["m_Mass"] for v in rag["AllRigidbodies"])
        release = {}
        settings = template["handling"] = dict(mass=mass, release=release, skeleton=ragdoll(source, rag),
            prompt=prompt(source, rag["Prompt"]), limbs=[name(source, ref) for ref in rag["Limb"]],
            clips=clips(source, template["StudentScript"], wanted, release))
        if not i:
            settings["player"] = clips(level, hero, motions)

    coords = Coordinates(level)

    def parts(tid):
        node = level.objects[tid].read()
        ids = [node.m_GameObject.path_id]
        for child in node.m_Children:
            ids.extend(parts(child.path_id))
        return ids

    stations = {}
    manager = next(v["fields"] for v in records.values() if v["type"] == "ClubManagerScript")
    vats = [path_id(v) for v in manager["AcidVats"]][1:]
    for key, place in locations.items():
        if (not place["active"] and int(key) not in vats) or place["type"] not in (
            "BodyHidingLockerScript", "WoodChipperScript", "IncineratorScript", "GardenHoleScript",
            "RooftopCorpseDisposalScript", "ManholeScript", "DumpsterLidScript", "DumpsterHandleScript"
        ):
            continue
        fields = records[key]["fields"]
        entry = dict(at=place["at"], kind=place["type"], points={}, doors={})
        if int(key) in vats:
            entry["classic"] = vats.index(int(key))
        if place["type"] in ("GardenHoleScript", "RooftopCorpseDisposalScript"):
            import numpy as np
            shape = level.objects[path_id(fields["MyCollider"])].read()
            basis = coords.transform(place["tid"])
            center = basis @ np.array([*xyz(shape.m_Center), 1])
            if hasattr(shape, "m_Size"):
                extent = np.abs(basis[:3, :3]) @ np.array(xyz(shape.m_Size)) * .5
                entry["bounds"] = [(center[:3]-extent).tolist(), (center[:3]+extent).tolist()]
            else:
                entry["radius"] = shape.m_Radius * float(np.linalg.norm(basis[:3, 0]))
        if place["type"] == "ManholeScript":
            entry["cover"] = path_id(fields["m_GameObject"])
        if place["type"] == "GardenHoleScript":
            entry["soil"] = path_id(fields["m_GameObject"])
            entry["plants"] = path_id(fields["Carrots"])
        for field in ("Prompt", "BucketPrompt"):
            if path_id(fields.get(field)):
                entry[field] = prompt(level, fields[field])
        for field in ("DumpPoint", "BucketPoint", "DropSpot", "GrabSpot", "SlideLocation"):
            tid = path_id(fields.get(field))
            if tid:
                coords.point(tid)
                entry["points"][field] = coords.points[tid][:4]
        for field in ("LeftDoor", "RightDoor", "Door", "Hinge", "Slab", "Lid"):
            tid = path_id(fields.get(field))
            if not tid or level.objects[tid].type.name != "Transform":
                continue
            obj = level.objects[tid].read()
            entry["doors"][field] = dict(ids=parts(tid), pivot=flat(coords.transform(tid)),
                                        parent=flat(coords.transform(obj.m_Father.path_id)),
                                        position=xyz(obj.m_LocalPosition), scale=xyz(obj.m_LocalScale))
        stations[key] = entry
    # These pivots carry child renderers from the streamed campus. Keep
    # their original coordinates for the reset pose and for late cells.
    fixtures = {}
    def pivot(tid):
        coords.point(tid)
        fixtures[tid] = dict(ids=parts(tid), at=coords.points[tid][:4])
    for tid in (108983, 192093, 192117, 176065, 163836, 173609, 156502,
                107130, 124174, 107396, 165488, 125053, 133817, 136470,
                191785, 191562, 126312, 183830, 134766, 140943, 165701):
        pivot(tid)
    grid = school["grid"]
    # The box has a second shape, sharing its original material and pose.
    box = records["277079"]["fields"]
    fixtures[134766]["alternate"] = 277079
    grid["closedBox"] = dict(go=fixtures[134766]["ids"][0], id=277079, mesh=box["ClosedMesh"])

    # The concert is a temporary 1989 setup. Its props follow independent
    # switches even when one transform lives under the stage root.
    stage = (116306, 208163, 196187, 157166, 131216)
    for tid in (*stage, 191536):
        pivot(tid)
        if tid in stage:
            fixtures[tid]["hidden"] = True
            if tid != 131216:
                grid["eraObjects"][fixtures[tid]["ids"][0]] = 2
    children = {i for tid in stage[1:] for i in fixtures[tid]["ids"]}
    fixtures[116306]["ids"] = [i for i in fixtures[116306]["ids"] if i not in children]
    grid["stageObjects"] = sorted({i for tid in stage for i in fixtures[tid]["ids"]})
    grid.setdefault("eventObjects", []).extend(grid["stageObjects"])
    interactions = {}
    for key, place in locations.items():
        if place["type"] not in ("PillowScript", "FreezerKillScript", "IronMaidenScript", "DisplayCaseScript", "CabinetDoorScript"):
            continue
        fields = records[key]["fields"]
        entry = dict(at=place["at"], panels=[])
        for name in ("YandereSpot", "VictimSpot", "BreakSpot"):
            tid = path_id(fields.get(name))
            if tid:
                coords.point(tid)
                entry[name] = coords.points[tid][:4]
        doors = fields.get("Door", [])
        tids = [path_id(ref) for ref in (doors if isinstance(doors, list) else [doors])]
        if place["type"] == "CabinetDoorScript":
            tids = [place["tid"]]
        for tid in tids:
            node = level.objects[tid].read()
            pivot(tid)
            fixtures[tid].update(pivot=flat(coords.transform(tid)),
                                 parent=flat(coords.transform(node.m_Father.path_id)),
                                 position=xyz(node.m_LocalPosition), scale=xyz(node.m_LocalScale))
            entry["panels"].append(tid)
        interactions[key] = entry
    school["grid"]["movingObjects"] = sorted({i for part in fixtures.values() for i in part["ids"]})
    # Moving a pickup across a streaming boundary must not remove its mesh.
    # These pickups share one small cell, independent of the room tiles.
    school["grid"]["portableObjects"] = sorted({i for place in locations.values()
        if place["type"] == "PickUpScript" and place["tid"] in fixtures
        for i in fixtures[place["tid"]]["ids"]})
    # Each station has a second mesh section for its crop. The planter
    # itself stays in the permanent scene, with the original colliders.
    plots = []
    for key, row in records.items():
        if row["type"] != "GrowStationScript" or not locations[str(key)]["active"]:
            continue
        fields = row["fields"]
        renderer = level.objects[path_id(fields["MyRenderer"])].read()
        plots.append(dict(id=int(key), go=renderer.m_GameObject.path_id, texture=fields["PlantTexture"]))
    grid["gardenPlots"] = plots
    import school_mecha
    mecha = school_mecha.attach(root, level, records, libraries, locations, script_for, schema_for, fixtures, grid)
    return dict(mecha=mecha, stations=stations, fixtures=fixtures, interactions=interactions, spring=joint["m_Spring"],
                tolerance=joint["m_Tolerance"], anchor=xyz(origin.m_LocalPosition))
