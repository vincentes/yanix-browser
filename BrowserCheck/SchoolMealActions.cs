using System.Numerics;

sealed partial class Player
{
    // BentoScript and GenericBentoScript have different button orders.
    static readonly string[] DeskChoices=["Emetic","Lethal","Sedative","Headache"];
    static readonly string[] TrayChoices=["Emetic","Sedative","Lethal","Headache"];
    const string PoisonMotion="f02_poisoning_00", DrownMotion="f02_fountainDrownA_00";
    const float DrownLength=13f;
    const string CabinetMotion="f02_lockPickHigh_00";
    Prop? mealSupply,medicineDoor;
    string? mealMotion;

    // GrowStationScript follows its own menu order. The same scene
    // instances are saved by EndOfDayScript and restored by Start.
    static readonly string[] GardenChoices=["Lethal","Emetic","Sedative","Headache"];
    readonly Dictionary<int,Prop> mealStations=[];

    void BindMealStations(){
        mealStations.Clear();
        foreach(var pair in data.GetProperty("locations").GetProperty("SchoolScene").EnumerateObject()){
            var row=pair.Value;
            if(row.GetProperty("type").GetString()!="GrowStationScript"||!row.GetProperty("active").GetBoolean())continue;
            int id=int.Parse(pair.Name);
            long tid=row.GetProperty("tid").GetInt64();
            var s=Node(0,id);
            var t=Node(0,tid);
            s["transform"]=t;
            t["position"]=Values(SoundVector(row.GetProperty("at")));
            var prompt=PreparePrompt(s.Child("Prompt"));
            prompt["enabled"]=1;prompt["Yandere"]=root;
            Run("GrowStationScript","Start",s);
            mealStations.Add(id,new(id,"GrowStationScript",row.GetProperty("name").GetString()!,tid,s));
        }
    }

    void CollectMealStations(List<CampusAction> options){
        foreach(var station in mealStations.Values){
            var s=station.Script;
            var at=At(s.Child("transform"));
            float range=s.Child("Prompt").Num("MinimumDistance");
            if(s.Int("Seeds")>0){
                int days=4-s.Int("SeedProgress");
                options.Add(new("MealHarvest",station.Key,0,at,days>0?"Check plant":"Harvest plant",range));
            }else{
                foreach(var kind in GardenChoices){
                    if(inventory.Int(kind+"Seeds")==0)continue;
                    options.Add(new("MealPlant"+kind,station.Key,0,at,"Plant "+kind.ToLowerInvariant()+" seeds",range));
                }
            }
        }
    }

    bool UseMealStation(Prop station,CampusAction action){
        var s=station.Script;
        int before=s.Int("Seeds");
        int button=before>0?0:Array.FindIndex(GardenChoices,k=>"MealPlant"+k==action.Key);
        if(button<0)return false;
        Press(s,station.Type,button);
        return before>0||s.Int("Seeds")==button+1;
    }

    void BindMedicineDoor(){
        medicineDoor=null;
        const int id=278970;
        if(!data.GetProperty("locations").GetProperty("SchoolScene").TryGetProperty(id.ToString(),out var place))return;
        var door=manager.Child("CabinetDoor");
        long tid=place.GetProperty("tid").GetInt64();
        var tr=Node(0,tid);
        door["transform"]=tr;
        var at=place.GetProperty("at");
        tr["position"]=Values(SoundVector(at));
        tr["rotation"]=Rotation(at[3].GetSingle());
        tr["localPosition"]=Values(SoundVector(SchoolData.GetProperty("handling").GetProperty("fixtures").GetProperty(tid.ToString()).GetProperty("position")));
        var prompt=PreparePrompt(door.Child("Prompt"));
        prompt["Yandere"]=root;prompt["enabled"]=1;
        Run("CabinetDoorScript","Start",door);
        medicineDoor=new(id,"CabinetDoorScript","Infirmary cabinet",tid,door);
    }

    bool ClosedMedicineDoor()=>medicineDoor is { } door&&
        (door.Script.Int("Open")==0||door.Script.Child("transform").Child("localPosition").Num("x")<.25f);

