"""Resolve the references used by the installed student manager, without opening saves."""

from pathlib import Path
import math
import io,zipfile,base64
import json

import numpy as np
from asset_io import asset_file

from world import matrix,flat,xyz


def path_id(obj):
    return obj.get("m_PathID",0) if obj and not obj.get("m_FileID",0) else 0


class Coordinates:
    def __init__(self, level):
        self.level=level
        self.world={}
        self.points={}
        self.children={}

    def transform(self, i):
        if i not in self.world:
            record=self.level.objects[i].read()
            local=matrix(record)
            parent=record.m_Father.path_id
            self.world[i]=self.transform(parent)@local if parent else local
            self.children[i]=[p.path_id for p in record.m_Children]
        return self.world[i]

    def point(self,i,children=False):
        obj=self.level.objects.get(i)
        if not obj or obj.type.name!="Transform":
            return
        m=self.transform(i)
        if i not in self.points:
            self.points[i]=[round(float(x),4) for x in (*m[:3,3], math.atan2(m[0,2],m[2,2]))]
        if children and len(self.points[i])==4:
            self.points[i].append(self.children[i])
            for j in self.children[i]:
                self.point(j)


def sliding_pose(panel, fields, index):
    # Some doors were saved against the wall even though the controller
    # starts closed. Keep the baked mesh origin separate from the script's
    # initial local position so both the panel and collider start in sync.
    if fields["Swinging"]:return
    x,y,z=panel["position"]
    start=fields["OpenPositions" if fields["Open"] else "ClosedPositions"][index]
    if abs(start-x)>1e-5:
        panel["bakedX"]=x
        panel["position"]=(start,y,z)


def door_data(level,controllers,coords,script_for,schema_for,era_objects):
    doors=[]
    alternatives={}
    def parts(i):
        t=level.objects[i].read()
        ids=[t.m_GameObject.path_id]
        for ref in t.m_Children:
            ids.extend(parts(ref.path_id))
        return ids
    def root_for(fields):
        go=level.objects[path_id(fields["m_GameObject"])].read()
        return go.m_Component[0].component.path_id
    def activation(i):
        enabled=True
        era=0
        while i:
            t=level.objects[i].read()
            obj=t.m_GameObject.path_id
            active=level.objects[obj].read().m_IsActive
            if obj in era_objects:era=era_objects[obj]
            elif not active:return False,0
            enabled=enabled and active
            i=t.m_Father.path_id
        return enabled,era
    def opener(root,key):
        # DoorOpenerScript.Start reshapes the student trigger. Use the actual
        # child transform, including the parent's orientation and scale.
        for child in coords.children[root]:
            t=level.objects[child].read()
            obj=level.objects[t.m_GameObject.path_id].read()
            if not obj.m_IsActive:continue
            parts=[level.objects[r.component.path_id] for r in obj.m_Component]
            for part in parts:
                if part.type.name!="MonoBehaviour":continue
                script=script_for(part)
                if not script or script.m_ClassName!="DoorOpenerScript":continue
                state=part.read_typetree(nodes=schema_for(script))
                if not state["m_Enabled"] or path_id(state["Door"])!=key:continue
                collider=next(p.read() for p in parts if p.type.name=="BoxCollider")
                if not collider.m_Enabled or not collider.m_IsTrigger:continue
                local=matrix(t)
                x,y,z=xyz(collider.m_Size)
                if y>=.5:
                    local[1,3]=.15
                    y,z=.3,y
                box=np.diag([x,y,z,1.])
                box[:3,3]=xyz(collider.m_Center)
                return flat(coords.transform(root)@local@box)
        return None
    for key,entry in controllers.items():
        f=entry["fields"]
        if entry["type"]!="DoorScript" or f["DisableSelf"]:continue
        root=root_for(f)
        enabled,era=activation(root)
        if not enabled and era not in (1,2):continue
        coords.point(root)
        panels=[]
        for index,ref in enumerate(f["Doors"]):
            i=path_id(ref)
            if not i:continue
            coords.point(i)
            t=level.objects[i].read()
            parent=coords.transform(t.m_Father.path_id)
            travel=abs(f["Swing"] if f["Swinging"] else f["OpenPositions"][index]-f["ClosedPositions"][index])
            panels.append(dict(ids=parts(i),pivot=flat(coords.transform(i)),parent=flat(parent),position=xyz(t.m_LocalPosition),travel=travel))
            sliding_pose(panels[-1],f,index)
        if not panels:continue
        at=coords.points[root][:4]
        if not enabled:
            # StudentManager switches entire club-room hierarchies. Pair
            # colocated doorways without renumbering saved panel state.
            alternatives[tuple(at[:3])]=dict(era=era,panels=panels,name=f["RoomName"],
                opener=opener(root,int(key)),inactive=not f["m_Enabled"])
            continue
        doors.append(dict(key=int(key),root=root,at=at,panels=panels,name=f["RoomName"],
                          opener=opener(root,int(key)),locked=bool(f["Locked"]),opened=bool(f["Open"]),swing=bool(f["Swinging"])))
    for door in doors:
        other=alternatives.get(tuple(door["at"][:3]))
        if other and len(other["panels"])==len(door["panels"]):
            door["alternative"]=other
    return doors


