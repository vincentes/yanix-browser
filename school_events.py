"""Original school event transforms, speech timing and motion durations."""
from pathlib import Path
import math

from asset_io import asset_file
from motion_length import duration as clip_duration

from school import path_id


def events(root,level,controllers,coords):
    records={}
    ambient={}
    gestures=set()
    durations={}
    orbits={}
    offers={}
    prompts={}
    rival_bag={}
    pool={}
    files={}
    for key,entry in controllers.items():
        kind=entry["type"]
        if not (kind=="RadioScript" and entry["fields"]["Delinquent"] or kind.endswith(("EventScript","Event1Script","Event2Script")) or kind in ("EventManagerScript",
            "RivalMorningEventManagerScript","RivalAfterClassEventManagerScript","SisterScriptsScript","DelinquentVoicesScript","ConvoManagerScript",
            "BentoScript","GenericRivalBagScript","SpyScript","MouseOrbitAndZoom","OfferHelpScript","AudioSoftwareScript")):
            continue
        fields=entry["fields"]
        go=level.objects[path_id(fields["m_GameObject"])].read()
        transform=go.m_Component[0].component.path_id
        coords.point(transform)
        records[key]=transform
        if kind=="AmbientEventScript":
            # Audio, interruption and subtitle distance are measured from
            # the parent of the first mark, not from either actor.
            mark=path_id(fields["EventLocation"][1])
            center=level.objects[mark].read().m_Father.path_id
            coords.point(center)
            ambient[key]=center
            gestures.update(("f02_benchSit_00","jojoPose_00"))
        if kind=="GenericRivalBagScript":
            rival_bag=dict(labels=[path_id(ref) for ref in fields["Label"]],
                           scale=float(go.m_Component[0].component.read().m_LocalScale.x))
        if kind in ("OsanaTuesdayLunchEventScript","OsanaPoolEventScript"):
            index=path_id(fields["PushPrompt" if kind=="OsanaTuesdayLunchEventScript" else "Prompt"])
            prompt=controllers[str(index)]["fields"]
            target=level.objects[path_id(prompt["m_GameObject"])].read()
            tid=target.m_Component[0].component.path_id
            coords.point(tid)
            prompts[str(index)]=tid
        if kind=="OsanaPoolEventScript":
            manager=controllers[str(path_id(fields["StudentManager"]))]["fields"]
            locker=controllers[str(path_id(manager["CommunalLocker"]))]["fields"]
            pool["id"]=fields["RivalID"]
            pool["hair"]=["Hair_"+fields["EventAnim"][n] for n in (1,2,3,4,6)]
            for effect,ref in (("steam",locker["SteamCloud"]),("splash",fields["BigSplash"])):
                pool[effect]=[Path(level.externals[ref["m_FileID"]-1].path).name,ref["m_PathID"]]
        if kind=="MouseOrbitAndZoom":
            m=coords.transform(transform)
            pitch=math.degrees(math.asin(max(-1,min(1,-float(m[1,2])))))
            yaw=math.degrees(math.atan2(m[0,2],m[2,2]))%360
            camera=next((p.component.read() for p in go.m_Component if level.objects[p.component.path_id].type.name=="Camera"),None)
            orbits[key]=[pitch,yaw,float(getattr(camera,"field_of_view",60))]
        for name,value in fields.items():
            for ref in value if isinstance(value,list) else [value]:
                if not isinstance(ref,dict):continue
                index=path_id(ref)
                if index:
                    coords.point(index)
                # Clock and subtitle durations also apply to unvoiced events.
                if not ref.get("m_FileID"):continue
                if not (kind=="OfferHelpScript" and name in ("ShortSilence","EventClipWeek2","AltClip")) and name not in ("EventClip","InterruptedClip") and not (kind=="SisterScriptsScript" and name=="Clips") and not (kind.startswith(("Osana","RivalMorning","RivalAfterClass")) and name.endswith("SpeechClip")):continue
                file=ref["m_FileID"]
                if file not in files:files[file]=asset_file(root/Path(level.externals[file-1].path).name)
                duration=files[file].objects[ref["m_PathID"]].read().m_Length
                durations[f'{file}-{ref["m_PathID"]}']=float(duration)
        names=fields.get("EventAnim",[])
        prefix="f02_" if kind in ("OsanaTuesdayLunchEventScript","OsanaWednesdayLunchEventScript","OsanaPoolEventScript") else ""
        gestures.update(prefix+text for text in ([names] if isinstance(names,str) else names) if text)
        if kind=="OfferHelpScript":
            gestures.add("f02_nervousLeftRight_00")
            source=next(p.component.path_id for p in go.m_Component
                        if level.objects[p.component.path_id].type.name=="AudioSource")
            spec=level.objects[source].read_typetree()
            offers[key]=dict(source=source,near=spec["MinDistance"],far=spec["MaxDistance"])
        if kind=="OsanaMorningFriendEventScript":
            for key in ("LongAnimA","LongAnimB","InterruptedAnim","AltEventAnim"):
                clips=fields.get(key,[])
                gestures.update(name for name in ([clips] if isinstance(clips,str) else clips) if name)
        if kind=="RivalMorningEventManagerScript":
            gestures.update(prefix+fields["RivalName"]+fields["Weekday"]+"_1" for prefix in ("","f02_"))
        if kind=="ConvoManagerScript":
            for key in ("FemaleDelinquentCombatAnims","FemaleCombatAnims","MaleCombatAnims"):
                gestures.update(clip for clip in fields[key] if clip)
            gestures.update(("loopingKick","f02_loopingKick","idle_20","f02_idle_20"))
        if kind=="GenericRivalEventScript":
            gestures.update(("impatientWait_00","impatience_00","f02_impatience_00"))
        if kind=="RivalAfterClassEventManagerScript":
            gestures.update(prefix+fields["Weekday"]+"_3"+suffix for prefix in ("","f02_") for suffix in "ABC")
            gestures.update(("impatientWait_00","impatience_00"))
        if kind=="OsanaFridayLunchEventScript":
            gestures.update(prefix+"Friday_3"+suffix for prefix in ("","f02_") for suffix in "ABC")
            gestures.add("impatientWait_00")
    # The player's clip belongs to the school animation list rather than the
    # student prototype. Bind its duration to the same absolute event clock.
    resources="resources.assets"
    file=next(i+1 for i,v in enumerate(level.externals) if Path(v.path).name==resources)
    if file not in files:files[file]=asset_file(root/resources)
    player={}
    for index,name in ((5745,"f02_Tuesday_2_PushBook"),(5730,"f02_sunbatheMurderA_00")):
        clip=files[file].objects[index]
        if clip.peek_name()!=name:raise ValueError("Unsupported school animation")
        player[name]=clip_duration(clip)
    return dict(transforms=records,ambient=ambient,durations=durations,gestures=sorted(gestures),orbits=orbits,prompts=prompts,
                rivalBag=rival_bag,player=player,pool=pool,offers=offers)


