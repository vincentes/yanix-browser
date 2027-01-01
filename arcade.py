"""Resolve game cabinets from the installed scenes and their actual prefab references.

Everything in here is read during local startup. Texture and mesh bytes are decoded
only when their scene is requested, with no file names supplied by the browser.
"""
import json
import arcade_hns
from pathlib import Path

# The first entry point is the controller for the scene, not a copy of its logic.
GAMES={
    62:("Player",arcade_hns.CONTROLLERS),
    14:("YanvaniaYanmontScript",{"Yanvania"+name+"Script" for name in (
        "Camera","Yanmont","Candlestick","Jar","Wine","TextBox","Witch","ZombieSpawner","Jukebox",
        "Intro","TryAgain","Dracula","BossHead","CutsceneTrigger")}|{"InputManagerScript","RiggedAccessoryAttacher","ScrollingTexture"}),
    41:("BeatEmUpScript",{"BeatEmUpScript","BeatEmUpEnemyScript","BeatEmUpHitboxScript",
        "RPG_Camera","InputDeviceScript","PromptSwapScript","RiggedAccessoryAttacher"}),
    23:("MusicMinigameScript",{"MusicMinigameScript","MusicTimesNotesScript","MusicAudienceScript","InputManagerScript"}),
    13:("YanvaniaTitleScript",{"YanvaniaTitleScript","InputManagerScript","PromptSwapScript"}),
    61:("TitleScreen",{"TitleScreen"}),
    20:("MGPMMenuScript",{"MGPMMenuScript","MGPMGifScript","InputManagerScript","PromptSwapScript"}),
    21:("MGPMManagerScript",{"MGPMManagerScript","MGPMMiyukiScript","MGPMWaterScript",
        "MGPMGifScript","MGPMSpawnerScript","InputManagerScript"}),
    22:("MGPMThanksScript",{"MGPMThanksScript"}),
}
CONTROLLERS={i:names for i,(_,names) in GAMES.items()}
PANELS={
    62:{610:"Arcade"},
    13:{127:"Artwork",103:"Controls",121:"Credits",125:"Menu",133:"Logo"},
    14:{1410:"Dialogue",1566:"Frame",1618:"Intro",1619:"HUD",1625:"Photo"},
    41:{1962:"Ring",1973:"Victory",1992:"Darkness",2000:"Controls"},
    61:{63:"Menu"},23:{107:"Reputation"},
    20:{52:"Credits",55:"Controls"},21:{146:"Pause",217:"Score"},22:{}}
QUADS={20,21,22,23}

