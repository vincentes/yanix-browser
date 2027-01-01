"""Read the title camera's material tags, sunlight and petal emitter."""
from actors import components,ptr
from world import World,matrix,xyz


class TitleWorld(World):
    def __init__(self,path,index):
        super().__init__(path,index,mip_limit=512)
        scene=self.scene
        self.shaders={}
        # Let World.material retain the shared campus normals, tree atlases
        # and wind-driven grass profiles in the title scene as well.
        self.surface_shaders={}
        self.surfaces={}
        light=scene.objects[16011].read()
        direction=components(scene,light)['Transform']
        beam=None
        while direction:
            obj=scene.objects[direction].read()
            beam=matrix(obj) if beam is None else matrix(obj)@beam
            direction=obj.m_Father.path_id
        sun=dict(direction=beam[:3,2].tolist(),intensity=light.m_Intensity)
        blossoms=scene.objects[16603].read()
        initial=blossoms.InitialModule
        def span(v):
            return [v.minScalar,v.scalar]
        petals=dict(size=span(initial.startSize),duration=span(initial.startLifetime),
                    box=xyz(blossoms.ShapeModule.m_Scale),rate=blossoms.EmissionModule.rateOverTime.scalar,
                    origin=xyz(scene.objects[components(scene,blossoms)['Transform']].read().m_LocalPosition))
        self.out['title']=dict(surfaces=self.surfaces,sun=sun,petals=petals)

    def display(self,records,screen,settings):
        """Keep the settings' scene references tied to the rendered materials."""
        def fields(ref):
            return records.get(str(ptr(ref).path_id),{}).get('fields',{})
        camera=self.scene.objects[ptr(settings['MainCamera']).path_id].read()
        color=camera.m_BackGroundColor
        window=self.scene.objects[ptr(settings['Window']).path_id].read()
        slot=self.material(window.m_Materials[0])
        self.surfaces[slot]['window']=True
        grade=fields(settings['ColorGrading'])
        quality=fields(settings['QualityManager'])
        tint=fields(quality['Tint']) if 'Tint' in quality else {}
        retro=fields(screen['EightiesEffects'])
        noise=self.texture(self.scene,ptr(retro['noiseTexture'])) if retro else -1
        self.out['title'].update(
            lightIntensity=settings['LightIntensity'],fog=[color.r,color.g,color.b],
            nashville=grade.get('FadeFX',0) if grade.get('filterchoice')==4 else 0,
            blueLagoon=tint.get('FadeFX',0) if tint.get('filterchoice')==1 else 0,
            noise=noise,retro={k:retro[k] for k in (
                'staticIntensity','displacementAmplitude','displacementSpeed',
                'displacementFrequency','chromaticAberration','vignette','bottomHeight',
                'bottomIntensity','radialIntensity','radialCurvature','scanlineSize',
                'scanlineIntensity') if k in retro})

    def props(self,screen,settings):
        """Original projector frusta and the 1989 heart on the animated letter."""
        import numpy as np
        level=self.scene
        def parent_matrix(part):
            i=components(level,part)['Transform']
            m=np.eye(4)
            while i:
                t=level.objects[i].read()
                m=matrix(t)@m
                i=t.m_Father.path_id
            return m
        def projector(field,local=None):
            camera=level.objects[ptr(settings[field]).path_id].read()
            # The avatar lamp belongs to the fixed title root. The knife
            # lamp shares an attachment with the blade, so its transform
            # relative to the moving mesh stays fixed through animation.
            model=parent_matrix(level.objects[local].read()) if local else np.diag([1,1,-1,1])
            view=np.linalg.inv(parent_matrix(camera))@model
            scale=.5/np.tan(np.radians(camera.m_FieldOfView)*.5)
            return dict(view=view.flatten().tolist(),clip=[camera.m_NearClipPlane,camera.m_FarClipPlane],
                        scale=[scale/camera.m_AspectRatio,scale])
        self.mip_limit=512
        masks=[self.texture(level,ptr(ref)) for ref in [*screen['BloodTextures'],screen['CensorFlowers']]]
        # HeartPanel's single centered 45x45 NGUI Heart sprite.
        heart=matrix(level.objects[8514].read())@matrix(level.objects[10933].read())
        self.out['title']['props']=dict(masks=masks,letter=2,knife=6,
            heart=heart.flatten().tolist(),player=projector('TitleScreenProjector'),
            blade=projector('KnifeProjector',13543))

    def material(self,ref,source=None):
        owner=source or self.scene
        if not ref or (owner.name,ref.file_id,ref.path_id) in self.materials:
            return super().material(ref,source)
        obj=self.resolve(owner,ref)
        if not obj or obj.type.name!='Material':return super().material(ref,source)
        # High-frequency leaf silhouettes and the foreground character need
        # the larger source mip. Other scenery is behind the focus plane.
        if obj.peek_name().startswith(('Optimized','hedge_03','Ayano','Ryoba','Yandere','f02_','LoveLetter')):
            self.mip_limit=1024
        else:self.mip_limit=512
        mat=obj.read()
        if mat.m_Name.startswith("Optimized"):
            # Keep fine leaf silhouettes, but use the smaller source mip for
            # packed normal, gloss, shade and transmission maps behind them.
            atlas=dict(mat.m_SavedProperties.m_TexEnvs).get('_MainTex')
            if atlas:self.texture(obj.assets_file,atlas.m_Texture)
            self.mip_limit=512
            self.channel_mip=True
        slot=super().material(ref,source)
        self.channel_mip=False
        # NormalBufferView requests a replacement shader by RenderType.
        # Material overrides take precedence over the source subshader tag.
        tag=dict(mat.stringTagMap).get('RenderType')
        shader=self.resolve(obj.assets_file,mat.m_Shader)
        if not tag and shader:
            key=shader.assets_file.name,shader.path_id
            if key not in self.shaders:
                subs=shader.read().m_ParsedForm.m_SubShaders
                self.shaders[key]=dict(subs[0].m_Tags.tags).get('RenderType') if subs else None
            tag=self.shaders[key]
        props=dict(mat.m_SavedProperties.m_Floats)
        self.surfaces[slot]=dict(tag=tag,name=mat.m_Name,cutoff=props.get('_Cutoff',.5))
        return slot
