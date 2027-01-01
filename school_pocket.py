"""Read the shed key prompt from each student's installed prefab."""
from pathlib import Path

from school_sparring import actor_motion,pose


def read(root,level,records,school,libraries,script_for,schema_for):
    import UnityPy
    def load(name):
        if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
        return libraries[name]
    def pid(v):return v['m_PathID']
    def resolve(scene,ref):
        if not ref.path_id:return None
        if ref.file_id:scene=load(Path(scene.externals[ref.file_id-1].path).name)
        return scene.objects.get(ref.path_id)
    def fields(obj):
        return obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)
    def controller(name):
        return next(r['fields'] for r in records.values() if r['type']==name)
    hero=controller("YandereScript")
    actors=[actor_motion(level,hero,{},{"f02_pickpocketing_00","f02_readyToFight_00"},resolve)]
    models=[]
    for template in school["templates"]:
        student=template["StudentScript"]
        source=load(template["source"])
        def transform(gid):
            return source.objects[source.objects[gid].read().m_Component[0].component.path_id].read()
        def bar(tr):
            go=source.objects[tr.m_GameObject.path_id].read()
            obj=next(source.objects[c.component.path_id] for c in go.m_Component
                     if source.objects[c.component.path_id].type.name=="MonoBehaviour")
            w=fields(obj)
            return dict(local=pose(tr),w=w['mWidth'],h=w['mHeight'],pivot=w['mPivot'],
                        color=list(w['mColor'].values()),fill=w['mType']==3)
        component=fields(source.objects[pid(student["PickPocket"])])
        prompt=fields(source.objects[pid(component["Prompt"])])
        spot=source.objects[pid(component["PickpocketSpot"])].read()
        handle=transform(pid(component["m_GameObject"]))
        keys=source.objects[handle.m_Father.path_id].read()
        special=transform(pid(component["Key"]))
        ring=source.objects[special.m_Father.path_id].read()
        panel=transform(pid(fields(source.objects[pid(component["PickpocketPanel"])])["m_GameObject"]))
        models.append(dict(source=source.name,chain=[pose(keys),pose(handle),pose(ring)],
              key=pid(component["Key"]),parts=[source.objects[r.path_id].read().m_GameObject.path_id for r in ring.m_Children],
              panel=pose(panel),widgets=[bar(source.objects[r.path_id].read()) for r in panel.m_Children]))
        prefix="" if student["Male"] else "f02_"
        clips={prefix+"thinking_00",student["LeanAnim"],student["IdleAnim"],prefix+"suspicious_00"}
        role=actor_motion(source,student,{},clips,resolve)
        role["spot"]=pose(spot)
        role["prompt"]={k:prompt[k] for k in ("ButtonActive","MinimumDistance","HideButton","Attack","Text","OffsetY")}
        role["id"]=component["ID"]
        actors.append(role)
    motions=[dict(source=p["source"],animation=p["animation"],names=[c[0] for c in p["clips"]]) for p in actors]
    manager=controller("StudentManagerScript")
    clubs=controller("ClubManagerScript")
    return dict(level=12,source=0,actors=actors,door=pid(manager["ShedDoor"]),lock=pid(clubs["Padlock"]),
                art=dict(models=models,actors=motions))


def art(root,meta):
    from world import World,geometry
    from school_cabinet_art import motion
    world=World(root,12,mip_limit=1024)
    scene=world.scene
    poses=[]
    for role in meta["actors"]:
        source=scene if role["source"]==scene.name else world.load(role["source"])
        poses.append(motion(world,role["animation"],source,set(role["names"])))
    world.out["poses"]=poses
    def model(src,gid,special):
        go=src.objects[gid].read()
        parts={src.objects[c.component.path_id].type.name:src.objects[c.component.path_id] for c in go.m_Component}
        mesh=world.resolve(src,parts["MeshFilter"].read().m_Mesh).read()
        renderer=parts["MeshRenderer"].read()
        verts,faces,groups=geometry(mesh)
        return dict(vertices=world.add(verts.tobytes()),indices=world.add(faces.tobytes()),
                    groups=groups,materials=[world.material(m,src) for m in renderer.m_Materials],
                    local=pose(parts["Transform"].read()),special=special)
    for item in meta["models"]:
        src=world.load(item["source"])
        item["parts"]=[model(src,gid,gid==item["key"]) for gid in item["parts"]]
    world.out["models"]=meta["models"]
    return world


if __name__=="__main__":
    import json,sys
    sys.stdout.buffer.write(art(Path(sys.argv[1]),json.load(sys.stdin)).packet())
