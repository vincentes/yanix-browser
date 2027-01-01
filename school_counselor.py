"""Counselor's office, timed choices and both installed counselor rigs."""
from pathlib import Path
from school_props import pid,transform
from school_sparring import pose
from arcade import vector


def read(root,level,records,school,libraries,script_for,schema_for):
    import UnityPy
    def fields(kind):
        return next(r["fields"] for r in records.values() if r["type"]==kind)
    def script(obj):
        return obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)
    def lib(ref):
        index=ref["m_FileID"]
        if not index:return level
        name=Path(level.externals[index-1].path).name
        if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
        return libraries[name]

    c=fields("CounselorScript")
    hero=fields("YandereScript")
    def clicked(row):
        v=records[str(pid(row))]["fields"]
        button=level.objects[pid(v["MyCollider"])].read()
        return dict(tid=level.objects[pid(v["m_GameObject"])].read().m_Component[0].component.path_id,
                    center=vector(button.m_Center),size=vector(button.m_Size))
    def attachment(game):
        for link in level.objects[game].read().m_Component[1:]:
            obj=level.objects[link.component.path_id]
            if obj.type.name=="MonoBehaviour" and script_for(obj).m_ClassName=="RiggedAccessoryAttacher":
                return pid(script(obj)["accessory"])

    # Use only durations. The controller chooses its own subtitle, expression
    # and timeout. No audio sample data is sent to the browser.
    lengths=[]
    for name,value in c.items():
        if not (name.endswith(("Clip","Clips")) or name in ("Countdown","EightiesCountdown","Choice","Silence","LongSilence","LongestSilence")):continue
        for ref in value if isinstance(value,list) else [value]:
            if isinstance(ref,dict) and pid(ref):
                obj=lib(ref).objects[pid(ref)]
                if obj.type.name=="AudioClip":lengths.append([ref,obj.read().m_Length])
    counselor=transform(level,pid(c["m_GameObject"]))
    reticle=level.objects[pid(c["Reticle"])].read()
    box=next(level.objects[k.component.path_id].read() for k in reticle.m_Component if level.objects[k.component.path_id].type.name=="BoxCollider")
    pieces=[attachment(pid(c["ModernAttacher"])),pid(script(level.objects[pid(c["EightiesAttacher"])])["accessory"])]
    def children(tree):
        for child in tree.m_Children:
            yield level.objects[child.path_id].read()
    def hierarchy(tree):
        yield tree.m_GameObject.path_id
        for child in children(tree):yield from hierarchy(child)
    laptop=transform(level,pid(c["Laptop"]))
    props=dict(laptop=list(hierarchy(laptop)),paper=pid(c["EightiesPaper"]),
               original=[pid(p) for p in [*c["OriginalMesh"],*c["EightiesMesh"]] if pid(p)])
    school["grid"].setdefault("eventObjects",[]).extend([*props["laptop"],props["paper"],*props["original"]])
    art=dict(animation=pid(c["MyAnimation"]),hero=pid(hero["CharacterAnimation"]),props=props,
             head=pid(c["Head"]),pieces=pieces,classic=pid(c["EightiesMesh"][1]),pen=pid(c["RedPen"]))
    door=fields("CounselorDoorScript")
    prompt=script(level.objects[pid(door["Prompt"])])
    return dict(level=12,source=0,art=art,times=lengths,reticle=vector(box.m_Size),
                buttons=[clicked(r) for r in c["CounselorOption"][1:]],body=pose(counselor),target=pose(level.objects[pid(c["CameraTarget"])].read()),
                focus=pose(level.objects[pid(c["Default"])].read()),
                prompt={k:prompt[k] for k in ("ButtonActive","MinimumDistance","HideButton","Attack","Text","OffsetY")})


def art(root,meta):
    from actors import Rig,outfit_renderer
    from school_cabinet_art import motion
    from story_cast import attach_outfit
    from story_faces import expression
    from world import World

    world=World(root,12,mip_limit=512)
    src=world.scene
    cast=[]
    def renderer(go):
        return next(k.component.path_id for k in src.objects[go].read().m_Component
                    if src.objects[k.component.path_id].type.name=="MeshRenderer")
    for i,game in enumerate(meta["pieces"]):
        rig=Rig(world,src,meta["animation"])
        body=outfit_renderer(rig,game)
        attach_outfit(rig,[body])
        rig.joint(meta["head"])
        row=rig.renderer(body)
        expression(rig,body,row,(4,5,3,2,9) if i else (1,5,6,9,2))
        if i:
            rig.renderer(renderer(meta["classic"]))
            rig.renderer(renderer(meta["pen"]))
        names=[world.resolve(src,p).peek_name() for p in rig.animation.m_Animations if p.path_id]
        rig.bind_clips(names)
        # The counselor's local origin is on the office floor. The source
        # skeleton keeps its own animated pelvis and head transforms.
        rig.bones[0][2]=[0,0,0]
        rig.bones[0][3]=[0,0,0,1]
        cast.append(rig.describe())
    world.out.update(cast=cast,motion=motion(world,meta["hero"],names={"f02_countdown_00","f02_sit_00"}))
    return world


if __name__=="__main__":
    import json,sys
    sys.stdout.buffer.write(art(Path(sys.argv[1]),json.load(sys.stdin)).packet())
