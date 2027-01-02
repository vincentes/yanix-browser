using System.Numerics;

sealed partial class Player
{
    // The level has three independent falling objects. Only the heavy weight
    // is reusable. The second drop point is covered until the air unit falls.
    const int AirBase=280232,AirUnit=275032,NorthDrop=279497,EastDrop=280654,WeightFall=279401;
    const int PullShelf=280836,PushShelf=281201,ShelfTrigger=279779,PoolChair=280064;
    const string RoofClip="f02_roofPushA_00",FountainClip="f02_fountainDrownA_00",
        FanClip="f02_fanMurderA_00",FanReaction="f02_fanMurderB_00",AirClip="f02_sabotageAirUnit_00",
        PullClip="f02_dumpsterPull_00",ShelfClip="f02_bookcasePush_00",ChairClip="f02_flipChair_00";
    static readonly Vector3 airSpot=new(29.34f,12,28.15f),northEdge=new(0,12,29.8f),eastEdge=new(29.8f,12,28),
        pullSpot=new(-26.6067f,4,10.425f),pushSpot=new(-26.59f,4,11.05f),chairSpot=new(-35,4,79.4f);
    // Keep the in-progress controller, actor and animation clocks in the same
    // slot graph as the student. Only the active branch needs a separate key.
    string? contextAction;
    Slot ContextScene=>manager.Child("ContextScene");
    bool RoofClosed=>manager.Int("RoofFenceUp")!=0||preferences.Int($"Profile_{SchoolProfile}_RoofFence")!=0;

    void ResetContextActions(){
        contextAction=null;
        PrepareIdolStage();
        PrepareGate();
    }
    string? SaveContextActions()=>contextAction;
    void RestoreContextActions(string? saved){
        PrepareIdolStage();
        PrepareGate();
        contextAction=saved switch{
            "RoofPush" or "FountainDrown" or "FanCover" or "DropAirUnit" or "PullBookcase" or "PushBookcase" or
            "PoolChair" or "DrainPool" when ContextScene.Read("clip") is string=>saved,
            _=>null
        };
        if(contextAction==null)return;
        root["CanMove"]=0;
        SetCampusPose(ContextScene.Read("clip") as string,ContextScene.Num("time"),
            contextAction=="DrainPool"?Node(0,ContextScene.Int("site")).Child("SubDarkness").Num("alpha"):0);
    }

    static bool ContextTarget(Resident p)=>!p.Finished&&p.Script.Int("DeathType")==0&&p.Script.Int("Dying")==0&&
        p.Script.Int("Attacked")==0&&p.Script.Int("ContextMotion")==0&&p.Script.Int("DeviceMotion")==0&&
        p.Script.Int("WaterAway")==0&&p.Script.Child("gameObject").Int("active")!=0;

    bool ContextPlayerReady=>contextAction==null&&root.Int("CanMove")!=0&&root.Int("Dragging")==0&&root.Int("Carrying")==0&&
        root.Int("Attacking")==0&&root.Int("Chased")==0&&root.Int("Chasers")==0&&root.Int("Noticed")==0&&
        manager.Int("Stop")==0&&partner==null&&poolTrip.Int("Murdering")==0;

    bool AtPoolChair(Resident p)=>manager.Int("Eighties")!=0&&manager.Int("Week")==5&&manager.Int("RivalID")==15&&
        ContextTarget(p)&&p.Script.Int("Hunted")==0&&p.Current.Action=="Sunbathe"&&p.Script.Int("SunbathePhase")==3&&
        p.Script.Int("Blind")!=0&&Vector3.DistanceSquared(p.Position,chairSpot)<1;

    bool WaitingAtFan(Slot fan,Resident p)=>FirstModernWeek&&fan.Int("enabled")!=0&&fan.Int("Phase")==0&&
        fan.Read("Rival")==p.Script&&ContextTarget(p)&&p.Script.Int("Meeting")!=0&&p.Script.Num("MeetTimer")>0&&
        p.Script.Int("Alarmed")==0&&fan.Child("NoteWindow").Int("MeetID")==9&&
        p.Script.Read("CurrentDestination")==manager.Child("MeetSpots").ArrayOf("List")[9]&&
        Vector3.DistanceSquared(p.Position,At(p.Script.Child("CurrentDestination")))<.01f;

