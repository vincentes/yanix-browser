"""School detection markers and the witness camera from the installed scene."""
from ngui import vector


def read(level,prefab,body,namespace,controller,script_for,schema_for,templates):
    def component(source,go,name):
        for ref in go.m_Component:
            item=source.objects[ref.component.path_id]
            if item.type.name!='MonoBehaviour':continue
            script=script_for(item)
            if script and script.m_ClassName==name:
                return item.read_typetree(nodes=schema_for(script),check_read=True)
        raise ValueError('Missing '+name)

    def transform(source,go):
        return source.objects[go.m_Component[0].component.path_id].read()

    def parent(source,child):
        return source.objects[child.m_Father.path_id].read()

    student=component(prefab,body,'StudentScript')
    marker=student['Marker']
    templates['Detection']=dict(m_FileID=namespace,m_PathID=marker['m_PathID'])
    panel=controller('YandereScript')['DetectionPanel']
    obj=level.objects[panel['m_PathID']].parse_monobehaviour_head()
    tr=transform(level,level.objects[obj.m_GameObject.path_id].read())
    owner=level.objects[parent(level,tr).m_GameObject.path_id].read()
    detection=next(level.objects[c.component.path_id].read() for c in owner.m_Component
                   if level.objects[c.component.path_id].type.name=='Camera')
    witness=level.objects[controller('WitnessCameraScript')['MyCamera']['m_PathID']].read()
    # The second camera follows the fleeing phone witness. It is a different
    # lens, with its own viewport and a timer panel above the student's head.
    counter=prefab.objects[student['Countdown']['m_PathID']]
    timer=counter.read_typetree(nodes=schema_for(script_for(counter)),check_read=True)
    templates['ReportTimer']=dict(m_FileID=namespace,m_PathID=timer['m_GameObject']['m_PathID'])
    view=prefab.objects[student['ChaseCamera']['m_PathID']].read()
    camera=next(prefab.objects[r.component.path_id].read() for r in view.m_Component
                if prefab.objects[r.component.path_id].type.name=='Camera')
    chase=transform(prefab,view)
    rect=camera.m_NormalizedViewPortRect
    pov=prefab.objects[student['WitnessPOV']['m_PathID']].read()
    return dict(scale=vector(tr.m_LocalScale),distance=tr.m_LocalPosition.z,
                fov=detection.field_of_view,eye=vector(pov.m_LocalPosition),
                rotation=[*vector(pov.m_LocalRotation),pov.m_LocalRotation.w],
                chase=dict(near=camera.near_clip_plane,far=camera.far_clip_plane,
                           fov=camera.field_of_view,mask=camera.m_CullingMask.m_Bits,
                           at=vector(chase.m_LocalPosition),speed=timer['Speed'],
                           rotation=[*vector(chase.m_LocalRotation),chase.m_LocalRotation.w],
                           rect=dict(x=rect.x,y=rect.y,w=rect.width,h=rect.height)),
                witness=dict(near=witness.near_clip_plane,far=witness.far_clip_plane,
                             fov=witness.field_of_view,mask=witness.m_CullingMask.m_Bits,
                             depthOnly=witness.m_ClearFlags==3))