    void TickMedicineDoor(float dt){
        if(medicineDoor is not { } entry)return;
        var s=entry.Script;
        if(s.Num("Timer")>=2f&&s.Int("ShownOpen")==s.Int("Open"))return;
        var prev=(fuel,delta);
        try{
            // A nurse can change Open between ticks. Compare against the
            // previously rendered state before refreshing pickup prompts.
            bool locked=s.Int("ShownOpen")==0||s.Child("transform").Child("localPosition").Num("x")<.25f;
            delta=Math.Min(.1f,dt);fuel=200000;
            Run(entry.Type,"Update",s);
            s["ShownOpen"]=s.Int("Open");
            var at=Pos(s.Child("transform").Child("localPosition"));
            SetCampusProp((int)entry.Tid,at,0);
            if(locked!=ClosedMedicineDoor())campusRevision++;
        }finally{(fuel,delta)=prev;}
    }

    void ResetMealActions(){
        mealMotion=null;
        mealSupply=null;
        BindMedicineDoor();
        BindMealStations();
        foreach(var pair in data.GetProperty("locations").GetProperty("SchoolScene").EnumerateObject()){
            var row=pair.Value;
            if(row.GetProperty("type").GetString()!="PoisonScript"||!row.GetProperty("active").GetBoolean())continue;
            int key=int.Parse(pair.Name);
            long tid=row.GetProperty("tid").GetInt64();
            var lab=Node(0,key);
            lab["Yandere"]=root;
            lab["gameObject"]=lab.Read("m_GameObject")??new Slot();
            lab["transform"]=Node(0,tid);
            var t=lab.Child("transform");
            t["position"]=Values(SoundVector(row.GetProperty("at")));
            t.Child("parent").Child("gameObject")["active"]=1;
            PreparePrompt(lab.Child("Prompt"))["Yandere"]=root;
            fuel=250000;
            Run("PoisonScript","Start",lab);
            mealSupply=new(key,"PoisonScript","Lethal poison",tid,lab);
            break;
        }
    }

    // The school save graph already contains actor flags, props, animation
    // cursors, inventory, doors and routes. Only the active player clip is external.
    string? SaveMealActions()=>mealMotion;
    void RestoreMealActions(string? saved){
        if(mealSupply is { } item&&item.Script.Child("transform").Read("parent") is not Slot)
            ResetMealActions();
        mealMotion=saved switch{
            CabinetMotion when root.Int("Lockpicking")!=0=>saved,
            PoisonMotion when root.Int("Poisoning")!=0=>saved,
            DrownMotion when root.Int("Drown")!=0&&root.Read("TargetStudent") is Slot=>saved,
            _=>null
        };
        if(mealMotion!=null){
            root["CanMove"]=0;
            SetCampusPose(mealMotion,root.Child("CharacterAnimation").Child(mealMotion).Num("time"));
        }
    }

    bool CanUseMealSupply()=>mealSupply is { } supply&&
        supply.Script.Child("transform").Child("parent").Child("gameObject").Int("active")!=0&&
        (supply.Script.Child("gameObject").Int("active")!=0||lesson.Int("ChemistryGrade")+lesson.Int("ChemistryBonus")>0);

    bool OpenTray(Resident person){
        var actor=person.Script;
        var box=actor.Child("MyBento");
        return person.Id>1&&!person.Finished&&actor.Int("DeathType")==0&&actor.Int("Dying")==0&&
            box.Int("Tampered")==0&&box.Child("Prompt").Int("enabled")!=0&&actor.Child("Bento").Int("active")!=0&&
            box.Child("transform").Read("parent")==null&&box.Child("transform").Read("position") is Slot point&&
            (person.Id==10||Vector3.DistanceSquared(person.Position,Pos(point))>=2.25f);
    }

    bool AtBathroom(Resident person){
        var actor=person.Script;
        return person.Id>1&&!person.Finished&&actor.Int("DeathType")==0&&actor.Int("Dying")==0&&
            actor.Int("Vomiting")!=0&&actor.Int("VomitPhase") is >=1 and <=3&&actor.Int("Drownable")!=0&&
            actor.Int("Drowned")==0&&actor.Read("CurrentDestination") is Slot spot&&
            Vector3.DistanceSquared(person.Position,At(spot))<.25f&&Equipped==null&&root.Int("Armed")==0&&
            root.Read("PickUp")==null&&root.Int("Dragging")==0&&root.Int("Carrying")==0&&
            root.Int("Chased")==0&&root.Int("Chasers")==0;
    }

