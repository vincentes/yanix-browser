using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    Slot? tranqCase;
    Slot? tranqDetector;

    void PrepareKidnapping(){
        tranqCase=null;tranqDetector=null;
        var locations=data.GetProperty("locations").GetProperty("SchoolScene");
        var savedFuel=fuel;
        try{
            fuel=2500000;
            foreach(var entry in locations.EnumerateObject()){
                var meta=entry.Value;
                if(!meta.GetProperty("active").GetBoolean())continue;
                string kind=meta.GetProperty("type").GetString()!;
                if(kind is not ("TranqCaseScript" or "TranqDetectorScript"))continue;
                int id=int.Parse(entry.Name);
                string label=meta.GetProperty("name").GetString()!;
                long tid=meta.GetProperty("tid").GetInt64();
                var pose=meta.GetProperty("at");
                float yaw=pose[3].GetSingle();
                var worldPos=Vec(pose[0].GetSingle(),pose[1].GetSingle(),pose[2].GetSingle());
                var s=Node(0,id);
                var t=Node(0,tid);
                var go=s.Child("m_GameObject");
                t["position"]=worldPos;t["rotation"]=Rotation(yaw);t["localScale"]=Vec(1,1,1);
                t["gameObject"]=s["gameObject"]=go;
                go["active"]=1;go["name"]=label;go["transform"]=s["transform"]=t;go[kind]=s;

                if(kind=="TranqCaseScript"){
                    var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=s["Yandere"]=root;
                    s["enabled"]=1;
                    s.Child("Hinge")["localEulerAngles"]=Vec(0,0,0);
                    s.Child("DoorBlocker")["enabled"]=0;
                    var door=s.Child("Door");
                    PreparePrompt(door.Child("Prompt"))["Yandere"]=root;
                    door["enabled"]=1;
                    if(door.Read("DoorColliders") is not object?[] dcs||dcs.Length<2)
                        door["DoorColliders"]=new object?[]{new Slot(),new Slot()};
                    Run("TranqCaseScript","Start",s);
                    tranqCase=s;
                }else{
                    s["Yandere"]=root;s["enabled"]=1;
                    var col=s.Child("MyCollider");
                    col["bounds"]=new Slot{
                        {"lower",Vec(pose[0].GetSingle()-3f,pose[1].GetSingle()-1f,pose[2].GetSingle()-3f)},
                        {"upper",Vec(pose[0].GetSingle()+3f,pose[1].GetSingle()+3f,pose[2].GetSingle()+3f)}
                    };
                    s.Child("Checklist")["alpha"]=0f;
                    s.Child("DoorBlocker")["enabled"]=0;
                    var door=s.Child("Door");
                    PreparePrompt(door.Child("Prompt"))["Yandere"]=root;
                    door["enabled"]=1;door["Open"]=0;door["Timer"]=2f;
                    if(door.Read("DoorColliders") is not object?[] dcs||dcs.Length<2)
                        door["DoorColliders"]=new object?[]{new Slot(),new Slot()};
                    s.Child("KidnappingLabel");
                    if(s.Read("KidnappingLabels") is not object?[] kls||kls.Length<6){
                        var arr=new object?[6];
                        for(int i=0;i<6;i++)arr[i]=new Slot();
                        s["KidnappingLabels"]=arr;
                    }
                    foreach(var icon in new[]{"TranquilizerIcon","FollowerIcon","BiologyIcon","SyringeIcon","DoorIcon"})
                        s.Child(icon)["spriteName"]="No";
                    if(s.Read("TranqClips") is not object?[] tc||tc.Length<1)s["TranqClips"]=new object?[]{new Slot()};
                    if(s.Read("FemaleGarroteClips") is not object?[] fgc||fgc.Length<1)s["FemaleGarroteClips"]=new object?[]{new Slot()};
                    if(s.Read("MaleGarroteClips") is not object?[] mgc||mgc.Length<1)s["MaleGarroteClips"]=new object?[]{new Slot()};
                    s.Child("MyAudioSource");
                    go.Child("AudioSource");
                    Run("TranqDetectorScript","Start",s);
                    tranqDetector=s;
                }
            }
            if(tranqCase!=null&&tranqDetector!=null){
                tranqCase["Detector"]=tranqDetector;
                tranqDetector["TranqCase"]=tranqCase;
                tranqDetector["Door"]=tranqCase.Child("Door");
                tranqDetector["DoorBlocker"]=tranqCase.Child("DoorBlocker");
            }
        }finally{fuel=savedFuel;}
    }

    void TickKidnapping(float dt){
        if(scene!="SchoolScene")return;
        var savedDelta=delta;
        delta=dt;
        try{
            if(tranqCase!=null&&tranqCase.Int("enabled")!=0)Run("TranqCaseScript","Update",tranqCase);
            if(tranqDetector!=null&&tranqDetector.Int("enabled")!=0){
                Run("TranqDetectorScript","Update",tranqDetector);
                Run("TranqDetectorScript","LateUpdate",tranqDetector);
            }
        }finally{delta=savedDelta;}
    }

    object KidnappingState(string? note=null)=>new{
        note,
        hasCase=tranqCase!=null,
        hasDetector=tranqDetector!=null,
        tranqCase=tranqCase==null?null:new{
            occupied=tranqCase.Int("Occupied")!=0,
            open=tranqCase.Int("Open")!=0,
            animate=tranqCase.Int("Animate")!=0,
            victimId=tranqCase.Int("VictimID"),
            victimClub=tranqCase.Int("VictimClubType"),
            rotation=tranqCase.Num("Rotation"),
            promptEnabled=tranqCase.Child("Prompt").Int("enabled")!=0,
            doorEnabled=tranqCase.Child("Door").Int("enabled")!=0,
            doorBlocker=tranqCase.Child("DoorBlocker").Int("enabled")!=0,
            pos=PropXYZ(tranqCase)
        },
        detector=tranqDetector==null?null:new{
            enabled=tranqDetector.Int("enabled")!=0,
            stopChecking=tranqDetector.Int("StopChecking")!=0,
            cannotKidnap=tranqDetector.Int("CannotKidnap")!=0,
            basementPrisoners=tranqDetector.Int("BasementPrisoners"),
            checklistAlpha=tranqDetector.Child("Checklist").Num("alpha"),
            label=tranqDetector.Child("KidnappingLabel").Read("text")?.ToString()??"",
            tranquilizer=tranqDetector.Child("TranquilizerIcon").Read("spriteName")?.ToString()??"",
            biology=tranqDetector.Child("BiologyIcon").Read("spriteName")?.ToString()??"",
            follower=tranqDetector.Child("FollowerIcon").Read("spriteName")?.ToString()??"",
            syringe=tranqDetector.Child("SyringeIcon").Read("spriteName")?.ToString()??"",
            door=tranqDetector.Child("DoorIcon").Read("spriteName")?.ToString()??"",
            canTranq=root.Int("CanTranq")!=0,
            sedatives=root.Child("Inventory").Int("SedativePoisons"),
            pos=PropXYZ(tranqDetector)
        }
    };

    public string SchoolKidnapping(string cmd,int id,int arg,float val){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var savedFuel=fuel;var savedDelta=delta;var savedAction=disposalAction;
        try{
            fuel=4000000;delta=val>0?val:1f/30f;disposalAction=true;
            string note=cmd;
            switch(cmd){
                case "State":break;
                case "CheckChecklist":{
                    if(tranqDetector==null)throw new InvalidOperationException("No TranqDetectorScript");
                    var pos=At(tranqDetector.Child("transform"));
                    root.Child("transform")["position"]=Values(pos);
                    Run("TranqDetectorScript","Update",tranqDetector);
                    note="Evaluated kidnapping checklist";
                    break;
                }
                case "TranqCheck":{
                    if(tranqDetector==null)throw new InvalidOperationException("No TranqDetectorScript");
                    Run("TranqDetectorScript","TranqCheck",tranqDetector);
                    note=root.Int("CanTranq")!=0?"Tranq ready":"Checklist incomplete";
                    break;
                }
                case "Garrote":{
                    if(tranqDetector==null)throw new InvalidOperationException("No TranqDetectorScript");
                    if(arg>0&&manager.ArrayOf("Students")[arg] is Slot target){
                        EnsureStudentEliminationFields(target);
                        root["TargetStudent"]=target;
                    }
                    Run("TranqDetectorScript","GarroteAttack",tranqDetector);
                    note="Garrote attack started";
                    break;
                }
                case "StoreVictim":{
                    if(tranqCase==null)throw new InvalidOperationException("No TranqCaseScript");
                    var rag=EnsureCorpse(arg);
                    var st=rag.Child("Student");
                    EnsureStudentEliminationFields(st);
                    st.Child("OsanaHairL").Child("transform")["localScale"]=Vec(1,1,1);
                    st.Child("OsanaHairR").Child("transform")["localScale"]=Vec(1,1,1);
                    var cos=st.Child("Cosmetic");
                    int hs=cos.Int("Hairstyle");
                    if(cos.Read("FemaleHair") is not object?[] fh||fh.Length<=hs){
                        var arr=new object?[Math.Max(hs+1,10)];
                        for(int i=0;i<arr.Length;i++)arr[i]=new Slot{{"active",1}};
                        cos["FemaleHair"]=arr;
                    }
                    if(st.Read("InstrumentBag") is not object?[] ib||ib.Length<=st.Int("ClubMemberID")){
                        var arr=new object?[Math.Max(st.Int("ClubMemberID")+1,6)];
                        st["InstrumentBag"]=arr;
                    }
                    rag["Tranquil"]=1;
                    root["Dragging"]=1;
                    root["Ragdoll"]=rag.Child("gameObject");
                    root["Chased"]=0;root["Chasers"]=0;
                    tranqCase["Ragdoll"]=null;
                    var cp=At(tranqCase.Child("transform"));
                    root.Child("transform")["position"]=Vec(cp.X+0.5f,cp.Y,cp.Z);
                    Run("TranqCaseScript","Update",tranqCase);
                    if(tranqCase.Child("Prompt").Int("enabled")!=0)Press(tranqCase,"TranqCaseScript",0);
                    note=tranqCase.Int("Occupied")!=0?"Stored victim "+arg:"Failed to store victim";
                    break;
                }
                case "CloseCase":{
                    if(tranqCase==null)throw new InvalidOperationException("No TranqCaseScript");
                    tranqCase["Open"]=0;
                    float rem=val>0?val:2f;
                    while(rem>0&&tranqCase.Int("Animate")!=0){
                        float step=Math.Min(0.1f,rem);
                        TickKidnapping(step);
                        rem-=step;
                    }
                    note=tranqCase.Int("Animate")==0?"Case closed":"Case closing";
                    break;
                }
                case "Tick":{
                    float rem=val>0?val:1f;
                    while(rem>0){
                        float step=Math.Min(0.1f,rem);
                        TickKidnapping(step);
                        rem-=step;
                    }
                    break;
                }
                default:throw new ArgumentException("Unknown kidnapping command "+cmd);
            }
            return JsonSerializer.Serialize(KidnappingState(note));
        }finally{fuel=savedFuel;delta=savedDelta;disposalAction=savedAction;}
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolKidnapping(string cmd,int id,int arg,float val)=>live!.SchoolKidnapping(cmd,id,arg,val);
}
