"""Installed sound triggers and the portable radio, with no recording data."""
from pathlib import Path
from school_props import pid,transform


def hearing_clips(template):
    actor=template["StudentScript"]
    names={actor[k] for k in ("RadioAnim","LeanAnim","SprintAnim","RunAnim","WalkAnim","IdleAnim")}
    if actor["Male"]:names.update(("heardSuspiciousNoise_00","lookLeftRight_00","runStink_00"))
    else:names.update(("f02_heardSuspiciousNoise_03","f02_lookLeftRight_00","f02_runStink_00","f02_stinkBombReact_00"))
    return sorted(names-{""})


def read(root,level,records,school,libraries,locations,script_for,schema_for):
    import UnityPy
    from actors import xyz

    def source(name):
        if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
        return libraries[name]

    def fields(name):
        return next(r["fields"] for r in records.values() if r["type"]==name)

    def script(obj):
        return obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)

    def trigger(ref):
        src=source(Path(level.externals[ref["m_FileID"]-1].path).name)
        game=src.objects[pid(ref)].read()
        parts={src.objects[c.component.path_id].type.name:src.objects[c.component.path_id] for c in game.m_Component}
        box=parts["BoxCollider"].read()
        raw=script(parts["MonoBehaviour"])
        # Prefab references have a private file ID namespace. Resolve clips
        # in the scene's namespace so the real Update method can choose
        # the original gender, character and alarm-specific recording.
        def scene_ref(clip):
            fid, key = clip["m_FileID"], pid(clip)
            if not key:return {"m_FileID":0,"m_PathID":0}
            asset = Path(src.externals[fid-1].path).name if fid else src.name
            slot = next((i for i,v in enumerate(level.externals,1) if Path(v.path).name==asset),0)
            return {"m_FileID":slot,"m_PathID":key if slot else 0}
        voices={k:[scene_ref(v) for v in row] for k,row in raw.items() if k.endswith("Screams")}
        values={k:v for k,v in raw.items() if isinstance(v,(bool,int,float)) and not k.startswith("m_")}
        return dict(scale=xyz(parts["Transform"].read().m_LocalScale),size=xyz(box.m_Size),
                    center=xyz(box.m_Center),values=values,voices=voices,marker=pid(raw["EmptyGameObject"]) if "EmptyGameObject" in raw else 0)

    hero=fields("YandereScript")
    colliders=[]
    for role in school["templates"]:
        src=source(role["source"])
        actor=role["StudentScript"]
        body=src.objects[pid(actor["MyController"])].read()
        colliders.append(dict(center=xyz(body.m_Center),height=body.m_Height,radius=body.m_Radius,skin=body.m_SkinWidth))
    radio_key=next(k for k,r in records.items() if r["type"]=="RadioScript" and not r["fields"]["Delinquent"])
    radio=records[radio_key]["fields"]
    loc=locations[radio_key]
    key=next(k for k,r in records.items() if r["type"]=="PickUpScript" and r["fields"]["m_GameObject"]==radio["m_GameObject"])
    pickup=records[key]["fields"]
    handle=script(level.objects[pid(radio["Prompt"])])
    info=dict(key=int(radio_key),item=int(key),tid=loc["tid"],at=loc["at"],ids=school["props"][key]["ids"],
              prompt={k:handle[k] for k in ("ButtonActive","MinimumDistance","HideButton","Attack","Text","OffsetY")})
    art=dict(body=pid(radio["m_GameObject"]),notes=pid(radio["RadioNotes"]),on=radio["OnTexture"],
             off=radio["OffTexture"],retro=pickup["EightiesTexture"],retroMesh=pickup["EightiesMesh"],giggle=pid(hero["GiggleLines"]),
             animation=pid(hero["CharacterAnimation"]),clip=hero["CarryAnims"][pickup["CarryAnimID"]],
             hand=school["hands"][int(pickup["LeftHand"])])
    import school_rummage
    desk=school_rummage.read(level,records,locations,script)
    art["papers"]=desk["papers"]
    return dict(level=12,source=0,radio=info,rummage=desk,art=art,colliders=colliders,
                giggle=trigger(hero["GiggleDisc"]),alarm=trigger(hero["AlarmDisc"]))


def art(root,meta):
    from types import SimpleNamespace
    from arcade_particles import emitter
    from school_cabinet_art import motion
    from school_props import mesh,texture
    from school_sparring import pose
    from world import World,geometry

    world=World(root,12,mip_limit=512)
    src=world.scene
    body=mesh(world,src,meta["body"])
    retro=dict(body)
    ref=meta["retroMesh"]
    if pid(ref):
        obj=world.resolve(src,SimpleNamespace(file_id=ref["m_FileID"],path_id=pid(ref)))
        v,i,g=geometry(obj.read())
        retro.update(vertices=world.add(v.tobytes()),indices=world.add(i.tobytes()),groups=g)
    shapes={}
    cache={}
    radio=src.objects[meta["notes"]].read()
    notes=next(c.component.path_id for c in radio.m_Component if src.objects[c.component.path_id].type.name=="ParticleSystem")
    for key,component in (("notes",notes),("giggle",meta["giggle"])):
        obj=src.objects[component]
        value=emitter(world,src,obj,cache)
        if value:
            game=obj.read().m_GameObject.path_id
            world.out[key]=dict(id=component,pose=pose(transform(src,game)))
            shapes[component]=value
    import school_rummage
    school_rummage.artwork(world,meta["papers"])
    world.out.update(body=body,retro=retro,particles=shapes,clip=meta["clip"],hand=meta["hand"],
                     skins={key:texture(world,src,meta[key]) for key in ("on","off","retro")},
                     motion=motion(world,meta["animation"],names={meta["clip"],"f02_rummage_00"}))
    return world


if __name__=="__main__":
    import json,sys
    sys.stdout.buffer.write(art(Path(sys.argv[1]),json.load(sys.stdin)).packet())
