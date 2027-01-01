using System.Numerics;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    // These independent blocks are in the supplied managed assembly, whose
    // build is verified on load. A branch in the original method jumps to
    // the instruction immediately after each block.
    readonly Dictionary<(string,string,int,int),(MethodDefinition Method,Instruction Entry,Instruction End)> contactRanges=new();
    void ContactBlock(string type,string name,Slot target,int begin,int end){
        var key=(type,name,begin,end);
        if(!contactRanges.TryGetValue(key,out var part)){
            var method=module.GetType(type).Methods.Single(m=>m.Name==name&&!m.HasParameters);
            var body=method.Body.Instructions;
            part=(method,body.Single(i=>i.Offset==begin),body.Single(i=>i.Offset==end));
            contactRanges[key]=part;
        }
        var saved=stopAt;
        stopAt=part.End;
        try{Execute(part.Method,target,[],part.Entry);}
        finally{stopAt=saved;}
    }

    static float ContactAngle(Slot a,Slot b){
        var x=Pos(a);var y=Pos(b);
        float magnitude=MathF.Sqrt(x.LengthSquared()*y.LengthSquared());
        if(magnitude<1e-15f)return 0;
        return MathF.Acos(Math.Clamp(Vector3.Dot(x,y)/magnitude,-1f,1f))*180/MathF.PI;
    }

    // UpdateEffects drives SenpaiFade and the sanity setter drives the pulse
    // monitor. Keep this tied to game time instead of a second distance test.
    float HeartLevel=>Math.Clamp(1f-root.Num("SenpaiFade")*.01f,0f,1f);
    int HeartRate{
        get{
            int bpm=root.Child("HeartRate").Int("BeatsPerMinute");
            return bpm is >=60 and <=240?bpm:Math.Clamp((int)(240-root.Num("sanity")*1.8f),60,240);
        }
    }

    void ResetProximity(){
        fuel=100000;
        root["Shutter"]=shutter;
        root.Child("MyController").TryAdd("radius",.2f);
        root.Child("SenpaiFilter");
        root["FilterUpdated"]=1;
        root["SenpaiFade"]=100f;
        root["SenpaiTint"]=0f;
        root["SenpaiTimer"]=0f;
        root["SenpaiThreshold"]=1f-.1f*I(Run("PlayerGlobals","get_ShrineItems",null));
        var combat=manager.Child("CombatMinigame");
        if(combat.Read("ButtonPrompts") is not object?[]{ Length:>=5 })
            combat["ButtonPrompts"]=Enumerable.Range(0,5).Select(_=>new Slot()).ToArray();
        shutter["Yandere"]=root;
        shutter["StudentManager"]=manager;
        shutter["Subtitle"]=dialogueSubtitle;
        shutter["MissionMode"]=manager.Int("MissionMode");
        shutter["Timer"]=0f;
        shutter["TargetStudent"]=0;
        bool classic=manager.Int("Eighties")!=0;
        foreach(var actor in pupils){
            fuel=100000;
            int id=actor.Int("StudentID");
            actor["Subtitle"]=dialogueSubtitle;
            actor["Reputation"]=items["ReputationScript"];
            actor.Child("MyController").TryAdd("radius",.1f);
            // Resume after seat selection through the four persona-dependent
            // camera animation assignments. Some students have overrides.
            // Sleuth setup runs later in Start. Preserve the hero reaction
            // selected for an active investigation or a cautious photographer.
            bool sleuthCamera=actor.Int("Persona")==13&&actor.Read("CameraAnims")==actor.Read("HeroAnims");
            ContactBlock("StudentScript","Start",actor,0x0397,0x0482);
            if(!classic){
                if(id is 6 or 9 or 60)actor["CameraAnims"]=actor["HeroAnims"];
                if(id==10)actor["PhotoPatience"]=0f;
                if(id==51&&Truth(Run("ClubGlobals","GetClubClosed",null,actor.Int("Club"))))
                    actor["CameraAnims"]=actor["CowardAnims"];
            }else if(id==20){
                actor["Shovey"]=I(manager.Int("RivalEliminated")==0);
                actor["ShoveAnim"]="f02_pushCouncilStrict_00";
                actor["SprayAnim"]="f02_sprayCouncilStrict_00";
            }
            if(actor.Int("Grudge")!=0)actor["CameraAnims"]=actor["EvilAnims"];
            if(sleuthCamera)actor["CameraAnims"]=actor["HeroAnims"];
            if(actor.Int("Club")==14)actor["ShoveAnim"]=actor.Int("Male")!=0?"pushTough_00":"f02_pushTough_00";
            if(actor.Int("Club")==12&&actor.Int("Slave")==0){
                ContactBlock("StudentScript","Start",actor,0x444c,0x4461);
                // Use the male branch after its local copy of the idle name.
                ContactBlock("StudentScript","Start",actor,classic&&actor.Int("Male")!=0?0x4627:0x44c4,0x46c8);
            }
        }
    }

    string? ContactDefeat=>root.Int("Sprayed")==0||root.Int("SprayPhase")<2?StruggleDefeat:
        root.Num("bloodiness")>0&&root.Int("RedPaint")==0?"Arrested":"Expelled";

    bool ProximityBusy(Resident p)=>p.Script.Int("CameraReacting")!=0||p.Script.Int("Shoving")!=0||p.Script.Int("Spraying")!=0;

    void CancelProximity(Resident p){
        var actor=p.Script;
        if(!ProximityBusy(p))return;
        actor["CameraReacting"]=actor["CameraReactPhase"]=actor["Shoving"]=actor["Spraying"]=0;
        actor["CameraPoseTimer"]=0f;
        actor.Child("Obstacle")["enabled"]=0;
        actor.Child("CharacterAnimation")["cullingType"]=0;
    }

    // Reuse the photo view's forward-facing, unobstructed head hit. Only
    // the face branch is dispatched, after its normal aim delay.
    void AimAt(Resident p){
        int subject=photoSubject;
        photoSubject=p.Id;
        try{
            if(PhotoRay(shutter.Child("hit"),65537)!=0)
                ContactBlock("ShutterScript","Update",shutter,0x053f,0x0ca6);
        }finally{photoSubject=subject;}
    }

    static string? ContactAnimation(Slot person,float dt){
        var animation=person.Child("CharacterAnimation");
        if(animation.Read("clip") is not string clip||clip.Length==0)return null;
        var state=animation.Child(clip);
        state["time"]=state.Num("time")+dt*(state.ContainsKey("speed")?state.Num("speed"):1f);
        return clip;
    }

    // PromptScript normally casts from the player's eyes toward the student
    // collider. The browser already supplies that line of sight in blockedEyes.
    void ContactSight(Resident p,float distance){
        var actor=p.Script;
        bool close=distance<1.1f;
        actor.Child("Prompt")["InSight"]=I(close&&!blockedEyes.Contains(p.Id)&&playerStance==0&&
            root.Int("CanMove")!=0&&!playerAiming&&root.Int("Mopping")==0&&root.Int("NearSenpai")==0);
        if(close)actor.Child("Hips").Child("transform")["position"]=Vec(p.Position.X,p.Position.Y+.9f,p.Position.Z);
    }

    bool TickProximity(Resident p,float dt,float hour){
        if(dt<=0||p.Finished||p.Paused)return false;
        var actor=p.Script;
        bool active=ProximityBusy(p);
        bool aiming=playerAiming&&playerCameraTarget==p.Id;
        float distance=Vector3.Distance(p.Position,playerPosition);
        if(!active&&!aiming&&distance>=5)return false;
        bool council=actor.Int("Club")==12||actor.Int("Shovey")!=0;
        if(!active&&(ReactionBusy(p)||HearingBusy(p)&&(!council||actor.Int("TurnOffRadio")!=0)))return false;
        if(!active&&!aiming&&distance>=.5f&&!council)return false;
        // UpdateMisc can start a shove by distance alone. Two controllers on
        // opposite sides of a partition cannot touch. Finish any animation
        // already in progress, even if a sliding panel crosses the sightline.
        if(!active&&blockedEyes.Contains(p.Id)){
            actor.Child("Prompt")["InSight"]=0;
            return false;
        }
        var oldSpeaker=dialogueSubtitle.Read("Speaker");
        var oldText=dialogueSubtitle.Child("Label").Read("text");
        var oldTimer=dialogueSubtitle.Num("Timer");
        var player=root.Child("transform");
        player["position"]=Vec(playerPosition.X,playerPosition.Y,playerPosition.Z);
        var before=inSchoolEvent;
        float saved=delta,rate=scale;
        var controller=actor.Child("MyController");
        var previous=controller.Read("eventActor");
        try{
            inSchoolEvent=true;
            controller["eventActor"]=p.Transform;
            delta=dt;scale=1;fuel=350000;
            actor["DistanceToPlayer"]=distance;
            var body=p.Transform;
            body["position"]=Vec(p.Position.X,p.Position.Y,p.Position.Z);
            body["rotation"]=Rotation(p.Yaw);
            ContactSight(p,distance);
            if(actor.Read("CurrentDestination") is Slot goal)actor["DistanceToDestination"]=Vector3.Distance(At(goal),p.Position);
            dialogueSubtitle["Speaker"]=actor;
            if(aiming&&shutter.Num("Timer")>.5f)AimAt(p);
            if(active){
                ContactAnimation(actor,dt);
                if(actor.Int("CameraReacting")!=0)ContactBlock("StudentScript","UpdateRoutine",actor,0x18c9a,0x190a2);
                if(actor.Int("Shoving")!=0)ContactBlock("StudentScript","UpdateRoutine",actor,0x19add,0x19c3b);
                if(actor.Int("Spraying")!=0)ContactBlock("StudentScript","UpdateRoutine",actor,0x19c3b,0x19cdb);
            }
            if(!active&&actor.Int("CameraReacting")==0){
                var h=root.Read("h");var v=root.Read("v");
                root["h"]=0f;root["v"]=playerSpeed>0?1f:0f;
                root["Running"]=I(playerRunning);
                root.Child("Stance")["current"]=playerStance;
                // TickReaction already advanced IgnoreTimer once, even for distant students.
                try{ContactBlock("StudentScript","UpdateMisc",actor,0x0028,0x0847);}
                finally{if(root.Int("Shoved")==0){root["h"]=h;root["v"]=v;}}
                if(actor.Num("Alarm")>=100){
                    CheckReactionAlarm(p);
                    return actor.Int("Alarmed")!=0;
                }
            }
            if(distance<.5f)ContactBlock("StudentScript","LateUpdate",actor,0x096c,0x0b21);
            if(actor.Int("Shoving")!=0)ContactBlock("StudentScript","LateUpdate",actor,0x0c1a,0x0cbe);
            if(!ProximityBusy(p)){
                if(active&&actor.Int("Routine")!=0){
                    actor.Child("Pathfinding")["canSearch"]=actor.Child("Pathfinding")["canMove"]=1;
                }
                return false;
            }
            p.Position=At(body);
            p.Yaw=Angle(body);
            var animation=actor.Child("CharacterAnimation");
            if(animation.Read("clip") is string clip&&clip.Length!=0)ReactionPose(p,clip,animation.Child(clip).Num("time"));
            return true;
        }finally{
            if(dialogueSubtitle.Num("Timer")==oldTimer&&Equals(dialogueSubtitle.Child("Label").Read("text"),oldText))
                dialogueSubtitle["Speaker"]=oldSpeaker;
            controller["eventActor"]=previous;
            inSchoolEvent=before;delta=saved;scale=rate;
        }
    }

    // Local separation runs after the route controller. A correction should
    // never spend clearance that the player and student just made.
    bool KeepsPlayerClear(Resident p,Vector3 candidate){
        if(!observing||MathF.Abs(candidate.Y-playerPosition.Y)>.6f)return true;
        var gap=playerPosition-candidate;
        gap.Y=0;
        float distance=gap.LengthSquared();
        if(distance>1)return true;
        var prior=playerPosition-p.Position;
        prior.Y=0;
        if(distance>=prior.LengthSquared())return true;
        float radius=root.Child("MyController").Num("radius")+p.Script.Child("MyController").Num("radius")+.05f;
        return distance>=radius*radius;
    }

    bool SteerAroundPlayer(Resident p,Vector3 path,float budget,float dt){
        var toPlayer=playerPosition-p.Position;
        if(MathF.Abs(toPlayer.Y)>.6f||root.Int("CanMove")==0||p.Script.Int("InEvent")!=0||
            p.Script.Int("Fleeing")!=0||ProximityBusy(p))return false;
        float playerRadius=root.Child("MyController").Num("radius");
        float actorRadius=p.Script.Child("MyController").Num("radius");
        if(actorRadius<=0||playerRadius<=0)return false;
        var waypoint=p.Path[p.Next];
        float rise=path.Y;
        path.Y=toPlayer.Y=0;
        float length=path.Length();
        if(length<=.001f)return false;
        var forward=path/length;
        var right=new Vector3(forward.Z,0,-forward.X);
        var slope=forward;
        slope.Y=rise/length;
        float ahead=Vector3.Dot(forward,toPlayer),side=Vector3.Dot(right,toPlayer);
        float gap=playerRadius+actorRadius+.05f;
        if(WaryOfPlayer(p)&&root.Read("Mask")==null&&root.Int("Invisible")==0&&!blockedEyes.Contains(p.Id)&&
            Vector3.DistanceSquared(path,toPlayer)>1f)
            gap+=ComfortDistance(p);
        if(ahead<=0||ahead>length+gap||MathF.Abs(side)>=gap)return false;

        // Pass on the nearer side if the actual floor grid has room. Steering
        // before the step keeps a stationary player from being pushed along.
        if(Vector3.DistanceSquared(path,toPlayer)>gap*gap){
            if(side>0)right=-right;
            for(int i=0;i<2;i++,right=-right){
                var direction=toPlayer+right*(gap+.13f);
                var target=p.Position+direction;
                target.Y+=ahead*slope.Y;
                if(!nav!.CanWalk(p.Position,target,exact:true)||!nav.CanWalk(target,target+slope*.45f,exact:true))continue;
                // A player who just moved into our path may already be close.
                // Limit the inward step to the remaining capsule clearance.
                float distance=toPlayer.Length();
                var toward=toPlayer/distance;
                var step=Vector3.Normalize(direction)*MathF.Min(budget,direction.Length());
                step-=toward*Math.Max(0,Vector3.Dot(step,toward)-Math.Max(0,distance-gap));
                // Keep the grade of the active route when stepping around
                // someone on stairs. A sidestep must leave a clear line to
                // the next corner, even if the player moves away at once.
                step.Y=Vector3.Dot(step,forward)*slope.Y;
                if(step.LengthSquared()>budget*budget)step*=budget/step.Length();
                var moved=p.Position+step;
                if(!nav.CanWalk(p.Position,moved,exact:true)||!nav.CanWalk(moved,waypoint,exact:true))continue;
                p.Position=moved;
                p.Yaw=Turn(p.Yaw,MathF.Atan2(direction.X,direction.Z),dt);
                return true;
            }
        }

        // A blocked destination stays pending. This also leaves the resident
        // facing the player for the game's personal-space checks.
        float unobstructed=Math.Max(0,ahead-MathF.Sqrt(gap*gap-side*side));
        if(unobstructed>=length)return false;
        float advance=Math.Min(budget/slope.Length(),unobstructed);
        p.Yaw=Turn(p.Yaw,MathF.Atan2(forward.X,forward.Z),dt);
        if(advance>.001f)p.Position+=slope*advance;
        else p.Pose=0;
        return true;
    }

    // The supplied player capsule has a radius of .2 m. The student
    // prefab uses .1 m, with per-role changes made in StudentScript.
    Vector3 ResolveContact(){
        var at=playerPosition;
        if(root.Int("CanMove")==0||root.Int("Talking")!=0)return at;
        float radius=root.Child("MyController").Num("radius");
        if(radius<=0)return at;
        foreach(var p in order){
            if(p.Paused||p.Finished||MathF.Abs(p.Position.Y-at.Y)>1.4f)continue;
            float x=at.X-p.Position.X,z=at.Z-p.Position.Z;
            float d2=x*x+z*z;
            if(d2>.8f*.8f||blockedEyes.Contains(p.Id))continue;
            var actor=p.Script;
            if(actor.Int("enabled")==0||actor.Int("Dying")!=0||actor.Child("gameObject").Int("active")==0)continue;
            float other=actor.Child("MyController").Num("radius");
            if(other<=0)continue;
            float minimum=radius+other,d=MathF.Sqrt(d2);
            var direction=d<1e-5f?new Vector3(-MathF.Sin(playerYaw),0,-MathF.Cos(playerYaw)):new Vector3(x/d,0,z/d);
            if(d<minimum)at+=direction*(minimum-d);
        }
        return at;
    }

    object? PlayerContact(float dt){
        if(dt<=0)return null;
        if(playerAiming)shutter["Timer"]=shutter.Num("Timer")+dt;
        else shutter["Timer"]=0f;
        if(!playerAiming||playerCameraTarget==0)shutter["TargetStudent"]=0;
        float oldDelta=delta,oldScale=scale;
        var before=inSchoolEvent;
        var controller=root.Child("MyController");
        var previous=controller.Read("eventActor");
        try{
            inSchoolEvent=true;
            delta=dt;scale=1;fuel=120000;
            var t=root.Child("transform");
            t["position"]=Vec(playerPosition.X,playerPosition.Y,playerPosition.Z);
            if(root.Num("NoShoveTimer")>0)root["NoShoveTimer"]=Math.Max(0,root.Num("NoShoveTimer")-dt);
            bool aiming=root.Int("Aiming")!=0||playerAiming;
            if(people.TryGetValue(1,out var senpai)&&!senpai.Finished&&
                (root.Int("NearSenpai")!=0||root.Num("SenpaiFade")<100f||
                 Vector3.Distance(playerPosition,senpai.Position)<root.Num("SenpaiThreshold"))){
                ContactBlock("YandereScript","UpdateEffects",root,0,0x04f5);
            }
            bool stopAiming=aiming&&root.Int("Aiming")==0;
            if(root.Int("Shoved")==0&&root.Int("Sprayed")==0){
                var corrected=ResolveContact();
                if(Vector3.DistanceSquared(corrected,playerPosition)>1e-8f){
                    t["position"]=Vec(corrected.X,corrected.Y,corrected.Z);
                    return new{position=new[]{corrected.X,corrected.Y,corrected.Z},yaw=playerYaw,freeze=false,stopAiming};
                }
                return stopAiming?new{stopAiming}:null;
            }
            if(root.Read("ContactYaw")==null)root["ContactYaw"]=Angle(t);
            else t["rotation"]=Rotation(root.Num("ContactYaw"));
            controller["eventActor"]=t;
            var clip=ContactAnimation(root,dt);
            if(root.Int("Sprayed")!=0)PlayerAction("Sprayed");
            else PlayerAction("Shoved");
            var at=At(t);
            if(root.Int("Shoved")==0&&root.Int("Sprayed")==0)root.Remove("ContactYaw");
            return new{position=new[]{at.X,playerPosition.Y,at.Z},yaw=Angle(t),clip,
                time=string.IsNullOrEmpty(clip)?0:root.Child("CharacterAnimation").Child(clip).Num("time"),
                freeze=root.Int("Shoved")!=0||root.Int("Sprayed")!=0,stopAiming,
                darkness=root.Int("Sprayed")==0?0:police.Child("Darkness").Child("color").Num("a")};
        }finally{
            controller["eventActor"]=previous;
            inSchoolEvent=before;delta=oldDelta;scale=oldScale;
        }
    }
}