def resources(output,settings,worker):
    if "counselor" in settings:
        payload=json.dumps(settings["counselor"]["art"],separators=(',',':')).encode()
        output["/runtime/arcade/SchoolCounselor"]=("application/octet-stream",worker("school_counselor.py",payload))
    if "bench" in settings:
        payload=json.dumps(settings["bench"]["art"],separators=(',',':')).encode()
        output["/runtime/arcade/SchoolWorkbench"]=("application/octet-stream",worker("school_workbench.py",payload))
    if "hearing" in settings:
        payload=json.dumps(settings["hearing"]["art"],separators=(',',':')).encode()
        output["/runtime/arcade/SchoolRadio"]=("application/octet-stream",worker("school_hearing.py",payload))
    if "water" in settings:
        payload=json.dumps(settings["water"]["art"],separators=(',',':')).encode()
        output["/runtime/arcade/SchoolBucket"]=("application/octet-stream",worker("school_water.py",payload))
    if "handset" in settings:
        payload=json.dumps(settings["handset"]["art"],separators=(',',':')).encode()
        output["/runtime/arcade/SchoolHandset"]=("application/octet-stream",worker("school_handset.py",payload))
    if "cake" in settings:
        payload=json.dumps(settings["cake"]["art"],separators=(',',':')).encode()
        output["/runtime/arcade/SchoolCake"]=("application/octet-stream",worker("school_cake.py",payload))
    if "roofAlarm" in settings:
        payload=json.dumps(settings["roofAlarm"]["art"],separators=(',',':')).encode()
        output["/runtime/arcade/SchoolAlarm"]=("application/octet-stream",worker("school_alarm.py",payload))
    if "pocket" in settings:
        payload=json.dumps(settings["pocket"]["art"],separators=(',',':')).encode()
        output["/runtime/arcade/SchoolPocket"]=("application/octet-stream",worker("school_pocket.py",payload))
    if "augmented" in settings:
        payload=json.dumps(settings["augmented"]["art"],separators=(',',':')).encode()
        output["/runtime/arcade/SchoolAugmented"]=("application/octet-stream",worker("school_augmented.py",payload))
    if "sparring" in settings:
        sparring=settings["sparring"]
        visuals={k:sparring[k] for k in ("effect","baton","source")}
        visuals["actors"]=[dict(source=actor["source"],animation=actor["animation"],names=[c[0] for c in actor["clips"]])
                           for actor in sparring["actors"]]
        payload=json.dumps(visuals,separators=(',',':')).encode()
        output["/runtime/arcade/SchoolSparring"]=("application/octet-stream",worker("school_sparring.py",payload))
    if "cabinets" in settings:
        visuals={k:v for k,v in settings["cabinets"].items() if k!="levels"}
        payload=json.dumps(visuals,separators=(',',':')).encode()
        output["/runtime/arcade/SchoolScene"]=("application/octet-stream",worker("school_cabinet_art.py",payload))
    for name,game in settings.get("arcades",{}).items():
        idx=game["level"]
        if idx not in (14,41,62):continue
        records={"controllers":settings["data"][name]}
        if idx==14:records["maps"]=game["maps"]
        payload=json.dumps(records,separators=(',',':')).encode()
        for suffix,args in (("",()),("/classic",("--classic",))) if idx==41 else (("",()),):
            output["/runtime/arcade/"+name+suffix]=("application/octet-stream",worker("arcade_art.py",payload,str(idx),*args))

def motion_details(clip,ids):
    curves=clip.m_RotationCurves+clip.m_PositionCurves+clip.m_ScaleCurves+clip.m_FloatCurves
    length=max((c.curve.m_Curve[-1].time for c in curves if c.curve.m_Curve),default=0.)
    details=[clip.m_Name,round(length,6),int(clip.m_WrapMode)]
    if ids:
        tracks=[]
        for field,bunch in enumerate((clip.m_PositionCurves,clip.m_RotationCurves,clip.m_ScaleCurves)):
            for curve in bunch:
                if curve.path not in ids or not curve.curve.m_Curve:continue
                samples=[]
                for sample in curve.curve.m_Curve:
                    samples.extend((round(sample.time,6),*vector(sample.value)))
                    if field==1:samples.append(round(sample.value.w,7))
                tracks.append([ids[curve.path],field,samples])
        details.append(tracks)
    return details

def vector(v):
    return [round(float(n),7) for n in (v.x,v.y,v.z)]

def rgba(v):
    return [round(float(n),5) for n in (v.r,v.g,v.b,v.a)]

