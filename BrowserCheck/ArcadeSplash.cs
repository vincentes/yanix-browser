using System.Numerics;

sealed partial class Player
{
    void ReleaseBucket(Slot door,Slot bucket,Resident student)
    {
        if(water==null||door.Int("BucketSet")!=0)return;
        var prior=(delta,fuel,scale,inSchoolEvent);
        try{
            fuel=2500000;delta=1f/60;scale=1;inSchoolEvent=true;arcade=water;
            water.Spill(door,bucket,student);
        }finally{arcade=null;(delta,fuel,scale,inSchoolEvent)=prior;}
    }

    bool TickWater(Resident p,float dt)
    {
        var actor=p.Script;
        if(water==null||actor.Int("WaterRoute")==0)return false;
        if(actor.Int("Dodging")!=0||actor.Int("Splashed")!=0){
            p.Pose=20;
            actor["WaterMotion"]=1;
            EventParticipant(p,0);
            var animation=actor.Child("CharacterAnimation");
            if(animation.Read("clip") is string clip){
                var state=animation.Child(clip);
                state["time"]=state.Num("time")+dt*state.Num("speed");
            }
            if(actor.Int("Dodging")!=0){
                var state=animation.Child(actor["DodgeAnim"]!.ToString()!);
                if(state.Num("time")<state.Num("length"))return true;
                actor["Dodging"]=actor["WaterRoute"]=actor["WaterMotion"]=0;
                actor["Routine"]=1;
                actor.Child("Pathfinding")["canMove"]=actor.Child("Pathfinding")["canSearch"]=1;
                ResumeStudent(p);
                return true;
            }
            int phase=actor.Int("SplashPhase");
            var prior=(delta,fuel,inSchoolEvent);
            try{
                delta=dt;fuel=750000;inSchoolEvent=true;
                Run("StudentScript","UpdateSplashed",actor);
            }finally{(delta,fuel,inSchoolEvent)=prior;}
            if(phase!=actor.Int("SplashPhase")&&dialogueSubtitle.Num("Timer")>0)StudentFarewell();
            if(actor.Int("Splashed")==0){
                var destination=At(actor.Child("CurrentDestination"));
                p.Path=nav!.Route(p.Position,destination);p.Next=0;p.Arrived=false;
                actor["WaterMotion"]=0;
            }
            return true;
        }
        if(p.Next<p.Path.Count){
            p.Pose=2;
            WalkPath(p,dt,actor.Child("Pathfinding").Num("speed"));
            return true;
        }
        if(actor.Int("WaterAway")==0){
            if(communal.Read("Student") is Slot owner&&owner!=actor){p.Pose=0;return true;}
            var target=actor.Child("CurrentDestination");
            p.Position=At(target);p.Yaw=Angle(target);p.Arrived=true;p.Pose=0;
            communal["Student"]=actor;
            LeavePhone(p);
            // The private interval stays off camera. No outfit assets or
            // private actions are sent to the renderer.
            actor["WaterAway"]=1;actor["WaterTimer"]=0f;
            return true;
        }
        actor["WaterTimer"]=actor.Num("WaterTimer")+dt;
        if(actor.Num("WaterTimer")<15f)return true;
        communal["Student"]=null;
        actor["WaterAway"]=actor["WaterRoute"]=actor["Wet"]=actor["Distracted"]=0;
        actor["Gas"]=actor["Bloody"]=actor["DyedBrown"]=0;
        actor["Routine"]=1;
        actor.Child("LiquidProjector").Child("gameObject")["active"]=0;
        foreach(var part in actor.ArrayOf("LiquidEmitters").OfType<Slot>())part.Child("gameObject")["active"]=0;
        actor.Child("CharacterAnimation").Child(actor["WetAnim"]!.ToString()!)["weight"]=0f;
        actor.Child("Pathfinding")["speed"]=p.Speed;
        actor["BathePhase"]=7;actor["BatheTimer"]=0f;
        if(p.Phase==1)actor["Phase"]=2;
        ResumeStudent(p);
        NoticeLostPhone(p);
        return true;
    }

