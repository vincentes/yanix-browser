"""Read the second week's event destinations, controls and installed dialogue timing."""
from pathlib import Path
from school import Coordinates
from motion_length import duration as clip_duration
from school_props import pid,transform


def read(root,level,records,school,libraries,locations,script_for,schema_for):
    import UnityPy
    coords=Coordinates(level)
    days={i:dict(events=[],clips=[set(),set()]) for i in range(1,5)}
    controls=[]
    active={}
    audio={}
    effects={}
    parents={}

    def load(name):
        if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
        return libraries[name]

    def emitter():
        ref=next(entry["fields"]["AudioSourceObject"] for entry in records.values()
                 if entry["type"]=="ModernRivalEventScript" and entry["fields"]["Week"]==2)
        src=load(Path(level.externals[ref["m_FileID"]-1].path).name)
        go=src.objects[pid(ref)].read()
        parts=[src.objects[c.component.path_id] for c in go.m_Component]
        obj=next(c for c in parts if c.type.name=="MonoBehaviour" and script_for(c).m_ClassName=="AudioSourceScript")
        body=obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)
        spec=src.objects[pid(body["MyAudioSource"])].read_typetree()
        return dict(kind=body["MyAudioType"],pitch=body["Pitch"],volume=spec["m_Volume"],
                    near=spec["MinDistance"],far=spec["MaxDistance"])

    def voice(clip):
        if not pid(clip):return
        n=clip["m_FileID"]
        src=load(Path(level.externals[n-1].path).name) if n else level
        key=f"{n}-{pid(clip)}"
        asset=src.objects[pid(clip)].read()
        audio[key]=asset.m_Length
        if asset.m_Name=="PhoneVibrate":effects[key]=asset.m_Name

    def point(ref):
        if pid(ref) and not ref["m_FileID"]:coords.point(pid(ref))

    def game(gid):
        if not gid or gid in active:return
        go=level.objects[gid].read()
        active[gid]=bool(go.m_IsActive)
        tr=transform(level,gid)
        if tr.m_Father.path_id:
            parent=level.objects[tr.m_Father.path_id].read().m_GameObject.path_id
            game(parent)
            parents[gid]=parent

    def objects(refs):
        for ref in refs:
            if not ref["m_FileID"]:game(pid(ref))

    def prompt(ptr):
        obj=level.objects[pid(ptr)]
        raw=obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)
        return {k:raw[k] for k in ("ButtonActive","MinimumDistance","HideButton","Attack","Text","OffsetY")}

    def episode(key,fields):
        day=fields["Day"]
        if day not in days or fields["Week"]!=2:return
        role=days[day]
        role["events"].append(int(key))
        objects([fields["m_GameObject"],*fields["EventObject"]])
        for row in fields["Instructions"]:
            for dest in row["Destination"]:point(dest)
            voice(row["Audio"])
            for i,anim in enumerate(row["Anim"]):
                if anim in ("","Idle","Walk","Talk","PrepareFood","Wait") or not anim:continue
                sid=fields["CharIDs"][i] if i<len(fields["CharIDs"]) else 0
                sex=int(school["modern"][sid-1]["Gender"]) if sid else int(not anim.startswith("f02_"))
                role["clips"][sex].add(anim)
        for clip in fields["AlternateAudio"]:voice(clip)
        for anim in fields["AlternateAnim"]:
            if anim:role["clips"][int(not anim.startswith("f02_"))].add(anim)

    for key,r in records.items():
        fields=r["fields"]
        kind=r["type"]
        if kind=="StudentManagerScript":
            manager=fields
            for name in ("BakeSaleFoodTrays","UsualFoodTrays"):objects(fields[name])
            for name in ("BakeSaleSpots","BakeSalePrepSpots","BakeSalePlateParents"):
                for dest in fields[name]:point(dest)
            continue
        if kind=="ModernRivalEventScript":
            episode(key,fields)
            continue
        if kind=="RivalMorningEventManagerScript" and fields["Week"]==2:
            objects(fields["ObjectsToActivate"]+fields["ObjectsToDeactivate"])
            continue
        if kind=="ModernRivalSabotageScript":
            if fields["ID"]==5 or not fields["m_Enabled"]:continue
            objects([fields[k] for k in ("ObjectToEnable","ObjectToDisable","SabotageObject")])
        elif kind=="InventoryItemScript":
            if fields["ID"] not in (2,3):continue
            objects([fields["ObjectToDectivate"]])
        elif kind=="CraftableItemScript":
            if fields["ID"]!=20:continue
        elif kind not in ("ThreadSpoolScript","VentilationSystemScript"):continue
        if kind=="VentilationSystemScript":
            for room in fields["Rooms"]:point(room)
            cloud=pid(fields["StinkBombCloud"])
        loc=locations[key]
        if kind!="ModernRivalSabotageScript" and not loc["active"]:continue
        gid=pid(fields["m_GameObject"])
        game(gid)
        controls.append(dict(key=int(key),type=kind,owner=gid,tid=loc["tid"],at=loc["at"],
                             prompt=prompt(fields["Prompt"])))
    days[2]["clips"][0].add("f02_walkHoldingBag_00")
    days[4]["clips"][0].update(("f02_picnicWalk_00","f02_picnicIdle_00"))
    bodies=[]
    for gid in active:
        go=level.objects[gid].read()
        for component in go.m_Component:
            obj=level.objects[component.component.path_id]
            if obj.type.name=="Rigidbody":
                rb=obj.read()
                bodies.append([gid,rb.m_Mass,rb.m_Drag])
    # Service is available every day in week two, including Friday's separate
    # morning controller. Keep the line and waiting positions in the main grid.
    sale=next(record["fields"] for record in records.values() if record["type"]=="BakeSaleScript")
    import sale_assets
    school["sale"]=sale_assets.describe(level,manager,sale,school["grid"],load,script_for,schema_for)
    for name in ("MeetSpot","WaitSpot"):
        ref=sale[name]
        point(ref)
        school["points"][pid(ref)]=coords.points[pid(ref)]
    actors=[]
    service=[]
    for sex,template in enumerate(school["templates"]):
        student=template["StudentScript"]
        src=load(template["source"])
        if pid(student["TaroApron"]):
            link=src.objects[pid(student["TaroApron"])]
            attacher=link.read_typetree(nodes=schema_for(script_for(link)),check_read=True)
            template["taroApron"]=attacher["accessoryMaterials"][0]
        component=pid(student["CharacterAnimation"])
        wanted=set().union(*(day["clips"][sex] for day in days.values()))
        prefix="" if sex else "f02_"
        serving={prefix+n for n in ("stomachPainWalk_00","vomit_00","impatientWait_00","celebrate_00",
                                      "admire_00" if sex else "admire_01","standTexting_00")}
        lengths={}
        for ref in src.objects[component].read().m_Animations:
            if not ref.path_id:continue
            file=load(Path(src.externals[ref.file_id-1].path).name) if ref.file_id else src
            obj=file.objects[ref.path_id]
            name=obj.peek_name()
            if name and name.startswith(prefix+"bakeSale"):
                serving.add(name)
            if name not in wanted and name not in serving:continue
            lengths[name]=clip_duration(obj,scale=False)
        service.append(sorted(serving & lengths.keys()))
        actors.append(dict(source=src.name,animation=component,lengths=lengths))
        for day in days.values():day["clips"][sex]=sorted(day["clips"][sex]&lengths.keys())
    school["rivalTracks"]={str(20+day):[sorted(set(clips+service[sex]))
        for sex,clips in enumerate(spec["clips"])] for day,spec in days.items()}
    school["rivalTracks"]["25"]=service
    return dict(level=12,source=0,emitter=emitter(),days=days,actors=actors,service=service,controls=controls,active=active,cloud=cloud,
                parents=parents,audio=audio,effects=effects,points=coords.points,bodies=bodies)
