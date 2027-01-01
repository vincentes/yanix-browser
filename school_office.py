"""Office staff, props and animation cues from the installed school scene."""
import json
from pathlib import Path
import sys

from asset_io import asset_file
from motion_length import duration


def describe(root, level, controllers, coords, eras):
    script = next(row["fields"] for row in controllers.values() if row["type"] == "HeadmasterScript")
    for key in ("Laptop", "Trashcan"):
        eras[script[key]["m_PathID"]] = 1
    eras[script["EightiesPaper"]["m_PathID"]] = 2
    # These two hierarchies are drawn by their animated rigs.
    eras[script["m_GameObject"]["m_PathID"]] = 0
    chair = script["Chair"]["m_PathID"]
    eras[level.objects[chair].read().m_GameObject.path_id] = 0
    coords.point(chair)
    anim = level.objects[script["MyAnimation"]["m_PathID"]].read()
    libraries, clips = {0: level}, {}
    for ptr in anim.m_Animations:
        if not ptr.path_id:
            continue
        if ptr.file_id not in libraries:
            name = Path(level.externals[ptr.file_id - 1].path).name
            libraries[ptr.file_id] = asset_file(root / name)
        clip = libraries[ptr.file_id].objects[ptr.path_id]
        clips[clip.peek_name()] = duration(clip)
    return dict(clips=clips, chair=coords.points[chair][:3],
                seat=level.objects[chair].read().m_LocalPosition.z)


def build(root, script):
    from actors import Rig, components
    from school_aftermath import Stage
    from story_cast import attach_outfit

    world = Stage(root, 12, mip_limit=512)
    scene = world.scene
    def parts(go):
        return components(scene, scene.objects[go["m_PathID"]].read().m_Component[0].component.deref().read())

    def furniture(t):
        node = scene.objects[t].read()
        obj = scene.objects[node.m_GameObject.path_id].read()
        for part in obj.m_Component:
            if part.component.deref().type.name == "MeshRenderer":
                chair.renderer(part.component.path_id)
        for child in node.m_Children:
            furniture(child.path_id)

    chair = Rig(world, scene, script["Chair"]["m_PathID"])
    furniture(chair.origin)
    chair.bones[0][2] = [0, 0, 0]
    world.out["chair"] = chair.describe()
    for old in (False, True):
        rig = Rig(world, scene, script["MyAnimation"]["m_PathID"])
        rig.bones[0][2] = [0, 0, 0]
        if old:
            # The young outfit sits on a donor skeleton. Match its bones to
            # the active rig in the same order as RiggedAccessoryAttacher.
            donor = 271276
            attach_outfit(rig, [donor])
            rig.renderer(donor, overrides={11: 100})
            rig.renderer(parts(script["Pen"])["MeshRenderer"])
        else:
            for ref in script["OriginalMesh"][1:]:
                mesh = parts(ref)
                rig.renderer(mesh.get("SkinnedMeshRenderer") or mesh["MeshRenderer"])
        tazer = len(rig.renderers)
        rig.renderer(parts(script["Tazer"])["MeshRenderer"])
        jaw = rig.joint(script["Jaw"]["m_PathID"])
        head = rig.joint(script["Head"]["m_PathID"])
        tip = rig.joint(script["TazerEffectTarget"]["m_PathID"])
        rig.bind_clips([world.resolve(scene, r).peek_name() for r in rig.animation.m_Animations if r.path_id])
        world.out["classic" if old else "modern"] = dict(**rig.describe(), jaw=jaw, head=head, tip=tip, tazer=tazer)
    from arcade_particles import emitter
    particles=world.out["particles"]={}
    prefab=script["LightningEffect"]
    bank=world.load(Path(scene.externals[prefab["m_FileID"]-1].path).name)
    cache={}
    def effects(game):
        for part in bank.objects[game].read().m_Component:
            obj=bank.objects[part.component.path_id]
            if obj.type.name=="Transform":
                for child in obj.read().m_Children:
                    effects(bank.objects[child.path_id].read().m_GameObject.path_id)
            if obj.type.name=="ParticleSystem":
                info=emitter(world,bank,obj,cache)
                if info:particles[obj.path_id]=info
    effects(prefab["m_PathID"])
    return world.packet()


if __name__ == "__main__":
    sys.stdout.buffer.write(build(Path(sys.argv[1]), json.load(sys.stdin)))
