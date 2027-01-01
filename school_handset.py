"""Bind the scene's lost phone, pickup prompt and movable desk target."""
from pathlib import Path
from school_props import pid,transform,mesh,texture
from school_sparring import pose


def read(root,level,records,school,libraries,script_for,schema_for):
    from school_props import event_motions

    def fields(name):
        return next(r["fields"] for r in records.values() if r["type"]==name)

    def prompt(ref):
        obj=level.objects[pid(ref)]
        settings=obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)
        return {k:settings[k] for k in ("ButtonActive","MinimumDistance","HideButton","Attack","Text","OffsetY")}

    phone=fields("RivalPhoneScript")
    desk=records[str(pid(fields("StudentManagerScript")["StolenPhoneSpot"]))]["fields"]
    child=level.objects[pid(phone["MyRenderer"])].read().m_GameObject.path_id
    school["grid"].setdefault("eventObjects",[]).append(child)
    cast=school["templates"][0]
    owner=cast["StudentScript"]
    costumes=cast["CosmeticScript"]
    src=libraries[cast["source"]]
    names={owner["SearchPatrolAnim"],owner["DiscoverPhoneAnim"],"f02_losingPhone_00"}
    durations=event_motions(root,cast,libraries,names)
    return dict(level=12,source=0,phone=pose(transform(level,pid(phone["m_GameObject"]))),
                target=pose(transform(level,pid(desk["m_GameObject"]))),place=pose(level.objects[pid(desk["PhoneSpot"])].read()),
                pickup=prompt(phone["Prompt"]),drop=prompt(desk["Prompt"]),motions=durations,
                art=dict(id=child,source=src.name,skins=costumes["SmartphoneTextures"]))


def art(root,meta):
    from world import World
    world=World(root,12,mip_limit=512)
    source=world.load(meta["source"])
    world.out.update(body=mesh(world,world.scene,meta["id"]),
                     skins=[texture(world,source,t) if pid(t) else None for t in meta["skins"]])
    return world


if __name__=="__main__":
    import json,sys
    sys.stdout.buffer.write(art(Path(sys.argv[1]),json.load(sys.stdin)).packet())
