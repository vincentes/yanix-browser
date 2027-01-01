"""Friday's decoration activity, its camera, actors and event locations."""
from pathlib import Path
from school_props import pid,transform,mesh,texture
from school_sparring import pose,actor_motion


def read(root,level,records,school,libraries,script_for,schema_for):
    import UnityPy

    def load(name):
        if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
        return libraries[name]

    def resolve(scene,p):
        if not p.path_id:return None
        if p.file_id:scene=load(Path(scene.externals[p.file_id-1].path).name)
        return scene.objects.get(p.path_id)

    def controller(name):
        return next(r["fields"] for r in records.values() if r["type"]==name)

    def body(ref):
        return records[str(pid(ref))]["fields"]

    game=controller("VandalizeCakeMinigameScript")
    sabotage=body(game["Sabotage"])
    cake_event=body(controller("StudentManagerScript")["CakeEvent"])
    decoration=pid(sabotage["m_GameObject"])
    cake=level.objects[transform(level,decoration).m_Father.path_id].read()
    cake_id=cake.m_GameObject.path_id
    morning_id,morning=next((int(i),v["fields"]) for i,v in records.items()
        if v["type"]=="RivalMorningEventManagerScript" and pid(v["fields"]["ObjectToActivate"])==cake_id)
    events=[cake_event,body(sabotage["NormalEvent"]),body(sabotage["SabotagedEvent"])]
    refs=[morning["Epicenter"],*morning["Location"]]
    audio=[]
    names=[{"f02_Wednesday_2_TakePicture"},set(),set()]
    intro=morning["RivalName"]+morning["Weekday"]+"_1"
    names[1].add("f02_"+intro)
    names[2].add(intro)
    for event in events:
        for row in event["Instructions"]:
            refs.extend(row["Destination"])
            clip=row["Audio"]
            if pid(clip):
                archive=load(Path(level.externals[clip["m_FileID"]-1].path).name)
                audio.append([clip,archive.objects[pid(clip)].read().m_Length])
            for anim in row["Anim"]:
                if anim!="Walk":names[2 if event["CharIDs"][0]==1 else 1].add(anim)

    hero=controller("YandereScript")
    roles=[(level,hero,"Phone")]
    for template in school["templates"]:
        roles.append((load(template["source"]),template["StudentScript"],"SmartPhone"))
    actors=[]
    meshes=[]
    for i,(scene,actor,key) in enumerate(roles):
        phone=pid(actor[key])
        tr=transform(scene,phone)
        info=actor_motion(scene,actor,{"phoneAnchor":tr.m_Father.path_id},names[i],resolve)
        info["phone"]=pose(tr)
        actors.append(info)
        meshes.append(dict(source=scene.name,animation=info["animation"],names=sorted(names[i]),phone=phone))
    case=school["templates"][0]["CosmeticScript"]["SmartphoneTextures"][morning["RivalID"]]
    if pid(case):
        for m in meshes[:2]:m.update(case=case,skin=meshes[1]["source"])
    camera=level.objects[pid(hero["MainCamera"])].read()
    obj=level.objects[pid(game["Prompt"])]
    prompt=obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)
    holder=level.objects[pid(game["DollopParent"])].read()
    reticle=level.objects[pid(game["Reticle"])].read()
    prefab=game["Dollop"]
    art=dict(cake=cake_id,decoration=decoration,actors=meshes,cursor=reticle.m_GameObject.path_id,
             dollop=pid(prefab),source=Path(level.externals[prefab["m_FileID"]-1].path).name)
    return dict(level=12,source=prefab["m_FileID"],morning=morning_id,at=pose(cake)[1],
                transforms={pid(r):pose(level.objects[pid(r)].read()) for r in refs if pid(r)},
                audio=audio,actors=actors,art=art,game=pose(transform(level,pid(game["m_GameObject"]))),
                cursor=pose(reticle),holder=pose(holder),fov=camera.field_of_view,near=camera.near_clip_plane,
                prompt={k:prompt[k] for k in ("ButtonActive","MinimumDistance","HideButton","Attack","Text","OffsetY")})


def art(root,meta):
    from world import World
    from school_cabinet_art import motion
    world=World(root,12,mip_limit=1024)
    src=world.scene
    for key in ("cake","decoration","cursor"):world.out[key]=mesh(world,src,meta[key])
    world.out["dollop"]=mesh(world,world.load(meta["source"]),meta["dollop"])
    poses=[]
    for role in meta["actors"]:
        scene=src if role["source"]==src.name else world.load(role["source"])
        actor=dict(phone=mesh(world,scene,role["phone"]),
                   motion=motion(world,role["animation"],scene,set(role["names"])))
        if "case" in role:actor["case"]=texture(world,world.load(role["skin"]),role["case"])
        poses.append(actor)
    world.out["actors"]=poses
    return world


if __name__=="__main__":
    import json,sys
    sys.stdout.buffer.write(art(Path(sys.argv[1]),json.load(sys.stdin)).packet())