def lunch_items(source,proto,script_for,schema_for):
    """Retain item transforms and the controller on the student prefab's box."""
    from world import xyz
    result={}
    for key in ("Bento","Lid"):
        item=source.objects[path_id(proto["StudentScript"][key])].read()
        transform=item.m_Component[0].component.read()
        q=transform.m_LocalRotation
        # Unity Transform.localEulerAngles applies Z, then X, then Y.
        angles=(math.asin(max(-1,min(1,2*(q.w*q.x-q.y*q.z)))),
                math.atan2(2*(q.x*q.z+q.w*q.y),1-2*(q.x*q.x+q.y*q.y)),
                math.atan2(2*(q.x*q.y+q.w*q.z),1-2*(q.x*q.x+q.z*q.z)))
        result[key]=[*xyz(transform.m_LocalPosition),*(math.degrees(x) for x in angles)]
        if key=="Bento":
            for component in item.m_Component:
                obj=source.objects[component.component.path_id]
                if obj.type.name!="MonoBehaviour":continue
                script=script_for(obj)
                if script and script.m_ClassName=="GenericBentoScript":
                    proto["GenericBentoScript"]=obj.read_typetree(nodes=schema_for(script),check_read=True)
    return result


def desk_labels(level, manager, coords, script_for, schema_for):
    """Keep the NGUI desk writing in the moving group's original local space."""
    import numpy as np
    from world import flat
    relative=np.linalg.inv(coords.transform(path_id(manager["BullyGroup"])))
    labels=[]
    for index,ref in enumerate(manager["Graffiti"][1:],start=1):
        parent=level.objects[path_id(ref)].read().m_Component[0].component.read()
        for child in parent.m_Children:
            game=child.read().m_GameObject.read()
            for link in game.m_Component:
                comp=level.objects[link.component.path_id]
                if comp.type.name!="MonoBehaviour":continue
                script=script_for(comp)
                if not script or script.m_ClassName!="UILabel":continue
                props=comp.read_typetree(nodes=schema_for(script))
                font=props["mTrueTypeFont"]
                color=props["mColor"]
                labels.append(dict(group=index,matrix=flat(relative@coords.transform(child.path_id)),
                                   text=props["mText"],size=props["mFontSize"],
                                   w=props["mWidth"],h=props["mHeight"],
                                   color=[color[k] for k in "rgba"],
                                   font=[Path(level.externals[font["m_FileID"]-1].path).name,font["m_PathID"]]))
    return labels


