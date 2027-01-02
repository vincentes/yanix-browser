using System.Numerics;

sealed partial class Player
{
    // Original student initialization runs after club leaders and grudges
    // have been resolved. BecomeSleuth changes the schedule as well as the
    // phone, clothes, animations, countdown speed and initial watch target.
    void PrepareSleuths(){
        if(manager.Int("SleuthReady")!=0)return;
        manager["SleuthReady"]=1;
        var saved=fuel;
        try{
            bool classic=manager.Int("Eighties")!=0;
            foreach(var a in pupils){
                if(a.Int("Persona")!=13)continue;
                fuel=600000;
                int id=a.Int("StudentID");
                if(!classic&&id is >=56 and <=60)
                    ContactBlock("StudentScript","Start",a,0x1afb,0x1ea4);
                bool leader=classic&&id==36&&a.Int("Club")==15;
                if(leader||manager.Num("Atmosphere")<=.8f||a.Int("Grudge")!=0)
                    PrepareLockerModel(a,a.Child("ShoeRemoval"));
                if(leader)ContactBlock("StudentScript","Start",a,0x260f,0x2616);
                ContactBlock("StudentScript","Start",a,0x2d5f,0x2de8);
                if(a.Int("Club")==15)ContactBlock("StudentScript","Start",a,0x3b63,0x3bdb);
                if(a.Int("Sleuthing")!=0){
                    Run("StudentScript","GetDestinations",a);
                    Run("StudentScript","SetOriginalActions",a);
                }
                Run("StudentScript","PickRandomSleuthAnim",a);
            }
            if(classic&&manager.Int("CustomMode")==0&&manager.Int("MissionMode")==0&&manager.Int("Week")==10&&
               manager.ArrayOf("Students")[20]!=null){
                fuel=2500000;
                foreach(var a in pupils){
                    if(a.Int("StudentID") is >=2 and <=10 or 20 or >=37 and <=40 or >=57 and <=60)
                        PrepareLockerModel(a,a.Child("ShoeRemoval"));
                }
                Run("StudentManagerScript","EightiesWeek10RoutineAdjustments",manager);
                foreach(var a in pupils.Where(a=>a.Int("Sleuthing")!=0)){
                    Run("StudentScript","SetOriginalActions",a);
                    Run("StudentScript","PickRandomSleuthAnim",a);
                }
                var guards=manager.ArrayOf("RivalGuardSpots");
                for(int i=57;i<=60;i++){
                    var point=(Slot)guards[i]!;
                    point["guardOffset"]=point.Read("position");
                }
            }
        }finally{fuel=saved;}
    }

    // Older saves predate the startup branch. Current snapshots contain
    // real timer values, live transform links and the exact clip cursor.
    void RestoreSleuths(){
        if(manager.Int("SleuthReady")!=0){
            // Resident wrappers rebuild from the fixed timetable, while
            // the saved route may already be tracking a moving person.
            foreach(var p in order){
                if(p.Current.Action is not ("Sleuth" or "Stalk")&&
                   !(p.Current.Action=="Club"&&p.Script.Int("Club")==15))continue;
                if(!ReactionBusy(p)&&!HearingBusy(p)&&!ProximityBusy(p)&&p.Script.Read("CurrentDestination") is Slot watch)
                    p.Plan[p.Phase]=p.Current with {Target=watch};
            }
            return;
        }
        var before=fuel;
        try{
            fuel=700000;
            ContactBlock("StudentManagerScript","SetAtmosphere",manager,0,0x0053);
            PrepareSleuths();
            foreach(var p in order){
                var a=p.Script;
                float old=a.Num("Paranoia");
                float now=2f-manager.Num("Atmosphere");
                if(old>0&&Math.Abs(old-now)>.0001f){
                    a["VisionDistance"]=a.Num("VisionDistance")*now/old;
                    a["Paranoia"]=now;
                }
                if(a.Int("Persona")!=13)continue;
                foreach(var clip in SchoolData.GetProperty("templates")[a.Int("Male")].GetProperty("eventMotions").EnumerateObject())
                    a.Child("CharacterAnimation").Child(clip.Name).TryAdd("length",clip.Value.GetSingle());
                a.Child("SmartPhone").Child("transform").TryAdd("parent",a.Child("ItemParent"));
                if(a.Int("Sleuthing")==0)continue;
                p.Plan=Schedule(a);
                if(nav!=null&&!ReactionBusy(p)&&!HearingBusy(p)&&!ProximityBusy(p))SetPhase(p,Math.Max(2,p.Phase));
            }
        }finally{fuel=before;}
    }

