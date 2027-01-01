"""Read the models and motion tracks used by the installed arcade controllers."""
import json
import sys
from pathlib import Path

from actors import Rig, ptr, outfit_renderer
from world import World, matrix
from arcade import rgba
from arcade_particles import particles

def renderer_ids(source,transform):
    node=source.objects[transform].read()
    go=source.objects[node.m_GameObject.path_id].read()
    for component in go.m_Component[1:]:
        obj=source.objects[component.component.path_id]
        if obj.type.name in ('MeshRenderer','SkinnedMeshRenderer'):
            yield obj.path_id
    for child in node.m_Children:
        yield from renderer_ids(source,child.path_id)

def lighting(world):
    lights=[]
    scene=world.scene
    for obj in scene.objects.values():
        if obj.type.name=='RenderSettings':
            props=obj.read()
            world.out['ambient']=rgba(props.m_AmbientSkyColor)
            sky=world.resolve(scene,props.m_SkyboxMaterial)
            if sky and sky.type.name=='Material':
                env=dict(sky.read().m_SavedProperties.m_TexEnvs)
                sides=['_'+side+'Tex' for side in ('Right','Left','Up','Down','Back','Front')]
                if all(k in env and env[k].m_Texture.path_id for k in sides):
                    world.out['sky']=[world.texture(sky.assets_file,env[k].m_Texture) for k in sides]
        if obj.type.name=='Light':
            obj=obj.read()
            if not obj.m_Enabled or obj.m_Type!=1:continue
            go=scene.objects[obj.m_GameObject.path_id].read()
            if not go.m_IsActive:continue
            t=scene.objects[go.m_Component[0].component.path_id].read()
            lights.append([matrix(t)[:3,2].tolist(),rgba(obj.m_Color),obj.m_Intensity])
    world.out['lights']=lights