def motions(root,files,source,proto,gestures):
    actor=proto["StudentScript"]
    animation=source.objects[path_id(actor["CharacterAnimation"])].read()
    wanted=set(gestures)
    from school_proximity import proximity_clips
    from school_hearing import hearing_clips
    wanted.update(proximity_clips(proto))
    wanted.update(hearing_clips(proto))
    wanted.update(actor.get(field) for field in (
        "OriginalSprintAnim","SprintAnim","ScaredAnim","SocialFearAnim","LeanAnim",
        "WalkBackAnim","PhoneAnim","SleuthReactAnim","SleuthSprintAnim","FreakAnim",
        "TerrifiedAnim","CowerAnim","DiscoverPhoneAnim","ReportAnim","AlertAnim",
        "ShockAnim","BullyReactAnim","ScreamAnim","StopAnim","GuardAnim","PonderAnim",
        "DistractAnim","ScaredIdleAnim","AggressiveAnim","ThreatenedAnim",
        "CallAnim","PickUpAnim","InspectAnim","InspectBloodAnim","LandLineAnim","ParanoidAnim",
        "SleuthIdleAnim","SleuthWalkAnim","SleuthScanAnim","SleuthReportAnim","TossNoteAnim","KeepNoteAnim",
        "ParanoidWalkAnim","SocialReportAnim","SocialTerrorAnim","EvilAnim","EvilWitnessAnim",
        "CowardAnim","DefendAnim","PinDownAnim","ReadyToFightAnim","SprayAnim",
        "StruggleAnim","StruggleWonAnim","StruggleLostAnim","CounterAnim",
        "EmeticAnim","HeadacheAnim","HeadacheSitAnim","PrepareFoodAnim") if actor.get(field))
    wanted.update(("onComputer_00","f02_onComputer_00","thinking_00","f02_thinking_00","impatientWait_00","f02_impatientWait_00",
                   "f02_pondering_00","idleConfident_00","walkConfident_00","idleChill_01","walkChill_01",
                   "idleChill_00","walkChill_00","f02_idleGraceful_00","f02_walkGraceful_00",
                   "f02_idleScholarly_00","f02_walkScholarly_00"))
    wanted.update(("delinquentTexting_00","standTexting_00","f02_standTexting_00","f02_socialCameraPose_00",
                   "f02_walkTalk_00","f02_walkTalk_01","walkTough_00","idleTough_00","f02_walkTough_00","f02_idleTough_00"))
    wanted.update(actor.get(key) for key in ("ThinkAnim","PatrolAnim","BulliedIdleAnim","BulliedWalkAnim","BullyVictimAnim","SadSitAnim","StripAnim") if actor.get(key))
    for field in ("PhoneAnims","ScaredAnims","ReactionAnims","SleuthAnims","DelinquentAnims","GossipAnims"):
        wanted.update(name for name in actor.get(field,[]) if isinstance(name,str) and name)
    for anim in ("scaredIdle_01","phoneSprint_00","cower_00","coward_00","panic_00",
                 "scaredIdle_00","confess_00","search_00","suspicious_00","struggleLoseB_00",
                 "struggleWinB_00","struggleB_00","report_00","holdPhone_00","horrified_00"):
        wanted.add(("" if actor["Male"] else "f02_")+anim)
    if "ShoeRemovalScript" in proto:
        shoes=proto["ShoeRemovalScript"]
        wanted.update((shoes["RemoveCasualAnim"]+"5_00",shoes["RemoveSchoolAnim"]+"5_01"))
    wanted.update(clip for clip in actor.get("AnimationNames",[]) if clip)
    wanted.update(actor[k] for k in ("IdleAnim","WalkAnim","RunAnim") if actor.get(k))
    prefix="" if actor["Male"] else "f02_"
    for name in ("bullyDesk_00","bullyEraser_00","bullyGiggle_00","bullyLaugh_00",
                 "studentPickUp_00","pondering_00","thinking_00","cornerPeek_00","Monday_2A","Monday_2B","stomachPainWalk_00","vomit_00","washFace_00",
                 "poisonDeath_00","witnessPoisoning_00","headacheWalk_00","headacheIdle_00","infirmaryRest_00","eatItem_00","giveItem_00"):
        wanted.add(prefix+name)
    for name in ("burning_00","electrocution_00","dodge_00","roofPushB_00","crushed_00",
                 "brokenIdle_00","brokenSit_00","brokenWalk_00","brokenStandUp_00","murderSuicide_00","murderSuicide_01",
                 "brokenAttackFailA_00","brokenAttackFailB_00","suicide_00","carryDisposeB_00","robotKillB_00","removeBoxCutter_00",
                 "scaredIdle_01","snapDie_00","snapBashB_00","snapGougeB_00","snapImpaleB_00","snapSnapB_00","snapStompB_00",
                 "kneelPhone_00","freezerMurder_B","smotherB_00","ClappingErasers_00","performing_00"):
        wanted.add(prefix+name)
    if actor["Male"]:
        wanted.update(("trip_00","runFeminine_00","fountainDrown_00_B","pushIntoIronMaiden_01_B",
                       "senpaiRivalCorpseReaction_00","senpaiRivalCorpseCry_00"))
    else:
        wanted.update(("f02_vocalSingA_00","f02_guitarPlayA_00","f02_guitarPlayB_00","f02_drumsPlay_00","f02_keysPlay_00",
                       "f02_waterPlant_00","f02_startFire_00","f02_inspectLoop_00",
                       "f02_fountainDrownB_00","f02_fanMurderB_00","f02_sunbatheSleep_00",
                       "f02_friendCorpseReaction_00","f02_friendCorpseCry_00",
                       "f02_pushIntoIronMaiden_00_B","f02_lockerPose_00"))
    wanted.add("toiletDrown_00_B" if actor["Male"] else "f02_toiletDrownB_00")
    if not actor["Male"]:
        wanted.update(("f02_sadWalk_00","f02_sadDeskSit_00","f02_teacherPickUp_00",
                       "f02_teacherInspect_00","f02_callIdle_00","f02_socialReport_00",
                       "f02_surprised_00","f02_paranoidIdle_00","f02_readyToFight_00"))
    else:
        wanted.update(("paranoidIdle_00","surprised_00","delinquentCombatIdle_00","delinquentShock_00"))
        wanted.update("senpai"+cause+"Reaction_00" for cause in ("Blood","Creepy","Fight","Insanity","Weapon"))
        wanted.update(f"senpaiMurderReaction_0{n}" for n in range(1,6))
    result={}
    for ref in animation.m_Animations:
        if not ref.path_id:continue
        file=source
        if ref.file_id:
            name=Path(source.externals[ref.file_id-1].path).name
            if name not in files:files[name]=asset_file(root/name)
            file=files[name]
        obj=file.objects[ref.path_id]
        name=obj.peek_name()
        if name not in wanted:continue
        result[name]=clip_duration(obj)
        wanted.remove(name)
        if not wanted:break
    return result


