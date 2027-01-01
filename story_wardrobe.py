"""Clothed school uniform selectors on the individual cinematic actors."""

# Local UniformSetterScript components used by the animated performers. The
# adjacent inactive preview copies are independent of the player's choices.
SETTERS={
    5:(25016,25017,25046,25062,25070,25127),
    7:(564,),
    8:(1782,),
    31:(23344,),
    37:(7791,),
    49:(3472,3480,3511),
}

# These actors own CosmeticScript directly instead of a UniformSetterScript.
COSTUMES={15:(7748,7768),32:(7610,7649)}


def fields(record):
    side='Male' if record['Male'] else 'Female'
    keep={'m_GameObject','m_Enabled','MyRenderer','Cosmetic','Male','ForceUniform','StudentID','Street','Ryoba',
          'SenpaiSkin','SenpaiFace','AyanoFace','RyobaFace','OsanaFace',side+'Uniforms',side+'UniformTextures'}
    return {k:v for k,v in record.items() if k in keep}


def prepare(world,records):
    world.story_wardrobe={}
    world.uniform_parts={}
    for level in records.values():
        for component,item in level.items():
            if item['type']=='CosmeticScript' and int(component) in COSTUMES.get(world.level,()):
                f=item['fields']
                world.story_wardrobe[f['MyRenderer']['m_PathID']]=(int(component),f,None)
                continue
            if item['type']!='UniformSetterScript' or int(component) not in SETTERS.get(world.level,()):continue
            f=item['fields']
            cosmetic=f['Cosmetic']['m_PathID']
            skin=None
            if cosmetic:
                look=level[str(cosmetic)]['fields']
                skin=look['SkinTextures'][look['SkinColor']]
            world.story_wardrobe[f['MyRenderer']['m_PathID']]=(int(component),f,skin)


def bind(rig,key,entry,parts):
    from actors import ptr
    world=rig.world
    for pos,pid in enumerate(parts):
        if pid not in world.story_wardrobe:continue
        setter,f,skin=world.story_wardrobe[pid]
        renderer=rig.read(pid)
        side='Male' if f['Male'] else 'Female'
        meshes=f[side+'Uniforms']
        force=f.get('ForceUniform',0)
        options={}
        base=entry['renderers'][pos]
        for n in range(1,len(meshes)):
            if force and force!=n:continue
            mesh=ptr(meshes[n])
            if not mesh.path_id:continue
            # Store geometry once per mesh and expression, even when several
            # shots and color variants bind the same uniform.
            token=(mesh.file_id,mesh.path_id,tuple(renderer.m_BlendShapeWeights))
            shape=world.uniform_parts.get(token)
            if shape is None:
                if mesh.path_id==renderer.m_Mesh.path_id and mesh.file_id==renderer.m_Mesh.file_id:
                    shape=base
                else:
                    shape=rig.renderer(pid,mesh_ref=mesh)
                    rig.renderers.pop()
                world.uniform_parts[token]=shape
            texture=f[side+'UniformTextures'][n]
            if f['Male']:
                slots=[f['SenpaiSkin'],texture,f['SenpaiFace']]
            elif skin:
                slots=[texture,skin,f['AyanoFace']] if n==1 else [skin,texture,f['AyanoFace']]
            else:
                slots=[texture,texture,None]
            materials=[base['materials'][j] if value is None else
                       [world.texture(rig.source,ptr(value)),[1,1,1,1],[1,1,0,0]]
                       for j,value in enumerate(slots)]
            options[n]=dict(shape,bones=base['bones'],materials=materials)
            if world.level==5 and key=='Yandere':
                from story_faces import expression
                expression(rig,pid,options[n],[5],mesh_ref=mesh)
        if options:entry['wardrobe']=[setter,pos,options]
        break
