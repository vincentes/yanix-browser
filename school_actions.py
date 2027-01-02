"""Stream the installed school's matching action, reaction and movement tracks."""
import json
from pathlib import Path
import sys

from arcade_particles import emitter
from school_cabinet_art import motion
from world import World


def robot(world):
    # The workbench and walking models share their skeleton, skin and materials.
    # Only the workbench has the sleep clip, and its parent is scaled and rotated.
    from actors import Rig
    from school import Coordinates
    rig = Rig(world, world.scene, 267992)
    for renderer in (270011, 231592, 235931):
        rig.renderer(renderer)
    rig.bind_clips({"f02_properIdle_00", "f02_properWalk_00", "f02_robotKillA_00",
                    "f02_fallBack_00", "f02_sleuthTalk_00", "f02_sleuthTalk_01", "f02_sleuthTalk_02"})
    sleep = world.resolve(world.scene, rig.read(268150).m_Animation).read()
    rig.clips[sleep.m_Name] = rig.tracks(sleep)
    coords = Coordinates(world.scene)
    coords.point(129335)
    # The browser sets absolute positions for both instances.
    rig.bones[0][2:4] = [[0, 0, 0], [0, 0, 0, 1]]
    return dict(**rig.describe(), bench=coords.points[129335][:4], sleep=sleep.m_Name,
                head=rig.ids[107857], noShadow=True)


def shoe_pair(world, ref):
    from school_props import mesh, transform
    source = world.load(Path(world.scene.externals[ref["m_FileID"]-1].path).name)
    parts = []
    for child in transform(source, ref["m_PathID"]).m_Children:
        go = child.read().m_GameObject.path_id
        part = mesh(world, source, go)
        # The paper's reverse is the same quad. Our material draws both sides.
        part["note"] = source.objects[go].read().m_Name == "Note"
        parts.append(part)
    return parts


def build(path, settings):
    world = World(path, 12, mip_limit=512)
    hero = settings["player"]
    poses = []
    movement = {hero[k+"Anim"] for k in ("CrouchIdle", "CrouchWalk", "CrouchRun", "CrawlIdle", "CrawlWalk")}
    from school_struggle import player_clips
    movement.update(player_clips)
    movement.update(settings["templates"][0].get("helpAnimations",{}))
    grips = set(hero["ArmedAnims"] + hero["CarryAnims"])
    grips.update(("f02_reachForWeapon_00", "f02_phonePose_01", "f02_reachIntoWeaponBag_00"))
    grips.add("f02_mopping_00")
    movement.update(("f02_dipping_00", "f02_lockPickHigh_00", "f02_idleShort_00"))
    movement.update(("f02_poisoning_00", "f02_cauterize_00", "f02_roofPushA_00", "f02_fountainDrownA_00",
                     "f02_fanMurderA_00", "f02_sabotageAirUnit_00", "f02_dumpsterPull_00",
                     "f02_bookcasePush_00", "f02_flipChair_00", "f02_smotherA_00",
                     "f02_pushIntoIronMaiden_00_A", "f02_freezerMurder_A", "f02_breakGlassHigh_00", "f02_breakGlassLow_00"))
    movement.update(settings["templates"][0].get("handling", {}).get("player", {}))
    movement.update(grips)
    movement.update(("f02_shoveA_01","f02_sprayed_00","f02_tied_00"))
    from school_loss import MOTIONS
    movement.update(MOTIONS)
    movement.update(("f02_riding_00", "f02_dismember_00", "f02_chainsawDismember_00"))
    movement.update(("f02_disappointed_00","f02_whimper_00","f02_surprised_00"))
    movement.update("f02_giggle_0"+str(i) for i in range(1,4))
    movement.add("f02_removeGloves_00")
    movement.update(("f02_heavyWeightLift_00",hero["HeavyIdleAnim"],hero["HeavyWalkAnim"],hero["CarryRunAnim"]))
    movement.add("f02_evilLaugh_00")
    movement.update("f02_laugh_0"+str(i) for i in range(1,5))
    for i, (source, actor) in enumerate([(world.scene,hero)] + [
            (world.load(t["source"]), t["StudentScript"]) for t in settings["templates"]]):
        animation = actor["CharacterAnimation"]["m_PathID"]
        names = set() if i else movement.copy()
        role = "B" if i else "A"
        if i:
            names.update(settings["templates"][i-1].get("handling", {}).get("clips", {}))
        for ref in source.objects[animation].read().m_Animations:
            if not ref.path_id:
                continue
            obj = world.resolve(source, ref)
            name = obj.peek_name() if obj else None
            if name and name.endswith(("Sanity"+role+"_00", "Stealth"+role+"_00")):
                names.add(name)
        poses.append(motion(world, animation, source, names, keep_bind=grips if not i else ()))
    world.out["poses"] = poses
    world.out["robot"] = robot(world)
    template = settings["templates"][0]
    if template.get("partCover"):
        from school_props import mesh
        world.out["partCover"] = mesh(world, world.load(template["source"]), template["partCover"])
    from school_storage import build as storage
    if "book" in settings:
        world.out["storage"] = storage(world, hero, settings["book"])
    from school_vision import art
    world.out["vision"] = art(world, hero)
    from school_blood import materials
    world.out["pools"] = materials(world, settings["templates"][0]["blood"])
    blood = settings["effect"]
    source = world.load(Path(world.scene.externals[blood["m_FileID"]-1].path).name)
    cache = {}
    particles = world.out["particles"] = {}
    if "sign" in settings:
        from school_pool_sign import art as sign
        world.out["poolSign"] = sign(world, settings["sign"])
    if hero.get("ShoePair", {}).get("m_PathID"):
        world.out["roofShoes"] = shoe_pair(world, hero["ShoePair"])
    if "weight" in settings:
        from school_weight import art as weight
        world.out["weight"] = weight(world, settings["weight"])
    if "wear" in settings:
        from school_wear import art as wear
        world.out["wear"] = wear(world, settings["wear"], hero)
    if "vending" in settings:
        from school_snacks import art as snacks
        world.out["vending"] = snacks(world, settings["vending"], settings["templates"])
    def visit(game):
        for part in source.objects[game].read().m_Component:
            obj = source.objects[part.component.path_id]
            if obj.type.name == "Transform":
                for child in obj.read().m_Children:
                    visit(source.objects[child.path_id].read().m_GameObject.path_id)
            if obj.type.name == "ParticleSystem":
                info = emitter(world, source, obj, cache)
                if info:
                    particles[obj.path_id] = info
    visit(blood["m_PathID"])
    if settings.get("tools"):
        from school_equipment import build as equipment
        world.out["equipment"] = equipment(world, settings["tools"])
    return world


if __name__ == "__main__":
    sys.stdout.buffer.write(build(Path(sys.argv[1]),json.load(sys.stdin)).packet())
