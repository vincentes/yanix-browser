"""Faculty desk and paper handoff, from the installed school scene."""
from school import Coordinates
from school_props import pid,mesh


def read(level,records,locations,script):
    coord=Coordinates(level)
    def at(tid):
        coord.point(tid)
        return coord.points[tid][:4]
    def prop(key):
        loc=locations[str(key)]
        fields=records[str(key)]["fields"]
        target=script(level.objects[pid(fields["Prompt"])])
        return dict(key=int(key),at=loc["at"],tid=loc["tid"],
                    prompt={k:target[k] for k in ("ButtonActive","MinimumDistance","HideButton","Attack","Text","OffsetY")})

    key=next(k for k,v in records.items() if v["type"]=="RummageSpotScript" and v["fields"]["ID"]==1)
    data=records[key]["fields"]
    gap=pid(data["DoorGap"])
    papers=records[str(gap)]["fields"]["Papers"]
    ids=[pid(v) for v in papers if pid(v)]
    parent=level.objects[ids[0]].read().m_Father.path_id
    from school_sparring import pose
    return dict(desk=prop(key),target=at(pid(data["Target"])),gap=prop(gap),parent=at(parent),papers=ids,
                poses=[pose(level.objects[i].read()) for i in ids])


def artwork(world,papers):
    src=world.scene
    def piece(t):
        row=mesh(world,src,t.m_GameObject.path_id)
        row["children"]=[piece(src.objects[v.path_id].read()) for v in t.m_Children]
        return row
    world.out["papers"]=[piece(src.objects[key].read()) for key in papers]
