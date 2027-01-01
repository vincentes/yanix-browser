using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    IEnumerable<Slot> CompletionLetters=>taskWindow.ArrayOf("TaskCompleteLetters").OfType<Slot>();
    void PrepareTaskBanner(){
        var letters=CompletionLetters.ToHashSet();
        foreach(var entry in data.GetProperty("locations").GetProperty("SchoolScene").EnumerateObject()){
            if(entry.Value.GetProperty("type").GetString()!="GrowShrinkScript")continue;
            var glyph=Node(0,long.Parse(entry.Name));
            if(glyph.Read("m_GameObject") is not Slot go||!letters.Contains(go))continue;
            go["GrowShrinkScript"]=glyph;
            glyph["gameObject"]=go;
            glyph["transform"]=go.Child("transform");
            Run("GrowShrinkScript","Start",glyph);
        }
    }
    void AdvanceTaskBanner(string input){
        int steps=input switch{"A" or "B"=>180,""=>2,_=>1};
        delta=1f/30;scale=1f;
        for(int i=0;i<steps&&taskWindow.Int("TaskComplete")!=0;i++){
            Run("TaskWindowScript","Update",taskWindow);
            foreach(var glyph in CompletionLetters)if(glyph.Int("active")!=0)
                Run("GrowShrinkScript","Update",glyph.Child("GrowShrinkScript"));
        }
    }
    readonly Dictionary<int,Prop> workstations=new();
    void PrepareSchoolWork(){
        workstations.Clear();
        if(manager.Int("Eighties")==0)return;
        foreach(var record in data.GetProperty("locations").GetProperty("SchoolScene").EnumerateObject()){
            var meta=record.Value;
            var kind=meta.GetProperty("type").GetString()!;
            if(kind is not ("ClothScript" or "SewingMachineScript" or "GenericEightiesTaskScript")
                ||!meta.GetProperty("active").GetBoolean())continue;
            int id=int.Parse(record.Name);
            var s=Node(0,id);
            if(kind=="GenericEightiesTaskScript"&&s.Int("Type") is not (1 or 2 or 3 or 6 or 8 or 9 or 10))continue;
            var point=meta.GetProperty("at");
            long tid=meta.GetProperty("tid").GetInt64();
            var transform=Node(0,tid);
            s["enabled"]=s.Int("m_Enabled");
            s["transform"]=transform;
            s["gameObject"]=s.Read("m_GameObject");
            transform["position"]=Vec(point[0].GetSingle(),point[1].GetSingle(),point[2].GetSingle());
            transform["rotation"]=Rotation(point[3].GetSingle());
            s.Child("gameObject")["active"]=1;
            s.Child("gameObject")["transform"]=transform;
            var p=PreparePrompt(s.Child("Prompt"));
            p["Yandere"]=root;p["enabled"]=1;
            if(kind=="SewingMachineScript"){
                var anchors=SchoolData.GetProperty("work");
                var chair=Node(0,anchors.GetProperty("chair").GetInt64());
                var machine=Node(0,anchors.GetProperty("machine").GetInt64());
                s.Child("Chair")["transform"]=s.Child("Chair").Child("gameObject")["transform"]=chair;
                transform.Child("parent").Child("transform")["parent"]=machine;
            }
            Run(kind,"Start",s);
            workstations[id]=new Prop(id,kind,meta.GetProperty("name").GetString()!,tid,s);
        }
    }
    int WorkButton(Prop p){
        // The 1989 tutorial disables the cloth and machine scripts in
        // Start. An inventory request alone cannot reactivate either one.
        if(p.Script.Int("enabled")==0)return -1;
        bool Needed(int type)=>I(inventory.ArrayOf("ItemsRequested")[type])>I(inventory.ArrayOf("ItemsCollected")[type]);
        return p.Type switch{
            "ClothScript" when p.Script.Int("PinkSockTask")!=0&&inventory.Int("PinkCloth")==0&&inventory.Int("PinkSocks")==0=>1,
            "ClothScript" when Needed(3)&&inventory.Int("Cloth")==0=>0,
            "SewingMachineScript" when inventory.Int("PinkCloth")!=0&&inventory.Int("PinkSocks")==0=>1,
            "GenericEightiesTaskScript" when Needed(p.Script.Int("Type"))=>0,
            _=>-1
        };
    }
    object WorkViews()=>workstations.Values.Select(p=>(p,key:WorkButton(p))).Where(v=>v.key>=0).Select(v=>new{
        id=v.p.Key,type=v.p.Type,button=v.key,name=v.p.Script.Child("Prompt").ArrayOf("Text")[v.key]?.ToString()?.Trim(),
        at=PropXYZ(v.p.Script)
    });
    public string SchoolWork(int id,int frames){
        if(scene!="SchoolScene"||!workstations.TryGetValue(id,out var p)||frames is <0 or >6)
            throw new InvalidOperationException("No active task here.");
        var s=p.Script;
        var tr=root.Child("transform");
        bool Busy()=>s.Int("Sewing")!=0||s.Int("Animate")!=0;
        fuel=600000;delta=1f/30;key="";notification=null;
        for(int i=0;i<Math.Max(frames,1);i++){
            dx=dz=0f;
            if(frames==0){
                int button=WorkButton(p);
                if(button<0||Busy())throw new InvalidOperationException("No active task here.");
                Run(p.Type,"Update",s);
                Press(s,p.Type,button);
            }else if(Busy())Run(p.Type,"Update",s);
            tr["position"]=Sum(tr.Child("position"),Vec(dx,0,dz));
            if(!Busy())break;
        }
        if(!Busy())Run("TaskManagerScript","UpdateTaskStatus",taskManager);
        return JsonSerializer.Serialize(new{
            busy=Busy(),position=Coords(tr.Child("position")),yaw=tr.Child("rotation").Num("yaw"),
            clip=root.Child("CharacterAnimation").Read("clip"),notice=notification
        });
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolWork(int id,int frames)=>live!.SchoolWork(id,frames);
}
