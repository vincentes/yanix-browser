"""Bindings on cinematic sets with animated cameras and accessory prefabs."""

import story_novel
import story_walk

SETS={
    'AbductionScene':46,
    'ConfessionScene':52,
    'CourtroomScene':44, 'TrueEndingScene':45,
    'VisualNovelScene':56, 'ThanksForPlayingScene':37,
    'HomeScene':10,
    'LivingRoomScene':15,
    'BusStopScene':35,
    'PostCreditsScene':36,
    'PostAmaiScene':60,
}

# Only these script references are reflected onto the transform hierarchy.
SCRIPTS={46:'AbductionScript',52:'AlternateConfessionScript',44:'CourtroomScript',45:'TrueEndingScript',56:'VisualNovelScript',37:'ThanksForPlayingScript',10:'SundayRivalCutsceneScript',15:'LivingRoomCutsceneScript',35:'BusStopScript',
         36:'PostCreditsScript',60:'NextRivalCutsceneScript'}

# Animation IDs and enabled renderers. The casual outfits at the bus stop
# are independent rigged accessories, attached to the animated bones below.
ACTORS={
    46:{'Vehicle':(460,[415,416,428,432,425,417,429,430,431,414,424,411,426])},
    52:{
        'Ryoba':(21278,[21361,22023]),
        'Senpai':(21246,[21363,19555,18658,18655,18659,18656]),
        'FemaleSenpai':(21243,[21357,22035,18577,18576,18573,18572]),
    },
    44:{
        'Ryoba':(11151,[11189,11188]),
        'Journalist':(11148,[11190]),
        'Judge':(11162,[11187]),
    },
    45:{'Ryoba':(1066,[1070,1071,986])},
    56:story_novel.ACTORS,37:story_walk.ACTORS,
    10:{'Ayano':(49838,[50194,50990,44819,44822])},
    15:{
        'FriendshipCamera':(7539,[]),
        'LivingRoomCamera':(7542,[]),
        'Rival':(7541,[7562,6091,6092,6093,6094,7637,6088]),
        'Yandere':(7544,[7584,6187,6184,6185,6183,7649,6087]),
        'Kitten':(7549,[7662]),
        'OfferTea':(7550,[7652,6339]),
    },
    35:{
        'Senpai':(10619,[10664,8275,8272,8273,8271,8280]),
        'FirstAmai':(10614,[10760,10769,10768,8680,8462,8435,8627,8534,8501,8638,8596,8577,8419,8558,8663,8547,8541,8415,8456,10759,10690,8214,8400]),
        'NewSenpai':(10615,[10639,8195,8187,8186,8188,8190]),
        'SecondAmai':(10616,[10760,10771,10765,8679,8461,8436,8628,8533,8500,8639,8597,8578,8420,8559,8662,8546,8540,8414,8457]),
        'BakeryAmai':(10617,[10760,10772,10767,10759,10643,8267,8207,8775]),
        'BakerySenpai':(10618,[10659,8248,8258,8257,8256,8255]),
        'ThirdAmai':(10620,[10760,10770,10764,8682,8460,8437,8625,8532,8503,8636,8595,8575,8417,8556,8665,8545,8543,8412,8459]),
        'NewAmai':(10621,[10760,8330,8344,10773,10766,8678,8464,8438,8624,8531,8499,8635,8599,8579,8421,8555,8661,8544,8539,8416,8455]),
        'SecondKizana':(10622,[10759,10687,8371,8776,8302]),
        'Info':(10623,[10709,8408,9022,8197,8127]),
    },
    36:{'Headmaster':(758,[768,765,766,767,503,497])},
    60:{
        'Camera':(3815,[]),
        'FirstTake':(3811,[3868,3827]),
        'SecondTake':(3806,[3860,3831]),
        'FirstBoard':(3801,[3832,3036,3096,3310,3032,2934,3031,3190,2881,3114,2913,2897,3030,3256,3143,3291,2952,3008,3250,3209,2968,3241,2883,3282,3258,2980,3210,3035,2890,3271,3080,3234,3274,3223,3275]),
        'SecondBoard':(3805,[3845,2949,3183,2996,3137,2986,2895,3305,3156,3309,3125,3176,2915,2879,3026,2985,2921,3095,3150,3195,3003,3170,3087,3124,3154,2994,3194,2942,3071,3146,2899,3186,3144,3179,3118]),
        'CuttingBoard':(3810,[3016]),
        'Utensil':(3808,[2989]),
        'Bow':(3803,[2947,3115,3050]),
        'Book':(3816,[3839]),
        'Phone':(3818,[3828,3862,3866,3821,3840,3838,3867,3826,3824,3842,3856,3871,3841,3878,3854]),
    },
}
BRANCHES={45:[719],37:[4712,4962],10:[23771],15:[3032,3068],35:[5304,4885,7902,6800]}
CAMERAS={46:409,52:18515,44:8318,45:932,56:24241,37:7019,10:43069,15:6062,35:8122,36:496,60:2863}
HIDDEN={52:[9695,10269,17177],44:[7992,4159],45:[720],10:[23716,36072],35:[6805,6811,6809]}
JOINTS={5:{24378:[14611,14563,14099,14102,14103],24389:[16307],24391:[16556],
           24373:[20177,20065,19885,19426],24385:[20178,19884,19427]},
        32:{7428:[4179,4231,4125,4132,4140,4269,4180],7427:[3862,3841,3861,3863,3797,3856,3873],7426:[3366]},
        45:{1066:[700,594,624,794]},15:{7541:[3040],7544:[3054]},
        35:{10621:[6510,6648,6400,5572,5616,5554,5678,5683],10615:[4351],10618:[5089,5055,5067,4972]},
        52:{21278:[16718,16438,16168,15544]},
        60:{3815:[1520],3806:[2133]}}


