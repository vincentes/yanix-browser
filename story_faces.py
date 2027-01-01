"""Sparse per-character blend shapes used by story controllers."""
import numpy as np


def expression(rig,renderer_id,part,channels,mesh_ref=None):
    # Rig.renderer bakes serialized expressions once. Keep each channel's
    # authored rest value so the running script can supply absolute weights.
    renderer=rig.read(renderer_id)
    world=rig.world
    shapes=world.resolve(rig.source,mesh_ref or renderer.m_Mesh).read().m_Shapes
    rest=renderer.m_BlendShapeWeights
    records=[]
    for i in channels:
        if not 0<=i<len(shapes.channels):continue
        channel=shapes.channels[i]
        if channel.frameCount!=1:continue
        frame=channel.frameIndex
        shape=shapes.shapes[frame]
        start=shape.firstVertex
        vertices=shapes.vertices[start:start+shape.vertexCount]
        if not vertices:continue
        index=np.array([v.index for v in vertices],dtype='<u4')
        positions=np.array([[v.vertex.x,v.vertex.y,v.vertex.z] for v in vertices],dtype='<f4')
        normals=None
        if shape.hasNormals:
            normals=world.add(np.asarray([[v.normal.x,v.normal.y,v.normal.z] for v in vertices],dtype='<f4').tobytes())
        records.append([i,rest[i] if i<len(rest) else 0,shapes.fullWeights[frame] or 100,
                        world.add(index.tobytes()),world.add(positions.tobytes()),normals])
    if records:part['expressions']=records
