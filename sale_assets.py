"""Week 2 food trays, profit sign and coin jar from the installed school."""
from types import SimpleNamespace

from school_props import pid,transform


def describe(level,manager,sale,grid,load,script_for,schema_for):
    from pathlib import Path
    from school_sparring import pose

    era=grid["eraObjects"]
    def children(t):
        yield t.m_GameObject.path_id
        for ref in t.m_Children:yield from children(level.objects[ref.path_id].read())

    # Unplaced trays are all serialized at the very same coordinates. Render
    # the moving ones separately from buildings and collision surfaces.
    trays=[level.objects[pid(ref)].read().m_GameObject.path_id for ref in manager["BakeSalePlates"] if pid(ref)]
    for gid in trays:era[gid]=0
    for ref in manager["BakeSaleFoodTrays"]:
        if pid(ref):era[pid(ref)]=3
    boards=[]
    for ref in manager["UsualFoodTrays"]:
        if pid(ref):boards.extend(children(transform(level,pid(ref))))
    for ref in manager["Plates"]:
        if pid(ref):boards.extend(children(level.objects[pid(ref)].read()))

    posters=[]
    for key in ("Poster","WallPoster","WallPoster2"):
        for i,ref in enumerate(sale[key]):
            if not pid(ref):continue
            renderer=level.objects[pid(ref)].read()
            mat=renderer.m_Materials[1 if key=="Poster" else 0]
            lib=load(Path(level.externals[mat.file_id-1].path).name) if mat.file_id else level
            posters.append([renderer.m_GameObject.path_id,i,lib.objects[mat.path_id].peek_name(),key!="Poster"])
    grid.setdefault("eventObjects",[]).extend([*boards,*(row[0] for row in posters)])

    cash=level.objects[pid(sale["MoneyRenderer"])].read()
    era[cash.m_GameObject.path_id]=0
    amount=pid(sale["ProfitLabel"])
    label=level.objects[amount].parse_monobehaviour_head().m_GameObject.path_id
    panel=level.objects[transform(level,label).m_Father.path_id].read()
    sign=level.objects[panel.m_Father.path_id].read()
    labels=[]
    for link in panel.m_Children:
        t=level.objects[link.path_id].read()
        go=level.objects[t.m_GameObject.path_id].read()
        for ref in go.m_Component[1:]:
            obj=level.objects[ref.component.path_id]
            if obj.type.name!="MonoBehaviour":continue
            script=script_for(obj)
            if not script or script.m_ClassName!="UILabel":continue
            raw=obj.read_typetree(nodes=schema_for(script),check_read=True)
            labels.append(dict(amount=ref.component.path_id==amount,local=pose(t),text=raw["mText"],
                color=[raw["mColor"][key] for key in "rgba"],size=raw["mFontSize"],
                width=raw["mWidth"],height=raw["mHeight"],font=raw["mTrueTypeFont"]))
    return dict(tray=trays[0],boards=boards,posters=posters,sign=[pose(sign),pose(panel)],labels=labels,
                money=pid(sale["MoneyRenderer"]),empty=cash.m_BlendShapeWeights[0],
                images=[sale["AmaiPoster"],sale["Apology"]],originals=[pid(r) for r in sale["Poster"]])


def assemble_tray(world,level,gid):
    import numpy as np
    from world import geometry,matrix
    from school_sparring import pose

    vertices=[]
    material_groups={}
    offset=0

    def visit(t,base):
        nonlocal offset
        go=level.objects[t.m_GameObject.path_id].read()
        parts={level.objects[c.component.path_id].type.name:level.objects[c.component.path_id]
               for c in go.m_Component}
        if "MeshFilter" in parts and "MeshRenderer" in parts:
            renderer=parts["MeshRenderer"].read()
            mesh=world.resolve(level,parts["MeshFilter"].read().m_Mesh).read()
            v,idx,groups=geometry(mesh)
            v=v.copy()
            v[:,:3]=v[:,:3]@base[:3,:3].T+base[:3,3]
            v[:,3:6]=v[:,3:6]@np.linalg.inv(base[:3,:3])
            vertices.append(v)
            for index,(start,count) in enumerate(groups):
                mat=world.material(renderer.m_Materials[index],level)
                material_groups.setdefault(mat,[]).append(idx[start:start+count]+offset)
            offset+=len(v)
        for ref in t.m_Children:
            child=level.objects[ref.path_id].read()
            visit(child,base@matrix(child))

    tray=transform(level,gid)
    visit(tray,np.eye(4,dtype="f"))
    offset=0
    indices=[]
    groups=[]
    for items in material_groups.values():
        chunk=np.concatenate(items)
        groups.append([offset,len(chunk)])
        offset+=len(chunk)
        indices.append(chunk)
    return dict(local=pose(tray),vertices=world.add(np.concatenate(vertices).astype("<f4").tobytes()),
                indices=world.add(np.concatenate(indices).astype("<u4").tobytes()),
                groups=groups,materials=list(material_groups))


def art(world,spec):
    import numpy as np
    from ngui import aligned_font
    from school_sparring import pose
    from school_props import texture
    from world import geometry,xyz

    level=world.load("level12")
    tray=assemble_tray(world,level,spec["tray"])
    renderer=level.objects[spec["money"]].read()
    transform_cash=transform(level,renderer.m_GameObject.path_id)
    jar=level.objects[transform_cash.m_Father.path_id].read()
    mesh=world.resolve(level,renderer.m_Mesh).read()
    vertices,indices,groups=geometry(mesh)
    shapes=mesh.m_Shapes
    frame=shapes.channels[0].frameIndex
    blend=shapes.shapes[frame]
    offset=np.zeros((len(vertices),3),dtype="<f4")
    for point in shapes.vertices[blend.firstVertex:blend.firstVertex+blend.vertexCount]:
        offset[point.index]=xyz(point.vertex)
    cash=dict(local=pose(transform_cash),vertices=world.add(vertices.tobytes()),indices=world.add(indices.tobytes()),
              groups=groups,materials=[world.material(m,level) for m in renderer.m_Materials],
              delta=world.add(offset.tobytes()),max=shapes.fullWeights[frame] or 100)
    ref=spec["labels"][0]["font"]
    font=world.resolve(level,SimpleNamespace(file_id=ref["m_FileID"],path_id=pid(ref))).read()
    return dict(tray=tray,jar=pose(jar),money=cash,sign=spec["sign"],labels=spec["labels"],
                font=world.add(aligned_font(bytes(font.m_FontData))),
                images=[texture(world,level,ref) for ref in spec["images"]]+[
                    world.out["materials"][world.material(level.objects[ref].read().m_Materials[1],level)][0]
                    for ref in spec["originals"]])

