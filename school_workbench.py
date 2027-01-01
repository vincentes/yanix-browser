"""Installed workbench and sound distraction prefabs for SchoolScene."""
from pathlib import Path
from school_props import pid,transform
from arcade import vector
from motion_length import duration as clip_duration


def read(root,level,records,school,libraries,locations,script_for,schema_for):
    import UnityPy
    def fields(kind):
        return next(r["fields"] for r in records.values() if r["type"]==kind)
    def script(obj):
        return obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)

    locations_out=[]
    groups=[]
    products=[]
    def parts(t):
        yield t.m_GameObject.path_id
        for child in t.m_Children:
            yield from parts(level.objects[child.path_id].read())
    for chemistry in (False,True):
        key=next(k for k,r in records.items() if r["type"]=="WorkbenchScript" and r["fields"]["Chemistry"]==chemistry)
        controller=records[key]["fields"]
        prompt=script(level.objects[pid(controller["Prompt"])])
        loc=locations[key]
        locations_out.append(dict(key=int(key),at=loc["at"],tid=loc["tid"],
            prompt={k:prompt[k] for k in ("ButtonActive","MinimumDistance","HideButton","Attack","Text","OffsetY")}))
        groups.extend(list(parts(transform(level,pid(go)))) if pid(go) else [] for go in controller["MaterialModel"])
        products.append([pid(go) for go in controller["OutcomeModel"]])
    for ids in groups:school["grid"].setdefault("eventObjects",[]).extend(ids)

    hero=fields("YandereScript")
    arc=fields("NewArcScript")
    drops=fields("InfoChanWindowScript")["Drops"]
    ref=drops[16]
    bank=ref["m_FileID"]
    external=[entry.path for entry in level.externals]
    def source(path):
        name=Path(path).name
        if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
        return libraries[name]
    src=source(external[bank-1])
    def resolve(v):
        if isinstance(v,list):return [resolve(x) for x in v]
        if isinstance(v,dict):
            if "m_PathID" in v:
                fid=v["m_FileID"]
                if pid(v):fid=external.index(src.externals[fid-1].path)+1 if fid else bank
                return dict(m_FileID=fid,m_PathID=pid(v))
            return {key:resolve(value) for key,value in v.items()}
        return v

    # Components on the root of each pooled prefab are live script instances.
    # Child meshes do not require VM slots and stay in the lazy artwork packet.
    def prefab(gid):
        g=src.objects[gid].read()
        tid=g.m_Component[0].component.path_id
        t=src.objects[tid].read()
        d=dict(go=gid,t=tid,up=0,name=g.m_Name,layer=g.m_Layer,tag=g.m_Tag,
               active=int(g.m_IsActive),p=vector(t.m_LocalPosition),r=[*vector(t.m_LocalRotation),t.m_LocalRotation.w],
               s=vector(t.m_LocalScale),children=[],components=[],records={})
        for entry in g.m_Component[1:]:
            cid=entry.component.path_id
            obj=src.objects[cid]
            name=obj.type.name
            if name=='MonoBehaviour':
                name=script_for(obj).m_ClassName
                d["records"][cid]=resolve(script(obj))
            elif name in ("Rigidbody","SphereCollider","BoxCollider"):
                v=obj.read_typetree()
                d["records"][cid]={k:v[k] for k in ("m_Radius","m_UseGravity","m_Mass","m_Center","m_Size") if k in v}
            d["components"].append([cid,name,1])
        return [d]

    def component(nodes,name):
        return next(nodes[0]["records"][k] for k,c,_ in nodes[0]["components"] if c==name)
    names={"f02_prepareThrow_00","f02_obviousThrowIdle_00","f02_subtleThrowIdle_00","f02_throw_00","f02_subtleThrow_00"}
    supplies={}
    graphics={}
    for index in (0,13,14,16):
        pack=prefab(pid(drops[index]))
        pickup=component(pack,"PickUpScript")
        clip=hero["CarryAnims"][pickup["CarryAnimID"]]
        names.add(clip)
        info=supplies[index]=dict(pack=pack)
        art=graphics[index]=dict(pack=pack[0]["go"],clip=clip)
        if not pickup["SmokeBomb"]:
            shot=prefab(pid(component(pack,"MatchboxScript")["Match"]))
            info["shot"]=shot
            art["shot"]=shot[0]["go"]
            flash=pid(component(shot,"MatchScript")["Flash"])

    clouds={}
    for obj in src.objects.values():
        if obj.type.name!="MonoBehaviour" or getattr(script_for(obj),"m_ClassName","")!="SmokeBombScript":continue
        fields_cloud=script(obj)
        gid=pid(fields_cloud["m_GameObject"])
        go=src.objects[gid].read()
        components={src.objects[e.component.path_id].type.name:e.component.path_id for e in go.m_Component}
        sphere=components.get("SphereCollider")
        collider=src.objects[sphere or components["BoxCollider"]].read()
        t=src.objects[components["Transform"]].read()
        clouds[gid]=dict(script={k:v for k,v in fields_cloud.items() if isinstance(v,(int,float))},
            capacity=len(fields_cloud["Students"]),center=vector(collider.m_Center),scale=vector(t.m_LocalScale),
            radius=collider.m_Radius if sphere else 0,
            halfSize=[x*.5 for x in vector(collider.m_Size)] if not sphere else [0,0,0],
            particle=components["ParticleSystem"])

    lengths={}
    for ptr in level.objects[pid(hero["CharacterAnimation"])].read().m_Animations:
        if not ptr.path_id:continue
        asset=source(external[ptr.file_id-1]) if ptr.file_id else level
        clip=asset.objects[ptr.path_id]
        name=clip.peek_name()
        if name in names:
            lengths[name]=clip_duration(clip,scale=False)
    camera=level.objects[pid(controller["OutcomeCamera"])].read()
    fov=next(level.objects[e.component.path_id].read_typetree()["field of view"] for e in camera.m_Component
             if level.objects[e.component.path_id].type.name=="Camera")
    art=dict(animation=pid(hero["CharacterAnimation"]),clips=sorted(names),supplies=graphics,
             hands=school["hands"],groups=groups,source=external[bank-1],products=products,
             clouds=[v["particle"] for v in clouds.values()],fov=fov,flash=flash,arc=pid(arc["ArcParticles"]))
    shoulder=level.objects[pid(fields("ShoulderCameraScript")["ShoulderPOV"])].read()
    return dict(level=12,source=bank,supplies=supplies,clouds=clouds,benches=locations_out,
                shoulder=vector(shoulder.m_LocalPosition),lengths=lengths,art=art)


