"""Project the installed level's active scenery, character rigs and clips into one WebGL scene.
The renderer indices are scoped to the checked build. The source files never change.
"""
from pathlib import Path
import json,sys
import numpy as np
from actors import Rig,controller,ptr
from world import World,flat,matrix

import story_levels,side_levels

STAGES={
    **story_levels.SETS,
    **side_levels.SETS,
    "NewTitleScene":39,
    "WeekSelectScene":47,
    "MissionModeScene":16,
    "SenpaiScene":4,
}

def make(path,records,name):
    index=STAGES[name]
    if index==39:
        from title_graphics import TitleWorld
        world=TitleWorld(path,index)
    else:world=World(path,index,mip_limit=512)
    source=world.scene
    cast=world.out['cast']={}
    def setup(animation):
        rig=Rig(world,source,animation,character=index==39)
        world.visibility[rig.animation.m_GameObject.path_id]=False
        return rig

    def bake(rig,key,parts,*,exclude=(),base=None):
        world.mip_limit=1024
        for idx in parts:
            if isinstance(idx,tuple):rig.renderer(idx[0],mesh_ref=idx[1])
            else:rig.renderer(idx)
        anim=rig.animation
        clips=[world.resolve(source,ref).peek_name() for ref in anim.m_Animations if ref.path_id]
        default=world.resolve(source,anim.m_Animation).peek_name() if anim.m_Animation.path_id else ''
        rig.bind_clips([n for n in clips if n not in exclude])
        m=np.eye(4)
        node=rig.read(rig.origin)
        while node.m_Father.path_id:
            node=rig.read(node.m_Father.path_id)
            m=matrix(node)@m
        cast[key]=dict(**rig.describe(),parent=flat(m),default=base or default)
        if getattr(world,'story_wardrobe',None):
            from story_wardrobe import bind
            bind(rig,key,cast[key],parts)
    def branch(t,mode):
        node=source.objects[t].read()
        world.variants[node.m_GameObject.path_id]=mode
        for ch in node.m_Children:branch(ch.path_id,mode)
    if index==47:
        c=controller(records,name,'WeekSelectScript')
        for key,base in [('Sleeve',100),('Tape',200)]:
            for i,t in enumerate(c[key][1:],1):
                obj=source.objects[ptr(t).path_id].read()
                world.variants[obj.m_GameObject.path_id]=base+i
        bg=ptr(c['PinkGradient']).path_id
        world.visibility[bg]=True
        world.variants[bg]=1
        world.out['sleeves']=[world.texture(source,ptr(v)) for v in c['ModernSleeveTexture'][1:]]
    if index==16:
        c=controller(records,name,'MissionModeMenuScript')
        for key,mode in [('InfoSet',1),('YakuzaSet',2)]:
            go=ptr(c[key]).path_id
            world.visibility[go]=True
            branch(source.objects[go].read().m_Component[0].component.path_id,mode)
        bake(setup(5802),'Info',[5828,5820,5825],base='f02_infoIdle_00')
        bake(setup(5804),'Chair',[5521],base='InfoChairWelcome')
        bake(setup(5803),'Yakuza',[5826,5819])
        bake(setup(5805),'Guard1',[5821])
        bake(setup(5806),'Guard2',[5822])
    if index==4:
        from customize import build
        build(world,records,setup,cast)
    if index==39:
        c=controller(records,name,'NewTitleScreenScript')
        settings=controller(records,name,'NewSettingsScript')
        world.display(records[name],c,settings)
        # The menu script toggles the hair and school uniform on the same skeleton.
        for field,on in [('Trees',True),('PalmTrees',True),('Knife',False),('NormalLogo',False),('BloodyAyano',False),('BloodyRyoba',False)]:
            world.visibility[ptr(c[field]).path_id]=on
        for key,mode in [('Trees',1),('PalmTrees',2)]:
            go=source.objects[ptr(c[key]).path_id].read()
            branch(go.m_Component[0].component.path_id,mode)
        world.out['skies']=[]
        for key in ('NormalSkybox','VaporwaveSkybox'):
            mat=world.resolve(source,ptr(c[key]))
            env=dict(mat.read().m_SavedProperties.m_TexEnvs)
            world.out['skies'].append([world.texture(mat.assets_file,env['_'+side+'Tex'].m_Texture) for side in ('Right','Left','Up','Down','Back','Front')])
        petals=source.objects[16610].read()
        world.out['blossom']=world.out['materials'][world.material(petals.m_Materials[0])][0]
        rig=setup(ptr(c['YandereAnimation']).path_id)
        main=ptr(c['YandereRenderer']).path_id
        bake(rig,'title',[main,16341,13509,13487,13523,13552,(main,ptr(c['ModernUniform'])),16347,13543])
        cast['title']['day']=[0,1,2,3,4,5,8]
        cast['title']['classicDay']=[6,7,2,3,4,5,8]
        world.props(c,settings)
    if name in side_levels.SETS:
        from side_stage import stage
        stage(world,records,name,setup,bake,branch)
    if index==10:
        world.home_layout(records,False)
        # The bedroom shares its props with the Sunday cutscene. Only scene
        # controller tables belong in the cinematic wardrobe pass.
        cast=world.out["cast"]
        records={name:records[name]}
    if index==56:
        import story_novel
        world.novel=records
        story_novel.prepare(world,records)
    if index in (44,45):world.ending_materials=controller(records,name,'RiggedAccessoryAttacher')['accessoryMaterials']
    if name in story_levels.SETS:
        story_levels.stage(world,setup,bake,branch,records)
    if index!=39:world.mip_limit=512
    return world.read()

if __name__=='__main__':
    sys.stdout.buffer.write(make(Path(sys.argv[1]),json.load(sys.stdin),sys.argv[2]))