    void CollectContextActions(List<CampusAction> options){
        if(!ContextPlayerReady)return;
        CollectIdolActions(options);
        CollectGateAction(options);
        if(root.Read("PickUp")==Heavy){
            if(!RoofClosed&&!LiftingWeight){
                options.Add(new("DropWeight",NorthDrop,0,northEdge,"Drop weight",1.1f));
                if(ContextScene.Int("airReleased")!=0)options.Add(new("DropWeight",EastDrop,0,eastEdge,"Drop weight",1.1f));
            }
            return;
        }
        if(root.Read("PickUp")!=null)return;
        if(Equipped is Slot tool){
            if(tool.Int("Broken")!=0)return;
            if(tool.Int("Type")==1)foreach(var rope in cutRopes.Values)
                if(rope.Script.Int("enabled")!=0&&rope.Script.Child("Prompt").Int("enabled")!=0)
                    options.Add(new("CutRope",rope.Key,0,At(rope.Script.Child("transform")),"Cut rope",2));
            if(tool.Int("WeaponID")==24&&ContextScene.Int("airReleased")==0&&fallingObjects.ContainsKey(AirUnit))
                options.Add(new("DropAirUnit",AirBase,0,airSpot,"Drop air unit",1.1f));
            if(tool.Int("WeaponID")==6&&people.TryGetValue(11,out var rival))foreach(var fan in fanCovers.Values)
                if(WaitingAtFan(fan.Script,rival))options.Add(new("FanCover",fan.Key,rival.Id,At(fan.Script.Child("transform")),"Remove cover",1.25f));
            return;
        }
        if(root.Int("Armed")!=0)return;
        CollectRoofNotes(options);
        foreach(var p in order){
            var s=p.Script;
            if(p.Id<=1||s.Int("Pushable")==0&&s.Int("Drownable")==0||!ContextTarget(p)||s.Int("Safe")!=0||
                s.Int("Alarmed")!=0||s.Int("Fleeing")!=0||s.Int("Talking")!=0||blockedEyes.Contains(p.Id))continue;
            if(s.Int("Pushable")!=0&&s.Int("FocusOnYandere")==0&&p.Position.Y>11&&!RoofClosed)
                options.Add(new("RoofPush",278095,p.Id,p.Position,"Push",1.1f));
            if(s.Int("Drownable")!=0&&s.Int("Vomiting")==0)foreach(var f in fountains.Values)
                if(f.Script.Int("Drowning")==0&&Vector3.DistanceSquared(p.Position,At(f.Script.Child("transform")))<25)
                    options.Add(new("FountainDrown",f.Key,p.Id,p.Position,"Drown",1.1f));
        }
        if(ContextScene.Int("shelf")==0&&lesson.Int("PhysicalGrade")+lesson.Int("PhysicalBonus")>0)
            options.Add(new("PullBookcase",PullShelf,0,pullSpot,"Pull bookcase",1.1f));
        if(ContextScene.Int("shelf")==1)options.Add(new("PushBookcase",PushShelf,0,pushSpot,"Push bookcase over",1.1f));
        if(people.TryGetValue(15,out var girl)&&AtPoolChair(girl))
            options.Add(new("PoolChair",PoolChair,15,chairSpot,"Push into water",1));
        if(people.TryGetValue(manager.Int("RivalID"),out var swimmer)&&swimmer.Finished&&swimmer.Script.Int("DeathType")==3&&
            (poolTrip.Int("OsanaDrowned")!=0||swimmer.Script.Int("PoolChairDrowned")!=0)){
            foreach(var drain in drainPools.Values)if(drain.Script.Int("enabled")!=0&&drain.Script.Int("Fade")==0)
                options.Add(new("DrainPool",drain.Key,swimmer.Id,At(drain.Script.Child("transform")),"Drain pool",1.2f));
        }
    }

    // Bind the original controller at the level's player marker. An older
    // scene export can lack the prompt and the animation-only transforms.
    Slot ContextPrompt(int id,Vector3 at,float yaw){
        var s=Node(0,id);
        var p=PreparePrompt(s.Child("Prompt"));
        p["Yandere"]=root;p["enabled"]=1;
        s["Yandere"]=root;s["enabled"]=1;
        var t=s.Child("transform");
        t["position"]=Values(at);t["rotation"]=Rotation(yaw);t["forward"]=Facing(yaw);
        s.Child("gameObject")["active"]=1;
        s.Child("MyAudio");s.Child("MyCollider");
        return s;
    }

