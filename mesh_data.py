"""Fast read of the static mesh streams in the supported Windows build.

UnityPy is the fallback for compressed meshes and other layouts. For large
static batches, avoid turning every byte of index data into a Python integer.
"""
import struct
from types import SimpleNamespace

import numpy as np

part_type = np.dtype([
    ("first","<u4"),("count","<u4"),("topology","<u4"),("base","<u4"),
    ("firstVertex","<u4"),("vertexCount","<u4"),("center","<f4",3),("extent","<f4",3)
])


def table(raw):
    start = (struct.unpack_from("<I",raw)[0]+7)&~3
    count = struct.unpack_from("<I",raw,start)[0]
    if count>65535 or start+4+count*48>len(raw): raise ValueError("Invalid submesh table")
    return np.frombuffer(raw,part_type,count,start+4)


def sections(obj):
    if obj.reader.endian!="<":
        raise ValueError("Expected little endian mesh")
    return table(obj.get_raw_data()).copy()


def static_mesh(obj):
    if obj.reader.endian!="<":return obj.read()
    raw=obj.get_raw_data()
    parts=table(raw)
    if not len(parts) or np.any(parts["topology"]):return obj.read()
    pos=((struct.unpack_from("<I",raw)[0]+7)&~3)+4+parts.nbytes
    # Blend shape, bind, bone and variable-weight sections must be empty.
    if len(raw)<pos+48 or any(raw[pos:pos+37]):return obj.read()
    pos+=40
    fmt,n=struct.unpack_from("<II",raw,pos)
    if fmt>1 or n<1:return obj.read()
    pos+=8
    indices=memoryview(raw)[pos:pos+n]
    pos=(pos+n+3)&~3
    count,num=struct.unpack_from("<II",raw,pos)
    if not 1<=count<=10000000 or not 1<=num<=14:return obj.read()
    pos+=8
    channels=[SimpleNamespace(stream=s,offset=o,format=f,dimension=d) for s,o,f,d in struct.iter_unpack("<4B",raw[pos:pos+4*num])]
    pos+=4*num
    length=struct.unpack_from("<I",raw,pos)[0]
    if not length or pos+4+length>len(raw):return obj.read()
    vertices=SimpleNamespace(m_VertexCount=count,m_Channels=channels,m_DataSize=memoryview(raw)[pos+4:pos+4+length])
    groups=[SimpleNamespace(firstByte=int(p["first"]),indexCount=int(p["count"]),baseVertex=int(p["base"]),topology=0) for p in parts]
    return SimpleNamespace(m_VertexData=vertices,m_IndexBuffer=indices,m_IndexFormat=fmt,m_SubMeshes=groups)