def art(root,meta):
    from school_cabinet_art import motion
    from school_props import mesh
    from arcade_particles import emitter
    from world import World

    world=World(root,12,mip_limit=512)
    source=world.load(meta["source"])
    def tree(src,gid):
        prop=mesh(world,src,gid)
        prop["children"]=[tree(src,src.objects[t.path_id].read().m_GameObject.path_id) for t in transform(src,gid).m_Children]
        return prop
    def effect(src,gid):
        group=src.objects[gid].read()
        for item in group.m_Component:
            obj=src.objects[item.component.path_id]
            if obj.type.name=="ParticleSystem":yield obj
        for child in transform(src,gid).m_Children:
            yield from effect(src,src.objects[child.path_id].read().m_GameObject.path_id)

    shapes={}
    cache={}
    for key,src,obj in (("flash",source,next(effect(source,meta["flash"]))),("arc",world.scene,world.scene.objects[meta["arc"]])):
        info=emitter(world,src,obj,cache)
        if info:
            shapes[obj.path_id]=info
            world.out[key]=obj.path_id
    trail=world.scene.objects[meta["arc"]].read_typetree()["TrailModule"]
    world.out["width"]=trail["widthOverTrail"]["scalar"]
    for idx in meta["clouds"]:
        info=emitter(world,source,source.objects[idx],cache)
        if info:shapes[idx]=info
    supplies={key:dict(pack=tree(source,v["pack"]),clip=v["clip"],shot=tree(source,v["shot"]) if "shot" in v else None)
              for key,v in meta["supplies"].items()}
    products=[[tree(world.scene,i) if i else None for i in group] for group in meta["products"]]
    world.out.update(motion=motion(world,meta["animation"],names=set(meta["clips"])),supplies=supplies,
                     products=products,hands=meta["hands"],fov=meta["fov"],particles=shapes)
    return world


if __name__=="__main__":
    import json,sys
    sys.stdout.buffer.write(art(Path(sys.argv[1]),json.load(sys.stdin)).packet())