def athletics(root,files,source,proto):
    # Record the actual duration and final hip offset of a sports motion so
    # pathfinding can resume at the character's landing or climb-out point.
    animation=source.objects[path_id(proto["StudentScript"]["CharacterAnimation"])].read()
    motions={}
    prefix="" if proto["StudentScript"]["Male"] else "f02_"
    wanted={prefix+s for s in ("stretch_00","stretch_01","stretch_02","poolDive_00","poolSwim_00","poolExit_00")}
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
        clip=obj.read()
        duration=max(c.curve.m_Curve[-1].time for curves in
                     (clip.m_PositionCurves,clip.m_RotationCurves,clip.m_ScaleCurves)
                     for c in curves if c.curve.m_Curve)
        hips=next((xyz(c.curve.m_Curve[-1].value) for c in clip.m_PositionCurves if c.path=="PelvisRoot/Hips"),[0,0,0])
        motions[name]=[duration,*hips]
        wanted.remove(name)
        if not wanted:break
    return motions


def weapon_case(level,script,grid,script_for,schema_for):
    """Keep the key and hinged panel separate when streaming the office."""
    coords=Coordinates(level)
    def fields(obj):
        return obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)
    source=fields(script)
    def prompt(name):
        p=fields(level.objects[path_id(source[name])])
        obj=level.objects[path_id(p["m_GameObject"])]
        tid=obj.read().m_Component[0].component.path_id
        coords.point(tid)
        return dict(id=obj.path_id,at=coords.points[tid][:3],distance=p["MinimumDistance"],
                    labels=p["Text"],offset=p["OffsetY"],hidden=p["HideButton"])
    key=prompt("KeyPrompt")
    tid=path_id(source["Door"])
    door=level.objects[tid].read().m_GameObject.path_id
    grid["weaponCase"]=dict(key=key,latch=prompt("CasePrompt"),door=door,
                            pivot=flat(coords.transform(tid)),rotation=source["Rotation"])
    grid.setdefault("eventObjects",[]).extend([key["id"],door])


