using Microsoft.JSInterop;

sealed partial class Player
{
    // MaskScript, GloveScript and PickUpScript share one transform, prompt
    // and physical item. Keeping that identity also preserves bag contents.
    sealed record Wearable(int Id,string Kind,string Name,Slot Body){
        public Slot Transform=>Body.Child("transform");
        public Slot Prompt=>Body.Child("Prompt");
        public Slot Go=>Body.Child("gameObject");
        public Slot? Pickup=>Body.Read("PickUp") as Slot;
        public bool Box=>Kind=="CardboardBoxScript";
    }
    readonly Dictionary<int,Wearable> wearables=[];
    bool wearFrame;
    void PrepareWearables(){
        wearables.Clear();
        if(!SchoolData.TryGetProperty("wear",out var gear))return;
        var locations=data.GetProperty("locations").GetProperty("SchoolScene");
        foreach(var entry in gear.EnumerateObject()){
            if(!int.TryParse(entry.Name,out int id))continue;
            var meta=locations.GetProperty(entry.Name);
            if(!meta.GetProperty("active").GetBoolean())continue;
            var s=Node(0,id);
            var kind=entry.Value.GetProperty("kind").GetString()!;
            var w=wearables[id]=new Wearable(id,kind,meta.GetProperty("name").GetString()!,s);
            var pose=meta.GetProperty("at");
            var t=Node(0,meta.GetProperty("tid").GetInt64());
            t["position"]=Vec(pose[0].GetSingle(),pose[1].GetSingle(),pose[2].GetSingle());
            t["rotation"]=Rotation(pose[3].GetSingle());
            t["localScale"]=Vec(1,1,1);
            s["transform"]=t;
            s["gameObject"]=s.Read("m_GameObject");
            s["enabled"]=s.Read("m_Enabled");
            var go=w.Go;
            t["gameObject"]=go;
            go["name"]=w.Name;
            go["active"]=1;
            go["transform"]=t;
            go[kind]=s;
            var p=PreparePrompt(w.Prompt);
            go["PromptScript"]=p;
            p["Yandere"]=s["Yandere"]=root;
            p["MyCollider"]=s["MyCollider"]=go["Collider"]=s.Child("Collider");
            p["OffsetY"]=Decode(entry.Value.GetProperty("heights"));
            for(int i=0;i<4;i++)((Slot)p.ArrayOf("Label")[i]!)["text"]=p.ArrayOf("Text")[i];
            var rb=s.Child("Rigidbody");
            go["Rigidbody"]=rb;
            rb["isKinematic"]=1;
            if(w.Pickup is Slot pickup){
                go["PickUpScript"]=pickup;
                pickup["wearable"]=id;
                pickup["transform"]=t;
                pickup["gameObject"]=go;
                pickup["Yandere"]=root;
                pickup["Prompt"]=p;
                pickup["MyCollider"]=go["Collider"];
                pickup["MyRigidbody"]=rb;
                pickup["OriginalPosition"]=t["position"];
                pickup["OriginalRotation"]=Vec(0,pose[3].GetSingle()*180f/MathF.PI,0);
                pickup["OriginalScale"]=t["localScale"];
                var outline=(Slot)pickup.ArrayOf("Outline")[0]!;
                go["OutlineScript"]=s["OutlineScript"]=outline;
                outline.Child("h");
                if(kind=="GloveScript")pickup["Gloves"]=s;
            }
            if(kind=="MaskScript"){
                s["StudentManager"]=manager;
                s["ClubManager"]=clubs;
            }
            // MaskScript.Start disables the component before ClubManager
            // decides membership. Inactive club gear starts on its shelf.
            if(s.Int("enabled")!=0)Run(kind,"Start",s);
            p["enabled"]=s.Int("enabled");
        }
        foreach(var name in new[]{"GloveAttacher","RaincoatAttacher"}){
            var renderer=root.Child(name).Child("newRenderer");
            renderer.Child("gameObject");
        }
    }
    // Older snapshots contain the shelf's pickup objects and partial
    // references to the masks, but no controller fields for these scripts.
    void RestoreWearables(){
        var level=data.GetProperty("data").GetProperty("SchoolScene");
        void Restore(int id){
            var slot=Node(0,id);
            foreach(var field in level.GetProperty(id.ToString()).GetProperty("fields").EnumerateObject())
                slot[field.Name]=Decode(field.Value);
        }
        foreach(var w in wearables.Values){
            Restore(w.Id);
            var f=level.GetProperty(w.Id.ToString()).GetProperty("fields");
            Restore(f.GetProperty("Prompt").GetProperty("m_PathID").GetInt32());
        }
        PrepareWearables();
        PrepareWeight();
        int club=root.Int("Club");
        if(club==DialogueConstant("ClubType","Drama")||club==DialogueConstant("ClubType","Occult"))
            Run("ClubManagerScript","ActivateClubBenefit",clubs);
    }