def references(index,level,bindings,transform):
    if index not in SCRIPTS:return
    record=next(item['fields'] for item in bindings.values() if item['type']==SCRIPTS[index])
    for field in record.values():
        for ref in field if isinstance(field,list) else [field]:
            if not isinstance(ref,dict) or ref.get('m_FileID')!=0:continue
            tid=ref['m_PathID']
            if not tid:continue
            obj=level.objects[tid]
            if obj.type.name=='Transform':transform(tid)
            if obj.type.name=='GameObject':transform(obj.read().m_Component[0].component.path_id)


# The script moves two props between animated joints. The browser samples
# these clips on the GPU side of the bridge, so the managed Transform needs
# just the parent chains at each handover, not another copy of every key.
HANDOVERS={
    'AmaiMeet_1':(6510,5540,5616,4),
    'AmaiMeet_3':(6400,5540,5572,28),
    'SenpaiMeet_3':(6400,4353,4351,28),
}


def sample_handover(level,clip,poses):
    from bisect import bisect_left
    prop,root,joint,time=HANDOVERS[clip.m_Name]
    chain=[]
    while joint!=root:
        t=level.objects[joint].read()
        chain.append((joint,level.objects[t.m_GameObject.path_id].peek_name()))
        joint=t.m_Father.path_id
    paths={'':root}
    path=[]
    for tid,name in reversed(chain):
        path.append(name)
        paths['/'.join(path)]=tid
    pose=poses.setdefault(prop,{})
    for n,curves in enumerate((clip.m_PositionCurves,clip.m_RotationCurves,clip.m_ScaleCurves)):
        for curve in curves:
            if curve.path not in paths:continue
            keys=curve.curve.m_Curve
            if not keys:continue
            idx=bisect_left(keys,time,key=lambda item:item.time)
            a,b=keys[max(0,idx-1)],keys[min(idx,len(keys)-1)]
            f=(time-a.time)/(b.time-a.time) if a.time!=b.time else 0
            axes='xyzw' if n==1 else 'xyz'
            values=[getattr(a.value,k)*(1-f)+getattr(b.value,k)*f for k in axes]
            pose.setdefault(paths[curve.path],[None]*3)[n]=values


def attach_outfit(rig,parts):
    # RiggedAccessoryAttacher builds its destination lookup by joint name.
    names={}
    def visit(tid):
        t=rig.read(tid)
        g=rig.read(t.m_GameObject.path_id)
        names.setdefault(g.m_Name,tid)
        for ch in t.m_Children:visit(ch.path_id)
    visit(rig.origin)
    for part in parts:
        for b in rig.read(part).m_Bones:
            t=rig.read(b.path_id)
            name=rig.read(t.m_GameObject.path_id).m_Name
            # Accessory-only end joints inherit the closest animated parent.
            while name not in names and t.m_Father.path_id:
                t=rig.read(t.m_Father.path_id)
                name=rig.read(t.m_GameObject.path_id).m_Name
            if name in names:rig.ids[b.path_id]=rig.joint(names[name])


