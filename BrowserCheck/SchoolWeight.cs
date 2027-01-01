using Microsoft.JSInterop;

sealed partial class Player
{
    const int WeightId=279400;
    const string WeightLift="f02_heavyWeightLift_00";
    Slot Heavy=>Node(0,WeightId);
    bool LiftingWeight=>Heavy.Int("BeingLifted")!=0&&root.Int("HeavyWeight")!=0;
    bool FreeWeight=>!LiftingWeight&&root.Read("PickUp")!=Heavy&&Heavy.Child("transform").Read("parent")==null&&
        Heavy.Child("gameObject").Int("active")!=0&&Heavy.Child("gameObject").Int("destroyed")==0&&!Bagged(Heavy);
    bool liftingInput;
    void PrepareWeight(){
        var row=data.GetProperty("locations").GetProperty("SchoolScene").GetProperty(WeightId.ToString());
        var s=Heavy;
        var t=Node(0,row.GetProperty("tid").GetInt64());
        var at=row.GetProperty("at");
        t["position"]=s["OriginalPosition"]=Vec(at[0].GetSingle(),at[1].GetSingle(),at[2].GetSingle());
        t["rotation"]=Rotation(at[3].GetSingle());
        t["localScale"]=s["OriginalScale"]=Vec(1,1,1);
        var go=s.Child("m_GameObject");
        go["transform"]=s["transform"]=t;
        t["gameObject"]=s["gameObject"]=go;
        go["active"]=1;
        go["name"]=s["name"]=row.GetProperty("name").GetString();
        go["PickUpScript"]=s;
        go["Animation"]=s["Animation"]=s["MyAnimation"];
        go["Rigidbody"]=s["Rigidbody"]=s["MyRigidbody"];
        go["Collider"]=s["Collider"]=s["MyCollider"];
        s["Yandere"]=root;
        s.Child("MyRigidbody")["isKinematic"]=1;
        s.Child("MyAnimation")["defaultClip"]="Weight_liftUp_00";
        var p=PreparePrompt(s.Child("Prompt"));
        p["enabled"]=1;
        p["Yandere"]=root;
        p["MyCollider"]=s["MyCollider"];
        go["PromptScript"]=p;
        root.Child("Character")["Animation"]=root["CharacterAnimation"];
        foreach(string action in new[]{"IdleAnim","WalkAnim","RunAnim"})
            if(string.IsNullOrEmpty(root.Read("Original"+action) as string))root["Original"+action]=root[action];
    }

    object WeightView(){
        var s=Heavy;
        var p=s.Child("Prompt");
        bool active=FreeWeight&&p.Int("enabled")!=0;
        if(active)ContactBlock("PickUpScript","LateUpdate",s,0,0x8b);
        string? caption=((Slot)p.ArrayOf("Label")[3]!).Read("text")?.ToString()?.Trim();
        return new{
            id=WeightId,name=s.Read("name"),active,caption,distance=p.Num("MinimumDistance"),
            at=PropXYZ(s),yaw=Angle(s.Child("transform")),placed=s.Int("placed")!=0,
            held=root.Read("PickUp")==s,lifting=LiftingWeight,idle=root.Read("IdleAnim"),turn=Coordinates(Pos(s.Child("HoldRotation"))),
            hold=Coordinates(Pos(s.Child("HoldPosition"))),face=Angle(root.Child("transform")),
            time=root.Child("CharacterAnimation").Child(WeightLift).Num("time")
        };
    }
    public string SchoolWeight(bool start,float elapsed,float duration){
        if(scene!="SchoolScene"||!float.IsFinite(elapsed)||!float.IsFinite(duration)||duration<=0)
            throw new ArgumentException("Invalid weight action");
        var previous=(fuel,delta,key,liftingInput);
        try{
            fuel=1200000;delta=Math.Clamp(elapsed,0,.1f);key="";notification=null;
            var s=Heavy;
            var p=s.Child("Prompt");
            var lift=root.Child("CharacterAnimation").Child(WeightLift);
            if(start){
                if(!FreeWeight||p.Int("enabled")==0||root.Int("CanMove")==0)return Pack();
                liftingInput=true;
                lift["time"]=0f;
                lift["length"]=duration;
                ((Slot)p.ArrayOf("Circle")[3]!)["fillAmount"]=0f;
            }else{
                if(!LiftingWeight)return Pack();
                lift["time"]=lift.Num("time")+delta;
                s.Child("MyAnimation").Child("Weight_liftUp_00")["time"]=lift["time"];
                // The original lift replaces idle/walk/run and only then lets
                // PickUpScript take over from the synchronized prop clip.
                ContactBlock("YandereScript","UpdateMovement",root,0x5aac,0x5bc5);
            }
            Run("PickUpScript","LateUpdate",s);
            if(s.Int("BeingLifted")!=0&&manager.Int("Stop")!=0){
                s["BeingLifted"]=root["Lifting"]=0;
                Run("YandereScript","StopCarrying",root);
                DropSmallPickup(s);
            }
            return !start&&LiftingWeight?"null":Pack(notification);
        }finally{(fuel,delta,key,liftingInput)=previous;}
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable]public static string SchoolWeight(bool start,float elapsed,float duration)=>live!.SchoolWeight(start,elapsed,duration);
}
