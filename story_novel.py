"""Installed visual novel rig, background and selected animation bindings."""

ACTORS={
    'Ayano':(28077,[28190,28625,24384,24382,24385,24386]),
    'Rival':(28079,[28559,28463,28479,28454,28200,24444,24434,
                    28199,28711,24475,24477,24481,24480,25158]),
    'Sister':(28076,[28172,28570,24316,24315,24312,24311]),
    'Senpai':(28081,[28216,24548,24562,24560,24563,24561]),
}


def prepare(world,records):
    from actors import ptr,controller
    scene=world.scene
    root=controller(records,'VisualNovelScene','VisualNovelScript')
    fields=records['VisualNovelScene']
    # Only the main camera is used. The character parents also contain
    # inactive duplicates and an editor preview of the accessory library.
    for tid in (13587,19059,15736,15977,15975,15976):
        world.visibility[scene.objects[tid].read().m_GameObject.path_id]=False
    backdrop=scene.objects[ptr(root['Backdrop']).path_id].read()
    worlds=world.out['backdrops']={}
    worlds['home']=world.out['materials'][world.material(backdrop.m_Materials[0])][0]
    for tag,name in [('street','KizanaMeetData'),('sisters','SisterData')]:
        data=fields[str(ptr(root[name]).path_id)]['fields']
        worlds[tag]=world.texture(scene,ptr(data['Backdrop']))
    worlds['second']=world.texture(scene,ptr(root['SecondBackground']))
    names={'f02_smile_01','f02_smugEyes_00','f02_evilWitness_00','f02_down_22','f02_down_23','f02_evilWitnessIdle_00','f02_snobIdle_00'}
    for row in fields.values():
        if row['type'] not in ('VisualNovelDataScript','VisualNovelScript'):continue
        for key in ('Anims','IdleAnims','CurrentIdleAnim','AltAnims','AltIdleAnims'):
            names.update(row['fields'].get(key,[]))
    world.novel_clips=names


def casual(rig,renderer,fields,look):
    # Both scripts apply the same three material slots to Taro's casual mesh.
    from actors import ptr
    n=look['SkinColor']
    rig.renderer(renderer,mesh_ref=ptr(fields['CasualMesh']),
                 textures=[ptr(fields['CasualClothes']),ptr(look['FaceTextures'][n]),ptr(look['SkinTextures'][n])])


def outfit(rig,key,records,parts):
    from actors import controller,ptr
    f=controller(records,'VisualNovelScene','VisualNovelScript')
    if key=='Rival':
        # The same installed outfit is bound in full in the preceding scene.
        # This copy has a shorter m_Bones list than the shared mesh.
        source=rig.world.load('level35')
        template=source.objects[10760].read()
        if rig.world.resolve(source,template.m_Mesh)!=rig.world.resolve(rig.source,rig.read(parts[0]).m_Mesh):
            raise ValueError('Unexpected casual outfit reference')
        names={}
        def visit(tid):
            t=rig.read(tid)
            names.setdefault(rig.read(t.m_GameObject.path_id).m_Name,tid)
            for c in t.m_Children:visit(c.path_id)
        visit(rig.origin)
        def match(i):
            node=source.objects[i].read()
            name=source.objects[node.m_GameObject.path_id].peek_name()
            if name in names:return rig.joint(names[name])
            return match(node.m_Father.path_id)
        rig.renderer(parts[0],bones=[match(b.path_id) for b in template.m_Bones])
        return parts[1:]
    if key=='Senpai':
        student=records['VisualNovelScene'][str(ptr(f['MaleCharacter']).path_id)]['fields']
        look=records['VisualNovelScene'][str(ptr(student['Cosmetic']).path_id)]['fields']
        casual(rig,parts[0],f,look)
        return parts[1:]
    return parts
