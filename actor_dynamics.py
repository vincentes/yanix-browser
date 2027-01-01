"""Serialized DynamicBone hair, ribbon and fabric chains on the supplied rigs."""
from functools import lru_cache
import struct

import numpy as np

from world import matrix,xyz


def component(obj,kind):
    """Read the fixed handoff from the installed DynamicBone scripts.

    Keep the native mesh worker separate from the managed type generator.
    This build has empty distribution curves and local collider arrays.
    Validate those layouts before using the physics values.
    """
    raw=obj.get_raw_data()
    offset=0
    def take(fmt):
        nonlocal offset
        fmt="<"+fmt
        fields=struct.unpack_from(fmt,raw,offset)
        offset+=struct.calcsize(fmt)
        return fields
    def ref():
        file,path=take("iq")
        return {"m_FileID":file,"m_PathID":path}
    def refs():
        count,=take("I")
        if count>(len(raw)-offset)//12:raise ValueError("Truncated dynamic bone references")
        return [ref() for _ in range(count)]
    def vector():
        return dict(zip("xyz",take("3f")))

    record={"m_GameObject":ref()}
    record["m_Enabled"],=take("B3x")
    record["m_Script"]=ref()
    size,=take("I")
    offset+=(size+3)&~3
    if kind=="DynamicBoneCollider":
        record["m_Center"]=vector()
        record["m_Radius"],record["m_Height"],record["m_Direction"],record["m_Bound"]=take("2f2i")
    elif kind=="DynamicBone":
        record["m_Root"]=ref()
        record["m_UpdateRate"],record["m_UpdateMode"]=take("fi")
        for key in ("m_Damping","m_Elasticity","m_Stiffness","m_Inert","m_Radius"):
            record[key],keys=take("fI")
            if keys:raise ValueError("Unexpected dynamic bone curve keys")
            take("3i")  # per-curve wrap modes and rotation order
        record["m_EndLength"],=take("f")
        for key in ("m_EndOffset","m_Gravity","m_Force"):record[key]=vector()
        record["m_Colliders"]=refs()
        record["m_Exclusions"]=refs()
        record["m_FreezeAxis"],record["m_DistantDisable"]=take("iB3x")
        record["m_ReferenceObject"]=ref()
        record["m_DistanceToObject"],=take("f")
    if offset!=len(raw):raise ValueError("Unexpected dynamic bone layout")
    return record


def _moving(path):
    return ("/Head/" in path or "_skart" in path or
            any(name in path for name in ("Scarf","Ribbon","CapeBone","/BlackTail/","/LiLmeowTail/")))


def dynamics(rig,school=None,*,prop=False):
    """Preserve the active render hierarchy. Home and school share the rig
    but have separate components and collider sets, addressed here by path.
    """
    from actors import components
    scripts=rig.world.load("globalgamemanagers.assets").objects
    source=rig.world.load("level12") if school else rig.source

    @lru_cache(None)
    def read(i):
        return source.objects[i].read()

    @lru_cache(None)
    def name(i):
        return scripts[i].read().m_ClassName if i in scripts else None

    @lru_cache(None)
    def fields(i,kind):
        obj=source.objects.get(i)
        if not obj or obj.type.name!="MonoBehaviour":return None
        if name(obj.parse_monobehaviour_head().m_Script.path_id)!=kind:return None
        data=component(obj,kind)
        return data if data["m_Enabled"] else None

    if school:
        origin=components(source,read(school["CharacterAnimation"]["m_PathID"]))["Transform"]
        ids={origin:0}
        def visit(i,path=""):
            for child in read(i).m_Children:
                j=child.path_id
                name=read(read(j).m_GameObject.path_id).m_Name
                candidate=f"{path}/{name}" if path else name
                if candidate in rig.paths:
                    ids[j]=rig.paths[candidate]
                    visit(j,candidate)
        visit(origin)
    else:
        ids=rig.ids

    @lru_cache(None)
    def collider(i):
        d=fields(i,"DynamicBoneCollider")
        if not d:return None
        go=read(d["m_GameObject"]["m_PathID"])
        tr=next(c.component.path_id for c in go.m_Component
                if source.objects[c.component.path_id].type.name=="Transform")
        local=np.eye(4)
        while tr and tr not in ids:
            t=read(tr)
            local=matrix(t)@local
            tr=t.m_Father.path_id
        if not tr:return None
        center=np.array([d["m_Center"][k] for k in "xyz"]+[1.])
        a,b=center.copy(),center.copy()
        axis=d["m_Direction"]
        half=max(0,d["m_Height"]*.5-d["m_Radius"])
        a[axis]-=half
        b[axis]+=half
        radius=d["m_Radius"]*float(np.linalg.norm(local[:3,0]))
        return [ids[tr],(local@a)[:3].tolist(),(local@b)[:3].tolist(),radius,d["m_Bound"]]

    chains={}
    for tr,anchor in ids.items():
        path=rig.bones[anchor][1]
        if not prop and not _moving(path):continue
        go=read(read(tr).m_GameObject.path_id)
        for comp in go.m_Component:
            d=fields(comp.component.path_id,"DynamicBone")
            if not d:continue
            root=d["m_Root"]["m_PathID"]
            if root not in ids or (not prop and not _moving(rig.bones[ids[root]][1])):continue
            walls=[c for ref in d["m_Colliders"] if (c:=collider(ref["m_PathID"]))]
            if root in chains:
                # Twin tails can share one transform tree but define a set
                # of collision volumes on each side of it.
                active=chains[root]["walls"]
                active.extend(wall for wall in walls if wall not in active)
                continue
            excluded={ref["m_PathID"] for ref in d["m_Exclusions"]}
            nodes=[]
            def append(j,parent=-1):
                if j in excluded:return
                t=read(j)
                index=len(nodes)
                if j not in ids:
                    # The final helper transform need not be a skin weight.
                    nodes.append([parent,-1,False,xyz(t.m_LocalPosition)])
                    return
                nodes.append([parent,ids[j],len(t.m_Children)<=1])
                for child in t.m_Children:append(child.path_id,index)
            append(root)
            if len(nodes)<2:continue
            chains[root]=dict(anchor=anchor,nodes=nodes,walls=walls,
                rate=d["m_UpdateRate"],distance=d["m_DistanceToObject"],
                damping=d["m_Damping"],elasticity=d["m_Elasticity"],
                stiffness=d["m_Stiffness"],inertia=d["m_Inert"],radius=d["m_Radius"],
                gravity=[d["m_Gravity"][k]for k in "xyz"],cloth="_skart" in path)
    return list(chains.values())