    void AssignSleuthPost(Resident p){
        var a=p.Script;
        var before=fuel;
        try{
            fuel=400000;
            ContactBlock("StudentScript","UpdateRoutine",a,0x08f3,0x093e);
            if(p.Current.Action=="Sleuth"){
                ContactBlock("StudentScript","UpdateRoutine",a,0x11df,0x1204);
                if(a.Read("SleuthTarget") is Slot watch)p.Plan[p.Phase]=p.Current with {Target=watch};
            }
            a.Child("Pathfinding")["speed"]=p.Speed;
            a["StalkerFleeing"]=0;
        }finally{fuel=before;}
    }

    static void LeaveSleuthPost(Resident p){
        var a=p.Script;
        a["SleuthMotion"]=0;
        a["RivalBodyguard"]=0;
        a["SpeechAge"]=0f;
        a.Child("SpeechLines")["isPlaying"]=0;
        a["StalkerFleeing"]=0;
        if(a.Int("InEvent")==0&&a.Int("Alarmed")==0)a.Child("SmartPhone")["active"]=0;
    }

    static object? SleuthPhone(Resident p){
        if(p.Script.Int("SleuthMotion")==0)return null;
        return WitnessPhone(p)??(p.Script.Int("SleuthMotion")==2&&p.Script.Child("SmartPhone").Int("active")!=0
            ?new{original=true}:null);
    }

    void SleuthWalk(Resident p,float dt){
        var a=p.Script;
        if(a.Int("Persona")!=13||a.Int("DeskMotion")!=0||ReactionBusy(p)||HearingBusy(p)||ProximityBusy(p))return;
        if(manager.Int("Eighties")!=0&&a.Int("Sleuthing")==0&&a.Read("WalkAnim") as string!=a.Read("ParanoidWalkAnim") as string)return;
        var animation=a.Child("CharacterAnimation");
        var clip=a.Read(p.Pose==2?"SprintAnim":"WalkAnim") as string;
        if(string.IsNullOrEmpty(clip))return;
        if(animation.Read("clip") as string!=clip){
            animation["clip"]=clip;
            animation.Child(clip)["time"]=0f;
        }
        StepClip(animation,dt);
        a["SleuthMotion"]=1;
    }

    // The manager and GetSleuthTarget update CurrentDestination directly,
    // including for students already visited in this frame. A new target
    // invalidates the old route even when the timetable has not changed.
    bool FollowSleuthTarget(Resident p){
        var a=p.Script;
        if(a.Int("Phase")!=p.Phase){
            p.Plan=Schedule(a);
            SetPhase(p,a.Int("Phase"));
            return false;
        }
        if(a.Read("CurrentDestination") is not Slot target)return false;
        if(p.Current.Target!=target){
            p.Plan[p.Phase]=p.Current with {Target=target};
            p.Arrived=false;
            p.Next=0;
            p.Path.Clear();
            p.SteerTimer=0;
        }
        return true;
    }