    void StartContext(CampusAction action,string clip,float length){
        var state=ContextScene;
        contextAction=action.Key;
        state["site"]=action.Site;state["target"]=action.Target;state["time"]=0f;state["clip"]=clip;
        var anim=root.Child("CharacterAnimation");
        anim["clip"]=clip;
        anim.Child(clip)["length"]=length;anim.Child(clip)["time"]=0f;
        root["CanMove"]=0;
        SetCampusPose(clip,0);
        // MoveTowardsTarget normally writes through Unity's controller.
        // Anchor paired poses to the authored marker in browser space.
        var marker=root.Child("transform");
        switch(action.Key){
            case "FountainDrown":
            case "RoofPush":
                var p=people[action.Target];
                if(action.Key=="RoofPush"&&p.Script.Child("Pathfinding").Read("target") is Slot goal)
                    p.Yaw=Angle(goal);
                marker["position"]=Values(p.Position-Pos(Facing(p.Yaw))*(action.Key=="RoofPush"?1f:.0001f));
                marker["rotation"]=Rotation(p.Yaw);
                break;
            case "FanCover":
                var spot=fanCovers[action.Site].Script.Child("MurderSpot");
                marker["position"]=spot["position"];marker["rotation"]=spot["rotation"];
                break;
            case "DropAirUnit":
            case "PoolChair":
                marker["position"]=Values(action.At);
                marker["rotation"]=Rotation(action.Key=="PoolChair"?MathF.PI:MathF.PI/2);
                break;
        }
    }

    bool StartMeetingAction(CampusAction action,Resident p){
        bool push=action.Key=="RoofPush";
        var s=p.Script;
        EnsureStudentEliminationFields(s);
        EventParticipant(p,0);
        dialogueSubtitle["Speaker"]=s;
        s.Child("VomitEmitter").Child("gameObject");
        s.Child("DrowningSplashes");
        root.Child("CameraTarget").Child("position");root.Child("Hips").Child("position");
        root.Child("SplashCamera").Child("transform");root.Child("AttackManager").Child("DisclaimerCamera");
        // The unarmed Drownable and Pushable branches of UpdateTalkInput.
        Meter(s.Child("Prompt"),2,0);
        ContactBlock("StudentScript","UpdateTalkInput",s,0x232e,0x27b4);
        if(root.Read("TargetStudent")!=s||root.Int(push?"RoofPush":"Drown")==0)return false;
        s["ContextMotion"]=1;
        var reply=(string)s[push?"PushedAnim":"DrownAnim"]!;
        var clip=s.Child("CharacterAnimation").Child(reply);
        clip["time"]=0f;clip["length"]=push?2.916667f:13f;
        if(!push){
            var f=fountains[action.Site].Script;
            f["Drowning"]=1;f["Timer"]=0f;
        }
        StartContext(action,push?RoofClip:FountainClip,push?6.6f:13f);
        return true;
    }

    bool StartFurnitureAction(CampusAction action){
        int id=action.Key switch{"PullBookcase"=>5,"PushBookcase"=>6,_=>7};
        var s=ContextPrompt(action.Site,action.At,id==7?MathF.PI:-MathF.PI/2);
        s["ID"]=id;s["PlayerSpot"]=s["transform"];s["Rival"]=s["CrushedStudent"]=null;
        s["TargetRotation"]=id==7?180f:75f;
        s.Child("ObjectToRotate")["localPosition"]=Vec(-.169f,0,-.95f);
        if(id==5){
            s["NextPrompt"]=Node(0,PushShelf);
            s.Child("NextPrompt").Child("gameObject");
        }
        s.Child("CrushCollider");
        s["Object"]=new Slot[]{(s.Read("Object") as object?[])?.FirstOrDefault() as Slot??new Slot()};
        if(id==6)s["AlarmDisc"]=root.Child("AlarmDisc");
        if(id==7){
            var parent=s.Child("transform").Child("parent");
            parent["position"]=Vec(-35,4,78);parent["localPosition"]=Vec(6,4,3);
            s.Child("Effect");
            var actor=people[15].Script;
            EnsureStudentEliminationFields(actor);
            actor.Child("MyCollider");
        }
        var sight=(checkingSight,manager.Read("YandereVisible"));
        try{
            checkingSight=true;
            manager["YandereVisible"]=I(order.Any(p=>p.Id!=action.Target&&SeesPlayer(p)));
            Press(s,"GenericPromptScript",0);
        }finally{(checkingSight,manager["YandereVisible"])=sight;}
        if(s.Int("PerformingAction")==0)return false;
        if(id==7)people[15].Script["ContextMotion"]=1;
        StartContext(action,id==5?PullClip:id==6?ShelfClip:ChairClip,id==5?1.166667f:id==6?1.2f:4f);
        return true;
    }

