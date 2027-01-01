"""Bind the Martial Arts practice controls to the installed character rigs."""
from pathlib import Path
from arcade import motion_details,vector


def pose(t,up=0):
    return [up,vector(t.m_LocalPosition),[*vector(t.m_LocalRotation),t.m_LocalRotation.w],vector(t.m_LocalScale)]


def actor_motion(source,body,anchors,names,resolve):
    ident=body["CharacterAnimation"]["m_PathID"]
    animation=source.objects[ident].read()
    origin=animation.m_GameObject.path_id
    joints={}
    paths={}
    for target in anchors.values():
        chain=[]
        node=target
        while node:
            t=source.objects[node].read()
            game=source.objects[t.m_GameObject.path_id].read()
            if t.m_GameObject.path_id==origin:
                joints[node]=pose(t,0)
                break
            chain.append((node,game.m_Name,t))
            node=t.m_Father.path_id
        parts=[]
        for node,name,tr in reversed(chain):
            parts.append(name)
            paths['/'.join(parts)]=node
            joints[node]=pose(tr,tr.m_Father.path_id)
    clips={}
    for ptr in animation.m_Animations:
        obj=resolve(source,ptr)
        if not obj:continue
        name=obj.peek_name()
        if name in names:
            clips[name]=motion_details(obj.read(),paths)
            if len(clips)==len(names):break
    return dict(animation=ident,source=source.name,joints=joints,anchors=anchors,clips=list(clips.values()))


def read(root,level,records,school,libraries,script_for,schema_for):
    import UnityPy
    def fields(name):
        return next(r['fields'] for r in records.values() if r['type']==name)
    def load(name):
        if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
        return libraries[name]
    def pid(v):return v['m_PathID']
    def resolve(scene,ref):
        if not ref.path_id:return None
        if ref.file_id:scene=load(Path(scene.externals[ref.file_id-1].path).name)
        return scene.objects.get(ref.path_id)
    combat=fields("CombatMinigameScript")
    hero=fields("YandereScript")
    rpg=level.objects[pid(hero["RPGCamera"])]
    pivot=pid(rpg.read_typetree(nodes=schema_for(script_for(rpg)),check_read=True)["cameraPivot"])

    targets={key:pid(hero[key]) for key in ("Hips","LeftArmRoll","RightArmRoll","RightKnee","RightHand")}
    actors=[actor_motion(level,hero,targets,{"Yandere_Combat"+n for n in ("Idle","A","B","C","D","F")},resolve)]
    for template in school["templates"]:
        student=template["StudentScript"]
        prefix="" if student["Male"] else "Female_"
        names={prefix+"Delinquent_Combat"+n for n in "ABCDF"}
        names.update((prefix+"delinquentDrawWeapon_00","delinquentCombatIdle_00",
                      "sit_04" if student["Male"] else "f02_sit_05"))
        anchors={k:pid(student[k]) for k in ("Hips","ItemParent","WeaponBagParent","LeftHand")}
        actors.append(actor_motion(load(template["source"]),student,anchors,names,resolve))
    baton=records[str(pid(fields("PracticeWindowScript")["Baton"]))]["fields"]
    collider=level.objects[pid(baton["MyCollider"])].read()
    def local(key):return level.objects[pid(combat[key])].read()
    camera=level.objects[local("MainCamera").m_GameObject.path_id].read()
    lens=next(level.objects[c.component.path_id].read() for c in camera.m_Component
              if level.objects[c.component.path_id].type.name=="Camera")
    effect=combat["HitEffect"]
    return dict(level=12,source=effect["m_FileID"],actors=actors,
                pivot=pose(level.objects[pivot].read(),0),target=pose(local("CombatTarget"),0),
                collider=[vector(collider.m_Center),vector(collider.m_Size)],
                fov=lens.field_of_view,baton=pid(baton["MyRenderer"]),effect=pid(effect))


def art(root,meta):
    from world import World,geometry
    from school_cabinet_art import motion
    from arcade_particles import emitter
    world=World(root,12,mip_limit=1024)
    scene=world.scene
    poses=[]
    for role in meta["actors"]:
        source=scene if role["source"]==scene.name else world.load(role["source"])
        poses.append(motion(world,role["animation"],source,set(role["names"])))
    world.out["poses"]=poses

    renderer=scene.objects[meta["baton"]].read()
    item=scene.objects[renderer.m_GameObject.path_id].read()
    components={scene.objects[c.component.path_id].type.name:c.component.path_id for c in item.m_Component}
    tr=scene.objects[components["Transform"]].read()
    mesh=world.resolve(scene,scene.objects[components["MeshFilter"]].read().m_Mesh).read()
    verts,indices,groups=geometry(mesh)
    world.out["baton"]=dict(vertices=world.add(verts.tobytes()),indices=world.add(indices.tobytes()),
        groups=groups,materials=[world.material(ref) for ref in renderer.m_Materials],
        position=vector(tr.m_LocalPosition),rotation=[*vector(tr.m_LocalRotation),tr.m_LocalRotation.w],
        scale=vector(tr.m_LocalScale))

    library=world.load(Path(scene.externals[meta["source"]-1].path).name)
    particles={};cache={}
    def visit(gid):
        go=library.objects[gid].read()
        for member in go.m_Component:
            obj=library.objects[member.component.path_id]
            if obj.type.name=="Transform":
                for child in obj.read().m_Children:
                    visit(library.objects[child.path_id].read().m_GameObject.path_id)
            if obj.type.name=="ParticleSystem":
                info=emitter(world,library,obj,cache)
                if info:particles[obj.path_id]=info
    visit(meta["effect"])
    world.out["particles"]=particles
    return world


if __name__=="__main__":
    import sys,json
    sys.stdout.buffer.write(art(Path(sys.argv[1]),json.load(sys.stdin)).packet())