def audio_desk(level, controllers, script_for, schema_for, coords, config, events):
    """Resolve the two computer monitors and the conversation editor's first action."""
    from world import flat
    screens = {}
    for entry in controllers.values():
        fields = entry["fields"]
        if entry["type"] == "OsanaFridayBeforeClassEvent1Script":
            monitor = fields["Yoogle"]
        elif entry["type"] == "AudioSoftwareScript":
            monitor = fields["Screen"]
            config["eraObjects"][path_id(fields["YoogleScreen"])] = 0
            prompt = level.objects[path_id(fields["Prompt"])]
            settings = prompt.read_typetree(nodes=schema_for(script_for(prompt)), check_read=True)
            owner = level.objects[path_id(fields["m_GameObject"])].read()
            source = next(part.component.path_id for part in owner.m_Component
                          if level.objects[part.component.path_id].type.name == "AudioSource")
            events["audioDesk"] = dict(label=settings["Text"][0], distance=settings["MinimumDistance"],
                                        offset=settings["OffsetY"][0], source=source, screens=screens)
        else:
            continue
        go = path_id(monitor)
        tid = level.objects[go].read().m_Component[0].component.path_id
        coords.point(tid)
        screens[str(go)] = tid
        config.setdefault("eventObjects", []).append(go)
        config["eraObjects"][go] = 1
        events.setdefault("props", {})[str(go)] = dict(ids=[go], pivot=flat(coords.transform(tid)))