    sealed partial class ArcadeRuntime
    {
        Slot? waterEmitter,waterReaction;
        void Fall(Slot bucket)
        {
            var t=bucket.Child("transform");
            float dt=player.delta;
            float speed=bucket.Num("FallSpeed")+9.81f*dt;
            bucket["FallSpeed"]=speed;
            var pos=Matrix(t).Translation;
            pos.Y=Math.Max(bucket.Num("GroundY"),pos.Y-speed*dt);
            t["localPosition"]=Point(LocalPosition(t,pos));
        }
        public void Spill(Slot door,Slot bucket,Resident person)
        {
            var t=bucket.Child("transform");
            var basePoint=At(door.Child("transform"));
            bucket["GroundY"]=basePoint.Y;bucket["FallSpeed"]=0f;
            if(bucket.Int("Fly")==0){
                bucket["Trap"]=0;
                CampusTransform(t,null,Point(basePoint),Quat(Quaternion.Identity));
                return;
            }
            Reparent(t,null,true);
            // Update clears the bucket before its spawned collider reaches a student.
            bool gas=bucket.Int("Gasoline")!=0,brown=bucket.Int("DyedBrown")!=0,blood=bucket.Num("Bloodiness")>=50;
            waterEmitter=bucket.Read(gas?"GasSpillEffect":brown?"BrownSpillEffect":blood?"BloodSpillEffect":"SpillEffect") as Slot;
            Call("BucketScript","Update",bucket);
            waterEmitter=null;
            if(bucket.Read("Effect") is not Slot effect)return;
            bucket["WaterEffect"]=effect.Child("transform");
            bucket["WaterAge"]=0f;bucket["WaterHit"]=0;
            var volume=new Slot();
            CampusTransform(volume,effect.Child("transform"),metadata.GetProperty("hit"));
            var go=new Slot{{"active",1},{"transform",volume}};
            var collider=new Slot{{"gameObject",go},{"transform",volume}};
            foreach(var p in metadata.GetProperty("shape").EnumerateObject())collider[p.Name]=player.Decode(p.Value);
            collider["Gas"]=I(gas);collider["Brown"]=I(brown);collider["Blood"]=I(blood);
            collider["Splash"]=new Slot();
            bucket["WaterCollider"]=collider;
            WetContact(bucket,collider,person);
        }

        void WetContact(Slot bucket,Slot collider,Resident? first=null)
        {
            if(collider.Int("AlreadyDoused")!=0||
               !Matrix4x4.Invert(Matrix(collider.Child("transform")),out var inverse))return;
            var actors=player.order.Where(p=>p!=first&&!p.Finished&&!p.Paused);
            if(first!=null)actors=actors.Prepend(first);
            foreach(var p in actors){
                if(collider.Int("AlreadyDoused")!=0)break;
                var q=Vector3.Transform(p.Position+Vector3.UnitY*.9f,inverse);
                if(Math.Abs(q.X)>.63f||Math.Abs(q.Y)>.63f||Math.Abs(q.Z)>.76f)continue;
                var actor=p.Script;
                var seen="Touched"+p.Id;
                if(actor.Int("WaterAway")!=0||actor.Int("WaterRoute")!=0||collider.Int(seen)!=0)continue;
                collider[seen]=1;
                var other=actor.Child("gameObject");
                other["layer"]=9;other["StudentScript"]=actor;
                FromCampus(actor.Child("transform"));
                actor["Clock"]=player.schoolClock;
                actor["Subtitle"]=player.dialogueSubtitle;
                player.dialogueSubtitle["Speaker"]=actor;
                foreach(var entry in metadata.GetProperty("motion")[actor.Int("Male")].EnumerateObject()){
                    var state=actor.Child("CharacterAnimation").Child(entry.Name);
                    state["speed"]=1f;state["length"]=entry.Value.GetSingle();state["time"]=0f;
                }
                waterReaction=actor;
                var prior=player.inSchoolEvent;
                try{
                    player.inSchoolEvent=true;
                    Call("LiquidColliderScript","OnTriggerEnter",collider,new Slot{{"gameObject",other}});
                }finally{waterReaction=null;player.inSchoolEvent=prior;}
                if(collider.Int("AlreadyDoused")!=0)bucket["WaterHit"]=1;
                if(actor.Int("Dodging")!=0||actor.Int("Splashed")!=0){
                    actor["WaterMotion"]=actor["WaterRoute"]=1;
                    p.Pose=20;
                    if(HearingBusy(p))player.CancelHearing(p);
                    if(player.dialogueSubtitle.Num("Timer")>0)player.StudentFarewell();
                }
            }
        }

        static Slot SplashObject(Slot pos,Slot rotation)
        {
            var body=new Slot();
            CampusTransform(body,null,pos,rotation);
            var go=new Slot{{"active",1},{"transform",body}};
            body["gameObject"]=go;
            return go;
        }
    }
}
