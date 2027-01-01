"""Room triggers used by the installed clock and student vision controllers."""

import numpy as np

from world import xyz


def restricted_rooms(level,controllers,coords):
    actor=next(v["fields"] for v in controllers.values() if v["type"]=="YandereScript")
    body=level.objects[actor["MyController"]["m_PathID"]].read()
    rooms=[]
    for key,record in controllers.items():
        if record["type"]!="TrespassScript":
            continue
        go=level.objects[record["fields"]["m_GameObject"]["m_PathID"]].read()
        parts=[level.objects[c.component.path_id] for c in go.m_Component]
        transform=coords.transform(next(p.path_id for p in parts if p.type.name=="Transform"))
        for obj in parts:
            if obj.type.name!="BoxCollider":
                continue
            box=obj.read()
            if not box.m_IsTrigger:
                continue
            # All current room volumes are aligned to the school's axes. The
            # parent hierarchy supplies their scale and sometimes a 90° turn.
            center=(transform @ [*xyz(box.m_Center),1])[:3]
            half=np.abs(transform[:3,:3]) @ (np.asarray(xyz(box.m_Size))*.5)
            rooms.append([int(key),obj.path_id,bool(box.m_Enabled),
                          *map(float,center-half),*map(float,center+half)])
    return {"radius":body.m_Radius,"center":body.m_Center.y,"height":body.m_Height,"boxes":rooms}