    void CollectMealActions(List<CampusAction> options){
        if(mealMotion!=null||root.Int("CanMove")==0||root.Int("Attacking")!=0)return;
        CollectMealStations(options);
        if(medicineDoor is { } cabinet){
            var s=cabinet.Script;
            var at=At(s.Child("transform"));
            float range=s.Child("Prompt").Num("MinimumDistance");
            if(s.Int("Locked")==0){
                // A campus prompt takes precedence over Carry. Leave the
                // exposed bottle selectable before offering to close.
                if(s.Int("Open")==0||!props.TryGetValue(282010,out var bottle)||!OnFloor(bottle))
                    options.Add(new("MealCabinet",cabinet.Key,0,at,s.Int("Open")==0?"Open infirmary cabinet":"Close infirmary cabinet",range));
            }else if(inventory.Int("LockPicks")>0&&s.Int("Eighties")!=0)
                options.Add(new("MealLockpick",cabinet.Key,0,at,"Use lockpick",range));
        }
        if(CanUseMealSupply()&&mealSupply is { } supply)
            options.Add(new("MealLab",supply.Key,0,At(supply.Script.Child("transform")),"Take lethal poison",2f));
        bool stocked=DeskChoices.Any(name=>inventory.Int(name+"Poisons")>0);
        void Choices(int site,int id,Vector3 at,string label){
            foreach(string kind in DeskChoices){
                if(id==1&&kind!="Emetic"||inventory.Int(kind+"Poisons")<=0)continue;
                options.Add(new("Meal"+kind,site,id,at,$"Poison {label} ({kind})",1.8f));
            }
        }
        if(stocked&&schoolClock.Num("HourTime")<13f){
            foreach(var p in facilities.Values){
                if(p.Type!="BentoScript"||!FacilityAvailable(p)||p.Script.Int("Poison")!=0)continue;
                int id=p.Script.Int("ID");
                if(people.TryGetValue(id,out var owner)&&!owner.Finished&&owner.Script.Child("MyBento").Int("Tampered")==0)
                    Choices(p.Key,id,At(p.Script.Child("transform")),p.Name);
            }
        }
        foreach(var p in order){
            if(p.Script.Int("Vomiting")!=0&&AtBathroom(p))
                options.Add(new("BathroomDrown",0,p.Id,p.Position,"Drown "+p.Script.Read("Name"),1f));
            if(stocked&&OpenTray(p))
                Choices(0,p.Id,At(p.Script.Child("MyBento").Child("transform")),p.Script.Read("Name")+"’s lunch");
        }
    }

    bool UseMealAction(CampusAction action){
        if(!action.Key.StartsWith("Meal",StringComparison.Ordinal)&&action.Key!="BathroomDrown")return false;
        var current=new List<CampusAction>();
        CollectMealActions(current);
        if(!current.Contains(action))return false;
        var old=(delta,fuel,inSchoolEvent,inHearing,checkingSight);
        try{
            delta=1f/30;fuel=1400000;inSchoolEvent=true;
            if(mealStations.TryGetValue(action.Site,out var station))return UseMealStation(station,action);
            if(action.Key is "MealCabinet" or "MealLockpick"){
                var door=medicineDoor!.Script;
                var before=door.Int("Open");
                int button=action.Key=="MealLockpick"?2:0;
                Press(door,"CabinetDoorScript",button);
                TickMedicineDoor(0);
                if(button==0)return before!=door.Int("Open");
                if(root.Int("Lockpicking")==0)return false;
                StartMealMotion(CabinetMotion,5f,1);
                return true;
            }
            if(action.Key=="MealLab"){
                var lab=mealSupply!.Script;
                lab.Child("gameObject")["active"]=1;
                int before=inventory.Int("LethalPoisons");
                Press(lab,"PoisonScript",0);
                return inventory.Int("LethalPoisons")==before+1;
            }
            var p=people[action.Target];
            var actor=p.Script;
            if(action.Key=="BathroomDrown"){
                // Enter the installed talking prompt after the silent alarm
                // object is created. It releases the stall and starts both actors.
                dialogueSubtitle["Speaker"]=actor;
                ContactBlock("StudentScript","UpdateTalkInput",actor,0x23a4,0x259b);
                StudentFarewell();
                actor["Drownable"]=actor["Vomiting"]=actor["EventRouting"]=0;
                actor["MealReaction"]=1;
                actor.Child("CharacterAnimation").Child((string)actor["DrownAnim"]!)["time"]=0f;
                p.Pose=20;
                StartMealMotion(DrownMotion,DrownLength,1);
                return true;
            }
            string kind=action.Key[4..];
            var seen=order.FirstOrDefault(other=>other.Script.Int("WaterAway")==0&&SeesPlayer(other));
            if(seen!=null){
                notification=seen.Script.Read("Name")+" can see you!";
                return false;
            }
            var box=actor.Child("MyBento");
            manager["YandereVisible"]=0;checkingSight=true;
            if(action.Site!=0){
                var desk=facilities[action.Site];
                Press(desk.Script,desk.Type,Array.IndexOf(DeskChoices,kind));
                if(desk.Script.Int("Poison")==0)return false;
                var mark=desk.Script.Child("PoisonSpot");
                mark["position"]=Values(At(root.Child("transform")));
                mark["rotation"]=Rotation(Angle(root.Child("transform")));
                root["MealDesk"]=desk.Script;
            }else{
                // ShutOff constructs a temporary transform. Use the same
                // empty marker binding as the school sound scripts.
                var original=box.Read("EmptyGameObject");
                box["EmptyGameObject"]=soundMarker;
                inHearing=true;
                try{Press(box,"GenericBentoScript",Array.IndexOf(TrayChoices,kind));}
                finally{box["EmptyGameObject"]=original;}
                if(box.Int("Tampered")==0)return false;
            }
            StartMealMotion(PoisonMotion,6.166667f,action.Site==0?2:1);
            return true;
        }finally{(delta,fuel,inSchoolEvent,inHearing,checkingSight)=old;}
    }

