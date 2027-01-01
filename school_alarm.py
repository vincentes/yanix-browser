"""Retrieve the rival's Thursday handset and alarm prompt."""
from school_props import pid,transform,mesh,texture
from school_sparring import pose


def read(level,records,school,libraries,script_for,schema_for):
    def controller(name):
        return next(r["fields"] for r in records.values() if r["type"]==name)
    selector=controller("PhoneMinigameScript")
    event=controller("OsanaThursdayAfterClassEventScript")
    body=school["templates"][0]
    rival=body["StudentScript"]
    cosmetic=body["CosmeticScript"]
    source=libraries[body['source']]
    phone=pid(rival['SmartPhone'])
    screen=source.objects[pid(rival['SmartPhoneScreen'])].read().m_GameObject.path_id
    charm=pid(cosmetic['PhoneCharms'][event['RivalID']])
    pivot=source.objects[transform(source,charm).m_Father.path_id].read()
    ref=level.objects[pid(selector["Prompt"])]
    prompt=ref.read_typetree(nodes=schema_for(script_for(ref)),check_read=True)
    camera=level.objects[pid(controller("YandereScript")["MainCamera"])].read()
    return dict(level=12,source=0,at=pose(transform(level,pid(prompt["m_GameObject"])))[1],
        prompt={k:prompt[k] for k in ("ButtonActive","MinimumDistance","HideButton","Attack","Text","OffsetY")},
        phone=pose(transform(source,phone)),location=pose(level.objects[pid(event["Location"])].read()),
        fov=camera.field_of_view,near=camera.near_clip_plane,
        art=dict(source=source.name,body=phone,screen=screen,charm=charm,pivot=pose(pivot),
                 case=cosmetic['SmartphoneTextures'][event['RivalID']],off=selector["AlarmOff"]))


def art(root,meta):
    from world import World
    world=World(root,12,mip_limit=1024)
    src=world.load(meta["source"])
    world.out.update(body=mesh(world,src,meta['body']),screen=mesh(world,src,meta["screen"]),
                     pivot=meta["pivot"],charm=mesh(world,src,meta["charm"]),
                     case=texture(world,src,meta['case']),off=texture(world,world.scene,meta["off"]))
    return world


if __name__=="__main__":
    import json,sys
    from pathlib import Path
    sys.stdout.buffer.write(art(Path(sys.argv[1]),json.load(sys.stdin)).packet())