    bool UseContextAction(CampusAction action){
        if(!ContextPlayerReady)return false;
        if(!campusOptions.Contains(action))return false;
        switch(action.Key){
            case "GateClose":case "GateOpen":return UseGateAction(action);
            case "StageOutlet":case "StageStrip":case "StageWater":case "StagePower":return UseIdolAction(action);
            case "RoofNote":return UseRoofNote(action);
            case "RoofPush":
            case "FountainDrown":
                return StartMeetingAction(action,people[action.Target]);
            case "FanCover":{
                var s=fanCovers[action.Site].Script;
                var p=people[action.Target];
                if(!WaitingAtFan(s,p))return false;
                EnsureStudentEliminationFields(p.Script);
                EventParticipant(p,0);
                var spot=s.Child("MurderSpot");
                spot["position"]=Vec(-28.1875f,12,27.975f);spot["rotation"]=Rotation(-MathF.PI/2);
                var reply=p.Script.Child("CharacterAnimation").Child(FanReaction);
                reply["time"]=0f;reply["length"]=9.2f;
                Press(s,"FanCoverScript",0);
                Meter(s.Child("Prompt"),0,1);
                if(s.Int("Phase")==0)return false;
                p.Script["ContextMotion"]=1;
                StartContext(action,FanClip,15);
                SetCampusProp((int)fanCovers[action.Site].Tid,action.At,0,false);
                return true;
            }
            case "CutRope":{
                var rope=cutRopes[action.Site];
                Press(rope.Script,rope.Type,0);
                var bag=rope.Script.Child("FallingObject");
                if(bag.Int("enabled")==0)return false;
                BeginContextDrop(bag);
                SetCampusProp((int)rope.Tid,action.At,0,false);
                return true;
            }
            case "DropWeight":{
                bool north=action.Site==NorthDrop;
                var point=ContextPrompt(action.Site,action.At,north?0:MathF.PI/2);
                var weight=fallingObjects[WeightFall].Script;
                Heavy.Child("gameObject")["FallingObjectScript"]=weight;
                Press(point,"BucketPourScript",0);
                if(weight.Int("enabled")==0||root.Read("PickUp")==Heavy)return false;
                Heavy.Child("Prompt")["enabled"]=0;
                BeginContextDrop(weight);
                return true;
            }
            case "DropAirUnit":{
                var s=ContextPrompt(AirBase,airSpot,MathF.PI/2);
                s["AirUnit"]=fallingObjects[AirUnit].Script;s["SabotageSpot"]=s["transform"];
                s.Child("BucketPourObject");s.Child("Rotation");
                s.Child("AirUnit").Child("transform")["localEulerAngles"]=Vec(0,0,0);
                root.Child("SplashCamera").Child("transform");
                Press(s,"SabotageAirUnitScript",0);
                if(s.Num("Timer")<=0)return false;
                StartContext(action,AirClip,7.5f);
                return true;
            }
            case "PullBookcase":
            case "PushBookcase":
            case "PoolChair":
                return StartFurnitureAction(action);
            case "DrainPool":{
                var drain=drainPools[action.Site];
                drain.Script["OsanaPoolEvent"]=poolTrip;
                Press(drain.Script,drain.Type,0);
                if(drain.Script.Int("Fade")==0)return false;
                StartContext(action,(string)root["IdleAnim"]!,4);
                return true;
            }
        }
        return false;
    }

    void BeginContextDrop(Slot item){
        var body=item.Child("MyRigidbody");
        body["isKinematic"]=0;
        Run("FallingObjectScript","Start",item);
        item["enabled"]=1;item["Frame"]=0;item["Nonlethal"]=0;
        item["PreviousVelocity"]=item["Velocity"]=item["Timer"]=0f;
        body["linearVelocity"]=Vec(0,0,0);
        var origin=At(item.Child("transform"));
        item["DropFloor"]=nav?.FloorBelow(origin-1.8f*Vector3.UnitY)??0;
        item["DropSpeed"]=0f;item["InFlight"]=1;
    }