    void StartMealMotion(string motion,float duration,float speed){
        mealMotion=motion;
        var animation=root.Child("CharacterAnimation");
        animation["clip"]=motion;
        var clip=animation.Child(motion);
        clip["time"]=0f;clip["length"]=duration;clip["speed"]=speed;
        SetCampusPose(motion,0);
    }

    void StepMealActions(float dt){
        TickMedicineDoor(dt);
        // GiggleScript and CheckForBento unparent the lunchbox before an
        // investigation. Unity normally preserves world space on unparenting.
        if(schoolClock.Int("Period")==3){
            foreach(var p in order){
                var actor=p.Script;
                if(actor.Int("MealStarted")==0||actor.Int("MealReaction")!=0||actor.Read("MealSeat") is not Slot seat)continue;
                var box=actor.Child("Bento");
                var t=box.Child("transform");
                if(box.Int("active")==0||t.Read("parent")!=null)continue;
                float yaw=actor.Num("MealFacing");
                var local=Pos(t.Child("localPosition"));
                t["position"]=Values(Pos(seat)+Vector3.Transform(local,Quaternion.CreateFromAxisAngle(Vector3.UnitY,yaw)));
                t["eulerAngles"]=Vec(0,yaw*180/MathF.PI,0);
                actor["MealStarted"]=0;
            }
        }
        if(mealMotion==null)return;
        var old=(delta,fuel,inSchoolEvent,scale);
        try{
            delta=dt;fuel=650000;inSchoolEvent=true;scale=1;
            var clip=root.Child("CharacterAnimation").Child(mealMotion);
            float time=clip.Num("time")+dt*clip.Num("speed");
            clip["time"]=time;
            SetCampusPose(mealMotion,time);
            if(mealMotion==CabinetMotion){
                var controller=root.Child("MyController");
                var moving=controller.Read("eventActor");
                controller["eventActor"]=root.Child("transform");
                try{
                    ContactBlock("YandereScript","UpdateMovement",root,0x728d,0x738b);
                    // Stop the movement at the solid cabinet face. The
                    // animation targets its pivot inside the cabinet.
                    var player=root.Child("transform");
                    var at=At(player);
                    at.Z=Math.Min(at.Z,At(root.Child("LockpickTarget")).Z-.62f);
                    player["position"]=Values(at);
                }finally{controller["eventActor"]=moving;}
                if(root.Int("Lockpicking")!=0)return;
            }else if(mealMotion==PoisonMotion){
                Run("YandereScript","UpdatePoisoning",root);
                if(root.Int("Poisoning")!=0)return;
                if(root.Read("MealDesk") is Slot desk)desk["BeingPoisoned"]=0;
                root.Remove("MealDesk");
                root["TargetBento"]=null;
            }else if(root.Read("TargetStudent") is Slot actor&&people.TryGetValue(actor.Int("StudentID"),out var p)){
                string motion=(string)actor["DrownAnim"]!;
                actor.Child("CharacterAnimation").Child(motion)["time"]=time;
                var controller=root.Child("MyController");
                var moving=controller.Read("eventActor");
                try{
                    controller["eventActor"]=root.Child("transform");
                    delta=Math.Min(.1f,dt);
                    ContactBlock("YandereScript","UpdateAttacking",root,0,0x00e2);
                }finally{controller["eventActor"]=moving;}
                // The shared incident handler owns DeathType, ragdoll and
                // police registration, so skip the duplicate DeathType setter.
                if(time<=DrownLength&&root.Int("Drown")!=0&&root.Int("Attacking")!=0)return;
                actor["MealReaction"]=0;
                if(root.Int("Drown")!=0&&root.Int("Attacking")!=0){
                    ContactBlock("YandereScript","UpdateAttacking",root,0x0141,0x018f);
                    FinishCampusIncident(p.Id,3,fallMotion:motion);
                }
            }
            mealMotion=null;
            SetCampusPose(null,0);
        }finally{(delta,fuel,inSchoolEvent,scale)=old;}
    }