    // The four camera operators' marks belong to a transform parented
    // to the rival. Preserve the local offsets when her route or yaw changes.
    void GuardRival(Resident p,float dt){
        var a=p.Script;
        var animation=a.Child("CharacterAnimation");
        if(p.Destination is not Slot target||!people.TryGetValue(manager.Int("RivalID"),out var rival))return;
        if(target.Read("guardOffset") is Slot offset){
            var rotation=Quaternion.CreateFromAxisAngle(Vector3.UnitY,rival.Yaw);
            target["position"]=Values(rival.Position+Vector3.Transform(Pos(offset),rotation));
        }
        ContactBlock("StudentScript","UpdateRoutine",a,0x3783,0x38d5);
        if(a.Child("Pathfinding").Int("canMove")!=0){
            SteerFavor(p,At(target),dt,2);
            if(!p.Arrived){SleuthWalk(p,dt);return;}
            var outward=p.Position-At(target);
            p.Yaw=Turn(p.Yaw,MathF.Atan2(outward.X,outward.Z),dt);
            ContactBlock("StudentScript","UpdateRoutine",a,0xd596,0xe8cd);
        }
        StepClip(animation,dt);
        a["SleuthMotion"]=1;
        p.Pose=20;
    }

    bool TickSleuth(Resident p,float dt){
        var a=p.Script;
        if(a.Int("Routine")==0||a.Int("Distracted")!=0||ReactionBusy(p)||HearingBusy(p)||ProximityBusy(p))return false;
        var prior=(delta,scale,fuel,inSchoolEvent);
        try{
            delta=dt;scale=1;fuel=500000;inSchoolEvent=true;
            bool seated=p.Current.Action=="SocialSit";
            bool stalk=p.Current.Action=="Stalk";
            a["DistanceToPlayer"]=Vector3.Distance(p.Position,At(root.Child("transform")));
            EventParticipant(p,0);
            var anim=a.Child("CharacterAnimation");
            if(p.Current.Action=="Guard"){
                GuardRival(p,dt);
                return true;
            }
            if(p.Current.Action=="Club"){
                GroupMark(p,dt);
                StepClip(anim,dt);
                ContactBlock("StudentScript","UpdateRoutine",a,0x5bd2,0x5bec);
                ContactBlock("StudentScript","UpdateRoutine",a,0x7fe2,0xe8cd);
                if(!FollowSleuthTarget(p))return true;
                if(!p.Arrived)Destination(p);
                a["SleuthMotion"]=1;
                p.Pose=20;
                return true;
            }
            if(!seated){
                if(stalk)ContactBlock("StudentScript","UpdateRoutine",a,0x0186,0x02f7);
                else if(a.Read("CurrentDestination")==null)ContactBlock("StudentScript","UpdateRoutine",a,0x255a,0x28cf);
                if(!FollowSleuthTarget(p))return true;
                bool watching=!stalk&&manager.Int("SleuthPhase")==3;
                float gap=stalk&&a.Int("StalkerFleeing")==0?10:watching?2:.45f;
                if(Vector3.DistanceSquared(p.Position,At(p.Destination!))>gap*gap){
                    ContactBlock("StudentScript","UpdateRoutine",a,0x255a,0x28cf);
                    if(!FollowSleuthTarget(p))return true;
                    if(stalk&&a.Int("StalkerFleeing")!=0)gap=.45f;
                }
                // A meeting mark can sit between walkable tiles, just outside the
                // arrival radius. Finish the short approach like other scheduled events.
                SteerFavor(p,At(p.Destination!),dt,gap,watching||stalk?0:p.Speed);
                if(!p.Arrived){
                    SleuthWalk(p,dt);
                    a["SpeechAge"]=0f;
                    return true;
                }
                if(!watching&&!stalk){
                    GroupMark(p,dt);
                    p.Yaw=Turn(p.Yaw,Angle(p.Destination!),dt);
                }
            }else GroupMark(p,dt);
            StepClip(anim,dt);
            int begin=seated?0x80d7:stalk?0xb3b9:0xb095;
            ContactBlock("StudentScript","UpdateRoutine",a,begin,0xe8cd);
            if(!seated&&!FollowSleuthTarget(p))return true;
            a["SpeechAge"]=a.Child("SpeechLines").Int("isPlaying")!=0?a.Num("SpeechAge")+dt:0f;
            a["SleuthMotion"]=seated?2:1;
            p.Pose=20;
            return true;
        }finally{(delta,scale,fuel,inSchoolEvent)=prior;}
    }
}