def bindings(root,level,controllers,script_for,schema_for):
    manager=next(v['fields'] for v in controllers.values() if v['type']=='StudentManagerScript')
    coords=Coordinates(level)
    for item in controllers.values():
        if item["type"] in ("TrailWindowScript", "SchemesScript"):
            for name, dest in item["fields"].items():
                if not name.endswith("Destinations") or not isinstance(dest,list):
                    continue
                for ptr in dest:
                    if path_id(ptr):
                        coords.point(path_id(ptr))
    for key,val in manager.items():
        if isinstance(val,list):
            for entry in val:
                if isinstance(entry,dict):
                    coords.point(path_id(entry),key=='GardeningPatrols')
        elif isinstance(val,dict):
            i=path_id(val)
            coords.point(i)
            fields=controllers.get(str(i),{}).get('fields',{})
            for ref in fields.get("List",[]):
                coords.point(path_id(ref),key in ('Patrols','EightiesPatrols','CleaningSpots','Clubs','EightiesClubs','SearchPatrols'))
    # ListScript.Start rebuilds the student-indexed withdrawal points from the
    # transform's children. The serialized list alone contains only ten IDs.
    away=controllers[str(path_id(manager["GoAwaySpots"]))]["fields"]
    away_root=level.objects[path_id(away["m_GameObject"])].read().m_Component[0].component.path_id
    coords.point(away_root,True)
    # Collider.bounds returns a world-axis-aligned box, including parent scale.
    areas={}
    for name in ("LockerRoomArea","MaleLockerRoomArea","WestBathroomArea","EastBathroomArea",
                 "GardenArea","TreeArea","PoolStairs",
                 "IncineratorArea","HeadmasterArea","TranqArea","FacultyRoom","EastFountain","WestFountain","NEStairs","NWStairs","SEStairs","SWStairs"):
        area=level.objects[path_id(manager[name])].read()
        root_id=level.objects[area.m_GameObject.path_id].read().m_Component[0].component.path_id
        model=coords.transform(root_id)
        center=(model @ [*xyz(area.m_Center),1])[:3]
        extent=np.abs(model[:3,:3]) @ (np.asarray(xyz(area.m_Size))*.5)
        areas[name]=[*map(float,center-extent),*map(float,center+extent)]
    # PopulationManager's List<AreaScript> counts actual people inside
    # each trigger. Preserve its ordering to break ties the same way.
    population=[]
    definitions=controllers[str(path_id(manager["PopulationManager"]))]["fields"]
    for ref in definitions["_definedAreas"]:
        area_id=path_id(ref)
        if not area_id:continue
        entry=controllers[str(area_id)]["fields"]
        go=level.objects[path_id(entry["m_GameObject"])].read()
        tid=go.m_Component[0].component.path_id
        shape=next((level.objects[c.component.path_id] for c in go.m_Component
                    if level.objects[c.component.path_id].type.name=="BoxCollider"),None)
        if not shape:continue
        box=shape.read()
        model=coords.transform(tid)
        center=(model @ [*xyz(box.m_Center),1])[:3]
        extent=np.abs(model[:3,:3]) @ (np.asarray(xyz(box.m_Size))*.5)
        coords.point(tid)
        population.append([area_id,tid,*map(float,center-extent),*map(float,center+extent)])
    hide=controllers[str(path_id(manager["HidingSpots"]))]["fields"]
    hiding=level.objects[path_id(hide["m_GameObject"])].read().m_Component[0].component.path_id
    coords.point(hiding,True)
    club_views={}
    game_chairs={}
    game_console={}
    for entry in controllers.values():
        if entry["type"] in ("ComputerGamesScript","TypewriterScript"):
            for prompt in entry["fields"].get("ComputerGames",[entry["fields"].get("Prompt")]):
                index=path_id(prompt)
                if not index:continue
                obj=level.objects[index]
                go=level.objects[obj.parse_monobehaviour_head().m_GameObject.path_id].read()
                point=go.m_Component[0].component.path_id
                coords.point(point)
                view=obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)
                game_console[index]=dict(point=point,controller=entry["type"],text=view["Text"][0],distance=view["MinimumDistance"],
                    offset=view["OffsetY"][0],matrix=flat(coords.transform(point)))
            for chair in entry["fields"].get("Chairs",[]):
                index=path_id(chair)
                if not index:continue
                component=level.objects[index].read()
                go=level.objects[component.m_GameObject.path_id].read()
                game_chairs[index]=go.m_Component[0].component.path_id
                coords.point(game_chairs[index])
        if entry["type"] in ("ClubManagerScript","PracticeWindowScript","ComputerGamesScript"):
            for key,values in entry["fields"].items():
                for item in values if isinstance(values,list) else [values]:
                    if isinstance(item,dict) and item.get("m_FileID")==0:
                        index=path_id(item)
                        coords.point(index)
                        if index and key in ("ClubVantages","ElightiesVantageLMC"):
                            m=coords.transform(index)
                            club_views[index]=round(math.atan2(-m[1,2],math.hypot(m[0,2],m[2,2])),6)
        if entry["type"]=="ConfessionManagerScript":
            for name in ("SenpaiPOV","ReactionPOV","OriginalPOV","ConfessionCamera"):
                coords.point(path_id(entry["fields"][name]))
        if entry["type"]=="CleaningManagerScript":
            for value in entry["fields"].values():
                if isinstance(value,list):
                    for ref in value: coords.point(path_id(ref), True)
    for entry in manager["Seats"]:
        for ref in controllers.get(str(path_id(entry)),{}).get('fields',{}).get('List',[]):
            coords.point(path_id(ref))

    # The prefab file has its own PPtr namespace and prototypes for each gender.
    files={}
    from school_events import events,motions,lunch_items,audio_desk,desk_labels
    from school_blood import footprints,prototype
    event_data=events(root,level,controllers,coords)
    from school_wear import metadata as wearables
    wear=wearables(level,controllers,script_for,schema_for)
    from school_snacks import catalog
    vending=catalog(root,level,controllers,coords,files,script_for,schema_for)
    event_data["deskLabels"]=desk_labels(level,manager,coords,script_for,schema_for)
    from school_notes import marker,offer_tracks
    event_data["notes"]=marker(level,controllers,manager,script_for,schema_for)
    templates=[]
    for label in ("StudentChan","StudentKun"):
        ref=manager[label]
        name=Path(level.externals[ref['m_FileID']-1].path).name
        if name not in files:
            files[name]=asset_file(root/name)
        source=files[name]
        go=source.objects[ref['m_PathID']].read()
        proto={"source":name}
        for c in go.m_Component:
            obj=source.objects[c.component.path_id]
            if obj.type.name!='MonoBehaviour':
                continue
            script=script_for(obj)
            if script and script.m_ClassName in ("StudentScript","CosmeticScript","RagdollScript","TalkingScript","GenericBentoScript","TaskScript"):
                proto[script.m_ClassName]=obj.read_typetree(nodes=schema_for(script),check_read=True)
        # The same opaque pickup cover is used by both student rigs.
        if not templates:
            item=source.objects[path_id(proto["RagdollScript"]["BodyParts"][0])].read()
            for part in item.m_Component:
                component=source.objects[part.component.path_id]
                if component.type.name!="MonoBehaviour":continue
                script=script_for(component)
                if script and script.m_ClassName=="BodyPartScript":
                    fields=component.read_typetree(nodes=schema_for(script),check_read=True)
                    proto["partCover"]=path_id(fields["GarbageBag"])
                    break
        snap=source.objects[path_id(proto["StudentScript"]["SnapStudent"])]
        definition=script_for(snap)
        if definition and definition.m_ClassName=="SnapStudentScript":
            proto["SnapStudentScript"]=snap.read_typetree(nodes=schema_for(definition),check_read=True)
        shoes=source.objects[path_id(proto["StudentScript"]["ShoeRemoval"])]
        definition=script_for(shoes)
        if definition and definition.m_ClassName=="ShoeRemovalScript":
            proto["ShoeRemovalScript"]=shoes.read_typetree(nodes=schema_for(definition),check_read=True)
        proto["blood"]=prototype(root,files,source,proto,script_for,schema_for)
        if not templates:
            proto["blood"]["prints"]=footprints(level,controllers,source,script_for,schema_for)
            proto["helpAnimations"]=offer_tracks(root,level,controllers,files)
        proto["athletics"]=athletics(root,files,source,proto)
        proto["lunchItems"]=lunch_items(source,proto,script_for,schema_for)
        gestures=event_data["gestures"]+[proto["StudentScript"][field] for field in ("EatChipsAnim","DrinkFountainAnim","Nod2Anim","GossipAnim")]
        proto["eventMotions"]=motions(root,files,source,proto,gestures)
        templates.append(proto)
    # This is game data for the interpreter. Do not inspect native profile files.
    def roster(filename):
        rows=json.loads((root/'StreamingAssets'/'JSON'/filename).read_text(encoding="utf-8-sig"))
        if not isinstance(rows,list) or len(rows)!=100 or any(int(r['ID'])!=j for j,r in enumerate(rows,1)):
            raise ValueError(f"Unexpected roster layout in {filename}")
        return rows
    astar=next(v["fields"] for v in controllers.values() if v["type"]=="AstarPath")
    with zipfile.ZipFile(io.BytesIO(base64.b64decode(astar["data"]["dataString"]))) as archive:
        config=json.loads(archive.read("graph0.json"))
    # Both sets are present in the serialized campus. The manager normally
    # switches the roots before the first physics scan and display frame.
    era_objects={}
    for number,fields in ((1,("ModernDayProps","InfoClubRoom","InfoClubProps","ModernDayScienceClub",
                              "ModernDayScienceProps","ModernDayPropsLMC","ModernDayRoomLMC")),
                          (2,("EightiesProps","NewspaperClubProps","NewspaperClubRoom","EightiesPropsLMC",
                              "EightiesRoomLMC","EightiesScienceClub","EightiesScienceProps")),
                          (0,("PoolPhotoShootCameras",))):
        for key in fields:
            refs=manager[key]
            for item in refs if isinstance(refs,list) else [refs]:
                if path_id(item):era_objects[path_id(item)]=number
    # StudentManager.Start disables this entire hierarchy and re-enables
    # it only for a modern Week 2 sale. Keep a distinct collision variant.
    if sale:=path_id(manager.get("BakeSale")):
        sale_object=level.objects[sale].parse_monobehaviour_head().m_GameObject.path_id
        era_objects[sale_object]=3
        config["bakeSale"]=sale_object
    from school_office import describe as describe_office
    office=describe_office(root,level,controllers,coords,era_objects)
    config["eraObjects"]=era_objects
    from school_vision import outlines
    config["vision"]=outlines(level,script_for,schema_for)
    anchors={}
    work={}
    for key,entry in controllers.items():
        if entry["type"]=="GenericEightiesTaskScript":
            for name in ("PropDestination","Destination","Prop"):
                coords.point(path_id(entry["fields"][name]))
        if entry["type"]=="SewingMachineScript":
            chair=level.objects[path_id(entry["fields"]["Chair"])].read()
            go=level.objects[chair.m_GameObject.path_id].read()
            t=level.objects[path_id(entry["fields"]["m_GameObject"])].read().m_Component[0].component.path_id
            parent=level.objects[t].read().m_Father.path_id
            work["chair"]=go.m_Component[0].component.path_id
            work["machine"]=level.objects[parent].read().m_Father.path_id
            for point in work.values():coords.point(point)
        if entry["type"] not in {"PortalScript","YandereShoeLockerScript","HeadmasterScript"}: continue
        go=level.objects[path_id(entry["fields"]["m_GameObject"])].read()
        tid=go.m_Component[0].component.path_id
        coords.point(tid)
        anchors[entry["type"]]=tid
    doors=door_data(level,controllers,coords,script_for,schema_for,era_objects)
    player=next(v["fields"] for v in controllers.values() if v["type"]=="YandereScript")
    def prop_parts(i):
        t=level.objects[i].read()
        yield t.m_GameObject.path_id
        for ref in t.m_Children:
            yield from prop_parts(ref.path_id)
    def hand(which):
        i=path_id(player[which])
        p=i
        while p:
            t=level.objects[p].read()
            name=level.objects[t.m_GameObject.path_id].read().m_Name
            if name in ("LeftHand","RightHand"):
                return {"joint":name,"offset":flat(np.linalg.inv(coords.transform(p))@coords.transform(i))}
            p=t.m_Father.path_id
        raise ValueError("Hand transform missing from player rig")
    hands=[hand("ItemParent"),hand("LeftItemParent")]
    audio_desk(level,controllers,script_for,schema_for,coords,config,event_data)
    props={}
    for key,entry in controllers.items():
        if entry["type"] in {"GenericRivalBagScript","BentoScript"}:
            tid=event_data["transforms"][key]
            ids=list(prop_parts(tid))
            config.setdefault("eventObjects",[]).extend(ids)
            event_data.setdefault("props",{})[key]={"ids":ids,"pivot":flat(coords.transform(tid))}
        if entry["type"] not in {"ContainerScript","BookbagScript","WeaponScript","TaskPickupScript","PoisonBottleScript","CollectibleScript","PickUpScript","GloveScript","MaskScript","CardboardBoxScript","SchoolMangaScript","RadioScript","CraftableItemScript"}:continue
        f=entry["fields"]
        go=level.objects[path_id(f["m_GameObject"])].read()
        t=go.m_Component[0].component.path_id
        props[key]={"ids":list(prop_parts(t)),"pivot":flat(coords.transform(t)),"left":bool(f.get("LeftHand"))}
        # The medicine cabinet shell surrounds its shelf. Its sliding door
        # and controller still block use until the cabinet actually opens.
        if int(key) == 282010:
            props[key]["reachIds"] = [*props[key]["ids"], 31146]
        # The four phone deliveries start hidden at an off-campus placeholder.
        if entry["type"] == "PoisonBottleScript" and int(key) in (277476, 276962, 279082, 282011):
            props[key]["delivery"] = True
            config.setdefault("deliveryObjects", []).extend(props[key]["ids"])
            config.setdefault("eventObjects", []).extend(props[key]["ids"])
        # The garden tool shares its original pickup pivot with the tree.
        # Match the adjusted spawn in Items.cs and keep the original angle.
        if str(key) == "280017":
            props[key]["pivot"][3] += .18
        if f.get("Sign") and entry["type"]=="PickUpScript":
            from school_pool_sign import trigger
            props[key]["closure"]=trigger(level,coords,f,script_for,schema_for)
        if (f.get("Weight") or f.get("Sign")) and entry["type"]=="PickUpScript":
            prompt=level.objects[path_id(f["Prompt"])]
            fields=prompt.read_typetree(nodes=schema_for(script_for(prompt)),check_read=True)
            props[key]["height"]=fields["OffsetY"][3]
        if entry["type"] in {"BookbagScript","ContainerScript","GloveScript","MaskScript","CardboardBoxScript"} or f.get("Tinfoil") or f.get("Weight") or f.get("Sign"):
            config.setdefault("eventObjects",[]).extend(props[key]["ids"])
    def label_for(ref):
        if not path_id(ref):return ""
        head=level.objects[path_id(ref)].parse_monobehaviour_head()
        go=level.objects[head.m_GameObject.path_id].read()
        tr=level.objects[go.m_Component[0].component.path_id].read()
        for child in tr.m_Children:
            item=level.objects[child.path_id].read()
            obj=level.objects[item.m_GameObject.path_id].read()
            for link in obj.m_Component[1:]:
                component=level.objects[link.component.path_id]
                if component.type.name!="MonoBehaviour":continue
                script=script_for(component)
                if script and script.m_ClassName=="UILabel":
                    return component.read_typetree(nodes=schema_for(script),check_read=True)["mText"]
        return ""
    social=next(v["fields"] for v in controllers.values() if v["type"]=="SocialScript")
    choices={key:[label_for(ref) for ref in social[key][1:]] for key in ("Button","ComplimentButton","ShowOffButton")}
    credits=json.loads((root/"StreamingAssets"/"JSON"/"Credits.json").read_text(encoding="utf-8-sig"))
    from school_zones import restricted_rooms
    return {"restricted":restricted_rooms(level,controllers,coords),"office":office,"events":event_data,"wear":wear,"vending":vending,"goAway":away_root,"hiding":hiding,"population":population,"areas":areas,"clubViews":club_views,"gameChairs":game_chairs,"computers":game_console,"work":work,"hands":hands,"props":props,"choices":choices,"credits":credits,"topics":roster("Topics.json"),"old_topics":roster("EightiesTopics.json"),"anchors":anchors,"doors":doors,"grid":config,"points":coords.points,"templates":templates,"modern":roster("Students.json"),"classic":roster("Eighties.json")}
