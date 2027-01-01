"""Resolve the offline chat's ScriptableObjects and NGUI message prefab.

The conversation choices and timing live in the assembly. Each instance owns
its transform and widgets. Profile pictures and fonts share one per-scene bank.
"""
from copy import deepcopy
from pathlib import Path

def read_chat(path,level,records,view,libraries,script_for,schema_for):
    from scene_data import UnityPy
    from ngui import describe,ref
    external=[Path(item.path).name for item in level.externals]
    def library(fid):
        source=external[fid-1]
        if source not in libraries:libraries[source]=UnityPy.load(str(path/source)).file
        return libraries[source]
    def local(fid,ptr):
        source=library(fid)
        relative=ptr['m_FileID']
        return {'m_FileID':fid if not relative else external.index(Path(source.externals[relative-1].path).name)+1,'m_PathID':ptr['m_PathID']}
    def component(ptr):
        obj=library(ptr['m_FileID']).objects[ptr['m_PathID']]
        return obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)
    profiles={}
    managers=[]
    textures=set(view['textures'])
    for name,entry in records.items():
        f=entry['fields']
        if entry['type']=='YancordManager' and f['m_Enabled']:managers.append(f)
        for k in ('MyProfile','CurrentPartner','SystemProfile'):
            ptr=f.get(k)
            if not ptr or not ptr['m_PathID'] or ref(ptr) in profiles:continue
            record=component(ptr)
            profile={k:record[k] for k in ('FirstName','LastName','Tag','CurrentStatus')}
            profile['ProfilePicture']=local(ptr['m_FileID'],record['ProfilePicture'])
            textures.add(ref(profile['ProfilePicture']))
            profiles[ref(ptr)]=profile
        for texture in f.get('StatusTextures',[]):textures.add(ref(texture))
    prefab=managers[0]['MessagePrefab']
    data=component(prefab)
    source=library(prefab['m_FileID'])
    root_id=source.objects[data['m_GameObject']['m_PathID']].read().m_Component[0].component.path_id
    template=describe(25,source,{},script_for,schema_for,roots={root_id:'Chat'})
    for node in template['nodes']:
        for widget in node['widgets']:
            for field in ('texture','font','atlas'):
                if not widget.get(field):continue
                fid,i=map(int,widget[field].split('-'))
                key=ref(local(prefab['m_FileID'],{'m_FileID':fid,'m_PathID':i}))
                widget[field]=key
                if field=='texture':textures.add(key)
                if field=='font' and key not in view['fonts']:view['fonts'].append(key)
                if field=='atlas':view['atlases'].setdefault(key,[]).append(widget['sprite'])
    view['textures']=sorted(textures-{''})
    parent=managers[0]['ConversationParent']['m_PathID']
    pool=[]
    for i in range(1,max(len(f['Dialogue']) for f in managers)):
        def instance(idx):
            return -(10000*i+idx)
        pool.append({field:instance(data[field]['m_PathID']) for field in ('m_GameObject','MessageLabel','NameLabel','ProfilPictureTexture')})
        for node in deepcopy(template['nodes']):
            node['parent']=instance(node['parent']) if node['parent'] else parent
            if node['t']==root_id:node['active']=0
            node['t']=instance(node['t'])
            node['go']=instance(node['go'])
            for widget in node['widgets']:widget['id']=instance(widget['id'])
            view['nodes'].append(node)
    return {'profiles':profiles,'pool':pool}
