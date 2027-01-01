"""Scene and asset references for HNSGameplay."""
CONTROLLERS=set("""
    Player PlayerController PlayerHealth PlayerStamina PlayerCombo PlayerAnimator PlayerDodge
    PlayerHit PlayerUltimate Weapon Announcement FadeManager PauseMenu GameOverScreen GameplayManager
    InputManager CameraRig CameraStateMachine TargetLockCameraState OrbitCameraState CameraController
    HitStop HitStopManager HitStopShakeTarget WaveManager EnemyCoordinator Rumble DebugMenu
    CameraFilterPack_TV_Vignetting CameraFilterPack_TV_WideScreenHorizontal CinemachineImpulseSource
    CinemachineCamera
""".split())


def profiles(package,script_for,fields,convert):
    result={}
    for idx,o in package.objects.items():
        if o.type.name!='MonoBehaviour':continue
        cls=script_for(o)
        if not cls or cls.m_Namespace!='HNS':continue
        if cls.m_ClassName not in ('AnimationEventStateBehaviour','PlayerProfile','EnemyProfile','WaveProfile'):continue
        result[idx]=dict(type=cls.m_ClassName,fields=convert(fields(o)))
    return result


def controllers(package):
    motions={}
    for idx,obj in package.objects.items():
        if obj.type.name!='AnimationClip':continue
        clip=obj.read_typetree()
        muscle=clip['m_MuscleClip']
        motions[idx]=dict(name=clip['m_Name'],
            duration=round(muscle['m_StopTime']-muscle['m_StartTime'],6),
            loop=bool(muscle['m_LoopTime']),
            velocity=[round(muscle['m_AverageSpeed'][k],6) for k in 'xyz'])
    result={}
    for idx,obj in package.objects.items():
        if obj.type.name!='AnimatorController':continue
        raw=obj.read_typetree()
        data=raw['m_Controller']
        names=dict(raw['m_TOS'])
        clips=raw['m_AnimationClips']
        behaviour=raw['m_StateMachineBehaviourVectorDescription']
        events={}
        for key,span in behaviour['m_StateMachineBehaviourRanges']:
            group=behaviour['m_StateMachineBehaviourIndices']
            indices=group[span['m_StartIndex']:span['m_StartIndex']+span['m_Count']]
            events[key['m_StateID']]=[raw['m_StateMachineBehaviours'][i]['m_PathID'] for i in indices]
        props={}
        for value in data['m_Values']['data']['m_ValueArray']:
            if value['m_Type']==1:
                props[names[value['m_ID']]]=data['m_DefaultValues']['data']['m_FloatValues'][value['m_Index']]
        layers=[]
        for layer in data['m_LayerArray']:
            desc=layer['data']
            state_machine=data['m_StateMachineArray'][desc['m_StateMachineIndex']]['data']
            states={}
            for record in state_machine['m_StateConstantArray']:
                s=record['data']
                label=names[s['m_NameID']]
                nodes=[n['data'] for tree in s['m_BlendTreeConstantArray'] for n in tree['data']['m_NodeArray']]
                items=[];axes=['','']
                if nodes:
                    parent=nodes[0]
                    axes=[names.get(parent[k],'') for k in ('m_BlendEventID','m_BlendEventYID')]
                    points=parent['m_Blend2dData']['data']['m_ChildPositionArray']
                    for child,n in enumerate(nodes):
                        index=n['m_ClipID']
                        if index>=len(clips):continue
                        point=points[child-1] if points and child else {'x':0,'y':0}
                        items.append([clips[index]['m_PathID'],round(point['x'],5),round(point['y'],5),n['m_Duration']])
                states[label]=dict(speed=s['m_Speed'],parameter=names.get(s['m_SpeedParamID'],''),
                    events=events.get(s['m_FullPathID'],[]),axes=axes,clips=items)
            layers.append(dict(start=list(states)[state_machine['m_DefaultState']],states=states,weight=desc['m_DefaultWeight']))
        result[idx]=dict(layers=layers,values=props)
    return dict(controllers=result,clips=motions)