def actor(world,setup,bake,key,aid,parts):
    rig=setup(aid)
    idx=world.level
    if idx==52 and key=='Ryoba':
        # This level includes fitted copies of the 1989 cast in addition to
        # the configurable player objects which run the scene controller.
        active=rig
        rig=setup(21241)
    if idx==52 and key=='Senpai':
        # The active, bald head uses the fitted hair object and its own face
        # slot. Apply the period uniform to the two clothing slots only.
        uniform=world.scene.objects[21360].read().m_Materials[1]
        body=rig.renderer(parts[0])
        body['materials'][:2]=[world.out['materials'][world.material(uniform)][:3]]*2
        parts=parts[1:]
    if idx in (44,45) and key=='Ryoba':
        from actors import ptr
        attach_outfit(rig,[parts[0]])
        dress=rig.renderer(parts[0])
        dress['materials']=[world.out['materials'][world.material(ptr(ref))][:3] for ref in world.ending_materials]
        parts=parts[1:]
    if idx==5 and (key.startswith('Flash') or key=='Corridor'):
        # Each insert plays only its default clip. Use the fitted uniform
        # with the black silhouette material on the matching skeleton.
        if key.startswith('FlashAyano'):
            parts=[(parts[0],rig.read(24648).m_Mesh),*parts[1:]]
        default=world.resolve(world.scene,rig.animation.m_Animation).peek_name()
        clips={world.resolve(world.scene,ref).peek_name() for ref in rig.animation.m_Animations if ref.path_id}
        bake(rig,key,parts,exclude=clips-{default})
        if key.startswith('Flash'):
            # Keep the pair's local offset. The camera above it moves at runtime.
            from world import matrix,flat
            pair=rig.read(rig.read(rig.origin).m_Father.path_id)
            data=world.out['cast'][key]
            data.update(parent=flat(matrix(pair)),cameraRelative=True)
            if key.startswith('FlashAyano'):data['weapon']=len(parts)-1
        return
    if idx==5 and key in ('Reflection','Stalker'):
        # Attach only the clothed school model to the shot's skeleton.
        # The selected hair has its own rig under that model's Head.
        # Preserve those extra joints and their original local offsets.
        attach_outfit(rig,[parts[0]])
    if idx==10:attach_outfit(rig,[50194])
    if idx==32 and key=='RivalAnim':attach_outfit(rig,[7560])
    if idx==56:
        if key=='Rival':attach_outfit(rig,[28454])
        parts=story_novel.outfit(rig,key,world.novel,parts)
    if idx==35:
        if key.endswith('Senpai'):
            from actors import controller,ptr
            f=controller(world.bus,'BusStopScene','BusStopScript')
            look=world.bus['BusStopScene'][str(ptr(f['Cosmetic']).path_id)]['fields']
            story_novel.casual(rig,parts[0],f,look)
            parts=parts[1:]
        accessory=[p for p in parts if p in (10759,10760)]
        if accessory:attach_outfit(rig,accessory)
    for joint in JOINTS.get(idx,{}).get(aid,[]):rig.joint(joint)
    if idx not in SCRIPTS:
        bake(rig,key,parts)
        if idx in JOINTS:
            data=world.out['cast'][key]
            data['joints']={t:rig.ids[t] for t in JOINTS[idx].get(aid,[])}
            if key=='Child':
                from story_faces import expression
                from story_curves import scalar
                expression(rig,parts[-1],data['renderers'][-1],[0])
                data['blink']=scalar(rig,data['default'],'blendShape.BlendShape.Blink')
        return
    clips=[world.resolve(world.scene,ref) for ref in rig.animation.m_Animations if ref.path_id]
    bake(rig,key,parts,exclude={c.peek_name() for c in clips})
    data=world.out['cast'][key]
    if idx in (44,45) and key=='Ryoba':
        from story_faces import expression
        expression(rig,11189 if idx==44 else 1070,data['renderers'][0],[0] if idx==44 else [0,5,12])
    if aid==3815:
        from story_curves import lens
        lens(rig,data,CAMERAS[idx])
    if idx==52 and key=='Ryoba':
        from world import matrix,flat
        up=active.read(active.origin).m_Father.path_id
        data['parent']=flat(matrix(active.read(up)))
        rig.bones[0][2:]=active.bones[0][2:]
    data['loops']=[]
    if idx==15 and key in ('Rival','Yandere'):data['cup']=parts.index(6087 if key=='Yandere' else 6088)
    if idx==56 and key=='Rival':
        data['novel']={'street':[3,4,5,6,13],'home':[0,1,2],'sisters':[7,8,9,10,11,12]}
    for obj in clips:
        name=obj.peek_name()
        if idx==56 and name not in world.novel_clips:continue
        if idx==10 and name not in ('f02_endOfWeek_00','f02_endOfWeekIdle_00'):continue
        if idx==36 and name!=data['default']:continue
        if idx==15 and 'Osana' in name and not name.endswith('_00'):continue
        clip=obj.read()
        if clip.m_WrapMode==2:data['loops'].append(name)
        # Higher layers can intentionally restore a moving joint to its
        # authored rest pose. Keep even constant keys in these masked clips.
        layer=name.startswith(('f02_amaiLipSync_','f02_smile_','f02_smugEyes_')) or name in (
            'f02_carry_00','AltYanKunFace','f02_faceCouncilGrace_00')
        try:rig.clips[name]=rig.tracks(clip,keep_bind=layer)
        except ValueError as error:
            # Static poses and blend-shape-only clips can have no joint keys.
            if str(error)!='No matching curves for rig':raise
        if aid==3815:
            for curve in clip.m_FloatCurves:
                if curve.attribute=='field of view':
                    data['fov']=[[k.time,k.value] for k in curve.curve.m_Curve]
    if idx==35 and key in ('FirstAmai','BakeryAmai'):
        split=parts.index(10759)
        data['outfits']=[list(range(split)),list(range(split,len(parts)))]
    if idx in SCRIPTS:
        data['joints']={t:b for t,b in rig.ids.items() if t==rig.origin or t in JOINTS.get(idx,{}).get(aid,())}