class Stage:
    def __init__(self,path,bindings,index):
        self.world=World(path,index,mip_limit=512)
        self.scene=self.world.scene
        self.library=self.world.load(f'sharedassets{index}.assets')
        self.data=bindings
        self.clips={}
        self.world.out.update(cast={},effects={},maps={})
        # Skybox alpha is not opacity. Keep the original RGB samples intact.
        self.world.mip_limit=1024
        lighting(self.world)
        self.world.mip_limit=512
    def controller(self,name):
        return next(v['fields'] for v in self.data.values() if v['type']==name)
    def texture(self,record):
        value=ptr(record)
        if value.path_id:
            key=f'{value.file_id}-{value.path_id}'
            self.world.out['maps'][key]=self.world.texture(self.scene,value)
    def bind_clips(self,rig):
        # Several opponents share motion assets but have different accessories
        # and therefore different local bone indices. Share the original samples.
        for ref in rig.animation.m_Animations:
            if not ref.path_id:continue
            clip=self.world.resolve(rig.source,ref)
            if not clip:continue
            key=(clip.assets_file.name,clip.path_id)
            if key not in self.clips:
                data=clip.read()
                try:
                    length,tracks=rig.tracks(data)
                except ValueError:
                    continue
                self.clips[key]=(data.m_Name,length,[(rig.bones[i][1],*track) for i,*track in tracks])
            name,length,tracks=self.clips[key]
            rig.clips[name]=[length,[[rig.paths[path],*track] for path,*track in tracks if path in rig.paths]]
    def attach(self,rig,script):
        # The wardrobe stores a second skeleton. The attacher maps the shared
        # mesh to bones on the active character by their original transform names.
        record=self.data[str(script)]['fields']
        garment=outfit_renderer(rig,ptr(record['accessory']).path_id)
        names={}
        def visit(tid):
            node=rig.read(tid)
            names.setdefault(rig.read(node.m_GameObject.path_id).m_Name,tid)
            for child in node.m_Children:visit(child.path_id)
        visit(rig.read(ptr(record['root']).path_id).m_Component[0].component.path_id)
        for b in rig.read(garment).m_Bones:
            name=rig.read(rig.read(b.path_id).m_GameObject.path_id).m_Name
            # Unweighted end markers have no equivalent in the actor skeleton.
            rig.ids[b.path_id]=rig.joint(names.get(name,rig.origin))
        part=rig.renderer(garment)
        part['id']=script
        if record['accessoryMaterials']:
            part['materials']=[self.world.out['materials'][self.world.material(ptr(m))][:3]
                for m in record['accessoryMaterials']]
    def load_rig(self,source,animation,*,parts=None,actor=True,overrides=None,accessory=None):
        rig=Rig(self.world,source,animation)
        if source==self.scene:
            self.world.visibility[rig.animation.m_GameObject.path_id]=False
        overrides=overrides or {}
        if parts is None:parts=list(renderer_ids(source,rig.origin))
        for idx in parts:
            renderer=source.objects[idx].read()
            item=rig.renderer(idx,**overrides.get(idx,{}))
            item['id']=idx
            item['go']=renderer.m_GameObject.path_id
        if accessory:self.attach(rig,accessory)
        if actor:self.bind_clips(rig)
        return dict(**rig.describe(),ids=rig.ids,origin=rig.origin)

    def hns(self):
        from animator import HumanoidAvatar, bind_motion
        world=self.world
        package=self.library
        avatars={}
        motion={}
        materials={}
        for source in (self.scene,package):
            for index,obj in source.objects.items():
                if obj.type.name!="Animator":continue
                rig=Rig(world,source,index)
                animator=rig.animation
                if source==self.scene:world.visibility[animator.m_GameObject.path_id]=False
                for mesh in renderer_ids(source,rig.origin):
                    renderer=rig.read(mesh)
                    part=rig.renderer(mesh)
                    part.update(id=mesh,go=renderer.m_GameObject.path_id)
                    shaders=[]
                    for ptr in renderer.m_Materials:
                        asset=world.resolve(source,ptr) if ptr.path_id else None
                        shaders.append(asset.peek_name() if asset else "")
                    part["shaders"]=shaders
                reference=world.resolve(source,animator.m_Avatar)
                key=reference.path_id
                if key not in avatars:avatars[key]=HumanoidAvatar(reference.read_typetree())
                controller=world.resolve(source,animator.m_Controller).read()
                for ref in controller.m_AnimationClips:
                    if not ref.path_id:continue
                    clip=world.resolve(package,ref)
                    k=(key,clip.path_id)
                    if k not in motion:
                        motion[k]=avatars[key].sample(clip.read_typetree()).store(world)
                    bind_motion(rig,motion[k])
                upper=avatars[key].paths[avatars[key].human[7]]
                world.out['cast'][index]=dict(**rig.describe(),ids=rig.ids,origin=rig.origin,upper=upper)
        for asset in package.objects.values():
            if asset.type.name!="Material":continue
            name=asset.peek_name()
            if name not in ("Ground","Enemy","Indicator","PlayerAccent","PlayerBody","PlayerWhip","PlayerHair"):continue
            props=asset.read().m_SavedProperties
            materials[name]={k:rgba(c) for k,c in props.m_Colors}
            materials[name].update(dict(props.m_Floats))
            if name=="Enemy":
                pattern=dict(props.m_TexEnvs).get("_Texture")
                if pattern:
                    world.mip_limit=1024
                    materials[name]["pattern"]=world.texture(package,pattern.m_Texture)
                    materials[name]["uv"]=[pattern.m_Scale.x,pattern.m_Scale.y,pattern.m_Offset.x,pattern.m_Offset.y]
                    world.mip_limit=512
        camera=next(o.read() for o in self.scene.objects.values() if o.type.name=="Camera")
        beams={}
        for i,obj in package.objects.items():
            if obj.type.name!="LineRenderer":continue
            width=obj.read_typetree()["m_Parameters"]["widthMultiplier"]
            material=world.material(obj.read().m_Materials[0],package)
            beams[i]=[width,*world.out["materials"][material][:3]]
        world.out['arena']=dict(materials=materials,background=rgba(camera.m_BackGroundColor),beams=beams)

    def sky(self):
        # Opaque Unity diffuse textures frequently use the alpha channel for
        # specular data. Only cut out geometry with a transparency shader.
        world=self.world
        scene=self.scene
        skies=world.out['skyMaterials']={}
        shaders={}
        for obj in scene.objects.values():
            if obj.type.name!='MeshRenderer':continue
            renderer=obj.read()
            if not renderer.m_Enabled:continue
            go=scene.objects[renderer.m_GameObject.path_id].read()
            for ref in renderer.m_Materials:
                mat=world.resolve(scene,ref)
                if not mat:continue
                q=mat.read()
                stage=world.material(ref)
                if stage in skies:continue
                data=world.out['materials'][stage]
                shader=world.resolve(mat.assets_file,q.m_Shader)
                if not shader:continue
                key=(shader.assets_file.name,shader.path_id)
                if key not in shaders:
                    shaders[key]=shader.read().m_ParsedForm.m_Name
                name=shaders[key]
                kind='transparent' if 'Transparent' in name else 'opaque'
                if go.m_Name=='SkyColor':kind='dome'
                elif go.m_Name=='MovingClouds':kind='clouds'
                elif name=='FX/Water':
                    kind='water'
                    env=dict(q.m_SavedProperties.m_TexEnvs)
                    data[0]=world.texture(mat.assets_file,env['_ReflectiveColor'].m_Texture)
                    world.out['water']={
                        'normal':world.texture(mat.assets_file,env['_BumpMap'].m_Texture),
                        'speed':rgba(dict(q.m_SavedProperties.m_Colors)['WaveSpeed']),
                        'scale':dict(q.m_SavedProperties.m_Floats)['_WaveScale']}
                if data[0]>=0:skies[stage]=kind

    def castle(self):
        world=self.world
        self.sky()
        world.mip_limit=1024
        outfit=next(int(k) for k,v in self.data.items() if v['type']=='RiggedAccessoryAttacher')
        hero=ptr(self.controller('YanvaniaYanmontScript')['Character']).path_id
        # Use the root Animation component from each installed actor. Accessories
        # and props follow their own parent nodes through the bind skeleton.
        for source in (self.scene,self.library):
            for idx,obj in source.objects.items():
                if obj.type.name!='Animation':continue
                anim=obj.read()
                if not anim.m_Animations:continue
                go=anim.m_GameObject.path_id
                worn=outfit if source==self.scene and go==hero else None
                world.out['cast'][idx]=self.load_rig(source,idx,accessory=worn)
        for record in self.data.values():
            if record['type'] not in ('YanvaniaCandlestickScript','YanvaniaJarScript'):continue
            go=ptr(record['fields']['m_GameObject']).path_id
            node=self.scene.objects[go].read().m_Component[0].component.path_id
            world.out['effects'][-go]=self.load_rig(self.scene,node,actor=False)
        for gid,obj in self.library.objects.items():
            if obj.type.name!='GameObject':continue
            t=obj.read().m_Component[0].component.path_id
            if self.library.objects[t].read().m_Father.path_id:continue
            if obj.read().m_Name in ('Zombie','zombieArmBase'):continue
            parts=list(renderer_ids(self.library,t))
            if parts:world.out['effects'][gid]=self.load_rig(self.library,t,actor=False,parts=parts)
        world.mip_limit=512

    def fight(self,classic):
        fields=self.controller('BeatEmUpScript')
        scene=self.scene
        world=self.world
        world.visibility[ptr(fields['IncineratorScene']).path_id]=not classic
        world.visibility[ptr(fields['StreetScene']).path_id]=classic
        world.mip_limit=1024
        body=ptr(fields['MyRenderer']).path_id
        uniform=ptr(fields['UniformTextures'][1])
        face=ptr(fields['FaceTexture'])
        if classic:
            hair=scene.objects[ptr(fields['RyobaHair']).path_id].read()
            for idx in renderer_ids(scene,hair.m_Component[0].component.path_id):
                renderer=scene.objects[idx].read()
                mat=world.resolve(scene,renderer.m_Materials[0])
                tex=dict(mat.read().m_SavedProperties.m_TexEnvs)['_MainTex'].m_Texture
                if not tex.path_id:continue
                asset=world.resolve(mat.assets_file,tex)
                for i,src in enumerate(scene.externals):
                    if Path(src.path).name==asset.assets_file.name:
                        face=ptr({'m_FileID':i+1,'m_PathID':asset.path_id})
                break
        self.texture(fields['BlondeTexture'])
        outfit=dict(mesh_ref=ptr(fields['Uniforms'][1]),textures=[
            ptr(fields['EightiesUniformTexture']) if classic else uniform,uniform,face])
        for idx,obj in scene.objects.items():
            if obj.type.name!='Animation':continue
            if not classic and idx==ptr(fields['YakuzaBrotherAnim']).path_id:
                world.visibility[obj.read().m_GameObject.path_id]=False
                continue
            accessory=None
            if classic:
                for key,entry in self.data.items():
                    if entry['type']!='RiggedAccessoryAttacher':continue
                    go=scene.objects[ptr(entry['fields']['m_GameObject']).path_id].read()
                    attach=scene.objects[go.m_Component[0].component.path_id].read()
                    actor=scene.objects[obj.read().m_GameObject.path_id].read()
                    if attach.m_Father.path_id==actor.m_Component[0].component.path_id:
                        accessory=int(key)
                        break
            world.out['cast'][idx]=self.load_rig(scene,idx,overrides={body:outfit},accessory=accessory)
        for entry in self.data.values():
            if entry['type']!='BeatEmUpEnemyScript':continue
            for key in ('StraightSpecialWarning','ArcSpecialWarning'):
                gid=ptr(entry['fields'][key]).path_id
                if gid in world.out['effects']:continue
                t=self.library.objects[gid].read().m_Component[0].component.path_id
                world.out['effects'][gid]=self.load_rig(self.library,t,actor=False)
        world.mip_limit=512

def make(path,records,index,classic=False):
    stage=Stage(path,records['controllers'],index)
    for reference in records.get('maps',[]):stage.texture(reference)
    if index==14:stage.castle()
    elif index==41:stage.fight(classic)
    elif index==62:stage.hns()
    else:raise ValueError('Arcade scene not supported')
    particles(stage.world,stage.library)
    return stage.world.read()

if __name__=='__main__':
    sys.stdout.buffer.write(make(Path(sys.argv[1]),json.load(sys.stdin),int(sys.argv[2]),'--classic' in sys.argv))
