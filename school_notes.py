"""Selected locker marker and the two paper prefabs in the school scene."""
from pathlib import Path

from school_props import mesh, pid


def marker(level, controllers, manager, script_for, schema_for):
    window=controllers[str(pid(manager["NoteWindow"]))]["fields"]
    locker=controllers[str(pid(window["NoteLocker"]))]["fields"]
    go=level.objects[pid(locker["m_GameObject"])].read()
    transform=go.m_Component[0].component.read().m_Children[0]
    child=transform.read()
    arrow=child.m_GameObject.read()
    # The second quad and the back of the folded note reuse the same image.
    # School prop meshes already render both sides.
    spec=dict(tid=transform.path_id,go=child.m_GameObject.path_id,
              quad=child.m_Children[0].read().m_GameObject.path_id,
              height=child.m_LocalPosition.y)
    for c in arrow.m_Component:
        obj=level.objects[c.component.path_id]
        if obj.type.name!="MonoBehaviour":continue
        script=script_for(obj)
        fields=obj.read_typetree(nodes=schema_for(script),check_read=True)
        if script.m_ClassName=="FloatScript":
            spec["bob"]={k:fields[k] for k in ("Down","Float","Speed","Limit","DownLimit","UpLimit")}
        elif script.m_ClassName=="SM_rotateThis":
            spec["speed"]=fields["rotationSpeedY"]
    for field in ("Note","Ball"):
        ref=locker[field]
        spec[field]=[Path(level.externals[ref["m_FileID"]-1].path).name,pid(ref)]
    return spec


def offer_tracks(root,level,controllers,files):
    from asset_io import asset_file
    from motion_length import duration as clip_duration
    player=next(v["fields"] for v in controllers.values() if v["type"]=="YandereScript")
    wanted={clip for entry in controllers.values() if entry["type"]=="OfferHelpScript"
            for clip in entry["fields"]["EventAnim"] if clip}
    durations={}
    anim=level.objects[pid(player["CharacterAnimation"])].read()
    for ref in anim.m_Animations:
        if not ref.path_id:continue
        source=level
        if ref.file_id:
            name=Path(level.externals[ref.file_id-1].path).name
            if name not in files:files[name]=asset_file(root/name)
            source=files[name]
        clip=source.objects[ref.path_id]
        name=clip.peek_name()
        if name in wanted:durations[name]=clip_duration(clip)
        if len(durations)==len(wanted):break
    return durations


def paper(world, spec):
    assets={"arrow":mesh(world,world.load("level12"),spec["quad"])}
    for field in ("Note","Ball"):
        name,gid=spec[field]
        source=world.load(name)
        assets[field]=mesh(world,source,gid)
        if field=="Ball":
            for c in source.objects[gid].read().m_Component:
                obj=source.objects[c.component.path_id]
                if obj.type.name=="SphereCollider":
                    assets["radius"]=obj.read().m_Radius*assets[field]["local"][3][0]
    return assets