    // Sweep the complete fall interval. A student who walks under the prop
    // after release can be hit, while someone who left the spot is safe.
    void StepContextDrop(Prop item,float dt){
        var s=item.Script;
        var t=s.Child("transform");
        var start=At(t);
        float speed=s.Num("DropSpeed")+9.81f*dt;
        float ground=s.Num("DropFloor");
        var at=start-Vector3.UnitY*((speed-4.905f*dt)*dt);
        at.Y=Math.Max(ground,at.Y);
        t["position"]=Values(at);
        s["DropSpeed"]=speed;
        var body=s.Child("MyRigidbody");
        body["linearVelocity"]=Vec(0,-speed,0);
        float pitch=item.Key==AirUnit?t.Child("localEulerAngles").Num("x")*MathF.PI/180:0;
        SetCampusProp((int)item.Tid,at,Angle(t),true,pitch);
        if(s.Num("PreviousVelocity")>5&&s.Int("Nonlethal")==0){
            foreach(var p in order){
                if(!ContextTarget(p)||p.Script.Int("Dodging")!=0||at.Y>p.Position.Y+1.7f||start.Y<p.Position.Y+.25f)continue;
                var diff=at-p.Position;
                float radius=item.Key==AirUnit?.76f:.56f;
                if(diff.X*diff.X+diff.Z*diff.Z>radius*radius)continue;
                var actor=p.Script;
                EnsureStudentEliminationFields(actor);
                Run(item.Type,"OnCollisionEnter",s,new Slot{{"gameObject",actor["gameObject"]}});
                if(p.Id==1&&actor.Int("Dodging")!=0){
                    actor["ContextMotion"]=1;actor["DodgeTime"]=0f;
                    actor.Child("CharacterAnimation").Child((string)actor["DodgeAnim"]!)["time"]=0f;
                    continue;
                }
                if(actor.Int("DeathType")==10){
                    FinishCampusIncident(p.Id,10,fallMotion:actor.Int("Male")!=0?"crushed_00":"f02_crushed_00");
                    break;
                }
            }
        }
        if(at.Y>ground)return;
        s["InFlight"]=0;
        body["linearVelocity"]=Vec(0,0,0);
        Run(item.Type,"Update",s);
        if(item.Key==WeightFall){
            Heavy["placed"]=1;Heavy.Child("Prompt")["enabled"]=1;
            campusRevision++;
        }
    }

    void StepContextMeeting(Resident p,bool push,float time){
        var actor=p.Script;
        string reply=(string)actor[push?"PushedAnim":"DrownAnim"]!;
        var state=actor.Child("CharacterAnimation").Child(reply);
        state["time"]=Math.Min(time,state.Num("length"));
        Run("YandereScript","UpdateAttacking",root);
        if(time<state.Num("length"))Run("StudentScript",push?"UpdatePushed":"UpdateDrowned",actor);
        // The student's clip ends before the player's shoe animation.
        // Hand the body to normal campus physics at the earlier boundary.
        if(!p.Finished&&time>=state.Num("length")){
            FinishCampusIncident(p.Id,push?6:3,fallMotion:reply);
            if(push){
                var rag=actor.Child("Ragdoll");
                var forward=Pos(Facing(p.Yaw));
                rag.Child("BloodPoolSpawner")["Falling"]=1;
                rag["flight"]=Values(forward*.65f-Vector3.UnitY);
                SetFallen(p,p.Position+forward*1.5f,p.Yaw);
            }
        }
        if(root.Int("Attacking")==0)EndContext();
    }

