"""Camera, officer groups and motion tracks from SchoolScene's end-of-day stage."""
import json
from pathlib import Path
import sys
import numpy as np

from actors import Rig
from school_cabinet_art import motion
from world import World,flat,matrix


class Stage(World):
    # The actors in each shot share their mesh streams and animation curves.
    def add(self,buf):
        if not hasattr(self,'shared'):self.shared={}
        if buf not in self.shared:self.shared[buf]=super().add(buf)
        return self.shared[buf]


def build(path,settings):
    world=Stage(path,12,mip_limit=512)
    source=world.scene
    script=settings['controller']
    camera=source.objects[script['EODCamera']['m_PathID']].read()
    theatre=camera.m_Father.path_id
    def read(n):
        return source.objects[n].read()
    def game(t):
        return read(read(t).m_GameObject.path_id)
    def objects(go):
        return [source.objects[component.component.path_id] for component in go.m_Component]
    lens=next(o.read() for o in objects(game(script['EODCamera']['m_PathID'])) if o.type.name=='Camera')
    world.out['lens']=dict(fov=lens.field_of_view,near=lens.near_clip_plane,far=lens.far_clip_plane)
    clips={a['m_PathID']:i for i,a in enumerate(script['CopAnimation'])}
    cast=world.out['cast']=[]
    def walk(t):
        yield t
        for ch in read(t).m_Children:
            if game(ch.path_id).m_IsActive:yield from walk(ch.path_id)
    def parts(root):
        for tr in walk(root):
            components={obj.type.name:obj for obj in objects(game(tr))}
            if 'SkinnedMeshRenderer' in components:renderer=components['SkinnedMeshRenderer']
            elif 'MeshRenderer' in components and 'MeshFilter' in components:
                renderer=components['MeshRenderer']
                if not components['MeshFilter'].read().m_Mesh.path_id:continue
            else:continue
            if renderer.read().m_Enabled:yield renderer.path_id
    def static(group,selected):
        if not selected:return
        rig=Rig(world,source,theatre)
        rig.bones[0][2]=[0,0,0]
        for n in selected:rig.renderer(n)
        cast.append(dict(group=group,model=dict(**rig.describe(),noShadow=True)))
    static('Floor',[216875])
    for group in ('Cops','ShruggingCops','ArrestingCops','SearchingCop','TabletCop',
                  'EyeWitnessScene','ScaredCops','SecuritySystemScene','MurderScene','Mask'):
        entry=read(script[group]['m_PathID'])
        root=entry.m_Component[0].component.path_id
        props=set(parts(root))
        for t in walk(root):
            owner=game(t)
            if owner.m_Name!='Police':continue
            anim=next(obj for obj in objects(owner) if obj.type.name=='Animation')
            rig=Rig(world,source,anim.path_id)
            for renderer in parts(t):
                rig.renderer(renderer)
                props.discard(renderer)
            clip=world.resolve(source,rig.animation.m_Animation).peek_name()
            rig.bind_clips([clip])
            m=np.eye(4)
            p=read(t).m_Father.path_id
            while p!=theatre:
                tr=read(p)
                m=matrix(tr)@m
                p=tr.m_Father.path_id
            cast.append(dict(group=group,model=rig.describe(),index=clips.get(anim.path_id,0),pose=clip,parent=flat(m)))
        # Only the marker plates, outline and tape on the evidence set are needed.
        if group=='MurderScene':props={i for i in props if game_name(source,i)!='BloodPool'}
        static(group,sorted(props))
    evidence=world.out['evidence']={}
    for key,tid in settings['weapons'].items():
        rig=Rig(world,source,tid)
        for i in parts(tid):
            item=game_name(source,i).lower()
            if 'blood' in item or 'effect' in item or 'trail' in item:continue
            rig.renderer(i)
        if not rig.renderers:continue
        rig.bones[0][2]=[0,0,0]
        rig.bones[0][3]=[0,0,0,1]
        evidence[key]=dict(**rig.describe(),noShadow=True)
    performers=[(source,settings['player'])]+[(world.load(x['source']),x['StudentScript']) for x in settings['templates']]
    names={'YandereConfessionRejected','f02_disappointed_00','f02_idleShort_00','f02_surprised_00',
           'idleShort_00','carefreeTalk_02','f02_carefreeTalk_02','f02_ryobaIdle_00',
           'kneelCry_00','f02_kneelCry_00','refuse_02','f02_refuse_00','surprised_00',
           'bulliedWalk_00','bulliedIdle_00','f02_bulliedWalk_00','f02_bulliedIdle_00'}
    world.out['poses']=[motion(world,item['CharacterAnimation']['m_PathID'],file,names)
                        for file,item in performers]
    return world.packet()


def game_name(source,renderer):
    return source.objects[source.objects[renderer].read().m_GameObject.path_id].read().m_Name


if __name__=='__main__':
    sys.stdout.buffer.write(build(Path(sys.argv[1]),json.load(sys.stdin)))
