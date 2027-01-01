"""Read the installed camera-layer arcade actors and effects."""
from pathlib import Path
from arcade import vector
from school_sparring import actor_motion,pose


def read(root,level,records,school,libraries,settings,script_for,schema_for):
    import UnityPy
    def pid(p):return p["m_PathID"]
    def load(name):
        if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
        return libraries[name]
    def resolve(scene,p):
        if not p.path_id:return None
        if p.file_id:scene=load(Path(scene.externals[p.file_id-1].path).name)
        return scene.objects.get(p.path_id)
    def fields(obj):
        return obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)
    def components(scene,gid):
        for c in scene.objects[gid].read().m_Component:
            obj=scene.objects[c.component.path_id]
            if obj.type.name!="MonoBehaviour":
                yield obj.type.name,obj
            else:
                script=script_for(obj)
                if script:yield script.m_ClassName,obj
    def transform(scene,gid):
        link=scene.objects[gid].read().m_Component[0].component
        return scene.objects[link.path_id]
    def library(ref):
        return load(Path(level.externals[ref['m_FileID']-1].path).name)
    def prefab(ref):
        scene=library(ref)
        members=dict(components(scene,pid(ref)))
        return dict(source=scene.name,go=pid(ref),duration=fields(members['SM_destroyThisTimed'])['destroyTime'])
    main=next(int(i) for i,r in records.items() if r['type']=='ARMiyukiScript' and not r['fields']['Student'])
    player=records[str(main)]['fields']
    enemy=next(r['fields'] for r in records.values() if r["type"]=="MiyukiEnemyScript")
    manager=next(r['fields'] for r in records.values() if r['type']=="StudentManagerScript")
    capsule=dict(components(level,pid(enemy["m_GameObject"])))["CapsuleCollider"].read()
    body=transform(level,pid(enemy["Enemy"])).read()
    eye=level.objects[body.m_Children[0].path_id].read()
    hero=transform(level,pid(player["m_GameObject"])).read()
    shot=player["Bullet"]
    package=library(shot)
    tag=package.objects[pid(shot)].read().m_Tag
    tags=next(o for o in settings.objects.values() if o.type.name=='TagManager').read_typetree()['tags']
    parts=dict(components(package,pid(shot)))
    speed=fields(parts["SM_moveThis"])
    bolt=dict(**prefab(shot),speed=[speed['translationSpeed'+n] for n in 'XYZ'],local=bool(speed['local']),
              size=parts['SphereCollider'].read().m_Radius,tag=tags[tag-20000])
    actors=[]
    for template in school["templates"]:
        student=template["StudentScript"]
        scene=load(template["source"])
        game=fields(scene.objects[pid(student["Miyuki"])])
        t=transform(scene,pid(game['m_GameObject']))
        motion=actor_motion(scene,student,{"launcher":t.path_id},{student['MiyukiAnim'],student['VictoryAnim']},resolve)
        motion["tip"]=pose(scene.objects[pid(game["BulletSpawnPoint"])].read())
        actors.append(motion)
    return dict(level=12,source=shot["m_FileID"],launcher=main,player=pose(hero),
                tip=pose(level.objects[pid(player['BulletSpawnPoint'])].read()),actors=actors,
                capsule=[vector(capsule.m_Center),capsule.m_Radius,capsule.m_Height],
                body=pose(body),eye=pose(eye),
                spawn=[pose(level.objects[pid(t)].read()) for t in enemy['SpawnPoints']],
                spots=[pose(level.objects[pid(t)].read()) for t in manager["MiyukiSpots"] if pid(t)],
                art=dict(models=[hero.m_GameObject.path_id,body.m_GameObject.path_id,eye.m_GameObject.path_id],
                         bullet=bolt,hit=prefab(enemy["HitEffect"]),burst=prefab(enemy["DeathEffect"])))


def art(root,meta):
    from world import World,geometry
    from arcade_particles import emitter,appearance
    world=World(root,12,mip_limit=1024)
    scene=world.scene
    def components(src,gid):
        return {src.objects[c.component.path_id].type.name:src.objects[c.component.path_id]
                for c in src.objects[gid].read().m_Component}
    def model(gid):
        objects=components(scene,gid)
        local=None
        if "MeshRenderer" not in objects:
            for ref in objects["Transform"].read().m_Children:
                child=scene.objects[ref.path_id].read()
                candidate=components(scene,child.m_GameObject.path_id)
                if "MeshRenderer" in candidate:
                    objects=candidate;local=pose(child)
                    break
        mesh=world.resolve(scene,objects["MeshFilter"].read().m_Mesh).read()
        renderer=objects["MeshRenderer"].read()
        v,i,groups=geometry(mesh)
        return dict(vertices=world.add(v.tobytes()),indices=world.add(i.tobytes()),
                    groups=groups,materials=[world.material(m) for m in renderer.m_Materials],local=local)
    world.out["models"]=[model(gid) for gid in meta["models"]]
    particles={};types={};cache={}
    def visit(src,gid,ids):
        objects=components(src,gid)
        if "ParticleSystem" in objects:
            item=objects["ParticleSystem"]
            info=emitter(world,src,item,cache)
            if info:
                particles[item.path_id]=info;ids.append(item.path_id)
        if "TrailRenderer" in objects:
            item=objects["TrailRenderer"]
            trail=item.read()
            material=appearance(world,src,trail.m_Materials[0],cache)
            if material:
                params=item.read_typetree().get('m_Parameters',{})
                gradient=params['colorGradient']
                def stops(kind,count,channels):
                    return [[gradient[f"{kind}time{i}"]/65535,*[gradient[f"key{i}"][c] for c in channels]]
                            for i in range(count)]
                colors=[stops('c',gradient['m_NumColorKeys'],'rgb'),stops('a',gradient['m_NumAlphaKeys'],'a')]
                width=[[k["time"],k["value"]*params["widthMultiplier"]] for k in params["widthCurve"]["m_Curve"]]
                world.out["trail"]=dict(**material,duration=trail.m_Time,width=width,colors=colors,
                                        speed=meta["bullet"]["speed"])
        for ref in objects["Transform"].read().m_Children:
            visit(src,src.objects[ref.path_id].read().m_GameObject.path_id,ids)
    for label in ("bullet","hit","burst"):
        record=meta[label];types[label]=[]
        visit(world.load(record["source"]),record["go"],types[label])
    world.out.update(emitters=types,particles=particles)
    return world


if __name__=="__main__":
    import sys,json
    sys.stdout.buffer.write(art(Path(sys.argv[1]),json.load(sys.stdin)).packet())
