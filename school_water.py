"""Read campus water props, attachment points and the door spill collider."""
from pathlib import Path
from school_props import pid,transform,mesh,event_motions
from school_sparring import pose


def read(root,level,records,school,libraries,locations,script_for,schema_for):
    import UnityPy

    def fields(name):
        return next(r["fields"] for r in records.values() if r["type"]==name)

    def prompt(ref):
        obj=level.objects[pid(ref)]
        settings=obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)
        return {k:settings[k] for k in ("ButtonActive","MinimumDistance","HideButton","Attack","Text","OffsetY")}

    buckets=[]
    sinks=[]
    doors=[]
    for key,place in locations.items():
        if place["type"] not in {"BucketScript","SinkScript","DoorScript"} or not place["active"]:continue
        obj=records[key]["fields"]
        record=dict(key=int(key),tid=place["tid"],at=place["at"])
        if place["type"]=="DoorScript":
            if obj["NoTrap"] or not obj["Swinging"] or len(obj["Doors"])!=2:continue
            doors.append(record)
        elif place["type"]=="SinkScript":
            sinks.append(record)
        else:
            item=pid(obj["PickUp"])
            record["item"]=item
            record["ids"]=school["props"][str(item)]["ids"]
            buckets.append(record)
        record["prompt"]=prompt(obj["Prompt"])
    first=records[str(buckets[0]["key"])]["fields"]
    def go(i):
        return level.objects[pid(i)].read().m_GameObject.path_id
    body=next(i for i in buckets[0]["ids"] if level.objects[i].peek_name()=="BucketMesh")
    motion=[event_motions(root,t,libraries,{t["StudentScript"][k] for k in ("SplashedAnim","DodgeAnim")})
            for t in school["templates"]]
    hero=fields("YandereScript")
    pickup=records[str(buckets[0]["item"])]["fields"]
    asset=first["SpillEffect"]
    key=Path(level.externals[asset["m_FileID"]-1].path).name
    if key not in libraries:libraries[key]=UnityPy.load(str(root/key)).file
    scene=libraries[key]
    for c in scene.objects[pid(asset)].read().m_Component:
        obj=scene.objects[c.component.path_id]
        if obj.type.name!="MonoBehaviour":continue
        control=script_for(obj)
        if control and control.m_ClassName=="SM_destroyThisTimed":
            lifetime=obj.read_typetree(nodes=schema_for(control),check_read=True)["destroyTime"]
    for t in transform(scene,pid(asset)).m_Children:
        child=scene.objects[t.path_id].read()
        game=scene.objects[child.m_GameObject.path_id].read()
        if not game.m_IsActive:continue
        for c in game.m_Component:
            o=scene.objects[c.component.path_id]
            if o.type.name!="MonoBehaviour":continue
            control=script_for(o)
            if control and control.m_ClassName=="LiquidColliderScript":
                collider=o.read_typetree(nodes=schema_for(control),check_read=True)
                hit=pose(child)
    from school_cleanup_art import cleaning
    targets,tools,dip=cleaning(root,level,records,school,libraries,locations,prompt,first,hero)
    return dict(level=12,source=0,buckets=buckets,sinks=sinks,doors=doors,motion=motion,
                cleaning=targets,dipping=dip,
                life=lifetime,hit=hit,shape={k:collider[k] for k in ("Static","Bucket","Brown","Blood","Gas")},
                art=dict(cleaning=tools,body=body,water=go(first["Water"]),animation=pid(hero["CharacterAnimation"]),
                         source=key,spill=pid(asset),splash=pid(collider["Splash"]),
                         clip=hero["CarryAnims"][pickup["CarryAnimID"]],hand=school["hands"][int(pickup["LeftHand"])]))


def art(root,meta):
    from world import World
    from school_cabinet_art import motion
    world=World(root,12,mip_limit=512)
    world.out.update(body=mesh(world,world.scene,meta["body"]),
                     water=mesh(world,world.scene,meta["water"]),
                     motion=motion(world,meta["animation"],names={meta["clip"]}),
                     clip=meta["clip"],hand=meta["hand"])
    from arcade_particles import emitter
    scene=world.load(meta["source"])
    particles={};cache={}
    for kind in ("spill","splash"):
        ids=world.out[kind]=[]
        for ref in scene.objects[meta[kind]].read().m_Component:
            obj=scene.objects[ref.component.path_id]
            if obj.type.name!="ParticleSystem":continue
            spec=emitter(world,scene,obj,cache)
            if spec:
                particles[obj.path_id]=spec
                ids.append(obj.path_id)
    from school_cleanup_art import cleaning_art
    world.out["cleaning"]=cleaning_art(world,scene,meta["cleaning"],particles,cache)
    world.out["particles"]=particles
    return world


if __name__=="__main__":
    import json,sys
    sys.stdout.buffer.write(art(Path(sys.argv[1]),json.load(sys.stdin)).packet())