    bool Wearing(Wearable w)=>w.Box?w.Transform.Read("parent")==root.Read("Hips"):
        root.Read("Mask")==w.Body||root.Read("Gloves")==w.Body;
    bool WearAvailable(Wearable w)=>w.Go.Int("active")!=0&&w.Go.Int("destroyed")==0&&
        (w.Pickup is not Slot item||item.Int("Disposed")==0&&!Bagged(item));
    bool Holding(Wearable w)=>w.Pickup is Slot item&&item==root.Read("PickUp");
    string? WearChoice(Wearable w,int button){
        var p=w.Prompt;
        if(button is not (0 or 3)||!WearAvailable(w)||Holding(w)||Wearing(w)||
            p.Int("enabled")==0||w.Body.Int("enabled")==0||!Truth(p.ArrayOf("ButtonActive")[button]))return null;
        if(button==0&&w.Kind=="GloveScript")p.ArrayOf("HideButton")[button]=root.Int("ClubAttire");
        if(Truth(p.ArrayOf("HideButton")[button]))return null;
        return (p.ArrayOf("Text")[button] as string)?.Trim();
    }
    object[] WearViews()=>wearables.Values.Select(w=>{
        var item=w.Pickup;
        return (object)new{
            id=w.Id,name=w.Name,kind=w.Kind,at=PropXYZ(w.Body),yaw=Angle(w.Transform),
            active=WearAvailable(w),held=Holding(w),worn=Wearing(w),placed=(item??w.Body).Int("placed")!=0,
            distance=w.Prompt.Num("MinimumDistance"),height=w.Prompt.ArrayOf("OffsetY"),
            point=Coordinates(Pos(w.Transform.Child("localPosition"))),
            hold=item!=null?Coordinates(Pos(item.Child("HoldPosition"))):null,
            turn=item!=null?Coordinates(Pos(item.Child("HoldRotation"))):null,
            buttons=new[]{WearChoice(w,0),null,null,WearChoice(w,3)}
        };
    }).ToArray();
    void DropWearable(Slot s){
        var item=s.Read("PickUp") as Slot;
        if(item!=null)DropSmallPickup(item);
        else{
            var player=root.Child("transform");
            var point=At(player);
            var t=s.Child("transform");
            t["position"]=Values(nav?.Ground(point)??point);
            t["rotation"]=Rotation(Angle(player));
            s["placed"]=1;
        }
    }
    public string WearableAction(int id,int button,int[] witnesses){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var prior=(key,checkingSight);
        try{
            fuel=2000000;delta=1f/30;key="";notification=null;
            checkingSight=true;
            manager["YandereVisible"]=I(witnesses.Length!=0);
            if(id==0)return Carry("Menu",button);
            if(!wearables.TryGetValue(id,out var w))throw new ArgumentException("Unknown item");
            if(w.Box&&button==-1&&Wearing(w)){
                key="RB";
                Run(w.Kind,"Update",w.Body);
                if(!Wearing(w))DropWearable(w.Body);
                return Pack();
            }
            if(WearChoice(w,button)==null)return Pack();
            if(button==3){
                var item=w.Pickup!;
                Run("PickUpScript","BePickedUp",item);
                Run("PickUpScript","LateUpdate",item);
            }else Press(w.Body,w.Kind,0);
            return Pack(notification,Wearing(w)?WornHint(w):null);
        }finally{(key,checkingSight)=prior;}
    }

    public string WearFrame(bool held,bool pad,float dt,float duration){
        if(scene!="SchoolScene"||!float.IsFinite(dt)||!float.IsFinite(duration)||duration<=0)
            throw new ArgumentException("Invalid clothing animation");
        if(root.Read("Gloves") is not Slot item)return "null";
        var input=root.Child("InputDevice");
        var previous=(key,delta,fuel,input.Read("Type"),wearFrame);
        try{
            wearFrame=true;
            fuel=2000000;delta=Math.Clamp(dt,0,.1f);
            key=held?"49":"";
            input["Type"]=pad?1:2;
            var animation=root.Child("CharacterAnimation").Child("f02_removeGloves_00");
            animation["length"]=duration;
            bool playing=root.Int("Degloving")!=0;
            if(playing)animation["time"]=animation.Num("time")+delta;
            else{
                animation["time"]=0f;
                if(root.Int("CanMove")==0)return "null";
                // Native UpdateMovement hold timers and controller thresholds.
                ContactBlock("YandereScript","UpdateMovement",root,0x2a8f,0x2bd3);
            }
            if(root.Int("Degloving")!=0)
                ContactBlock("YandereScript","UpdateMovement",root,0x5207,0x52f1);
            if(root.Read("Gloves")==null)DropWearable(item);
            return playing!=(root.Int("Degloving")!=0)?Pack():"null";
        }finally{(key,delta,fuel,input["Type"],wearFrame)=previous;}
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string WearableAction(int id,int button,int[] witnesses)=>live!.WearableAction(id,button,witnesses);
    [JSInvokable] public static string WearFrame(bool held,bool pad,float delta,float duration)=>live!.WearFrame(held,pad,delta,duration);
}
