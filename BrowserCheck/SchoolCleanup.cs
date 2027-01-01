using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    readonly Dictionary<int,Prop> mops=[];
    readonly Dictionary<int,Prop> cleaners=[];
    readonly Dictionary<int,Prop> washers=[];
    readonly Dictionary<int,Prop> additives=[];
    readonly Dictionary<int,Prop> foldedUniforms=[];
    readonly Dictionary<int,Slot> cleanupBuckets=[];
    bool washingLoad;

    void BindCleanupPickup(Slot pickup,Slot go,Slot t,Slot prompt,float yaw,string name){
        if(pickup.Int("wearable")!=0)return;
        pickup["cleanup"]=1;
        go["PickUpScript"]=pickup;
        pickup["transform"]=t;
        pickup["gameObject"]=go;
        pickup["Yandere"]=root;
        pickup["Prompt"]=prompt;
        var col=pickup.Child("MyCollider");
        var rb=pickup.Child("MyRigidbody");
        col["gameObject"]=go;col["transform"]=t;
        go["Collider"]=col;go["Rigidbody"]=rb;
        rb["isKinematic"]=1;
        pickup["OriginalPosition"]=t["position"];
        pickup["OriginalRotation"]=Vec(0,yaw*180f/MathF.PI,0);
        pickup["OriginalScale"]=t.Read("localScale")??Vec(1,1,1);
        var outlines=pickup.Read("Outline") as object?[];
        if(outlines==null||outlines.Length==0){
            var o=new Slot();o.Child("h");
            pickup["Outline"]=new object?[]{o};
            go["OutlineScript"]=pickup["OutlineScript"]=o;
        }else{
            for(int i=0;i<outlines.Length;i++){
                outlines[i]??=new Slot();
                ((Slot)outlines[i]!).Child("h");
            }
            go["OutlineScript"]=pickup["OutlineScript"]=outlines[0];
        }
        if(string.IsNullOrEmpty(go.Read("name") as string))go["name"]=name;
        Run("PickUpScript","Start",pickup);
    }

    void PrepareCleanup(){
        mops.Clear();cleaners.Clear();washers.Clear();additives.Clear();foldedUniforms.Clear();cleanupBuckets.Clear();
        washingLoad=false;
        var locations=data.GetProperty("locations").GetProperty("SchoolScene");
        var savedFuel=fuel;
        try{
            fuel=2000000;
            foreach(var entry in locations.EnumerateObject()){
                var meta=entry.Value;
                if(!meta.GetProperty("active").GetBoolean())continue;
                string kind=meta.GetProperty("type").GetString()!;
                if(kind is not ("MopScript" or "BloodCleanerScript" or "WashingMachineScript" or "PickUpScript" or "FoldedUniformScript" or "BucketScript"))continue;
                int id=int.Parse(entry.Name);
                string label=meta.GetProperty("name").GetString()!;
                long tid=meta.GetProperty("tid").GetInt64();
                var pose=meta.GetProperty("at");
                float yaw=pose[3].GetSingle();
                var s=Node(0,id);
                var t=Node(0,tid);
                var go=s.Child("m_GameObject");

                if(kind=="BucketScript"){
                    cleanupBuckets[id]=s;
                    if(s.Read("transform")==null){
                        t["position"]=Vec(pose[0].GetSingle(),pose[1].GetSingle(),pose[2].GetSingle());
                        t["rotation"]=Rotation(yaw);
                        t["localScale"]=Vec(1,1,1);
                        t["gameObject"]=s["gameObject"]=go;
                        go["active"]=1;go["name"]=label;go["transform"]=s["transform"]=t;go["BucketScript"]=s;
                        var p=PreparePrompt(s.Child("Prompt"));
                        p["Yandere"]=s["Yandere"]=root;p["enabled"]=1;
                    }
                    s["Yandere"]=root;
                    s.Child("Sparkles");
                    s.Child("MyAudio");
                    continue;
                }

                if(kind=="PickUpScript"){
                    bool liquid=s.Int("Bleach")!=0||s.Int("JerryCan")!=0||s.Int("BrownPaint")!=0;
                    bool hasCleaner=s.Read("BloodCleaner") is Slot bc&&bc.Int("m_Enabled")>=0&&bc.Count>0;
                    if(!liquid&&!hasCleaner)continue;
                    t["position"]=Vec(pose[0].GetSingle(),pose[1].GetSingle(),pose[2].GetSingle());
                    t["rotation"]=Rotation(yaw);
                    t["localScale"]=Vec(1,1,1);
                    t["gameObject"]=go;go["active"]=1;go["name"]=label;go["transform"]=t;
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=root;p["enabled"]=1;
                    BindCleanupPickup(s,go,t,p,yaw,label);
                    if(liquid)additives[id]=new Prop(id,kind,label,tid,s);
                    continue;
                }

                t["position"]=Vec(pose[0].GetSingle(),pose[1].GetSingle(),pose[2].GetSingle());
                t["rotation"]=Rotation(yaw);
                t["localScale"]=Vec(1,1,1);
                t["gameObject"]=s["gameObject"]=go;
                go["active"]=1;go["name"]=label;go["transform"]=s["transform"]=t;go[kind]=s;

                if(kind=="MopScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=s["Yandere"]=root;p["enabled"]=1;
                    var buttons=p.ArrayOf("Button");
                    if(buttons.Length<4){buttons=new object?[4];p["Button"]=buttons;}
                    for(int i=0;i<buttons.Length;i++){
                        var btn=buttons[i] as Slot??new Slot();
                        btn["mColor"]=new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",1f}};
                        buttons[i]=btn;
                    }
                    s["enabled"]=1;
                    var headTr=s.Child("Head");
                    headTr["position"]=t["position"];headTr["localEulerAngles"]=Vec(0,0,0);headTr["gameObject"]=go;headTr["transform"]=headTr;
                    var headCol=s.Child("HeadCollider");
                    headCol["enabled"]=0;headCol["gameObject"]=go;headCol["transform"]=headTr;
                    s.Child("Blood").Child("material")["color"]=new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",0f}};
                    s.Child("Sparkles");
                    s.Child("MyAudio");
                    s.Child("Splash");
                    if(s.Read("PickUp") is Slot pickup){
                        pickup["Mop"]=s;
                        BindCleanupPickup(pickup,go,t,p,yaw,label);
                    }
                    Run("MopScript","Start",s);
                    mops[id]=new Prop(id,kind,label,tid,s);
                }else if(kind=="BloodCleanerScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=root;p["enabled"]=1;
                    s["enabled"]=s.Int("m_Enabled");
                    s["BloodParent"]=BloodFloor;
                    var pf=s.Child("Pathfinding");
                    pf["enabled"]=s.Int("enabled");
                    pf["canMove"]=0;pf["canSearch"]=0;pf["speed"]=0f;
                    s.Child("Lens")["active"]=0;
                    s.Child("Label");
                    Run("BloodCleanerScript","Start",s);
                    cleaners[id]=new Prop(id,kind,label,tid,s);
                }else if(kind=="WashingMachineScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=root;p["enabled"]=1;
                    s["enabled"]=1;
                    s.Child("Tumbler");
                    s.Child("Door").Child("transform");
                    s.Child("Panel")["active"]=0;
                    s.Child("Colliders")["active"]=0;
                    s.Child("TimeLabel");
                    s.Child("Circle");
                    s.Child("MyAudio");
                    s.Child("CleanUniform");
                    Run("WashingMachineScript","Start",s);
                    washers[id]=new Prop(id,kind,label,tid,s);
                }else if(kind=="FoldedUniformScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=s["Yandere"]=root;p["enabled"]=1;
                    s["StudentManager"]=manager;
                    s["enabled"]=1;
                    s.Child("Blood");
                    Run("FoldedUniformScript","Start",s);
                    foldedUniforms[id]=new Prop(id,kind,label,tid,s);
                }
            }
            // Link PickUpScripts to BloodCleanerScript and FoldedUniformScript, and MopHeadScript to MopScript.
            foreach(var entry in locations.EnumerateObject()){
                var meta=entry.Value;
                if(!meta.GetProperty("active").GetBoolean())continue;
                string kind=meta.GetProperty("type").GetString()!;
                if(kind=="PickUpScript"){
                    int pid=int.Parse(entry.Name);
                    var p=Node(0,pid);
                    if(p.Read("BloodCleaner") is Slot bc){
                        bc["PickUp"]=p;
                        bc.Child("gameObject")["PickUpScript"]=p;
                    }
                    var go=p.Child("m_GameObject");
                    if(go.Read("FoldedUniformScript") is Slot fu){
                        var t=fu.Child("transform");
                        var pr=fu.Child("Prompt");
                        BindCleanupPickup(p,go,t,pr,Angle(t),go.Read("name")?.ToString()??"Uniform");
                        fu["PickUp"]=fu["PickUpScript"]=p;
                        p["FoldedUniformScript"]=fu;
                    }
                }else if(kind=="MopHeadScript"){
                    var mh=Node(0,int.Parse(entry.Name));
                    if(mh.Read("Mop") is Slot mop){
                        mop["MopHeadScript"]=mh;
                    }
                }
            }
        }finally{fuel=savedFuel;}
    }

    void PruneDestroyedPools(){
        if(!Pools.Any(x=>x is Slot t&&t.Int("destroyed")!=0))return;
        BloodFloor["children"]=Pools.Where(x=>x is Slot t&&t.Int("destroyed")==0).ToArray();
        Array.Clear(manager.ArrayOf("Blood"));
        Run("StudentManagerScript","UpdateBlood",manager);
    }

    void StepBloodCleaner(Slot cleaner,float dt){
        if(cleaner.Int("enabled")==0||cleaner.Child("gameObject").Int("active")==0)return;
        Run("BloodCleanerScript","Update",cleaner);
        var pf=cleaner.Child("Pathfinding");
        if(pf.Int("enabled")!=0&&pf.Num("speed")>0&&pf.Read("target") is Slot target&&target.Int("destroyed")==0){
            var t=cleaner.Child("transform");
            var cur=At(t);
            var goal=At(target);
            float step=pf.Num("speed")*dt;
            Vector3 next;
            if(nav!=null&&Vector3.Distance(cur,goal)>step){
                var route=nav.Route(cur,goal);
                if(route.Count>1){
                    var wp=route[1];
                    var diff=wp-cur;
                    float len=diff.Length();
                    next=len<=step?wp:cur+diff*(step/len);
                }else{
                    var diff=goal-cur;
                    float len=diff.Length();
                    next=len<=step?goal:cur+diff*(step/len);
                }
            }else{
                var diff=goal-cur;
                float len=diff.Length();
                next=len<=step?goal:cur+diff*(step/len);
            }
            t["position"]=Values(next);
            Run("BloodCleanerScript","Update",cleaner);
        }
    }

    void TickCleanup(float dt){
        if(dt<=0)return;
        var saved=(delta,scale,fuel);
        try{
            delta=dt;scale=1;fuel=800000;
            foreach(var c in cleaners.Values)StepBloodCleaner(c.Script,dt);
            foreach(var w in washers.Values){
                var s=w.Script;
                if(s.Int("Washing")!=0||s.Num("AnimationTimer")>0||s.Int("Open")!=0||s.Num("Rotation")>0){
                    Run("WashingMachineScript","Update",s);
                }
            }
            TickDisposal(dt);
            PruneDestroyedPools();
        }finally{(delta,scale,fuel)=saved;}
    }

    int MoppedBloodCount(){
        if(statics.Read("QuestTracker") is Slot qt){
            int n=qt.Int("<MoppedBloodCount>k__BackingField");
            return n!=0?n:qt.Int("MoppedBloodCount");
        }
        return 0;
    }

    object CleanupView(string? note=null)=>new{
        note,
        mopping=root.Int("Mopping")!=0,
        dipping=root.Int("Dipping")!=0,
        moppedBlood=MoppedBloodCount(),
        pools=Pools.OfType<Slot>().Count(t=>t.Int("destroyed")==0),
        bloodyClothing=police.Int("BloodyClothing"),
        redPaintClothing=police.Int("RedPaintClothing"),
        originalUniforms=manager.Int("OriginalUniforms"),
        held=(root.Read("PickUp") as Slot)?.Child("gameObject").Read("name"),
        mops=mops.Values.Select(p=>new{
            id=p.Key,name=p.Name,at=PropXYZ(p.Script),
            held=root.Read("Mop")==p.Script,
            bleached=p.Script.Int("Bleached")!=0,
            bloodiness=p.Script.Num("Bloodiness"),
            headEnabled=p.Script.Child("HeadCollider").Int("enabled")!=0,
            studentBloodId=p.Script.Int("StudentBloodID")
        }),
        additives=additives.Values.Select(p=>new{
            id=p.Key,name=p.Name,at=PropXYZ(p.Script),
            held=root.Read("PickUp")==p.Script,
            bleach=p.Script.Int("Bleach")!=0,
            gasoline=p.Script.Int("JerryCan")!=0,
            brownPaint=p.Script.Int("BrownPaint")!=0
        }),
        buckets=cleanupBuckets.Select(kv=>new{
            id=kv.Key,at=PropXYZ(kv.Value),
            full=kv.Value.Int("Full")!=0,
            bleached=kv.Value.Int("Bleached")!=0,
            gasoline=kv.Value.Int("Gasoline")!=0,
            brown=kv.Value.Int("DyedBrown")!=0,
            bloodiness=kv.Value.Num("Bloodiness"),
            dippable=kv.Value.Int("Dippable")!=0
        }),
        cleaners=cleaners.Values.Select(p=>new{
            id=p.Key,name=p.Name,at=PropXYZ(p.Script),
            enabled=p.Script.Int("enabled")!=0,
            super=p.Script.Int("Super")!=0,
            blood=p.Script.Num("Blood"),
            lens=p.Script.Child("Lens").Int("active")!=0
        }),
        washers=washers.Values.Select(p=>new{
            id=p.Key,name=p.Name,at=PropXYZ(p.Script),
            washing=p.Script.Int("Washing")!=0,
            timer=p.Script.Num("WashTimer"),
            speed=p.Script.Num("WashSpeed"),
            count=p.Script.Int("ClothingInMachine"),
            open=p.Script.Int("Open")!=0,
            label=p.Script.Child("TimeLabel").Read("text")
        })
    };

    Slot? FindCleanupPickup(int id){
        if(mops.TryGetValue(id,out var m))return m.Script.Read("PickUp") as Slot;
        if(additives.TryGetValue(id,out var a))return a.Script;
        if(cleaners.TryGetValue(id,out var c))return c.Script.Read("PickUp") as Slot;
        if(foldedUniforms.TryGetValue(id,out var u))return u.Script.Read("PickUp") as Slot;
        if(wearables.TryGetValue(id,out var w))return w.Pickup;
        return null;
    }

    public string SchoolCleanup(string cmd,int id=0,float x=0,float y=0,float z=0,float dt=1f/30){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var saved=(delta,scale,fuel,key,washingLoad);
        try{
            delta=Math.Clamp(dt>0?dt:1f/30,1f/120,0.1f);scale=1;fuel=2500000;key="";notification=null;
            string? note=null;
            switch(cmd){
                case "List":break;
                case "Take":{
                    if(FindCleanupPickup(id) is not Slot item)throw new ArgumentException("Unknown cleanup item");
                    if(root.Read("PickUp") is Slot prior&&prior!=item)Run("PickUpScript","Drop",prior);
                    Run("PickUpScript","BePickedUp",item);
                    Run("PickUpScript","LateUpdate",item);
                    if(item.Read("Mop") is Slot mop)root["Mop"]=mop;
                    note="Picked up "+item.Child("gameObject").Read("name");
                    break;
                }
                case "Drop":{
                    if(root.Read("PickUp") is Slot held){
                        if(root.Int("Mopping")!=0&&root.Read("Mop") is Slot activeMop){
                            root["Mopping"]=0;Run("MopScript","Update",activeMop);
                        }
                        Run("PickUpScript","Drop",held);
                        if(held.Read("Mop")!=null)root["Mop"]=null;
                        note="Dropped "+held.Child("gameObject").Read("name");
                    }
                    break;
                }
                case "Pour":{
                    if(!cleanupBuckets.TryGetValue(id,out var bucket))throw new ArgumentException("Unknown bucket");
                    if(root.Read("PickUp") is not Slot held)break;
                    var p=bucket.Child("Prompt");
                    p["InView"]=1;p["Hidden"]=0;p["DistanceSqr"]=0.3f;
                    // Run one update to refresh flags, then trigger button 0.
                    Run("BucketScript","Update",bucket);
                    ((Slot)p.ArrayOf("Circle")[0]!)["fillAmount"]=0f;
                    Run("BucketScript","Update",bucket);
                    note="Poured into bucket";
                    break;
                }
                case "Dip":{
                    if(!cleanupBuckets.TryGetValue(id,out var bucket))throw new ArgumentException("Unknown bucket");
                    if(root.Read("Mop") is not Slot mop)break;
                    var bt=bucket.Child("transform");
                    var bpos=At(bt);
                    root.Child("transform")["position"]=Values(new Vector3(bpos.X,bpos.Y,bpos.Z+0.4f));
                    var p=bucket.Child("Prompt");
                    p["InView"]=1;p["Hidden"]=0;p["DistanceSqr"]=0.3f;
                    Run("BucketScript","Update",bucket);
                    ((Slot)p.ArrayOf("Circle")[3]!)["fillAmount"]=0f;
                    Run("BucketScript","Update",bucket);
                    if(root.Int("Dipping")!=0){
                        var anim=root.Child("CharacterAnimation").Child("f02_dipping_00");
                        anim["length"]=1f;anim["time"]=0f;
                        for(int i=0;i<40&&root.Int("Dipping")!=0;i++){
                            anim["time"]=anim.Num("time")+delta;
                            UpdateDip();
                            if(bucket.Int("UpdateAppearance")!=0)Run("BucketScript","Update",bucket);
                        }
                        note="Dipped mop";
                    }
                    root["Bucket"]=null;
                    break;
                }
                case "Sweep":{
                    if(root.Read("Mop") is not Slot mop)break;
                    root["Bucket"]=null;
                    var sweepPos=new Vector3(x,y,z);
                    root.Child("transform")["position"]=Values(sweepPos);
                    mop.Child("transform")["position"]=Values(sweepPos);
                    mop.Child("Head")["position"]=Values(sweepPos);
                    playerPosition=sweepPos;
                    if(root.Int("Mopping")==0){
                        key="A";
                        Run("MopScript","Update",mop);
                        key="";
                    }
                    float total=Math.Max(dt,1f/30);
                    int steps=Math.Max(1,(int)MathF.Ceiling(total/0.05f));
                    delta=total/steps;
                    var head=mop.Read("MopHeadScript") as Slot??new Slot{{"Mop",mop}};
                    var headCol=mop.Child("HeadCollider");
                    for(int i=0;i<steps;i++){
                        Run("MopScript","Update",mop);
                        if(root.Int("Mopping")==0||headCol.Int("enabled")==0)break;
                        foreach(Slot? tr in Pools.ToArray()){
                            if(tr==null||tr.Int("destroyed")!=0)continue;
                            var d=At(tr)-sweepPos;
                            if(MathF.Abs(d.Y)>0.6f||d.X*d.X+d.Z*d.Z>1.5f)continue;
                            Run("MopHeadScript","OnTriggerStay",head,tr.Child("Collider"));
                        }
                        PruneDestroyedPools();
                    }
                    note=root.Int("Mopping")!=0?"Mopping":"Mop full";
                    break;
                }
                case "StopMop":{
                    if(root.Int("Mopping")!=0&&root.Read("Mop") is Slot mop){
                        root["Mopping"]=0;
                        Run("MopScript","Update",mop);
                        note="Stopped mopping";
                    }
                    break;
                }
                case "LoadWash":{
                    if(!washers.TryGetValue(id,out var w))throw new ArgumentException("Unknown washing machine");
                    washingLoad=true;
                    var s=w.Script;
                    Run("WashingMachineScript","Update",s);
                    Press(s,"WashingMachineScript",3);
                    note="Loaded washing machine";
                    break;
                }
                case "StartWash":{
                    if(!washers.TryGetValue(id,out var w))throw new ArgumentException("Unknown washing machine");
                    Press(w.Script,"WashingMachineScript",0);
                    note="Started wash cycle";
                    break;
                }
                case "EmptyCleaner":{
                    if(!facilities.TryGetValue(id,out var sink)||sink.Type!="SinkScript")throw new ArgumentException("Unknown sink");
                    Press(sink.Script,"SinkScript",0);
                    note="Emptied blood cleaner";
                    break;
                }
                case "Tick":{
                    float rem=Math.Max(dt,1f/30);
                    while(rem>0.0001f){
                        float step=MathF.Min(rem,0.1f);
                        TickCleanup(step);
                        rem-=step;
                    }
                    break;
                }
                default:throw new ArgumentException("Unknown cleanup command: "+cmd);
            }
            return JsonSerializer.Serialize(CleanupView(note??notification));
        }finally{(delta,scale,fuel,key,washingLoad)=saved;}
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolCleanup(string cmd,int id,float x,float y,float z,float dt)=>live!.SchoolCleanup(cmd,id,x,y,z,dt);
}