def timelines(level,package,script_for,fields):
    timelines={}
    for index,obj in level.objects.items():
        if obj.type.name!='PlayableDirector':continue
        raw=obj.read_typetree()
        asset=fields(package.objects[raw['m_PlayableAsset']['m_PathID']])
        bound={item['key']['m_PathID']:item['value']['m_PathID'] for item in raw['m_SceneBindings']}
        refs={name:v['m_PathID'] for name,v in raw['m_ExposedReferences']['m_References']}
        clips=[]
        def collect(track):
            for link in track.get('m_Tracks',track.get('m_Children',[])):
                key=link['m_PathID']
                obj=package.objects[key]
                kind=script_for(obj).m_ClassName
                if kind=='AudioTrack':continue
                content=fields(obj)
                if content.get('m_Muted'):continue
                collect(content)
                for item in content['m_Clips']:
                    entry=fields(package.objects[item['m_Asset']['m_PathID']])
                    target=bound.get(key,0)
                    if kind=='CinemachineTrack':
                        target=refs.get(entry['VirtualCamera']['exposedName']['id'],0)
                    if kind=='ControlTrack':
                        target=refs.get(entry['sourceGameObject']['exposedName']['id'],0)
                    if not target:continue
                    clips.append(dict(kind=kind,start=round(item['m_Start'],6),speed=item['m_TimeScale'],
                        length=round(item['m_Duration'],6),blend=round(item['m_BlendInDuration'],6),
                        offset=item['m_ClipIn'],target=target,clip=entry.get('m_Clip',{}).get('m_PathID',0)))
        collect(asset)
        timelines[index]=dict(duration=max(r['start']+r['length'] for r in clips),tracks=clips)
    return timelines


def contacts(package,bindings,nodes,prefabs,data):
    """Share the Animator samples that affect script-side collisions.

    Only transforms driving a collider or weapon tip (and their ancestors) are
    needed in WebAssembly. The full, original-rate pose lives in the WebGL packet.
    """
    import base64
    import numpy as np
    from animator import HumanoidAvatar
    def field(kind,name):
        return next(record["fields"][name] for record in bindings.values() if record["type"]==kind)
    player=field("Player","MyAnimator")["m_PathID"]
    weapons={ref["m_PathID"] for ref in field("Weapon","Segments")}
    avatars={}
    motions={}
    for group in [nodes,*prefabs.values()]:
        root=next((r for r in group if "animator"in r and (group is not nodes or r["animator"][0]==player)),None)
        if not root:continue
        index,controller,avatar,_=root["animator"]
        targets=weapons if group is nodes else {r["t"] for r in group
            if r!=root and ("box" in r or "capsule" in r or any(name=='TargetLockIndicator' for _,name,_ in r['components']))}
        if not targets:continue
        mapping={r["t"]:r for r in group}
        names={root["t"]:""}
        def path(t):
            if t not in names:
                r=mapping[t]
                names[t]=(path(r["up"])+"/"+r["name"]).lstrip("/")
            return names[t]
        for t in sorted(targets):path(t)
        local={v:k for k,v in names.items() if v}
        if avatar not in avatars:
            avatars[avatar]=HumanoidAvatar(package.objects[avatar].read_typetree())
        layers=data["controllers"][controller]["layers"]
        keys={row[0] for layer in layers for state in layer["states"].values() for row in state["clips"]}
        for key in sorted(keys):
            if (avatar,key) not in motions:
                motions[avatar,key]=avatars[avatar].sample(package.objects[key].read_typetree(),30)
            motion=motions[avatar,key]
            clip=data['clips'][key]
            if np.max(np.abs(motion.motion[:,:3]))>1e-6 and 'root' not in clip:
                clip['root']=base64.b64encode(motion.motion[:,:3].astype("<f4").tobytes()).decode("ascii")
            fields=[];packed=[]
            for (name,kind),values in motion.tracks.items():
                if name not in local or kind not in ("position","quaternion"):continue
                if kind=="position" and np.max(np.abs(values-motion.default[name][0]))<1.e-5:continue
                fields.append(local[name] if kind=="position" else -local[name])
                packed.append(values*(4096 if kind=="position" else 32767))
            if not packed:continue
            samples=np.rint(np.concatenate(packed,axis=1)).clip(-32767,32767).astype("<i2")
            clip.setdefault("poses",{})[index]=[fields,base64.b64encode(samples.tobytes()).decode("ascii")]
