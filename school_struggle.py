"""Bind the inserted player and witness motions to the native camera and bar."""
from pathlib import Path
from math import atan2

from school_events import clip_duration

player_clips={
    prefix+action+"A_00" for prefix in ("f02_struggle","f02_teacherStruggle")
    for action in ("","Win","Lose")
}
player_clips.update(("f02_teacherCounterA_00","f02_moCounterA_00",
                     "f02_pinDownPanic_00","f02_pinDown_00","f02_pinDownLoop_00"))
teacher_clips={"f02_teacherStruggle"+action+"B_00" for action in ("","Win","Lose")}
teacher_clips.update(("f02_teacherCounterB_00","f02_moCounterB_00"))


def read(root,level,records,school,libraries):
    import UnityPy
    def fields(name):
        return next(r["fields"] for r in records.values() if r["type"]==name)
    def source(name):
        if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
        return libraries[name]
    def times(asset,person,wanted):
        times={}
        animation=asset.objects[person["CharacterAnimation"]["m_PathID"]].read()
        for ref in animation.m_Animations:
            if not ref.path_id:continue
            host=source(Path(asset.externals[ref.file_id-1].path).name) if ref.file_id else asset
            clip=host.objects[ref.path_id]
            name=clip.peek_name()
            if name in wanted:times[name]=clip_duration(clip)
            if len(times)==len(wanted):break
        return times
    def pos(field):
        t=level.objects[camera[field]["m_PathID"]].read()
        v=t.m_LocalPosition
        return [v.x,v.y,v.z]
    def fallback_room():
        # StudentScript.TeleportToBlackCube activates an unlit box made of
        # six matching quads. Read their opposite planes and shared color.
        game=level.objects[fields("StudentManagerScript")["BlackCube"]["m_PathID"]].read()
        tr=level.objects[game.m_Component[0].component.path_id].read()
        surfaces=[]
        for child in tr.m_Children:
            transform=level.objects[child.path_id].read()
            go=level.objects[transform.m_GameObject.path_id].read()
            for ref in go.m_Component:
                part=level.objects[ref.component.path_id]
                if part.type.name!="MeshRenderer":continue
                p=transform.m_LocalPosition
                surfaces.append((p.x,p.y,p.z))
                material=part.read().m_Materials[0]
        host=source(Path(level.externals[material.file_id-1].path).name) if material.file_id else level
        color=dict(host.objects[material.path_id].read().m_SavedProperties.m_Colors)["_Color"]
        return dict(size=[max(axis)-min(axis) for axis in zip(*surfaces)],
                    color=[color.r,color.g,color.b])
    camera=fields("ShoulderCameraScript")
    hero=fields("YandereScript")
    for template in school["templates"]:
        student=template["StudentScript"]
        wanted={"moCounterB_00"} if student["Male"] else set(teacher_clips)
        prefix="" if student["Male"] else "f02_"
        wanted.update(f"{prefix}pinDown{loop}_0{i}" for loop in ("","Loop") for i in range(1,5))
        template["eventMotions"].update(times(source(template["source"]),student,wanted))
    # The four landing marks are children of the player. Their world positions
    # in the scene file describe the gate spawn only.
    marks=[]
    for ref in fields("StudentManagerScript")["PinDownSpots"][1:5]:
        mark=level.objects[ref["m_PathID"]].read()
        parent=level.objects[mark.m_Father.path_id].read()
        if parent.m_GameObject.path_id!=hero["m_GameObject"]["m_PathID"]:
            raise ValueError("Witness position no longer follows the player")
        p,q=mark.m_LocalPosition,mark.m_LocalRotation
        marks.append([p.x,p.y,p.z,2*atan2(q.y,q.w)])
    return dict(player=times(level,hero,player_clips),focus=pos("StruggleFocus"),camera=pos("StrugglePOV"),
                pins=marks,room=fallback_room())