    // Durations in new exports come from each actor's animation list. Older
    // school exports omit these clips, so use their original measured lengths.
    void MealDuration(Slot actor,string name,float fallback){
        var motions=SchoolData.GetProperty("templates")[actor.Int("Male")].GetProperty("eventMotions");
        actor.Child("CharacterAnimation").Child(name)["length"]=motions.TryGetProperty(name,out var value)?value.GetSingle():fallback;
    }
    bool NeedsMealSteps(Resident p)=>!p.Finished&&(p.Script.Int("MealReaction")!=0||
        p.Script.Int("Vomiting")!=0||p.Script.Int("RetrievingMedicine")!=0||
        p.Current.Action=="PrepareFood"||p.Current.Code==sitAndEat&&p.Script.Child("MyBento").Int("Tampered")!=0);

    bool PrepareLunchTray(Resident p,float dt){
        var old=(inSchoolEvent,fuel,delta,scale);
        try{
            inSchoolEvent=true;fuel=900000;delta=dt;scale=1;
            var actor=p.Script;
            if(p.Destination is Slot station)p.Yaw=Turn(p.Yaw,Angle(station),dt);
            EventParticipant(p,dt);
            StepClip(actor.Child("CharacterAnimation"),dt);
            p.Pose=20;
            ContactBlock("StudentScript","UpdateRoutine",actor,0xcfd7,0xe8cd);
            if(I(actor.ArrayOf("Actions")[p.Phase])==sitAndEat){
                p.Plan=Schedule(actor);
                SetPhase(p,p.Phase);
            }
            return true;
        }finally{(inSchoolEvent,fuel,delta,scale)=old;}
    }
    bool StartMealReaction(Resident p){
        var actor=p.Script;
        var old=(inSchoolEvent,fuel);
        try{
            inSchoolEvent=true;fuel=700000;
            actor["MealReaction"]=1;
            p.Pose=20;
            if(actor.Int("Lethal")!=0){
                // Enter after the native audio object is instantiated. Keep
                // the source's gender-specific gesture and prompt shutdown.
                ContactBlock("StudentScript","UpdateRoutine",actor,0x87ca,0x8a19);
                MealDuration(actor,(string)actor["PoisonDeathAnim"]!,26.666668f);
            }else{
                MealDuration(actor,(string)actor["EmeticAnim"]!,actor.Int("Male")!=0?19f:26f);
                MealDuration(actor,(string)actor["HeadacheAnim"]!,17.5f);
                ContactBlock("StudentScript","UpdateRoutine",actor,0x869b,0xe8cd);
            }
            return true;
        }finally{(inSchoolEvent,fuel)=old;}
    }
    bool TickMealReaction(Resident p,float dt){
        var actor=p.Script;
        var old=(inSchoolEvent,fuel,delta,scale,reacting);
        try{
            inSchoolEvent=true;fuel=900000;delta=dt;scale=1;
            var anim=actor.Child("CharacterAnimation");
            p.Pose=20;
            if(actor.Int("Drowned")!=0)return true;
            EventParticipant(p,0);
            StepClip(anim,dt);
            if(actor.Int("SenpaiWitnessingRivalDie")!=0){
                var t=actor.Child("Hips");
                t["position"]=Values(p.Position+Vector3.UnitY*.85f);
                ContactBlock("StudentScript","UpdateRoutine",actor,0x1c42c,0x1c9e1);
                p.Position=At(p.Transform);
                p.Yaw=Angle(p.Transform);
                return true;
            }
            if(actor.Int("SeekingMedicine")!=0||actor.Int("RetrievingMedicine")!=0)
                return TickMedicine(p,dt);
            if(actor.Int("MealStarted")==0){
                if(p.Current.Place is not ("InfirmarySeat" or "InfirmaryBed")||schoolClock.Num("HourTime")>=p.Current.Until){
                    actor["MealReaction"]=0;
                    if(actor.Int("SitInInfirmary")!=0){
                        actor["SitInInfirmary"]=actor["Headache"]=actor["Distracted"]=actor["Private"]=0;
                        actor["CanTalk"]=1;
                    }
                    return false;
                }
                SteerFavor(p,At(actor.Child("CurrentDestination")),dt,.25f,p.Speed);
                anim["clip"]=actor.Read(p.Arrived?"RelaxAnim":"SprintAnim");
                p.Pose=20;
                return true;
            }
            if(actor.Int("Lethal")!=0){
                var state=anim.Child((string)actor["PoisonDeathAnim"]!);
                // The installed branch owns the witness handoff and the 17.5s
                // alarm, including reserving the police slot exactly once.
                reacting=p;
                ContactBlock("StudentScript","UpdateRoutine",actor,0x8858,0x8b45);
                if(p.Id==11&&people.TryGetValue(1,out var witness)&&witness.Script.Int("SenpaiWitnessingRivalDie")!=0&&witness.Script.Int("MealReaction")==0){
                    var s=witness.Script;
                    s["MealReaction"]=1;
                    MealDuration(s,(string)s.Child("CharacterAnimation")["clip"]!,31.3f);
                    MealDuration(s,s.Int("Male")==0?"f02_friendCorpseReaction_00":"senpaiRivalCorpseReaction_00",17.266668f);
                }
                if(state.Num("time")>=state.Num("length")){
                    actor["MealStarted"]=actor["MealReaction"]=0;
                    actor.Child("Ragdoll")["Choking"]=0;
                    FinishCampusIncident(p.Id,7,fallMotion:(string)actor["PoisonDeathAnim"]!);
                }
                return true;
            }
            // The original branches trigger GoPuke, GetHeadache or
            // GoSleepInInfirmary once the matching animation completes.
            ContactBlock("StudentScript","UpdateRoutine",actor,0x869b,0xe8cd);
            if(actor.Int("Vomiting")!=0){
                actor["MealStarted"]=actor["MealReaction"]=0;
                p.SteerTimer=0;p.Arrived=false;p.Path.Clear();p.Next=0;
            }else if(actor.Int("Sleepy")!=0||actor.Int("SeekingMedicine")!=0){
                actor["MealStarted"]=0;
                if(actor.Int("SeekingMedicine")==0){
                    p.Plan=Schedule(actor);
                    ResumeStudent(p);
                }
            }
            return true;
        }finally{(inSchoolEvent,fuel,delta,scale,reacting)=old;}
    }

    bool TickMedicine(Resident p,float dt){
        var actor=p.Script;
        actor["MealReaction"]=1;
        var previous=actor.Read("CurrentDestination");
        ContactBlock("StudentScript","UpdateRoutine",actor,0x1a870,0x1b049);
        if(actor.Int("SeekingMedicine")==0&&actor.Int("RetrievingMedicine")==0){
            actor["MealReaction"]=actor.Int("SitInInfirmary");
            p.Plan=Schedule(actor);
            ResumeStudent(p);
            return true;
        }
        if(actor.Child("Pathfinding").Int("canMove")!=0&&actor.Read("CurrentDestination") is Slot goal){
            if(goal!=previous){
                p.Arrived=false;p.Next=0;p.Path.Clear();p.SteerTimer=0;
            }
            SteerFavor(p,At(goal),dt,.8f,p.Speed);
        }else p.Yaw=Angle(p.Transform);
        p.Pose=20;
        return true;
    }
}
