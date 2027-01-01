"""Read only the referenced object graph of the other playable sets.

Object indices are scoped to the shipped scene and never supplied by the tab.
"""
from pathlib import Path
from school import path_id

COMMON={"RiggedAccessoryAttacher","RPG_Camera","BefriendBetrayPauseScript","StalkerPromptScript","StalkerYandereScript","StruggleBarScript"}
TOWN={"StealthInventoryScript","StealthCinematicScript","StalkerIntroScript","NotificationManagerScript","PickpocketMinigameScript"}
ENEMIES={"DetectionCameraScript","DetectionMarkerScript","HeartbrokenScript","HeartbrokenCursorScript","VibrateScript","OutlineScript"}
FAMILY={"StalkerIntroScript","FamilyVoiceScript","StalkerScript"}
CONTROLLERS={
    3:{"TitleMenuScript"},
    38:COMMON|ENEMIES|FAMILY|{"StealthBushScript"},
    43:COMMON|ENEMIES|{"AsylumIntroScript","EvilPhotographerScript","AddictVoiceScript","NewArcScript","ArcScript"},
    50:{"PortraitSceneManagerScript","JsonScript","StudentManagerScript","ReputationSetterScript"},
    51:{"ColorPicker","UniformSetterScript","RadarChart","YandereScript","CustomModeScript","JsonScript","CosmeticScript","PromptBarScript","PortraitChanScript","ReputationSetterScript","StudentManagerScript"},
    54:{"DreamYandereScript","GlassShardSpawnerScript"},
    55:COMMON|ENEMIES|FAMILY|TOWN|{"EvilPhotographerScript"},
    57:{"DreamYandereScript","GlassShardSpawnerScript"},
    59:{"CamShotHandler","HeartBeatEffects","CurentFrameCounter"},
    63:COMMON|TOWN|{"TownManagerScript","TownMapScript","TownJukeboxScript"},
}

SETS={"TitleScene":3,"StalkerHouseScene":38,"AsylumScene":43,"PortraitScene":50,
      "CustomModeScene":51,"OriginDreamScene":54,"RivalBakeryScene":55,
      "OutlanderDreamScene":57,"SwordScene":59,"BurazaTownScene":63}
def animation_ids(level,index):
    for i,o in level.objects.items():
        if o.type.name!='Animation':continue
        if index==50 or index==51 and i not in (35340,35341,35368,35371,35375,35385,35387,35390):continue
        if index==54 and i in (9012,9016,9025):continue
        if index==59 and i not in (3031,3032,3035,3039,3045):continue
        if index==63 and i!=54884:continue
        a=o.read()
        if a.m_Enabled and (a.m_Animation.path_id or a.m_Animations):yield i

def sword_sequence(root,level,libraries,load):
    """Camera keys and event times from the two legacy timeline tracks."""
    from scene_data import UnityPy
    def clip(i):
        a=load(i)
        ref=a.m_Animation if a.m_Animation.path_id else a.m_Animations[0]
        key=Path(level.externals[ref.file_id-1].path).name
        if key not in libraries:libraries[key]=UnityPy.load(str(root/key)).file
        return libraries[key].objects[ref.path_id].read()
    events=[[e.time,e.functionName]for e in clip(3044).m_Events]
    def frames(c,rot):
        return [[v.time,v.value.x,v.value.y,v.value.z]+([v.value.w]if rot else [])for v in c.curve.m_Curve]
    camera=clip(3031)
    curves={}
    for rot,series in [(False,camera.m_PositionCurves),(True,camera.m_RotationCurves)]:
        for track in series:
            if track.path in ('','Cam01','Cam02'):
                ref={'':1710,'Cam01':1689,'Cam02':1642}[track.path]
                curves.setdefault(ref,{})['r'if rot else 'p']=frames(track,rot)
    lengths={i:max(t.curve.m_Curve[-1].time for t in clip(i).m_RotationCurves if t.curve.m_Curve) for i in [3031,3032,3035]}
    return dict(events=events,curves=curves,lengths=lengths)

def moving_parts(level,bindings,index):
    """The transforms whose poses or visibility are driven by mission scripts."""
    roots=set()
    def resolve(i):
        if not i:return 0
        o=level.objects[i]
        if o.type.name=="Transform":return i
        if o.type.name=="GameObject":return o.read().m_Component[0].component.path_id
        return 0
    for record in bindings.values():
        kind=record["type"]
        if kind=="StalkerPromptScript":
            fields=record["fields"]
            for key in ("SlidingObject","ObjectsToActivate","ObjectToActivate","ObjectToDeactivate",
                        "Door","KitchenDoor","CatCage","Lights","Fire","StairBlocker","DomesticDispute","Father","Mother"):
                refs=fields.get(key)
                for r in refs if isinstance(refs,list) else [refs]:
                    if t:=resolve(path_id(r)):roots.add(t)
            if index==43 and fields.get("ID")==4:
                t=resolve(path_id(fields["m_GameObject"]))
                for _ in range(2):
                    if t:t=level.objects[t].read().m_Father.path_id
                if t:roots.add(t)
        if kind in ("FamilyVoiceScript","StalkerScript"):
            for key in ("FrontDoor","StalkerDoor","KnockoutStars"):
                if t:=resolve(path_id(record["fields"].get(key))):roots.add(t)
    def depth(t):
        n=0
        while t:
            n+=1
            t=level.objects[t].read().m_Father.path_id
        return n
    return sorted(roots,key=lambda t:(depth(t),t))

