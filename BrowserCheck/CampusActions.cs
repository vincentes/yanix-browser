using Microsoft.JSInterop;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // Prompts are rebuilt against the current actor and inventory on use,
    // so a released hold cannot act on a different student or spent item.
    sealed record CampusAction(string Key,int Site,int Target,Vector3 At,string Label,float Range=1.6f,float Hold=.65f);
    readonly List<CampusAction> campusOptions=[];
    readonly Dictionary<int,float[]> campusProps=[];
    string? campusPose,campusLoss;
    float campusTime,campusDarkness;
    int campusRevision,deliveredRevision;
    bool changedProp,wasPosed;

    void SetCampusPose(string? clip,float time,float darkness=0){
        campusDarkness=Math.Clamp(darkness,0,1);
        campusPose=clip;
        campusTime=time;
    }
    void SetCampusLoss(string cause)=>campusLoss=cause;
    void SetCampusProp(int tid,Vector3 at,float yaw,bool visible=true,float pitch=0,float roll=0){
        if(!campusProps.TryGetValue(tid,out var data))campusProps[tid]=data=new float[7];
        if(data[0]==at.X&&data[1]==at.Y&&data[2]==at.Z&&data[3]==yaw&&data[4]==(visible?1:0)&&data[5]==pitch&&data[6]==roll)return;
        changedProp=true;
        data[0]=at.X;data[1]=at.Y;data[2]=at.Z;data[3]=yaw;data[4]=visible?1:0;data[5]=pitch;data[6]=roll;
    }

    void ResetCampusActions(){
        campusOptions.Clear();
        campusProps.Clear();
        campusPose=campusLoss=null;
        deliveredRevision=campusRevision=0;
        changedProp=wasPosed=false;
        ResetMealActions();
        ResetDeviceActions();
        ResetIndirectActions();
        ResetContextActions();
        ResetStationActions();
        ResetWeaponCases();
        PrepareMecha(false);
    }
    Slot SaveCampusActions()=>new(){
        ["meal"]=SaveMealActions(),["devices"]=SaveDeviceActions(),["indirect"]=SaveIndirectActions(),["context"]=SaveContextActions(),
        ["objects"]=campusProps.Select(pair=>new Slot{{"id",pair.Key},{"frame",pair.Value.Cast<object>().ToArray()}}).ToArray()
    };
    void RestoreCampusActions(Slot? saved){
        campusPose=campusLoss=null;
        campusOptions.Clear();
        campusProps.Clear();
        foreach(var row in saved?.ArrayOf("objects").OfType<Slot>()??[]){
            var frame=row.ArrayOf("frame");
            if(frame.Length==7&&frame.All(n=>n is float f&&float.IsFinite(f)))
                campusProps[row.Int("id")]=frame.Cast<float>().ToArray();
        }
        deliveredRevision=-1;
        RestoreMealActions(saved?.Read("meal") as string);
        RestoreDeviceActions(saved?.Read("devices") as string);
        RestoreIndirectActions(saved?.Read("indirect") as string);
        RestoreContextActions(saved?.Read("context") as string);
        RestoreStationActions();
        PrepareMecha(true);
        StepWeaponCases(0);
        RestoreChecklistActions();
        campusRevision++;
    }

    void FinishCampusIncident(int id,int deathType,int cause=0,string? fallMotion=null){
        if(id<=1||deathType<=0||!people.TryGetValue(id,out var resident)||fallenStudents.Contains(resident))return;
        var student=resident.Script;
        var body=student.Child("Ragdoll");
        student["DeathType"]=deathType;
        if(cause!=0)student["DeathCause"]=cause;
        // A controller may have already run BecomeRagdoll, or reserved its
        // evidence slot at the start of a timed reaction.
        var corpses=police.ArrayOf("CorpseList");
        int count=police.Int("Corpses");
        bool listed=corpses.Take(count).Contains(body);
        // NoRagdoll deliberately leaves the component disabled after
        // BecomeRagdoll has filled the identity and charged Police.Deaths.
        bool resolved=body.Int("StudentID")==id&&(body.Int("enabled")!=0||listed&&(student.Int("NoRagdoll")!=0||body.Int("Hidden")!=0));
        if(!resolved){
            int saved=fuel;
            try{
                fuel=850000;
                Run("StudentScript","BecomeRagdoll",student);
            }finally{fuel=saved;}
        }
        if(listed&&police.Int("Corpses")>count){
            if(count<corpses.Length&&corpses[count]==body)corpses[count]=null;
            police["Corpses"]=count;
        }
        student["Alive"]=0;
        student["Dying"]=0;
        student["Attacked"]=0;
        student["IndirectMotion"]=student["DeviceMotion"]=student["ContextMotion"]=student["MealReaction"]=0;
        if(!string.IsNullOrEmpty(fallMotion)){
            student["FallMotion"]=fallMotion;
            student["FallTime"]=student.Child("CharacterAnimation").Child(fallMotion).Num("time");
        }
        resident.Finished=true;
        RegisterEvidence(resident);
        campusRevision++;
    }

    void StepCampusActions(float dt){
        if(dt<=0||campusLoss!=null)return;
        var previous=(delta,scale,key,fuel,disposalAction);
        try{
            delta=dt;scale=1;key="";fuel=1500000;disposalAction=true;
            // During normal play BeginObservation advances disposal, including
            // the event controllers. The headless loop omits that pass.
            if(!observing)TickDisposal(dt);
            campusPose=null;
            StepMealActions(dt);
            StepDeviceActions(dt);
            StepIndirectActions(dt);
            StepContextActions(dt);
            StepStationActions(dt);
            StepWeaponCases(dt);
            StepChecklistActions(dt);
            StepMecha(dt);
        }finally{(delta,scale,key,fuel,disposalAction)=previous;}
    }

    object? CampusActionFrame(bool changesOnly=false){
        // Keep the normal school frame small. Pose time and moving scenery
        // change continuously, inventory and evidence only on transitions.
        bool full=!changesOnly||deliveredRevision!=campusRevision;
        if(!full&&!changedProp&&!wasPosed&&campusPose==null&&schoolRobot==null&&!Riding&&(!MechaOn||Vehicle.ArrayOf("rounds").Length==0))return null;
        bool objects=full||changedProp;
        if(changesOnly){
            deliveredRevision=campusRevision;
            wasPosed=campusPose!=null;
            changedProp=false;
        }
        return new{
            revision=campusRevision,loss=campusLoss,props=objects?campusProps:null,devices=objects?DeviceView():null,
            boxClosed=objects&&BoxClosed,boxedTool=objects?BoxedTool:0,
            crops=objects?mealStations.Values.Where(s=>s.Script.Int("Seeds")>0&&s.Script.Int("SeedProgress")>=4)
                .ToDictionary(s=>s.Key,s=>s.Script.Int("Seeds")):null,
            carried=objects&&root.Read("PickUp") is Slot held&&devicePickups.TryGetValue(held.Int("DeviceId"),out var prop)?prop.Tid:0,
            parts=objects?ChecklistPartsView():null,
            roofShoes=objects?RoofShoeView():null,robot=RobotView(),mecha=MechaView(),
            pose=campusPose==null?null:new{clip=campusPose,time=campusTime,darkness=campusDarkness,
                position=Coordinates(At(root.Child("transform"))),yaw=Angle(root.Child("transform"))},
            fallen=full?fallenStudents.Select(r=>new{id=r.Id,clip=r.Script.Read("FallMotion"),time=r.Script.Num("FallTime"),
                position=Coordinates(r.Position),yaw=r.Yaw}):null
        };
    }

    List<CampusAction> CurrentCampusActions(){
        campusOptions.Clear();
        if(scene!="SchoolScene"||nav==null||campusLoss!=null||campusPose!=null||liveAttack!=null||
           Riding||playerStance!=0||root.Int("Struggling")!=0||SchoolLost)return campusOptions;
        CollectMealActions(campusOptions);
        CollectDeviceActions(campusOptions);
        CollectIndirectActions(campusOptions);
        CollectContextActions(campusOptions);
        CollectStationActions(campusOptions);
        CollectWeaponCases(campusOptions);
        CollectChecklistActions(campusOptions);
        CollectMechaActions(campusOptions);
        return campusOptions;
    }

    public string CampusActions(string command,int site,int target){
        if(scene!="SchoolScene"||nav==null)return "null";
        var previous=(delta,scale,key,fuel,disposalAction);
        try{
            delta=1f/30;scale=1;key="";fuel=2000000;disposalAction=true;
            var options=CurrentCampusActions();
            bool nearby=command=="Nearby";
            bool ok=command=="List"||nearby;
            string? message=null;
            if(!ok){
                var picked=options.FirstOrDefault(a=>a.Key==command&&a.Site==site&&a.Target==target);
                if(picked!=null){
                    var difference=picked.At-At(root.Child("transform"));
                    if(MathF.Abs(difference.Y)<2.25f&&difference.X*difference.X+difference.Z*difference.Z<=picked.Range*picked.Range){
                        notification=null;
                        ok=UseMealAction(picked)||UseDeviceAction(picked)||UseIndirectAction(picked)||UseContextAction(picked)||UseStationAction(picked)||UseWeaponCaseAction(picked)||UseChecklistAction(picked)||UseMechaAction(picked);
                        message=notification;
                        if(ok)campusRevision++;
                    }
                }
                options=CurrentCampusActions();
            }
            // The browser polls a small area around the current position.
            // Preserve the full list for menus, input validation and tests.
            var origin=At(root.Child("transform"));
            bool Close(CampusAction o){
                var d=o.At-origin;
                return MathF.Abs(d.Y)<3&&d.X*d.X+d.Z*d.Z<=(o.Range+2)*(o.Range+2);
            }
            return JsonSerializer.Serialize(new{ok,message,pickup=ok?CampusPickupHint(command):null,frame=nearby?null:CampusActionFrame(),
                options=options.Where(o=>!nearby||Close(o)).Select(o=>new{
                key=o.Key,site=o.Site,target=o.Target,at=Coordinates(o.At),label=o.Label,range=o.Range,hold=o.Hold,
                // The cooler and its carry prompt are separate scripts on one prop.
                fixture=waterCoolers.TryGetValue(o.Site,out var cooler)&&cooler.Script.Read("PickUp") is Slot item
                    ?item.Int("DeviceId"):o.Site
            })});
        }finally{(delta,scale,key,fuel,disposalAction)=previous;}
    }
}

public static partial class BrowserPlayer{
    [JSInvokable] public static string CampusActions(string command,int site,int target)=>live!.CampusActions(command,site,target);
}
