"""Static meshes and transforms used by the school activity controllers."""
from types import SimpleNamespace
from school_sparring import pose
from motion_length import duration as clip_duration


def pid(ref):
    return ref["m_PathID"]


def transform(source,gid):
    return source.objects[source.objects[gid].read().m_Component[0].component.path_id].read()


def texture(world,source,ref):
    return world.texture(source,SimpleNamespace(file_id=ref['m_FileID'],path_id=pid(ref)))


def mesh(world,source,gid):
    from world import geometry
    go=source.objects[gid].read()
    parts={source.objects[c.component.path_id].type.name:source.objects[c.component.path_id]
           for c in go.m_Component}
    tr=parts["Transform"].read()
    record=dict(id=gid,local=pose(tr),active=bool(go.m_IsActive))
    if "MeshFilter" not in parts or "MeshRenderer" not in parts:return record
    ref=parts["MeshFilter"].read().m_Mesh
    if not ref.path_id:return record
    model=world.resolve(source,ref).read()
    renderer=parts["MeshRenderer"].read()
    verts,faces,groups=geometry(model)
    record.update(vertices=world.add(verts.tobytes()),indices=world.add(faces.tobytes()),
                  groups=groups,enabled=bool(renderer.m_Enabled),
                  materials=[world.material(m,source) for m in renderer.m_Materials])
    return record


def event_motions(root,cast,libraries,names):
    import UnityPy
    from pathlib import Path

    src=libraries[cast["source"]]
    owner=cast["StudentScript"]
    durations={}
    for ref in src.objects[pid(owner["CharacterAnimation"])].read().m_Animations:
        if not ref.path_id:continue
        source=src
        if ref.file_id:
            name=Path(src.externals[ref.file_id-1].path).name
            if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
            source=libraries[name]
        clip=source.objects[ref.path_id]
        key=clip.peek_name()
        if key not in names:continue
        durations[key]=clip_duration(clip,scale=False)
        if len(durations)==len(names):break
    cast["eventMotions"].update(durations)
    return durations
