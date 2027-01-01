"""Load the local playable side sets, using the same reference frame as their controllers."""
from functools import lru_cache
from actors import controller,ptr, Rig, components
from side_levels import animation_ids
from world import flat, matrix
import numpy as np
from collections import defaultdict

def stage(w,records,name,setup,bake,branch):
    level=w.level
    src=w.scene
    cast=w.out['cast']
    @lru_cache(None)
    def obj(i):return src.objects[i].read()
    def go(t):return obj(obj(t).m_GameObject.path_id)
    def game_tid(g):return g.m_Component[0].component.path_id
    def tid(c):return game_tid(obj(c.m_GameObject.path_id))
    def path(t):
        while t:
            yield t
            t=obj(t).m_Father.path_id
    def world(t):
        m=np.eye(4)
        for i in path(t):m=matrix(obj(i))@m
        return m
    def active(t):return all(go(i).m_IsActive for i in path(t))
    def handle(kind,key):return ptr(controller(records,name,kind)[key]).path_id
    settings=next((o.read() for o in src.objects.values() if o.type.name=='RenderSettings'),None)
    if settings:
        if settings.m_SkyboxMaterial.path_id:
            sky=w.resolve(src,settings.m_SkyboxMaterial)
            env=dict(sky.read().m_SavedProperties.m_TexEnvs)
            keys=['_'+n+'Tex' for n in ('Right','Left','Up','Down','Back','Front')]
            if all(k in env for k in keys):w.out['sky']=[w.texture(sky.assets_file,env[n].m_Texture)for n in keys]
        if settings.m_Fog:
            c=settings.m_FogColor
            w.out['fog']=[[c.r,c.g,c.b],settings.m_FogMode,settings.m_FogDensity,settings.m_LinearFogStart,settings.m_LinearFogEnd]
    if level in (38,43,55):
        from side_levels import moving_parts
        props=w.out["props"]={}
        for t in moving_parts(src,records[name],level):
            w.visibility[obj(t).m_GameObject.path_id]=True
            branch(t,t)
            props[t]=flat(world(t))
    if level==43:
        from arcade_particles import emitter
        systems=w.out["particles"]={}
        bindings=w.out["emitters"]=[]
        cache={}
        for key,ref in src.objects.items():
            if ref.type.name!="ParticleSystem":continue
            t=tid(obj(key))
            root=next((i for i in path(t) if i in props),None)
            if not root and go(t).m_Name!="Arc Particle System":continue
            if not (spec:=emitter(w,src,ref,cache)):continue
            systems[key]=spec
            if root:
                bindings.append([key,root,flat(np.linalg.inv(world(root))@world(t))])
            else:w.out["arc"]=key
    if level==63:
        # Keep the ground visible when the camera moves above the weather.
        branch(game_tid(obj(2308)),-4)
    if level==59:
        for h,group in [('InteractableObjectsStatic',-2),('DarknessCubes',-3)]:
            gid=handle('CamShotHandler',h)
            w.visibility[gid]=True
            branch(game_tid(obj(gid)),group)
    if level==50:
        # Background on PortraitSceneManager is an NGUI texture rendered
        # behind the studio camera. Read its installed PinkGradient.
        from types import SimpleNamespace
        w.out['studioGradient']=w.texture(src,SimpleNamespace(file_id=13,path_id=55))
        src_bg=w.path/'StreamingAssets'/'CustomMode'/'Textures'/'PortraitBG.png'
        if src_bg.is_file() and not src_bg.is_symlink() and src_bg.stat().st_size<=8*1024*1024:
            w.out['portraitBackdrop']=len(w.out['textures'])
            w.out['textures'].append(w.add(src_bg.read_bytes()))
        for label in ('Petals','Tree'):
            gid=handle('PortraitSceneManagerScript',label)
            branch(game_tid(obj(gid)),-5)
    if level==51:
        for label in ['StudentChan','StudentKun','Protagonist','Journalist','Counselor','Headmaster']:
            gid=handle('CustomModeScript',label)
            if gid:w.visibility[gid]=False
    ids={tid(obj(i)):i for i in animation_ids(src,level) if level!=51 or i in (35375,35385)}
    hero=0
    if level in (54,57):
        hero=handle('DreamYandereScript','MyAnim')
        glass=handle('GlassShardSpawnerScript','BrokenGlassParent')
        shards=w.out['shards']=[]
        for child in obj(glass).m_Children:
            branch(child.path_id,child.path_id)
            shards.append(child.path_id)
        environment=handle('DreamYandereScript','Environment')
        w.visibility[obj(environment).m_GameObject.path_id]=True
        branch(environment,-1)
        w.out['environment']=flat(world(environment))
    if level in (38,43,55,63):
        hero=handle('StalkerYandereScript','MyAnimation')
    w.out['lead']=str(hero) if hero else ''
    by_actor=defaultdict(list)
    @lru_cache(None)
    def owner(t):
        return next((ids[n] for n in path(t) if n in ids),None)
    for i,ref in src.objects.items():
        kind=ref.type.name
        if kind not in ('MeshRenderer','SkinnedMeshRenderer'):continue
        part=obj(i)
        if not part.m_Enabled:continue
        tr=tid(part);g=go(tr)
        if not g.m_IsActive:continue
        inside=owner(tr)
        if not inside and kind=='SkinnedMeshRenderer' and part.m_Bones:
            inside=owner(part.m_RootBone.path_id or part.m_Bones[0].path_id)
        if not inside or inside==hero:continue
        if not active(tr) and level!=59:continue
        if level==59 and inside in (3032,3035) and not g.m_Name.startswith(('f02_schoolwear','BD_Ayano_Hair','Eye')):continue
        if kind=='SkinnedMeshRenderer' and not part.m_Mesh.path_id:continue
        if kind=='MeshRenderer' and 'MeshFilter' not in components(src,part):continue
        if any(s in g.m_Name for s in ('LOD1','LOD2','LOD3')):continue
        if 'naked' in g.m_Name.lower() and inside not in (26460,26442,26447):continue
        by_actor[inside].append(i)
    def stage_rig(rig,key,parts):
        # Environment clips can be a single pose with no duration. Keep their
        # transforms and bind animated properties to the same local paths.
        def visit(j):
            rig.joint(j)
            for child in obj(j).m_Children:visit(child.path_id)
        visit(rig.origin)
        source=rig.animation
        names=set()
        tracks_by_ref=getattr(w,'side_tracks',{})
        w.side_tracks=tracks_by_ref
        for ref in [source.m_Animation,*source.m_Animations]:
            if not ref.path_id:continue
            clip=w.resolve(src,ref).read()
            if clip.m_Name in names:continue
            names.add(clip.m_Name)
            cache_key=(ref.file_id,ref.path_id,tuple(rig.paths))
            if cache_key not in tracks_by_ref:
                try:tracks_by_ref[cache_key]=rig.tracks(clip)
                except ValueError as e:
                    if str(e)!='No matching curves for rig':raise
                    tracks_by_ref[cache_key]=[1,[]]
            rig.clips[clip.m_Name]=tracks_by_ref[cache_key]
        bake(rig,key,parts,exclude=names)
    for t,i in ids.items():
        key=str(i)
        if level==51:
            # The two mannequins have one idle track each. Keep the stock
            # silhouettes and map UniformSetter's slots in the same order.
            rig=setup(i)
            state=records[name]
            setter=next(v['fields'] for v in state.values() if v['type']=='UniformSetterScript' and v['fields']['m_GameObject']['m_PathID']==rig.animation.m_GameObject.path_id)
            male=bool(setter['Male'])
            prefix='Male' if male else 'Female'
            stage_rig(rig,key,[31624 if male else 36436])
            options=[None]
            for n in range(1,7):
                clothing=ptr(setter[prefix+'UniformTextures'][n])
                if male:
                    skin=ptr(setter['SenpaiSkin'])
                    face=ptr(setter['SenpaiFace'])
                    mats=[skin,clothing,face] if n==1 else [clothing,face,skin] if n<=3 else [face,skin,clothing]
                else:
                    face=ptr(setter['RyobaFace'])
                    mats=[clothing,clothing,face,face]
                options.append(len(rig.renderers))
                rig.renderer(ptr(setter['MyRenderer']).path_id,mesh_ref=ptr(setter[prefix+'Uniforms'][n]),textures=mats)
            cast[key]['uniform']=prefix.lower()
            cast[key]['choices']=options
            continue
        if i==hero:
            # Use the complete outfit from the wardrobe on the animated rig.
            # The dream controller ships with only a base mesh on this object.
            rig=setup(i)
            if level not in (54,57):
                # Stealth outfits start on a duplicate armature, then follow
                # the player's animation via RiggedAccessoryAttacher.
                outfit={38:8731,43:11309,55:26478,63:54895}[level]
                hair=handle('StalkerYandereScript','PonytailRenderer')
                pieces=[outfit,hair]
                if level==63:pieces.extend([54896,54935,54944])
                if level==43:pieces.append(11311)
                stage_rig(rig,key,[])
                hand=handle("StalkerYandereScript","RightHand")
                if hand in rig.ids:w.out["hand"]=rig.ids[hand]
                joints={}
                for j in rig.ids:joints.setdefault(go(j).m_Name,j)
                for r in pieces:
                    mapped=[rig.joint(joints[go(p.path_id).m_Name]) for p in obj(r).m_Bones]
                    material=rig.renderer(r,bones=mapped)
                    if r==outfit:
                        # RiggedAccessoryAttacher supplies the actual costume
                        # materials when remapping the duplicate armature.
                        attachment=next(a['fields'] for a in records[name].values() if a['type']=='RiggedAccessoryAttacher' and len(a['fields']['accessoryMaterials'])>=2 and ptr(a['fields']['accessoryMaterials'][0]).file_id==obj(r).m_Materials[0].file_id)
                        for k,mat in enumerate(attachment['accessoryMaterials']):
                            if k>=len(material['materials']):break
                            ref=w.material(ptr(mat),src)
                            material['materials'][k]=w.out['materials'][ref][:3]
                        if len(material['materials'])>2:
                            base=handle('StalkerYandereScript','MyRenderer')
                            base_mats=obj(base).m_Materials
                            if len(base_mats)>2:
                                material['materials'][2]=w.out['materials'][w.material(base_mats[2],src)][:3]
                if level==63:cast[key]['wardrobes']=[[2,1],[0,1],[2,3],[0,4]]
                if level==43:cast[key]['wardrobes']=[[2,1],[2,1],[2,1],[2,1]]
                continue
            chosen='night'
            stage_rig(rig,key,[])
            cast[key]['wardrobe']=chosen
            cast[key]['paths']=[b[1] for b in rig.bones]
            continue
        if not active(t) and level!=59:continue
        parts=by_actor[i]
        if not parts:continue
        rig=setup(i)
        # A few accessories use a second copy of the same joint names.
        aliases={}
        def register(j):
            aliases.setdefault(go(j).m_Name,j)
            for c in obj(j).m_Children:register(c.path_id)
        register(t)
        suitable=[]
        for r in parts:
            fields=getattr(obj(r),'m_Bones',[])
            detached=[p.path_id for p in fields if p.path_id and t not in path(p.path_id)]
            if any(go(j).m_Name not in aliases for j in detached):continue
            for j in detached:rig.ids[j]=rig.joint(aliases[go(j).m_Name])
            if any(not p.path_id for p in fields):continue
            suitable.append(r)
        if not suitable:continue
        stage_rig(rig,key,suitable)
        for r in suitable:w.visibility[obj(r).m_GameObject.path_id]=False
    for i,o in src.objects.items():
        if o.type.name!='Camera':continue
        cam=obj(i)
        if obj(cam.m_GameObject.path_id).m_Name in ('Main Camera','MainCamera','RenderCamera'):
            bg=cam.m_BackGroundColor
            w.out['picture']=dict(background=[bg.r,bg.g,bg.b],fov=cam.field_of_view)
            break
    obj.cache_clear()
    owner.cache_clear()