def read(root,idx,level,bindings,script_for,schema_for,libraries,panel):
    import UnityPy
    external={Path(e.path).name:i+1 for i,e in enumerate(level.externals)}
    shared=f"sharedassets{idx}.assets"
    source=external[shared]
    def library(name):
        if name not in libraries:
            path=root/name
            if not path.is_file():path=root/'Resources'/name
            libraries[name]=UnityPy.load(str(path)).file
        return libraries[name]
    package=library(shared)
    def file_number(f,fid):
        if not fid:return 0 if f is level else external.get(Path(f.name).name,100)
        name=Path(f.externals[fid-1].path).name
        return external.get(name,100+fid)
    def resolve(f,ref):
        if not ref.path_id:return None
        if ref.file_id:f=library(Path(f.externals[ref.file_id-1].path).name)
        return f.objects.get(ref.path_id)
    def convert(value):
        if isinstance(value,list):return [convert(x) for x in value]
        if not isinstance(value,dict):return value
        if 'm_FileID' in value:
            return {'m_FileID':file_number(package,value['m_FileID']),'m_PathID':value['m_PathID']}
        return {key:convert(val) for key,val in value.items()}
    texture_refs=set(panel['textures'])
    def texture(fid,ident):
        if not ident or not 0<fid<=len(level.externals):return ''
        name=Path(level.externals[fid-1].path).name
        obj=library(name).objects.get(ident)
        if not obj or obj.type.name!='Texture2D':return ''
        key=f'{fid}-{ident}'
        texture_refs.add(key)
        return key
    def scan(d):
        if isinstance(d,dict):
            if 'm_FileID' in d:
                if d['m_FileID']>1:texture(d['m_FileID'],d['m_PathID'])
            else:
                for v in d.values():scan(v)
        elif isinstance(d,list):
            for sub in d:scan(sub)
    def material(f,ref):
        obj=resolve(f,ref)
        if not obj:return ['', [1,1,1,1],-1]
        mat=obj.read()
        values=mat.m_SavedProperties
        colors=dict(values.m_Colors)
        color=colors.get('_Color') or colors.get('_BaseColor')
        envs=dict(values.m_TexEnvs)
        main=envs.get('_MainTex') or envs.get('_BaseMap')
        image=''
        if main:
            ptr=main.m_Texture
            image=texture(file_number(obj.assets_file,ptr.file_id),ptr.path_id)
        return [image,rgba(color) if color else [1,1,1,1],mat.m_CustomRenderQueue]
    def fields(o):
        cls=script_for(o)
        return o.read_typetree(nodes=schema_for(cls),check_read=True)
    # For collider locations and projectile attachment points the interpreter
    # needs the same skeletal tracks as the renderer, limited to the joint path.
    tracked={}
    if idx==14:
        for record in bindings.values():
            fields_=record['fields']
            if record['type']=='YanvaniaYanmontScript':targets=[fields_['WhipChain'][0]]
            elif record['type']=='YanvaniaDraculaScript':targets=[fields_['RightHand'],fields_['Head']]
            else:continue
            character=fields_['Character']['m_PathID']
            paths=tracked.setdefault(character,{})
            for target in targets:
                path=[]
                tid=target['m_PathID']
                while tid:
                    tr=level.objects[tid].read()
                    if tr.m_GameObject.path_id==character:break
                    path.append((tid,level.objects[tr.m_GameObject.path_id].read().m_Name))
                    tid=tr.m_Father.path_id
                names=[]
                for key,name in reversed(path):
                    names.append(name)
                    paths['/'.join(names)]=key
    clip_info={}
    def animation(f,obj):
        ids=tracked.get(obj.m_GameObject.path_id) if f is level else None
        def clip_details(ref):
            asset=resolve(f,ref)
            if not asset:return ''
            key=(asset.assets_file.name,asset.path_id)
            if key not in clip_info:
                clip=asset.read()
                clip_info[key]=motion_details(clip,ids)
            return clip_info[key]
        default=clip_details(obj.m_Animation)
        return [default[0] if default else "",bool(obj.m_PlayAutomatically),
            [clip_details(ref) for ref in obj.m_Animations if ref.path_id]]
    def node(f,gid):
        g=f.objects[gid].read()
        tid=g.m_Component[0].component.path_id
        t=f.objects[tid].read()
        q=t.m_LocalRotation
        d=dict(go=gid,t=tid,up=t.m_Father.path_id,name=g.m_Name,layer=g.m_Layer,tag=g.m_Tag,
            active=int(g.m_IsActive),p=vector(t.m_LocalPosition),r=[*vector(q),round(q.w,7)],
            s=vector(t.m_LocalScale),children=[c.path_id for c in t.m_Children],components=[])
        for entry in g.m_Component[1:]:
            cid=entry.component.path_id
            comp=f.objects[cid]
            kind=comp.type.name
            enabled=1
            if kind=='MonoBehaviour':
                cls=script_for(comp)
                if not cls:continue
                kind=cls.m_ClassName
                if f is level and str(cid) not in bindings and kind not in {'UIPanel','UILabel','UISprite','UITexture','UIRoot','Text'}:
                    continue
                if kind=="Text":
                    data=fields(comp)
                    enabled=int(data['m_Enabled'])
                    d['text']=[data.get('m_Text',''),data.get('m_FontData',{}).get('m_FontSize',16)]
                if f is not level:
                    if kind=="SM_destroyThisTimed":
                        d["lifetime"]=fields(comp)["destroyTime"]
                        continue
                    if (not kind.startswith(('MGPM','Music','Yanvania','BeatEmUp')) and cls.m_Namespace!='HNS'
                            and not (idx==14 and kind in ('UILabel','TypewriterEffect'))):continue
                    props=convert(fields(comp))
                    d.setdefault("records",{})[cid]=props
                    if idx in QUADS:scan(props)
            elif kind in ('MeshRenderer','SkinnedMeshRenderer'):
                r=comp.read()
                enabled=int(r.m_Enabled)
                if idx not in QUADS:
                    d["renderer"]=[cid,len(r.m_Materials)]
                    if idx==62:
                        materials=[]
                        for ref in r.m_Materials:
                            target=resolve(f,ref)
                            colors=target.read().m_SavedProperties.m_Colors if target else []
                            materials.append({k:rgba(v) for k,v in colors if k in ('_Color','_EmissionColor')})
                        d["renderer"].append(materials)
                elif r.m_Materials:
                    d['quad']=[cid,*material(f,r.m_Materials[0])]
            elif kind=='BoxCollider':
                box=comp.read()
                d['box']=[cid,vector(box.m_Center),vector(box.m_Size),int(box.m_IsTrigger)]
                enabled=int(box.m_Enabled)
            elif kind=='AudioSource':
                # Silent timing only. Read duration headers, never audio payloads.
                src=comp.read_typetree()
                entry=[cid,src.get('m_Volume',1),src.get('m_Pitch',1)]
                sound=src.get('m_Resource') or src.get('m_audioClip')
                if sound and sound.get('m_PathID'):
                    fid=file_number(f,sound['m_FileID'])
                    if 0<fid<=len(level.externals):
                        media=library(Path(level.externals[fid-1].path).name).objects.get(sound['m_PathID'])
                        if media and media.type.name=='AudioClip':
                            entry.extend([fid,sound['m_PathID'],round(media.read().m_Length,5),
                                bool(src.get('Loop',False)),bool(src.get('m_PlayOnAwake',False))])
                d['audio']=entry
            elif kind in ('CapsuleCollider','SphereCollider','CharacterController'):
                hit=comp.read()
                d["capsule"]=[cid,vector(hit.m_Center),hit.m_Radius,getattr(hit,'m_Height',None) or hit.m_Radius*2,
                    int(getattr(hit,'m_IsTrigger',0) or 0)]
                if kind=='CapsuleCollider' and hit.m_Direction!=1:d["capsule"].append(hit.m_Direction)
                if kind=='CharacterController':d['slope']=hit.m_SlopeLimit
                enabled=int(hit.m_Enabled)
            elif kind=='Camera':
                c=comp.read_typetree()
                d["camera"]=[cid,c["field of view"],c["near clip plane"],c["far clip plane"],
                    c["orthographic size"] if c["orthographic"] else 0,c["m_Depth"]]
                enabled=int(c['m_Enabled'])
            elif kind=='Animation':
                anim=comp.read()
                if anim.m_Animation.path_id or anim.m_Animations:d['animation']=[cid,*animation(f,anim)]
                enabled=int(anim.m_Enabled)
            elif kind=='Rigidbody':
                rb=comp.read()
                d["body"]=[cid,rb.m_Mass,int(rb.m_UseGravity),int(rb.m_IsKinematic)]
            elif kind=='Animator' and idx==62:
                actor=comp.read()
                d['animator']=[cid,actor.m_Controller.path_id,actor.m_Avatar.path_id,int(actor.m_ApplyRootMotion)]
                enabled=int(actor.m_Enabled)
            elif kind=='ParticleSystem' and idx not in QUADS:
                p=comp.read_typetree()
                life=p['InitialModule']['startLifetime']
                duration=(p['startDelay']['scalar']+p['lengthInSec']+max(life['scalar'],
                    life['minScalar'] if life['minMaxState']==3 else 0))/max(.001,p['simulationSpeed'])
                d["particle"]=[cid,int(p['playOnAwake']),int(p['looping']),p['stopAction'],round(duration,5)]
                if idx==62:d["particle"].append(round(max(life['scalar'],
                    life['minScalar'] if life['minMaxState']==3 else 0)/max(.001,p['simulationSpeed']),5))
            elif kind in ('Animator','ParticleSystem','Light','PlayableDirector','AudioListener','LineRenderer'):
                enabled=int(getattr(comp.read(),'m_Enabled',1))
            else:continue
            d["components"].append([cid,kind,enabled])
        return d
    def tree(f,gid):
        parent=node(f,gid)
        yield parent
        for tid in parent['children']:
            yield from tree(f,f.objects[tid].read().m_GameObject.path_id)
    nodes=[node(level,i) for i,o in level.objects.items() if o.type.name=='GameObject']
    prefabs={}
    for gid,o in package.objects.items():
        if o.type.name!='GameObject':continue
        tr=package.objects[o.read().m_Component[0].component.path_id].read()
        if tr.m_Father.path_id:continue
        batch=list(tree(package,gid))
        if idx in (14,41,62) or any('records' in record for record in batch):prefabs[gid]=batch
    if idx in QUADS:scan(bindings)
    maps=[]
    extra={}
    if idx==62:
        extra.update(arcade_hns.controllers(package))
        extra['timelines']=arcade_hns.timelines(level,package,script_for,fields)
        extra["profiles"]=arcade_hns.profiles(package,script_for,fields,convert)
        arcade_hns.contacts(package,bindings,nodes,prefabs,extra)
    if idx==14:
        # Runtime-selected outfits live on the zombie prefab, outside the scene.
        for batch in prefabs.values():
            for obj in batch:
                for record in obj.get("records",{}).values():maps.extend(record.get('Textures',[]))
        textbox=next(r["fields"] for r in bindings.values() if r["type"]=="YanvaniaTextBoxScript")
        scan(textbox["Portraits"])
        # The dialogue controller advances on the original voice-over durations.
        panel["voices"]=[round(library(Path(level.externals[a["m_FileID"]-1].path).name)
            .objects[a["m_PathID"]].read().m_Length,5) if a["m_PathID"] else 0 for a in textbox["Voices"]]
        prefab=prefabs[textbox['Label']['m_PathID']][0]
        cid=next(cid for cid,name,_ in prefab['components'] if name=='UILabel')
        f=prefab['records'][cid]
        font=f['mTrueTypeFont']
        key=f"{font['m_FileID']}-{font['m_PathID']}"
        if key not in panel['fonts']:panel['fonts'].append(key)
        def tone(c):return [c[x] for x in 'rgba']
        panel['dialogue']=dict(id=-cid,kind='UILabel',size=f['mFontSize'],w=f['mWidth'],h=f['mHeight'],
            pivot=f['mPivot'],font=key,style=f['mFontStyle'],align=f['mAlignment'],effect=f['mEffectStyle'],
            ink=tone(f['mEffectColor']),offset=[f['mEffectDistance'][k] for k in 'xy'],
            spacing=[f['mSpacingX'],f['mSpacingY']],overflow=f['mOverflow'],maxLines=f['mMaxLineCount'],
            format=bool(f['mEncoding']),c=tone(f["mColor"]),z=f['mDepth'])
    if idx==13:
        record=next(r["fields"] for r in bindings.values() if r["type"]=="YanvaniaTitleScript")
        scan(record['SadMidori'])
    # UITexture supports per-widget borders in addition to UISprite atlases.
    for row in panel['nodes']:
        for widget in row['widgets']:
            if widget['kind']=='UITexture' and widget['type']==1:
                f=fields(level.objects[widget['id']])
                widget["border"]=[f['mBorder'][k] for k in 'xwzy']
                widget["fillCenter"]=f.get("centerType",1)!=0
    for rec in bindings.values():
        if rec["type"]=="PromptSwapScript":
            p=rec['fields']
            for names in panel["atlases"].values():
                for name in (p["KeyboardName"],p["GamepadName"]):
                    if name and name not in names:names.append(name)
    panel['textures']=sorted(texture_refs)
    main=next(o.read_typetree() for o in level.objects.values() if o.type.name=='Camera')
    return dict(**extra,level=idx,root=GAMES[idx][0],source=source,nodes=nodes,prefabs=prefabs,maps=maps,
        ortho=main['orthographic size'] if main['orthographic'] else 0,fov=main['field of view'])
