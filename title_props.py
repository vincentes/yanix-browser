"""Lazy, scene-bound resources selected by the two title outcome controllers."""
import sys
from pathlib import Path


def register(resources, records, worker):
    # Only IDs referenced by this title scene have a route. The client cannot
    # supply a path or request an arbitrary object from the installation.
    for record in records.values():
        fields=record['fields']
        if record['type']=='NewTitleScreenScript':
            for key in ('BloodyAyano','BloodyRyoba'):
                image=fields[key]
                ref=f"{image['m_FileID']}-{image['m_PathID']}"
                resources['/runtime/title/'+key]=('image/png',worker('picture.py',b'','39',ref))
        if record['type']=='TitleScreenOsanaScript':
            for obj in fields['DeadOsanas']:
                if obj['m_PathID']:
                    key=str(obj['m_PathID'])
                    resources['/runtime/title/'+key]=('application/octet-stream',worker('title_props.py',b'',key))


def build(path, item):
    """Read just the activated branch, preserving its joints and child animations."""
    import numpy as np
    from actors import Rig
    from story_effects import emitter
    from world import World, flat, matrix

    world=World(path,39,mip_limit=512)
    level=world.scene
    origin=level.objects[item].read().m_Component[0].component.path_id
    # A Transform is the common root here. Animations, when present, live
    # below it, so their paths are relative to their own child components.
    rig=Rig(world,level,origin,character=True)
    animations=[]
    particles=[]
    def visit(tid):
        transform=rig.read(tid)
        go=rig.read(transform.m_GameObject.path_id)
        if tid!=origin and not go.m_IsActive:return
        components={level.objects[c.component.path_id].type.name:c.component.path_id for c in go.m_Component}
        if 'Animation' in components:
            clip=rig.read(components['Animation'])
            if clip.m_Enabled and clip.m_PlayAutomatically and clip.m_Animation.path_id:
                animations.append((rig.joint(tid),world.resolve(level,clip.m_Animation)))
        for kind in ('MeshRenderer','SkinnedMeshRenderer'):
            if kind in components:
                renderer=components[kind]
                if not rig.read(renderer).m_Enabled:continue
                part=rig.renderer(renderer)
                if renderer==13891:part['flowerSlot']=5
        if 'ParticleSystem' in components and 'ParticleSystemRenderer' in components:
            particles.append(emitter(world,go.m_Name,components['ParticleSystem'],components['ParticleSystemRenderer']))
        for child in transform.m_Children:visit(child.path_id)

    visit(origin)
    # Each animation drives a distinct set of joints. Body and hair start
    # together and run at half speed in TitleScreenOsanaScript.Start.
    paths=rig.paths
    for bone,asset in animations:
        prefix=rig.bones[bone][1]
        rig.paths={name[len(prefix):].lstrip('/'):index for name,index in paths.items()
                   if name==prefix or name.startswith(prefix+'/')}
        rig.clips[asset.peek_name()]=rig.tracks(asset.read())
    parent=np.eye(4)
    target=rig.read(origin).m_Father.path_id
    while target:
        if target==6857:  # Two Week 2 array entries reference an existing hip accessory.
            world.out['attach']='PelvisRoot/Hips'
            break
        node=rig.read(target)
        parent=matrix(node)@parent
        target=node.m_Father.path_id
    world.out.update(emitters=particles,model=dict(**rig.describe(),parent=flat(parent),noShadow=True))
    return world.packet()


if __name__=='__main__':
    sys.stdout.buffer.write(build(Path(sys.argv[1]),int(sys.argv[2])))
