"""Load the installed student gestures for one scheduled school day."""
from pathlib import Path
import json
import sys

# The nested glyph arrays in the installed sign font need the portable decoder.
if __name__=="__main__" and len(sys.argv)>2 and sys.argv[2].startswith("2"):
    sys.modules["UnityPy.UnityPyBoost"]=None

from actors import Rig,components
from world import World

DAYS=("Monday","Tuesday","Wednesday","Thursday","Friday")


def day_of(clip):
    name=clip.removeprefix("f02_")
    week=2 if name.startswith("Amai") else 1
    if week==2:name=name[4:]
    for index,day in enumerate(DAYS,1):
        if name.startswith(day+"_"):return week*10+index
    return 0


def resources(routes,school,worker):
    # The browser selects a fixed school day. No paths or animation names
    # supplied by a request are ever followed into the installation.
    actors=[dict(source=t["source"],component=t["StudentScript"]["CharacterAnimation"]["m_PathID"],
                 renderers=[t["StudentScript"]["MyRenderer"]["m_PathID"],
                            t["CosmeticScript"]["RightEyeRenderer"]["m_PathID"],
                            t["CosmeticScript"]["LeftEyeRenderer"]["m_PathID"]],
                 names=list(t["eventMotions"]),
                 extra={key:value[sex] for key,value in school.get("rivalTracks",{}).items()})
            for sex,t in enumerate(school["templates"])]
    if "sale" in school:actors[0]["sale"]=school["sale"]
    payload=json.dumps(actors,separators=(",",":")).encode()
    for week in (1,2):
        for day in range(1,6):
            key=str(week*10+day)
            routes["/runtime/weekday/"+key]=("application/octet-stream",worker("weekday_assets.py",payload,key))


def weekday(root,actors,date):
    world=World(root,12,source=actors[0]["source"])
    tracks=[]
    for actor in actors:
        source=world.load(actor["source"])
        rig=Rig(world,source,actor["component"])
        # Match the base skeleton in student_assets.styles, including rest
        # transforms. The day worker only needs joint IDs, never mesh pixels.
        for ref in actor["renderers"]:
            part=rig.read(ref)
            joints=getattr(part,"m_Bones",None)
            if joints:
                for joint in joints:rig.joint(joint.path_id)
            else:rig.joint(components(source,part)["Transform"])
        wanted={clip for clip in actor["names"] if day_of(clip)==date}
        wanted.update(actor.get("extra",{}).get(str(date),()))
        rig.bind_clips(wanted)
        tracks.append(dict(paths=[bone[1] for bone in rig.bones],clips=rig.clips))
    world.out["tracks"]=tracks
    if date//10==2 and "sale" in actors[0]:
        import sale_assets
        world.out["sale"]=sale_assets.art(world,actors[0]["sale"])
    return world


if __name__=="__main__":
    result=weekday(Path(sys.argv[1]),json.load(sys.stdin),int(sys.argv[2]))
    sys.stdout.buffer.write(result.packet())
