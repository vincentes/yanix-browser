"""Resolve NGUI prefab references relative to their own serialized file."""
from pathlib import Path


def _prefab(path,level,view,libraries,script_for,schema_for,ptr,tag):
    from scene_data import UnityPy
    from ngui import describe
    external=[Path(v.path).name for v in level.externals]
    source=external[ptr['m_FileID']-1]
    if source not in libraries:libraries[source]=UnityPy.load(str(path/source)).file
    lib=libraries[source]
    go=lib.objects[ptr['m_PathID']].read()
    tid=go.m_Component[0].component.path_id
    def local(ref):
        file,n=map(int,ref.split('-'))
        key=Path(lib.externals[file-1].path).name if file else source
        return f"{external.index(key)+1}-{n}"
    data=describe(view['level'],lib,{},script_for,schema_for,roots={tid:tag})
    rows=data['nodes']
    if tag=='Message':
        # The chat uses text balloons only. Attachments are separate objects.
        rows=[r for r in rows if r['t']==tid or r['name']=='Label']
    for row in rows:
        for widget in row['widgets']:
            for field in ('font','atlas','texture'):
                if widget.get(field):widget[field]=local(widget[field])
            for field in ('font','texture'):
                if widget.get(field) and widget[field] not in view[field+'s']:
                    view[field+'s'].append(widget[field])
            atlas=widget.get('atlas')
            if atlas:
                names=view['atlases'].setdefault(atlas,[])
                sprites=[widget['sprite']]
                if tag=='Message':sprites.append('MessageRightGrey')
                for name in sprites:
                    if name not in names:names.append(name)
    return lib,go,rows


def add_messages(path,level,records,view,libraries,script_for,schema_for):
    phone=next((o["fields"] for o in records.values() if o["type"]=="PhoneScript"),None)
    if not phone:return
    templates=view['messages']={}
    for direction in ['LeftMessage','RightMessage']:
        for height,ptr in enumerate(phone[direction]):
            if not ptr['m_PathID']:continue
            _,_,rows=_prefab(path,level,view,libraries,script_for,schema_for,ptr,'Message')
            templates[direction+str(height)]=rows
    view['messageParent']=phone['Panel']['m_PathID']


def add_labels(path,level,records,view,libraries,script_for,schema_for):
    credits=view['level']==19
    kind='CreditsScript' if credits else 'TimelineScript'
    fields=next(o['fields'] for o in records.values() if o['type']==kind)
    labels=view['labels']={}
    keys=['SmallCreditsLabel','BigCreditsLabel'] if credits else ['TextObject','YearObject','LongTextObject']
    for key in keys:
        lib,go,rows=_prefab(path,level,view,libraries,script_for,schema_for,fields[key],'Scroll')
        labels[key]=rows
        if credits:
            for component in go.m_Component[1:]:
                obj=lib.objects[component.component.path_id]
                if obj.type.name!='MonoBehaviour':continue
                script=script_for(obj)
                if not script or script.m_ClassName!='CreditsLabelScript':continue
                values=obj.read_typetree(nodes=schema_for(script),check_read=True)
                view.setdefault('motion',{})[key]=[values['RotationSpeed'],values['MovementSpeed']]
    if credits:add_blossoms(path,level,view,libraries)


def add_blossoms(path,level,view,libraries):
    # Installed credit particles use a box emitter and two-constant ranges.
    from ngui import vector
    spec=level.objects[29].read_typetree()
    mat=level.objects[30].read().m_Materials[0]
    from scene_data import UnityPy
    name=Path(level.externals[mat.file_id-1].path).name
    if name not in libraries:libraries[name]=UnityPy.load(str(path/name)).file
    source=libraries[name]
    props=source.objects[mat.path_id].read().m_SavedProperties
    image=dict(props.m_TexEnvs)['_MainTex'].m_Texture
    if image.file_id:return
    key=f'{mat.file_id}-{image.path_id}'
    view['textures'].append(key)
    ini=spec['InitialModule']
    box=spec['ShapeModule']['m_Scale']
    def span(v):return [v['minScalar'],v['scalar']]
    view['blossoms']=dict(texture=key,center=vector(level.objects[21].read().m_LocalPosition),
        box=[box[c] for c in 'xyz'],rate=spec['EmissionModule']['rateOverTime']['scalar'],
        lifetime=ini['startLifetime']['scalar'],size=span(ini['startSize']),angle=span(ini['startRotation']),
        spin=span(spec['RotationModule']['curve']),velocity=[span(spec['VelocityModule'][c]) for c in 'xyz'],
        fade=spec['ColorModule']['gradient']['maxGradient']['atime0']/65535)
