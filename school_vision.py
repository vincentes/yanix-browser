"""Installed Yandere Vision outlines and props for the school camera."""

from school_props import mesh, pid, transform


def outlines(level, script_for, schema_for):
    """Keep the Highlighter colour alongside each renderer during batching."""
    out = {}

    def children(gid, color):
        if gid in out:
            return
        out[gid] = color
        for child in transform(level, gid).m_Children:
            children(level.objects[child.path_id].read().m_GameObject.path_id, color)

    for item in level.objects.values():
        if item.type.name != "MonoBehaviour":
            continue
        script = script_for(item)
        if not script or script.m_ClassName != "OutlineScript":
            continue
        record = item.read_typetree(nodes=schema_for(script), check_read=True)
        c = record["color"]
        if not record["m_Enabled"] or not c["a"]:
            continue
        rgb = sum(round(c[ch] * 255) << bit for ch, bit in zip("rgb", (16, 8, 0)))
        children(pid(record["m_GameObject"]), rgb)
    return out


def art(world, hero):
    level = world.scene

    def attachment(gid):
        tr = transform(level, gid)
        parent = level.objects[tr.m_Father.path_id].read()
        joint = level.objects[parent.m_GameObject.path_id].read().m_Name
        children = [mesh(world, level, level.objects[c.path_id].read().m_GameObject.path_id)
                    for c in tr.m_Children]
        return dict(joint=joint, part=mesh(world, level, gid), children=children)

    def eye(field):
        renderer = level.objects[pid(hero[field])].read()
        return attachment(renderer.m_GameObject.path_id)

    # RedStringScript on RedStringOfFate. The two faces share a translucent
    # material and are scaled along local Z between the students' left hands.
    string = level.objects[275760].parse_monobehaviour_head().m_GameObject.path_id
    line = [mesh(world, level, level.objects[c.path_id].read().m_GameObject.path_id)
            for c in transform(level, string).m_Children]
    # TOZ/Object/Fx/Electric stores its only sampler in _NoiseTex,
    # outside the usual _MainTex path used by the other school props.
    faces = level.objects[line[0]["id"]].read().m_Component
    renderer = next(level.objects[c.component.path_id] for c in faces
                    if level.objects[c.component.path_id].type.name == "MeshRenderer")
    mat = world.resolve(level, renderer.read().m_Materials[0])
    attrs = mat.read().m_SavedProperties
    texture = dict(attrs.m_TexEnvs)["_NoiseTex"].m_Texture
    electric = dict(noise=world.texture(mat.assets_file, texture), values=dict(attrs.m_Floats))
    return dict(electric=electric, eyes=[eye("LeftRedEye"), eye("RightRedEye")], line=line,
                phone=attachment(pid(hero["Phone"])),
                photo=attachment(pid(hero["PolaroidOfSenpai"])))
