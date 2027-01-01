"""Scene object handles for nearby interactions. Coordinates use the level's own transforms."""
from school import Coordinates,path_id

def locate(level,bindings,script_for,schema_for):
    coordinates=Coordinates(level)
    records={}
    active={0:True}
    def visible(t):
        if t not in active:
            node=level.objects[t].read()
            obj=level.objects[node.m_GameObject.path_id].read()
            active[t]=bool(obj.m_IsActive and visible(node.m_Father.path_id))
        return active[t]
    prompts={}
    for key,record in list(bindings.items()):
        fields=record["fields"]
        obj=level.objects[path_id(fields["m_GameObject"])].read()
        t=obj.m_Component[0].component.path_id
        coordinates.point(t)
        records[key]={"type":record["type"],"name":obj.m_Name,"tid":t,"active":visible(t),"at":coordinates.points[t][:4]}
        pi=path_id(fields.get("PushPrompt" if record["type"]=="OsanaTuesdayLunchEventScript" else "Prompt"))
        if not pi or pi in prompts:continue
        prompt=level.objects[pi]
        target=script_for(prompt)
        if not target or target.m_ClassName!="PromptScript":continue
        values=prompt.read_typetree(nodes=schema_for(target),check_read=True)
        prompts[pi]={"type":target.m_ClassName,"fields":{k:v for k,v in values.items() if k in {
            "m_Enabled","m_GameObject","Text","HideButton","ButtonActive","MinimumDistance","MaximumDistance","OwnerType","ID","Yandere","Label","Priority","Circle","Button","AcceptingInput"
        }}}
    for pi,entry in prompts.items():bindings[str(pi)]=entry
    return records