    void StepShelf(Slot s,bool pulling){
        Run("GenericPromptScript","Update",s);
        if(pulling)SetCampusProp(163836,new(-27.0067f,4,12),s.Num("Rotation")*MathF.PI/180);
        else{
            SetCampusProp(173609,new(-27.509f,4,11.05f),-MathF.PI/2,true,s.Num("Rotation")*MathF.PI/180);
            if(s.Num("Rotation")>0&&s.Read("CrushedStudent")==null){
                var trigger=Node(0,ShelfTrigger);
                trigger["GenericPrompt"]=s;
                foreach(var p in order){
                    var gap=p.Position-new Vector3(-28.78f,4,11.05f);
                    if(p.Id<=1||!ContextTarget(p)||MathF.Abs(gap.X)>1.05f||MathF.Abs(gap.Y)>.65f||MathF.Abs(gap.Z)>.96f)continue;
                    EnsureStudentEliminationFields(p.Script);
                    Run("DeathColliderScript","OnTriggerEnter",trigger,new Slot{{"gameObject",p.Script["gameObject"]}});
                    // The native rigidbody moves offscreen, while the browser
                    // displays the pinned pose here on the library floor.
                    p.Transform["position"]=Values(p.Position);
                    FinishCampusIncident(p.Id,10,fallMotion:p.Script.Int("Male")==1?"crushed_00":"f02_crushed_00");
                    break;
                }
            }
        }
        if(s.Int("PerformingAction")!=0)return;
        ContextScene["shelf"]=pulling?1:2;
        if(!pulling&&people.TryGetValue(13,out var reader)&&!reader.Finished){
            reader.Plan=Schedule(reader.Script);
            if(reader.Phase is 2 or 7)SetPhase(reader,reader.Phase);
        }
        EndContext();
    }

    void StepChair(Slot s,Resident p,float time){
        var actor=p.Script;
        var parent=s.Child("transform").Child("parent");
        float frame=Math.Max(0,time-1f);
        root.Child("CharacterAnimation").Child(ChairClip)["time"]=frame;
        Run("GenericPromptScript","Update",s);
        float angle=s.Num("Rotation")*MathF.PI/180;
        var chair=At(parent);
        SetCampusProp(156502,chair,-MathF.PI/2,true,0,angle);
        p.Position=chair+new Vector3(0,1.374f*MathF.Sin(angle),1.374f*MathF.Cos(angle));
        p.Transform["position"]=Values(p.Position);
        if(s.Int("PerformingAction")!=0){
            root["CanMove"]=0;
            SetCampusPose(frame==0?(string?)root.Read("IdleAnim"):ChairClip,frame);
            return;
        }
        actor["PoolChairDrowned"]=1;
        actor["PoolRoutine"]=0;
        FinishCampusIncident(p.Id,3,fallMotion:"f02_sunbatheSleep_00");
        actor.Child("Ragdoll")["Hidden"]=1;
        EndContext();
    }

    void EndContext(){
        contextAction=null;
        SetCampusPose(null,0);
        if(root.Int("Noticed")==0&&manager.Int("Stop")==0&&root.Int("Struggling")==0)root["CanMove"]=1;
        campusRevision++;
    }

    // The resident walker supplies travel. The club's controller changes
    // the marks, including the stage mark beneath the hanging sandbag.
    void StepRehearsal(float dt){
        int phase=manager.Int("DramaPhase");
        float timer=manager.Num("DramaTimer");
        bool active=false;
        for(int id=26;id<=30;id++){
            if(!people.TryGetValue(id,out var p))continue;
            var s=p.Script;
            s["ContextRoutine"]=0;
            if(s.Int("OriginalClub")!=2||p.Current.Action!="Club"||p.Current.Place!="Club"||
                ReactionBusy(p)||s.Int("Meeting")!=0||s.Int("Routine")==0)continue;
            active=true;
            if(!p.Arrived)continue;
            timer+=dt;
            if(phase==2&&id is 26 or 29&&s.Read("ActAnim") is string clip)RoutineClip(p,clip,p.Wait);
        }
        if(!active)return;
        manager["DramaTimer"]=timer;
        if(phase!=0&&timer<=(phase==2?300f:100f))return;
        manager["DramaTimer"]=0f;
        if(phase==3)manager["DramaPhase"]=1; // UpdateDrama cycles between stage and backstage.
        Run("StudentManagerScript","UpdateDrama",manager);
        for(int id=26;id<=30;id++){
            if(!people.TryGetValue(id,out var p)||p.Script.Int("OriginalClub")!=2||
                p.Current.Action!="Club"||p.Current.Place!="Club"||ReactionBusy(p)||p.Script.Int("Meeting")!=0)continue;
            p.Plan=Schedule(p.Script);
            Destination(p);
        }
    }

