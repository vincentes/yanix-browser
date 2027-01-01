"""Recover the school map camera, its independent NGUI panels and all floor art."""
from pathlib import Path
import io
import json
import struct
import sys


def read(root,level,records,school,libraries,script_for,schema_for):
    import ngui
    from asset_io import asset_file
    from school_props import transform
    from world import matrix

    def controller(name):
        return next(row['fields'] for row in records.values() if row['type']==name)

    def source(scene,index):
        if not index:return scene
        name=Path(scene.externals[index-1].path).name
        if name not in libraries:libraries[name]=asset_file(root/name)
        return libraries[name]

    def ref(scene,ptr):
        src=source(scene,ptr['m_FileID'])
        return [src.name,ptr['m_PathID']]

    def rendered(scene,tr):
        go=scene.objects[tr.m_GameObject.path_id].read()
        renderer=next(scene.objects[c.component.path_id] for c in go.m_Component
                      if scene.objects[c.component.path_id].type.name=='MeshRenderer')
        mat=renderer.read().m_Materials[0]
        src=source(scene,mat.file_id)
        props=src.objects[mat.path_id].read().m_SavedProperties
        main=dict(props.m_TexEnvs)['_MainTex'].m_Texture
        return [source(src,main.file_id).name,main.path_id]

    def world(scene,tr):
        result=matrix(tr)
        while tr.m_Father.path_id:
            tr=scene.objects[tr.m_Father.path_id].read()
            result=matrix(tr)@result
        return result

    obj=level.objects[controller('PauseScreenScript')['Map']['m_PathID']]
    fields=obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)
    def ident(k):return fields[k]['m_PathID']
    camera=level.objects[ident('MyCamera')].read_typetree()
    origin=world(level,transform(level,ident('m_GameObject')))[:3,3].tolist()
    floors=[]
    for ptr in transform(level,ident('MapParent')).m_Children:
        tr=level.objects[ptr.path_id].read()
        # The level places a unit quad on the ground per floor. Its UV origin
        # is bottom left. PIL presents the top left pixel first.
        m=world(level,tr)
        x,y,z=m[:3,3]
        floors.append(dict(center=[float(x),float(y),float(z)],width=float(m[0,0]),
                           height=float(m[2,1]),texture=rendered(level,tr)))
    floors.sort(key=lambda f:f['center'][1])
    marker=level.objects[ident('YandereMapMarker')].read()
    portal=level.objects[ident('PortalMapMarker')].read()
    door=level.objects[portal.m_Father.path_id].read()
    portal_offset=world(level,portal)[:3,3]-world(level,door)[:3,3]
    manager=controller('StudentManagerScript')
    instructor=controller('CounselorScript')
    icons=dict(player=rendered(level,marker),portal=rendered(level,portal),
               home=ref(level,controller('PortalScript')['HomeMapMarker']),
               ryoba=ref(level,fields['RyobaFace']),target=ref(level,manager['TargetMapMarker']),
               rival=ref(level,manager['RivalMapMarker']))
    offsets=dict(player=marker.m_LocalPosition.y,portal=float(portal_offset[1]))
    for template in school['templates']:
        actor=template['StudentScript']
        src=libraries.get(template['source'])
        if src is None:
            src=libraries[template['source']]=asset_file(root/template['source'])
        tr=src.objects[actor['MapMarker']['m_PathID']].read()
        offsets['senpai' if actor['Male'] else 'rival']=tr.m_LocalPosition.y
        if actor['Male']:
            icons['senpai']=rendered(src,tr)
            icons['jokichi']=ref(src,actor['JokichiHead'])
    for group in ('RivalHeads','EightiesRivalHeads'):
        for i,ptr in enumerate(instructor[group]):
            if ptr['m_PathID']:icons[group+str(i)]=ref(level,ptr)

    compass=transform(level,ident('Compass'))
    top=level.objects[fields['AllLabels'][0]['m_PathID']].read().m_Father.path_id
    panel=ngui.describe(12,level,{},script_for,schema_for,
                       roots={compass.m_Father.path_id:'Hud',top:'Rooms'})
    default={w['id']:w['text'] for node in panel['nodes'] for w in node['widgets']
             if w['kind']=='UILabel'}
    names=[default[p['m_PathID']] for p in fields['Labels']]
    view=dict(nodes=panel['nodes'],floors=floors,icons=icons,elevation=ident('ElevationLabel'),
              border=ident('Border'),compass=ident('Compass'),changes=[p['m_PathID'] for p in fields['Labels']])
    return dict(fields=fields,camera=origin,size=camera['orthographic size'],names=names,
                elevation=default[ident('ElevationLabel')],portal=world(level,door)[:3,3].tolist(),
                offsets=offsets,view=view)


def resources(routes,settings,worker):
    # Install fixed resources from the supplied scene. Browser input is never
    # used to access a file or an arbitrary texture from the installation.
    view=settings['schoolMap'].pop('view')
    encode=lambda data:json.dumps(data,separators=(',',':')).encode()
    for i,floor in enumerate(view['floors']):
        routes['/runtime/school-map/floor/'+str(i)]=('image/png',worker('school_map.py',encode(floor.pop('texture'))))
    routes['/runtime/school-map/icons']=('application/octet-stream',worker('school_map.py',encode(view.pop('icons'))))
    routes['/runtime/school-map']=('application/json',encode(view))


def image_data(root,refs):
    from asset_io import asset_file
    from picture import texture_image
    libraries={}
    output=io.BytesIO()

    def put(ref):
        name,pid=ref
        if name not in libraries:libraries[name]=asset_file(root/Path(name).name)
        tex=libraries[name].objects[pid]
        if tex.type.name!='Texture2D':raise ValueError('Expected a map texture')
        start=output.tell()
        texture_image(root,tex).save(output,'PNG',compress_level=1)
        return [start,output.tell()-start]

    if isinstance(refs,list):
        put(refs)
        return output.getvalue()
    index=json.dumps({key:put(value) for key,value in refs.items()},separators=(',',':')).encode()
    return struct.pack('<I',len(index))+index+output.getvalue()


if __name__=='__main__':
    sys.stdout.buffer.write(image_data(Path(sys.argv[1]),json.load(sys.stdin)))
