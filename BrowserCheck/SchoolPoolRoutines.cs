using System.Numerics;

sealed partial class Player
{
    static bool PoolRegular(Slot actor)=>actor.Int("PoolRoutine")!=0||actor.Int("PoolReturn")!=0;

    void AssignPoolSchedule(Resident p){
        var actor=p.Script;
        if(p.Current.Action is "Bully" or "Graffiti"){
            // Morning and lunch destinations change with the current target,
            // witnessed rival event, day and school situation.
            var previous=fuel;
            try{
                fuel=600000;
                ContactBlock("StudentScript","UpdateRoutine",actor,0x0aa2,0x0bfb);
            }finally{fuel=previous;}
            p.Plan=Schedule(actor);
        }
        if(actor.Int("PoolRoutine")!=0&&p.Current.Action!="Sunbathe"){
            actor["PoolRoutine"]=0;
            actor["Blind"]=actor["Stripping"]=0;
            actor.Child("Ragdoll").Child("Zs")["active"]=0;
            actor.Child("Pathfinding")["canSearch"]=actor.Child("Pathfinding")["canMove"]=1;
            if(actor.Int("Schoolwear")!=2){
                actor["MustChangeClothing"]=0;
                return;
            }
            // The wardrobe decision precedes the target switch. A locker
            // detour happens before class, changing shoes or going home.
            var previous=fuel;
            try{
                fuel=600000;
                ContactBlock("StudentScript","UpdateRoutine",actor,0x09dc,0x0aa2);
            }finally{fuel=previous;}
            if(actor.Int("MustChangeClothing")!=0&&actor.Int("ChangeClothingPhase")==0)
                actor["PoolReturn"]=1;
        }
        if(p.Current.Action!="Sunbathe"||actor.Int("PoolMotion")!=0)return;
        if(actor.Int("Schoolwear")==1){
            actor["SunbathePhase"]=0;
            actor["ChangeClothingPhase"]=0;
        }
        actor["PoolRoutine"]=1;
        actor["PoolReturn"]=0;
        actor.Child("Ragdoll").Child("Zs")["active"]=0;
        // The early GetDestinations call can precede the spawning of the
        // private locker markers. Bind to the same instance as the sign.
        if(PoolLocker(actor) is Slot locker&&actor.Int("SunbathePhase")<2){
            actor.ArrayOf("Destinations")[p.Phase]=locker;
            p.Plan[p.Phase]=p.Current with{Target=locker};
        }
    }

    Slot? PoolLocker(Slot actor){
        int index=actor.Int("Male")==0?actor.Int("GirlID"):0;
        var places=manager.ArrayOf("StrippingPositions");
        return index>=0&&index<places.Length?places[index] as Slot:null;
    }

    void LeavePool(Resident p){
        var actor=p.Script;
        if(PoolLocker(actor) is not Slot locker)return;
        actor["CurrentDestination"]=actor.Child("Pathfinding")["target"]=locker;
        p.SteerTimer=0;p.Arrived=false;p.Next=0;p.Path.Clear();
    }

    bool TickPoolRegular(Resident p,float dt){
        var actor=p.Script;
        if(actor.Int("InEvent")!=0)return false;
        // PlaceBag can change the current action without advancing Phase.
        if(!PoolRegular(actor)){
            if(p.Current.Action!="Sunbathe")return false;
            AssignPoolSchedule(p);
            Destination(p);
        }
        if(actor.Int("PoolReturn")==0&&(p.Current.Action!="Sunbathe"||schoolClock.Num("HourTime")>=p.Current.Until)){
            int next=p.Phase;
            while(next<p.Plan.Length-1&&schoolClock.Num("HourTime")>=p.Plan[next].Until)next++;
            if(next!=p.Phase||p.Current.Action!="Sunbathe")SetPhase(p,next);
            if(!PoolRegular(actor))return false;
        }
        bool leaving=actor.Int("PoolReturn")!=0;
        if(leaving&&actor.Int("PoolRoutine")!=0){
            actor["PoolRoutine"]=0;
            actor["Blind"]=0;
            actor.Child("Ragdoll").Child("Zs")["active"]=0;
        }
        EventParticipant(p,0);
        StepClip(actor.Child("CharacterAnimation"),dt);
        return MovePoolStudent(p,dt,false,leaving);
    }

    bool MovePoolStudent(Resident p,float dt,bool follow,bool leaving){
        var actor=p.Script;
        var animation=actor.Child("CharacterAnimation");
        var target=actor.Child("CurrentDestination");
        var point=At(target);
        float gap=follow?1:.32f;
        var facing=p.Yaw;
        SteerFavor(p,point,dt,gap);
        var direction=point-p.Position;
        if(!p.Arrived&&p.Next>=p.Path.Count&&direction.LengthSquared()<1.21f&&direction.LengthSquared()>gap*gap){
            p.Position+=Vector3.Normalize(direction)*Math.Min(direction.Length(),p.Speed*dt);
            p.Pose=1;
        }
        if(!p.Arrived||follow){
            animation["clip"]=actor.Read(p.Pose==0?"IdleAnim":"WalkAnim");
            return true;
        }
        if(actor.Int("SunbathePhase")>=2&&!leaving)p.Position=Vector3.Lerp(p.Position,point,1-MathF.Exp(-dt*12));
        p.Yaw=Turn(facing,Angle(target),dt);
        p.Pose=20;
        var prior=(delta,scale,fuel,inSchoolEvent);
        try{
            delta=dt;scale=1;fuel=600000;inSchoolEvent=true;
            if(leaving)Run("StudentScript","ChangeClothing",actor);
            else ContactBlock("StudentScript","UpdateRoutine",actor,0xb5e9,0xe8cd);
        }finally{(delta,scale,fuel,inSchoolEvent)=prior;}
        if(target!=actor.Read("CurrentDestination")){
            actor["Routine"]=1;
            p.SteerTimer=0;p.Arrived=false;p.Next=0;p.Path.Clear();
        }
        if(leaving&&actor.Int("MustChangeClothing")==0){
            actor["PoolReturn"]=0;
            actor["Routine"]=1;
            p.Plan=Schedule(actor);
            ResumeStudent(p);
        }
        return true;
    }
}