    static void RoutineClip(Resident p,string clip,float time){
        var anim=p.Script.Child("CharacterAnimation");
        p.Script["ContextRoutine"]=1;
        anim["clip"]=clip;
        float length=anim.Child(clip).Num("length");
        anim.Child(clip)["time"]=length>0?time%length:time;
    }

    void StepRoofCleaners(List<Resident>? group=null){
        bool cleaning=schoolClock.Int("Period")==5;
        if(!cleaning&&ContextScene.Int("cleaning")==0)return;
        ContextScene["cleaning"]=I(cleaning);
        foreach(var p in group??order){
            var s=p.Script;
            if(s.Int("CleaningRole")!=5)continue;
            if(s.Int("RoofCleaning")!=0){
                s["RoofCleaning"]=s["ContextRoutine"]=0;
                if(s.Int("Meeting")==0)s["Pushable"]=0;
            }
            if(!cleaning||p.Current.Action!="Clean"||!p.Arrived||ReactionBusy(p)||s.Int("Meeting")!=0||
                s.Int("Routine")==0||s.Child("CleaningSpot").Read("children") is not object?[] points||points.Length<2)continue;
            int index=s.Int("CleanID");
            // StudentScript's eraser-cleaning duty alternates classroom and
            // rooftop at the end of the ten-second cleaning animation.
            if(p.Wait>=10){
                index=(index+1)%points.Length;
                if(points[index] is not Slot next)continue;
                s["CleanID"]=index;
                s.ArrayOf("Destinations")[p.Phase]=next;
                p.Plan[p.Phase]=p.Current with{Target=next};
                Destination(p);
            }else if(index!=0&&p.Position.Y>11){
                s["RoofCleaning"]=1;
                s["Pushable"]=I(!RoofClosed);
                RoutineClip(p,s.Int("Male")!=0?"ClappingErasers_00":"f02_ClappingErasers_00",p.Wait);
            }
        }
    }

    // Waiting normally advances most students in one-minute jumps. Only
    // synchronized groups need to share a finer clock between those jumps.
    readonly List<Resident> timedResidents=[];
    bool collectingTimedResidents;
    bool TimedRoute(Resident p,float hour){
        if(p.Finished)return false;
        if(p.Id is >=26 and <=30)return hour<8||hour>=16||p.Script.Int("ContextRoutine")!=0;
        if(p.Script.Int("CleaningRole")==5&&(hour is >=15.5f and <16||p.Script.Int("RoofCleaning")!=0))return true;
        if(manager.Int("Eighties")==0)return false;
        return p.Id==13&&manager.Int("Week")==3&&(hour<8||hour is >=16 and <17.25f)||
            p.Id==15&&manager.Int("Week")==5&&(p.Current.Action=="Sunbathe"||hour>=16);
    }

    bool ActiveCampusWait=>campusLoss==null&&(contextAction!=null||mealMotion!=null||
        actionStations.Values.Any(a=>a.Script.Int("StationActor")>0)||
        fallingObjects.Values.Any(a=>a.Script.Int("InFlight")!=0)||
        people.TryGetValue(1,out var senpai)&&senpai.Script.Int("Dodging")!=0&&senpai.Script.Int("ContextMotion")!=0||
        NeedsGateSteps||NeedsIdolSteps||NeedsDeviceSteps);

    void AdvanceSchedule(float elapsed,float hour){
        if(nav==null||elapsed<=0)return;
        var previous=(arcade,delta,scale,key,fuel);
        try{
            // The cabinet shares the school clock, but school scripts must
            // still resolve their objects in the main scene.
            arcade=null;
            PrepareGateJump(elapsed);
            while(elapsed>.0001f&&ActiveCampusWait){
                float step=Math.Min(.2f,elapsed);
                delta=step;scale=1;key="";fuel=1500000;
                AdvanceFrame(step);
                elapsed-=step;
            }
            if(elapsed<=.0001f)return;
            (delta,scale,key,fuel)=(previous.delta,previous.scale,previous.key,previous.fuel);
            collectingTimedResidents=true;
            AdvanceScheduleBatch(elapsed,hour);
            collectingTimedResidents=false;
            if(timedResidents.Count==0)return;
            bool letter=timedResidents.Any(p=>selectedLocker.Read("Student")==p.Script);
            for(float left=elapsed;left>.0001f;left-=.2f){
                float step=Math.Min(left,.2f);
                delta=step;scale=1;key="";fuel=1500000;
                if(letter)TickLockerFinder(step);
                StepRehearsal(step);
                StepRoofCleaners(timedResidents);
                foreach(var p in timedResidents)TickResident(p,step,hour);
            }
        }finally{
            collectingTimedResidents=false;
            timedResidents.Clear();
            (arcade,delta,scale,key,fuel)=previous;
        }
    }