def projectile(path, level, bindings, libraries):
    """Read both overlapping spheres from the local pebble and sound prefabs."""
    from scene_data import UnityPy
    p=next(v["fields"]["Pebble"] for v in bindings.values() if v["type"]=="StalkerYandereScript")
    name=Path(level.externals[p["m_FileID"]-1].path).name
    if name not in libraries:libraries[name]=UnityPy.load(str(path/name)).file
    src=libraries[name]
    def sphere(go):
        for c in go.m_Component:
            o=src.objects[c.component.path_id]
            if o.type.name=="SphereCollider":return o.read().m_Radius
        raise ValueError("Mission sphere missing")
    pebble=src.objects[p["m_PathID"]].read()
    distraction=next(o.read() for o in src.objects.values() if o.type.name=="GameObject" and o.peek_name()=="Distraction")
    return [sphere(pebble),sphere(distraction)]

def describe(path,index,level,bindings,libraries):
    from scene_data import UnityPy
    nodes={}
    attrs={}
    links={}
    children={}
    cameras={}
    solids={}
    tags=[]
    if index==55:
        settings=UnityPy.load(str(path/'globalgamemanagers')).file
        tags=next(o.read_typetree()['tags'] for o in settings.objects.values() if o.type.name=='TagManager')
    sizes={}
    animations={}
    def load(key):return level.objects[key].read()
    def tr(i,expand=False):
        if not i:return
        if i not in nodes:
            t=load(i)
            gid=t.m_GameObject.path_id
            g=load(gid)
            parent=t.m_Father.path_id
            tr(parent)
            p=t.m_LocalPosition
            q=t.m_LocalRotation
            s=t.m_LocalScale
            nodes[i]=[gid,parent,bool(g.m_IsActive),[p.x,p.y,p.z],[q.x,q.y,q.z,q.w],[s.x,s.y,s.z]]
            attrs[i]=[g.m_Name,g.m_Layer]
        if expand and i not in children:
            sub=[ref.path_id for ref in load(i).m_Children]
            children[i]=sub
            for child in sub:tr(child)
    def asset(ref):
        if not ref.path_id:return ''
        src=level
        if ref.file_id:
            key=Path(level.externals[ref.file_id-1].path).name
            if key not in libraries:libraries[key]=UnityPy.load(str(path/key)).file
            src=libraries[key]
        record=src.objects.get(ref.path_id)
        return record.peek_name() if record else ''
    def attach(i,kind=None):
        if not i or i in links:return
        obj=level.objects.get(i)
        if obj is None:return
        raw=obj.type.name
        if raw=='Transform':
            tr(i,True)
            return
        if raw=='GameObject':
            tr(load(i).m_Component[0].component.path_id)
            return
        if raw=='MonoBehaviour':
            gid=obj.parse_monobehaviour_head().m_GameObject.path_id
            if not kind:return
        elif raw in ('Animation','Camera','AudioSource','CharacterController','Collider','BoxCollider','Rigidbody','SkinnedMeshRenderer','MeshRenderer','Light','Animator','ParticleSystem'):
            comp=obj.read()
            gid=comp.m_GameObject.path_id
        else:return
        if not gid:return
        tid=load(gid).m_Component[0].component.path_id
        tr(tid)
        links[i]=[tid,kind or raw]
        if raw=='Animation':
            animations[str(i)]=[i,tid,asset(comp.m_Animation),bool(comp.m_PlayAutomatically)]
        elif raw=='Camera':
            cameras[i]=[tid,round(comp.field_of_view,3),bool(comp.m_Enabled),round(comp.near_clip_plane,4),round(comp.far_clip_plane,4)]
        elif raw in ('Light','CharacterController'):
            if raw=='CharacterController':
                sizes[i]=[comp.m_Radius,comp.m_Height,comp.m_StepOffset]
    for name,item in bindings.items():
        if item['type'] in ('StudentManagerScript','CosmeticScript','JsonScript'):continue
        attach(int(name),item['type'])
        for key,value in item['fields'].items():
            for entry in value if isinstance(value,list) else [value]:
                if isinstance(entry,dict) and 'm_PathID' in entry:attach(path_id(entry))
    for i,obj in level.objects.items():
        if obj.type.name=='Camera':attach(i)
        elif index in (38,43,55,63) and obj.type.name=='BoxCollider':
            box=obj.read()
            if not box.m_Enabled:continue
            gid=box.m_GameObject.path_id
            tid=load(gid).m_Component[0].component.path_id
            tr(tid)
            c=box.m_Center;s=box.m_Size
            tag=load(gid).m_Tag-20000
            solids[i]=[tid,[c.x,c.y,c.z],[s.x,s.y,s.z],bool(box.m_IsTrigger),tags[tag] if 0<=tag<len(tags) else '']
    for i in animation_ids(level,index):attach(i)
    props=moving_parts(level,bindings,index) if index in (38,43,55) else []
    for t in props:tr(t)
    return dict(projectile=projectile(path,level,bindings,libraries) if index==43 else None,props=props,sequence=sword_sequence(path,level,libraries,load) if index==59 else None,nodes=nodes,actors=animations,branches=[],camera=None,shards=[],solids=solids,sizes=sizes,objects=attrs,components=links,children=children,cameras=cameras)
