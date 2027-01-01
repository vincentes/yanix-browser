"""Bind the customization controller's clothing, accessory and palette choices."""
from actors import controller,outfit_renderer,ptr
from world import flat
import numpy as np

def build(world,records,setup,cast):
    fields=controller(records,'SenpaiScene','CustomizationScript')
    world.mip_limit=512
    def slot(name):return fields[name]['m_PathID']
    def accessories(rig,field):
        def collect(go,parts):
            for component in rig.read(go).m_Component:
                o=rig.source.objects[component.component.path_id]
                if o.type.name in ('SkinnedMeshRenderer','MeshRenderer') and o.read().m_Enabled:
                    parts.append(len(rig.renderers));rig.renderer(o.path_id)
                if o.type.name=='Transform':
                    for child in o.read().m_Children:collect(rig.read(child.path_id).m_GameObject.path_id,parts)
        options=[]
        for ref in fields[field]:
            parts=[]
            if ref['m_PathID']:collect(ref['m_PathID'],parts)
            options.append(parts)
        return options
    def uniforms(rig,prefix):
        count=len(fields[prefix+'Uniforms'])
        options=[None]
        # Render clothed selection meshes only. Their material order varies per uniform.
        for n in range(1,count):
            tex=ptr(fields[prefix+'UniformTextures'][n])
            if prefix=='Male':
                skin=ptr(fields['SkinTextures'][3]);face=ptr(fields['FaceTextures'][3])
                mats=[skin,tex,face] if n==1 else [tex,face,skin] if n in (2,3) else [face,skin,tex]
                rid=slot('SenpaiRenderer')
            else:
                face=ptr(fields['FemaleFace'])
                mats=[tex,tex,face,face]
                rid=slot('YandereRenderer')
            options.append(len(rig.renderers))
            rig.renderer(rid,mesh_ref=ptr(fields[prefix+'Uniforms'][n]),textures=mats)
        return options
    def colors(field):return [world.texture(world.scene,ptr(c)) for c in fields[field]]
    def describe(rig,clip,**options):
        rig.bind_clips([clip])
        return dict(**rig.describe(),parent=flat(np.eye(4)),default=clip,**options)
    male=setup(3113)
    clothing=uniforms(male,'Male')
    eyes=list(range(len(male.renderers),len(male.renderers)+4))
    for idx in (slot('EyeL'),slot('EyeR'),2411,2489):male.renderer(idx)
    hair=accessories(male,'Hairstyles')
    facial=accessories(male,'FacialHairstyles')
    glasses=accessories(male,'Eyewears')
    cast['Senpai']=describe(male,'newWalk_00',uniforms=clothing,skin=colors('SkinTextures'),face=colors('FaceTextures'),
        styles=hair,facial=facial,glasses=glasses,eyes=eyes)
    partner=setup(3112)
    clothing=uniforms(partner,'Female')
    hair=len(partner.renderers)
    partner.renderer(outfit_renderer(partner,slot('YandereHair')))
    cast['Yandere']=describe(partner,'f02_newWalk_00',uniforms=clothing,hair=hair)