    void StepContextActions(float dt){
        StepRehearsal(dt);
        StepIdolActions();
        StepGate(dt);
        StepRoofCleaners();
        foreach(var item in fallingObjects.Values)if(item.Script.Int("InFlight")!=0)StepContextDrop(item,dt);
        if(people.TryGetValue(1,out var senpai)&&senpai.Script.Int("ContextMotion")!=0&&senpai.Script.Int("Dodging")!=0){
            var s=senpai.Script;
            float t=s.Num("DodgeTime")+dt;
            s["DodgeTime"]=t;
            s.Child("CharacterAnimation").Child((string)s["DodgeAnim"]!)["time"]=t;
            if(t<.66666f){
                float speed=s.Num("DodgeSpeed");
                var next=senpai.Position-Pos(Facing(senpai.Yaw))*speed*dt;
                if(nav!.CanWalk(senpai.Position,next,true))senpai.Position=next;
                s["DodgeSpeed"]=Math.Max(0,speed-3*dt);
            }
            if(t>=1.5f){
                s["ContextMotion"]=s["Dodging"]=0;
                s["Routine"]=1;s.Child("Pathfinding")["canSearch"]=s.Child("Pathfinding")["canMove"]=1;
                ResumeStudent(senpai);
            }
        }
        if(contextAction==null)return;
        var current=ContextScene;
        var site=Node(0,current.Int("site"));
        int target=current.Int("target");
        float time=current.Num("time")+dt;
        current["time"]=time;
        var clip=(string)current["clip"]!;
        root.Child("CharacterAnimation").Child(clip)["time"]=time;
        SetCampusPose(clip,time,contextAction=="DrainPool"?site.Child("SubDarkness").Num("alpha"):0);
        switch(contextAction){
            case "RoofPush":
            case "FountainDrown":
                StepContextMeeting(people[target],contextAction=="RoofPush",time);
                break;
            case "FanCover":
                if(site.Int("Phase")>=10&&!people[target].Finished)FinishCampusIncident(target,8,fallMotion:FanReaction);
                if(site.Int("enabled")==0)EndContext();
                break;
            case "DropAirUnit":
                if(current.Int("airReleased")==0){
                    Run("SabotageAirUnitScript","Update",site);
                    var t=site.Child("AirUnit").Child("transform");
                    float pitch=t.Child("localEulerAngles").Num("x")*MathF.PI/180;
                    if(pitch>0)SetCampusProp((int)fallingObjects[AirUnit].Tid,At(t),Angle(t),true,pitch);
                    if(site.Int("enabled")==0){
                        current["airReleased"]=1;
                        BeginContextDrop(site.Child("AirUnit"));
                    }
                }
                ContactBlock("YandereScript","UpdateMovement",root,0x738b,0x74b2);
                if(root.Int("SabotagingWithWrench")==0)EndContext();
                break;
            case "PullBookcase":
            case "PushBookcase":
                StepShelf(site,contextAction=="PullBookcase");
                break;
            case "PoolChair":
                StepChair(site,people[target],time);
                break;
            case "DrainPool":
                if(site.Int("Fade")!=0)break;
                var p=people[target];
                var actor=p.Script;
                // Both pool events use the regular corpse count. The chair's
                // animation sets Drowned without registering a DrownVictim.
                // Clear the motion flag before a station can subtract it.
                if(actor.Int("PoolChairDrowned")!=0)actor["Drowned"]=actor.Child("Ragdoll")["Drowned"]=0;
                actor["PoolChairDrowned"]=actor["NoRagdoll"]=0;
                actor.Child("Ragdoll")["Hidden"]=0;
                actor["FallMotion"]="f02_knifeHighSanityB_00";
                actor["FallTime"]=actor.Child("CharacterAnimation").Child("f02_knifeHighSanityB_00").Num("length");
                SetFallen(p,At(root.Child("transform")),p.Yaw);
                EndContext();
                break;
        }
    }
}
