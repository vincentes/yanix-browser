using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    const int PoolSignId=279213;
    Slot PoolNotice=>Node(0,PoolSignId);
    Slot? signRelease,signReader;
    bool checkingPool;
    bool FreeSign=>PoolNotice.Int("enabled")!=0&&PoolNotice.Child("Prompt").Int("enabled")!=0&&
        PoolNotice.Child("gameObject").Int("active")!=0&&PoolNotice.Child("gameObject").Int("destroyed")==0&&
        root.Read("PickUp")!=PoolNotice&&PoolNotice.Child("transform").Read("parent")==null&&!Bagged(PoolNotice);

    void PreparePoolSign(){
        var row=data.GetProperty("locations").GetProperty("SchoolScene").GetProperty(PoolSignId.ToString());
        var entry=SchoolData.GetProperty("props").GetProperty(PoolSignId.ToString()).GetProperty("closure");
        static Slot Vector(JsonElement v)=>Vec(v[0].GetSingle(),v[1].GetSingle(),v[2].GetSingle());
        var s=PoolNotice;
        var t=Node(0,row.GetProperty("tid").GetInt64());
        var at=row.GetProperty("at");
        t["position"]=s["OriginalPosition"]=Vector(at);
        t["rotation"]=Rotation(at[3].GetSingle());
        t["eulerAngles"]=s["OriginalRotation"]=Vec(0,at[3].GetSingle()*180/MathF.PI,0);
        t["localScale"]=s["OriginalScale"];
        var go=s.Child("m_GameObject");
        go["transform"]=s["transform"]=t;
        t["gameObject"]=s["gameObject"]=go;
        go["active"]=s["enabled"]=1;
        go["name"]=s["name"]=row.GetProperty("name").GetString();
        go["PickUpScript"]=s;
        go["Collider"]=s["Collider"]=s["MyCollider"];
        go["Rigidbody"]=s["Rigidbody"]=s.Child("MyRigidbody");
        s.Child("MyRigidbody")["isKinematic"]=1;
        s["Yandere"]=root;
        s["Clock"]=schoolClock;
        var p=PreparePrompt(s.Child("Prompt"));
        p["enabled"]=1;
        p["Yandere"]=root;
        p["MyCollider"]=s["MyCollider"];
        go["PromptScript"]=p;
        var notice=s.Child("PoolSign");
        foreach(var field in entry.GetProperty("fields").EnumerateObject())notice[field.Name]=Decode(field.Value);
        notice["enabled"]=notice["m_Enabled"];
        notice["transform"]=t;
        notice["gameObject"]=go;
        go["PoolSignScript"]=notice;
        var gate=s.Child("PoolClosureCollider");
        var stairs=Node(0,entry.GetProperty("tid").GetInt64());
        at=entry.GetProperty("at");
        stairs["position"]=Vector(at);
        stairs["rotation"]=Rotation(at[3].GetSingle());
        stairs["eulerAngles"]=Vec(0,at[3].GetSingle()*180/MathF.PI,0);
        gate["transform"]=stairs;
        var bounds=gate.Child("bounds");
        bounds["poolDoor"]=1;
        bounds["lower"]=Vector(entry.GetProperty("lower"));
        bounds["upper"]=Vector(entry.GetProperty("upper"));
    }

    object PoolSignView(){
        var s=PoolNotice;
        var p=s.Child("Prompt");
        var t=s.Child("transform");
        if(s.Int("placed")!=0&&At(t)==Pos(s.Child("OriginalPosition"))){
            s["placed"]=0;
            t["rotation"]=Rotation(s.Child("OriginalRotation").Num("y")*MathF.PI/180);
        }
        return new{
            id=PoolSignId,name=s.Read("name"),active=FreeSign,caption=p.ArrayOf("Text")[3],distance=p.Num("MinimumDistance"),
            at=PropXYZ(s),yaw=Angle(s.Child("transform")),placed=s.Int("placed")!=0,closed=s.Child("PoolSign").Int("enabled")!=0,
            lunch=s.Child("PoolSign").Int("enabled")==0?null:order.Where(r=>r.Id is >=81 and <=85)
                .Select(r=>new {id=r.Id,place=r.Plan[4].Place,action=r.Plan[4].Action}),
            held=root.Read("PickUp")==s,hold=Coordinates(Pos(s.Child("HoldPosition"))),turn=Coordinates(Pos(s.Child("HoldRotation")))
        };
    }

    // The placement test uses the pivot in the hand before gravity takes
    // over. A normal miss still lands on the navigable ground as usual.
    public string PoolSignMenu(int button,float[] point,int[] witnesses){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var before=signRelease;
        try{
            if(root.Read("PickUp")==PoolNotice&&point.Length==3&&point.All(float.IsFinite)){
                var pivot=new Vector3(point[0],point[1],point[2]);
                if(Vector3.DistanceSquared(pivot,At(root.Child("transform")))<4)signRelease=Values(pivot);
            }
            return WearableAction(0,button,witnesses);
        }finally{signRelease=before;}
    }

    void ClosePool(){
        var actors=manager.ArrayOf("Students");
        if(actors[81..86].All(o=>o is Slot))
            Run("StudentManagerScript","RemovePoolFromRoutines",manager);
        else{
            // The original loop dereferences all five teammates. A previous
            // save can already have removed one from the school.
            ContactBlock("StudentManagerScript","RemovePoolFromRoutines",manager,0,0x1d);
            foreach(var actor in actors[81..86].OfType<Slot>()){
                var meal=(Slot)actor.ArrayOf("ScheduleBlocks")[4]!;
                meal["destination"]="LunchSpot";
                meal["action"]="Eat";
                actor.ArrayOf("Actions")[4]=DialogueConstant("StudentActionType","SitAndEatBento");
                Run("StudentScript","GetDestinations",actor);
            }
        }
        var s=PoolNotice;
        s.Child("transform")["rotation"]=s.Child("PoolClosureCollider").Child("transform")["rotation"];
        foreach(var p in order){
            if(p.Script.Int("Club")!=9&&p.Id is not (>=81 and <=85))continue;
            var current=p.Current;
            p.Plan=Schedule(p.Script);
            if(!p.Finished&&(current.Pool||current.Action!=p.Current.Action||current.Place!=p.Current.Place))SetPhase(p,p.Phase);
        }
    }

    void TurnBackFromPool(int student){
        Run("StudentManagerScript","ForgetAboutSunbathing",manager,student);
        if(!people.TryGetValue(student,out var p))return;
        var actor=p.Script;
        p.Plan=Schedule(actor);
        if(actor.Int("MustChangeClothing")==0)return;
        actor["PoolReturn"]=1;
        p.Phase=Math.Min(actor.Int("Phase"),p.Plan.Length-1);
        p.Arrived=false;
        p.Next=0;
        p.Wait=0;
        p.Path=[];
    }

    void TickPoolSign(float elapsed){
        var sign=PoolNotice.Child("PoolSign");
        if(sign.Int("enabled")==0)return;
        var saved=(fuel,delta,key,checkingPool,signReader);
        try{
            fuel=1200000;delta=elapsed;key="";checkingPool=true;
            Run("PoolSignScript","Update",sign);
        }finally{(fuel,delta,key,checkingPool,signReader)=saved;}
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string PoolSignMenu(int button,float[] point,int[] witnesses)=>live!.PoolSignMenu(button,point,witnesses);
}
