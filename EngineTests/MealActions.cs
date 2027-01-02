using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void TestMealBench(bool pick=false){
        foreach(int material in pick?new[]{5,8}:new[]{13,14}){
            var item=props.Values.Single(p=>p.Type=="CraftableItemScript"&&p.Script.Int("ID")==material);
            var pos=nav!.Point(nav.Nearest(At(item.Script.Child("transform"))));
            Move(pos.X,pos.Y,pos.Z,0,0,0,false,.03f);
            Carry("Take",item.Key);
        }
        float[] pose=[26,4,pick?4.82f:-9.42f,0];
        JsonElement Step(string input)=>JsonSerializer.Deserialize<JsonElement>(SchoolWorkbench(input,.05f,pose,[]));
        var frame=Step("");
        for(int i=0;i<30&&!frame.GetProperty("show").GetBoolean();i++)frame=Step("A");
        EventRequire(frame.GetProperty("show").GetBoolean(),"Missing workbench");
        string recipe=pick?"Down Down Down Down A Down Down Down A X":"Down Down A Down A X";
        Step("");
        foreach(string button in recipe.Split(' ')){Step(button);frame=Step("");}
        EventRequire(frame.GetProperty("confirm").GetBoolean(),"Missing workbench confirmation");
        for(int j=0;j<2;j++){
            Step("A");
            for(int i=0;i<21;i++)frame=Step("");
        }
        pose=frame.GetProperty("position").EnumerateArray().Select(v=>v.GetSingle()).ToArray();
        Step("B");
        EventRequire(root.Int("CanMove")==1,"Workbench didn't close");
    }

    CampusAction? FindMeal(string command,int id=0)=>CurrentCampusActions().FirstOrDefault(x=>x.Key==command&&x.Target==id);

    int TestDroppedMeal(string key,Action tick,Action<Vector3> go,bool cooking,bool interrupt){
        bool classic=manager.Int("Eighties")!=0;
        int id=cooking?14:classic?67:6;
        var resident=people[id];
        bool Seated()=>cooking?resident.Script.Num("ClubTimer")>51:resident.Script.Int("MealStarted")!=0;
        for(int i=0;i<1250&&!Seated();i++)tick();
        EventRequire(Seated(),"Lunch station not occupied");
        void Distract(){
            var at=At(root.Child("transform"));
            Giggle(at.X,at.Y,at.Z,1);
            for(int j=0;j<32&&root.Int("Laughing")!=0;j++)LaughStep(false,.1f);
        }
        Vector3 kitchenDoor=new(22,0,-9);
        if(cooking){
            // Pause the rival's preparation while the others finish theirs.
            go(resident.Position-Pos(Facing(resident.Yaw))*3f);
            Distract();
            go(kitchenDoor);
            for(int j=0;j<330;j++){
                tick();
                if(j>50&&resident.Arrived&&!HearingBusy(resident))break;
            }
            for(int j=0;j<9;j++)tick();
            EventRequire(resident.Current.Action=="PrepareFood"&&resident.Arrived,"Rival did not return to the counter");
            EventRequire(Enumerable.Range(6,5).All(n=>people[n].Script.Num("ClubTimer")>=60),"Missing classmates");
        }else for(int j=0;j<20;j++)tick();
        var pos=resident.Position;
        var facing=Pos(Facing(resident.Yaw+(classic?0:-.9f)));
        go(pos-facing*(cooking?3:3.75f));
        EventRequire(!SeesPlayer(resident),"Listener could see the player");
        Distract();
        if(!interrupt)go(cooking?kitchenDoor:pos+facing*3f);
        EventRequire(FindMeal(key,id)==null,"Exposed tray while its owner was still near");
        for(int i=0;i<150;i++){
            tick();
            if(FindMeal(key,id) is not CampusAction tray)continue;
            EventRequire(!interrupt,"A cancelled distraction exposed lunch");
            EventRequire(Vector3.Distance(tray.At,pos)<1.5f,"Loose tray followed its owner");
            go(cooking?tray.At+new Vector3(-1,0,1):pos-facing*1.25f);
            if(order.Any(SeesPlayer))continue;
            var outcome=JsonSerializer.Deserialize<JsonElement>(CampusActions(key,tray.Site,id));
            EventRequire(outcome.GetProperty("ok").GetBoolean(),"Unattended lunch unavailable "+outcome);
            for(int j=0;j<30&&mealMotion!=null;j++)tick();
            return id;
        }
        if(interrupt){
            EventRequire(Seated()&&resident.Script.Child("MyBento").Int("Tampered")==0,"Interrupted lunch did not resume");
            return 0;
        }
        throw new Exception($"Failed to alter unattended lunch {id} at {pos}, now at {resident.Position}");
    }

    void OrderMealSupply(string kind,Action<Vector3> go,Action roundtrip){
        int index=kind switch{"Emetic"=>5,"Lethal"=>6,"Headache"=>7,_=>8};
        var item=props[DeliveryItem(index)];
        var menu=items["DropsScript"];
        var window=items["InfoChanWindowScript"];
        EventRequire(MealDeliveries.All(key=>!OnFloor(props[key])),"Bottle available before purchase");
        var bugs=CurrentCampusActions().Where(a=>a.Key=="PlantBug").ToArray();
        EventRequire(bugs.Length==10,$"Incorrect week {manager.Int("Week")} device count {bugs.Length}");
        bool restock=manager.Int("MissionMode")!=0&&index is 5 or 6;
        // DropsScript.Start lowers both costs to 10 in Mission Mode.
        int cost=restock?20:I(menu.ArrayOf("DropCosts")[index]);
        foreach(var bug in bugs){
            if(inventory.Int("PantyShots")>=cost)break;
            // These small gaps fit the player's capsule and pass the
            // browser visibility test, but the NPC grid omits the tile.
            if(bug.Site==281629)Move(2.65f,0,-.05f,-MathF.PI/2,0,0,false,.03f);
            else if(bug.Site==281628)Move(-12,8,24.644f,MathF.PI,0,0,false,.03f);
            else go(bug.At);
            var placed=JsonSerializer.Deserialize<JsonElement>(CampusActions("PlantBug",bug.Site,0));
            EventRequire(placed.GetProperty("ok").GetBoolean(),$"Device {bug.Site} not reachable");
        }
        EventRequire(inventory.Int("PantyShots")==cost,$"Missing Info Points for {kind}, balance={inventory.Int("PantyShots")}");
        foreach(string button in new[]{"Open","A","Right","Right","A"})SchoolPhone(button);
        for(int i=1;i<index;i++)SchoolPhone("Down");
        EventRequire(menu.Int("Selected")==index,$"Wrong selected order {menu.Int("Selected")}");
        SchoolPhone("A");SchoolPhone("A");SchoolPhone("Close");
        EventRequire(window.Int("Orders")== (restock?2:1)&&inventory.Int("PantyShots")==0,"Incorrect price or duplicate purchase");
        for(int i=0;i<4;i++)AdvanceFrame(.2f);
        EventRequire(!OnFloor(item),"Item enabled prematurely");
        roundtrip();
        for(int i=0;i<27;i++)AdvanceFrame(.2f);
        EventRequire(window.Int("Orders")== (restock?1:0)&&window.Int("Drop")== (restock?1:0)&&OnFloor(item),"No delivered bottle");
        roundtrip();
        var drop=At(item.Script.Child("transform"));
        EventRequire(Vector3.DistanceSquared(drop,new(1.562f,.08f,30.5f))<.09f&&OnFloor(item),$"Missing delivered bottle at {drop}");
        go(drop);
        Carry("Take",item.Key);Carry("Take",item.Key);
        EventRequire(!OnFloor(item)&&inventory.Int(kind+"Poisons")==1,"Bottle pickup failed");
        roundtrip();
        if(restock){
            for(int i=0;i<27;i++)AdvanceFrame(.2f);
            EventRequire(window.Int("Orders")==0&&OnFloor(item),"Second paid bottle missing");
            Carry("Take",item.Key);
            EventRequire(inventory.Int(kind+"Poisons")==2,"Wrong inventory after restocking");
        }
        EventRequire(!OnFloor(item),"Bottle respawned");
    }

    // The browser raycasts through streamed geometry. Supply the same
    // floor and faculty-room wall occlusion at the infirmary beds.
    int[] MealBlindSpots(Vector3 pos){
        var faculty=SchoolData.GetProperty("areas").GetProperty("FacultyRoom");
        bool infirmary=pos.X>=faculty[0].GetSingle()&&pos.X<=faculty[3].GetSingle()&&pos.Z<faculty[2].GetSingle();
        return order.Where(s=>MathF.Abs(s.Position.Y-pos.Y)>2||
            infirmary&&s.Position.Z>faculty[2].GetSingle()&&s.Position.X>=faculty[0].GetSingle()&&s.Position.X<=faculty[3].GetSingle()).Select(s=>s.Id).ToArray();
    }

    void CheckCabinetPickup(){
        var bottle=props[282010];
        EventRequire(!LockedExhibit(bottle.Key)&&OnFloor(bottle)&&FindMeal("MealCabinet")==null,
            "Cabinet controls masked the bottle");
    }

    void TakeSchoolSedative(Action? roundtrip=null){
        void Go(Vector3 point){
            var at=nav!.Point(nav.Nearest(point));
            Move(at.X,at.Y,at.Z,0,0,0,false,.03f);
        }
        if(manager.Int("Eighties")==0){
            OrderMealSupply("Sedative",Go,roundtrip??(()=>{}));
            return;
        }
        var bottle=props[282010];
        if(medicineDoor is { } cabinet){
            bool Use(string key)=>JsonSerializer.Deserialize<JsonElement>(CampusActions(key,cabinet.Key,0)).GetProperty("ok").GetBoolean();
            Carry("Take",bottle.Key);
            EventRequire(inventory.Int("SedativePoisons")==0&&LockedExhibit(bottle.Key)&&!Use("MealCabinet"),"Closed cabinet accepted");
            TestMealBench(true);
            EventRequire(inventory.Int("LockPicks")==1&&FindMeal("MealLockpick")!=null,"Cabinet lockpick unavailable");
            Move(-23.973f,0,-7,0,0,0,false,.03f);
            EventRequire(Use("MealLockpick")&&root.Int("CanMove")==0&&inventory.Int("LockPicks")==0,"Lockpick did not engage");
            for(int i=0;i<10;i++)AdvanceFrame(.05f);
            roundtrip?.Invoke();
            for(int i=0;i<110&&root.Int("Lockpicking")!=0;i++)AdvanceFrame(.05f);
            EventRequire(root.Int("CanMove")==1&&cabinet.Script.Int("Locked")==0&&LockedExhibit(bottle.Key),"Cabinet lock did not release");
            Move(-23.973f,0,-7,0,0,0,false,.03f);
            var front=new Vector3(-23.75f,0,-7.25f);
            for(int i=0;i<300;i++){
                var eyes=SchoolWitnesses(front.X,0,front.Z,0,MealBlindSpots(front));
                if(eyes=="[]")break;
                AdvanceFrame(.1f);
            }
            EventRequire(Use("MealCabinet"),"Door did not slide");
            for(int i=0;i<10;i++)AdvanceFrame(.05f);
            CheckCabinetPickup();
            roundtrip?.Invoke();
            CheckCabinetPickup();
            EventRequire(campusProps[(int)cabinet.Tid][0]>.4f,"Opened cabinet still blocked");
        }
        Go(At(bottle.Script.Child("transform")));
        Carry("Take",bottle.Key);Carry("Take",bottle.Key);
        EventRequire(inventory.Int("SedativePoisons")==1,"Missing sedative");
        if(medicineDoor!=null)EventRequire(FindMeal("MealCabinet")!=null,"Close unavailable after pickup");
        // Process the short theft timer at the cabinet, before travelling
        // back to class. The normal browser runs this on every frame.
        var hero=At(root.Child("transform"));
        bool prior=observing;
        try{ReactionFrame(.2f,[hero.X,hero.Y,hero.Z,0,0,0,0,0,0],MealBlindSpots(hero));}
        finally{observing=prior;}
        EventRequire(root.Int("Noticed")==0,"Observed at the cabinet");
    }

    void TestGardenSupply(string kind,bool lab,bool save){
        int choice=Array.IndexOf(GardenChoices,kind);
        var leader=people[71];
        void Visit(){
            // Ordinary Talk opens a club wheel only while its leader is
            // on duty at a valid destination.
            bool Ready()=>leader.Arrived&&!TalkHidden(leader)&&ClubGreeting(leader.Script);
            for(int i=0;i<1900&&!Ready();i++){Clock(6);AdvanceFrame(.2f);}
            EventRequire(Ready(),"Club leader unavailable");
            var point=leader.Position+Pos(Facing(leader.Yaw))*.8f;
            Move(point.X,point.Y,point.Z,leader.Yaw+MathF.PI,0,0,false,.03f);
        }
        void Press(string input)=>SchoolDialogue(71,input);
        EventRequire(mealStations.Count==2,"Missing stations");
        var plot=mealStations.Values.Single(p=>(p.Script.Int("BiologyLab")!=0)==lab);
        int site=plot.Key;
        bool Use(string key)=>JsonSerializer.Deserialize<JsonElement>(CampusActions(key,site,0)).GetProperty("ok").GetBoolean();
        string sow="MealPlant"+kind;
        EventRequire(!Use(sow),"Planted without seeds");
        Visit();
        foreach(var step in "Open Select2 A A A A".Split(' '))Press(step);
        EventRequire(root.Int("Club")==leader.Script.Int("Club"),"Club join failed");
        for(int i=0;i<24;i++)AdvanceFrame(.1f);
        Visit();
        foreach(var step in "Open Select6 A A".Split(' '))Press(step);
        for(int i=0;i<choice;i++)Press("Down");
        Press("A");
        for(int i=0;i<6&&partner!=null;i++)Press("A");
        EventRequire(inventory.Int(kind+"Seeds")==1&&practice.Int("OutOfSeeds")!=0&&partner==null,"Missing club award");
        EventRequire(!Use(sow),"Accepted a remote station command");
        void Stand(){
            var at=At(mealStations[site].Script.Child("transform"));
            var p=nav!.Point(nav.Nearest(at));
            Move(p.X,p.Y,p.Z,0,0,0,false,.03f);
        }
        Stand();
        EventRequire(Use(sow)&&!Use(sow)&&inventory.Int(kind+"Seeds")==0,"Station did not accept the club award");
        if(save)SaveIndirectTest();
        for(int day=0;day<=4;day++){
            var script=mealStations[site].Script;
            EventRequire(mealStations.Values.Single(p=>p.Key!=site).Script.Int("Seeds")==0,"The other station changed");
            Console.WriteLine($"Garden {site} day {day} {kind} progress={script.Int("SeedProgress")}");
            EventRequire(script.Int("Seeds")==choice+1&&script.Int("SeedProgress")==day,"Lost growing progress");
            Stand();
            EventRequire(Use("MealHarvest"),"Station unavailable");
            if(day==4)break;
            EventRequire(inventory.Int(kind+"Poisons")==0&&script.Int("Seeds")==choice+1,"Early harvest succeeded");
            TestFollowingMorning();
            if(save)SaveIndirectTest();
        }
        EventRequire(inventory.Int(kind+"Poisons")==1&&!Use("MealHarvest"),"Missing or duplicated harvest");
        if(save)SaveIndirectTest();
        EventRequire(mealStations[site].Script.Int("Seeds")==0&&inventory.Int(kind+"Poisons")==1,"Harvest did not persist");
    }

    public void TestMealActions(string[] args){
        bool classic=manager.Int("Eighties")!=0,week4=args.Contains("week4"),week5=args.Contains("week5"),tray=args.Contains("tray");
        string kind=args.Contains("sedative")||week5||args.Contains("pillow")?"Sedative":args.Contains("headache")?"Headache":
            args.Contains("lethal")?"Lethal":"Emetic";
        bool drown=args.Contains("drown"),pillow=args.Contains("pillow"),save=args.Contains("save");
        string stock=kind+"Poisons",key="Meal"+kind;
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        void Tick(){
            Clock(6);
            if(args.Contains("eyes")&&schoolClock.Int("Period")==3){
                var t=root.Child("transform");
                var pos=At(t);
                ReactionFrame(.2f,[pos.X,pos.Y,pos.Z,Angle(t),0,0,0,0,0],MealBlindSpots(pos));
            }else AdvanceFrame(.2f);
        }
        void Until(Func<bool> condition,int limit,string label){
            for(int i=0;i<limit&&!condition();i++)Tick();
            EventRequire(condition(),"Did not reach "+label+" by "+schoolClock.Num("HourTime"));
        }
        JsonElement Action(string key,int site=0,int id=0)=>JsonSerializer.Deserialize<JsonElement>(CampusActions(key,site,id));
        bool Use(string key,int site,int id)=>Action(key,site,id).GetProperty("ok").GetBoolean();
        void Go(Vector3 at){
            var tile=nav!.Nearest(at);
            EventRequire(tile>=0,"Missing ground at "+at);
            var pos=nav.Point(tile);
            Move(pos.X,pos.Y,pos.Z,MathF.Atan2(at.X-pos.X,at.Z-pos.Z),0,0,false,.03f);
            // The browser supplies the occluded actors from its scene raycasts.
            SchoolWitnesses(pos.X,pos.Y,pos.Z,0,MealBlindSpots(pos));
        }
        void Roundtrip(){
            // Mission Mode disables school slots.
            if(!save||manager.Int("MissionMode")!=0)return;
            var pos=At(root.Child("transform"));
            string snapshot=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,
                JsonSerializer.Serialize(new float[]{pos.X,pos.Y,pos.Z,0,0,3,0,1})))!;
            var before=mealMotion;
            for(int i=0;i<6;i++)Tick();
            SchoolResume(1,snapshot);
            EventRequire(before==mealMotion,"Save lost the player gesture");
        }
        bool phone=args.Contains("phone"),garden=args.Contains("garden");
        bool week2bag=args.Contains("week2bag");
        int weekday=RivalTestDay(args,1);
        bool orderOnly=phone&&(args.Contains("week2")||args.Contains("mission"));
        if(orderOnly||week2bag||week4||week5||!phone&&!garden&&kind is ("Lethal" or "Headache")){
            if(phone&&args.Contains("mission")){
                Run("MissionModeGlobals","set_MissionMode",null,1);
                Run("MissionModeGlobals","set_MissionTarget",null,6);
                Run("MissionModeGlobals","set_MissionDifficulty",null,1);
            }
            if(week2bag||phone&&args.Contains("week2"))Run("DateGlobals","set_Week",null,2);
            if(week2bag)Run("DateGlobals","set_Weekday",null,weekday);
            fuel=600000;
            if(week4||week5){Run("DateGlobals","set_Week",null,week4?4:5);Run("DateGlobals","set_Weekday",null,1);}
            if(!phone&&kind is ("Lethal" or "Headache"))Run("ClassGlobals","set_ChemistryGrade",null,kind=="Lethal"?1:2);
            Load("SchoolScene");Clock(30);
        }
        PrepareRoutes(grid);
        int id=manager.Int("RivalID");
        Resident Target()=>people[id];
        Slot Actor()=>Target().Script;
        string Status()=>$"{id} {Target().Current.Action} at {Target().Position}, reaction {Actor().Int("MealReaction")}, motion {Actor().Child("CharacterAnimation").Read("clip")}";
        EventRequire(inventory.Int(stock)==0&&FindMeal(key,id)==null,"Unowned supply available");
        if(garden){
            TestGardenSupply(kind,args.Contains("lab"),save);
            if(!args.Contains("serve"))return;
            tray=true;
        }else if(phone){
            if(classic){
                EventRequire(!CurrentCampusActions().Any(a=>a.Key=="PlantBug")&&MealDeliveries.All(k=>!OnFloor(props[k])),"Modern phone stock in classic");
                return;
            }
            OrderMealSupply(kind,Go,Roundtrip);
            if(orderOnly)return;
        }else if(kind=="Lethal"){
            var lab=FindMeal("MealLab")??throw new Exception("Missing Chemistry pickup");
            EventRequire(!Use(lab.Key,lab.Site,0),"Remote pickup succeeded");
            Go(lab.At);
            EventRequire(Use(lab.Key,lab.Site,0)&&!Use(lab.Key,lab.Site,0),"Lab pickup count");
            Roundtrip();
            EventRequire(FindMeal("MealLab")==null,"Lab supply respawned");
        }else if(kind=="Headache"){
            TestMealBench();
        }else if(kind=="Sedative"){
            TakeSchoolSedative(Roundtrip);
        }else{
            if(manager.Int("MissionMode")==0)EventRequire(FindMeal("MealLab")==null,"Lab available without Chemistry");
            var item=props[281834];
            Go(At(item.Script.Child("transform")));
            Carry("Take",item.Key);Carry("Take",item.Key);
        }
        EventRequire(inventory.Int(stock)==1,"Pickup failed "+stock);
        Console.WriteLine($"Meal {kind} acquired in {(classic?1989:2026)}, week {manager.Int("Week")}");
        if(!tray&&!week4){
            if(classic||week2bag){
                Until(()=>BagAvailable,2800,"bag placed on desk");
                Go(At(schoolbag.Child("transform")));
                void PressBag(string k)=>InspectRivalBag(k,[]);
                EventRequire(!JsonSerializer.Deserialize<JsonElement>(InspectRivalBag("Open",[22])).GetProperty("open").GetBoolean(),"Witness ignored");
                PressBag("Open");PressBag("Down");PressBag("A");
                EventRequire(schoolbag.Int("Menu")==3,"Lunch submenu unavailable");
                int row=kind switch{"Lethal"=>2,"Headache"=>3,"Sedative"=>4,_=>1};
                for(int n=1;n<row;n++)PressBag("Down");
                PressBag("A");PressBag("Up");PressBag("A");
                EventRequire(schoolbag.Child("Window").Int("active")==0,"Bag remained open");
            }else{
                Until(()=>FindMeal(key,id)!=null,2800,"desk bento");
                var desk=FindMeal(key,id)!;
                EventRequire(FindMeal(key,1)!=null==(kind=="Emetic"),"Wrong Senpai options");
                EventRequire(!Use(key,desk.Site,id),"Remote desk action succeeded");
                Go(desk.At);
                Until(()=>!order.Any(SeesPlayer),1900,"unobserved desk");
                var result=Action(key,desk.Site,id);
                EventRequire(result.GetProperty("ok").GetBoolean()&&mealMotion==PoisonMotion,"Desk unavailable "+result);
                Roundtrip();
                Until(()=>mealMotion==null,50,"bento gesture");
                EventRequire(!Use(key,desk.Site,id)&&root.Int("CanMove")==1,"Desk reusable or frozen");
            }
            EventRequire(inventory.Int(stock)==0&&Actor().Child("MyBento").Int("Tampered")==1,"Lunch selection was lost");
            Roundtrip();
        }
        EventClass();
        bool specialLunch=week2bag&&!classic&&weekday is 3 or 4;
        if(kind=="Lethal"&&(args.Contains("skip")||specialLunch)){
            // Wednesday's event and Thursday's picnic replace Eat. The class portal resolves pending lunch.
            if(specialLunch&&!args.Contains("skip")){
                Until(()=>schoolClock.Num("HourTime")>=13.25f,2800,"scripted lunch");
                EventRequire(Target().Current.Action==(weekday==3?"Patrol":"Picnic")&&Actor().Int("MealReaction")==0,
                    "Wrong scripted lunch "+Status());
            }else Tick();
            var next=JsonSerializer.Deserialize<JsonElement>(ClassChoice("Attend"));
            EventRequire(next.TryGetProperty("interrupted",out var interrupted)&&interrupted.GetBoolean()&&dayEnded&&
                Actor().Int("DeathType")==7&&police.Int("Deaths")==1&&police.Int("Corpses")==1,
                "Afternoon class lost the lunch incident");
            ConcludeSchool();
            EventRequire(I(Run("GameGlobals","get_RivalEliminationID",null))==12&&
                I(Run("GameGlobals","get_SpecificEliminationID",null))==15,"Wrong lunch result after afternoon class");
            return;
        }
        if(tray||week4){
            if(week4)EventRequire(schoolbag.Int("NoBento")!=0,"Week-four rival should prepare her lunch");
            id=TestDroppedMeal(key,Tick,Go,week4,args.Contains("interrupt"));
            if(id==0){
                EventRequire(inventory.Int(stock)==1,"Cancelled distraction spent the item");
                Console.WriteLine("Meal interruption verified");
                return;
            }
            EventRequire(inventory.Int(stock)==0,"Unattended tray did not consume inventory");
            Roundtrip();
        }
        Until(()=>Actor().Int("MealReaction")!=0,1900,"reaction "+Status());
        Console.WriteLine("Meal reaction "+Status());
        EventRequire(Actor().Int("MealStarted")==1&&Actor().Child("Bento").Int("active")==1,"Student never ate");
        Roundtrip();
        if(kind=="Emetic"){
            EventRequire(FindMeal("BathroomDrown",id)==null,"Premature bathroom prompt");
            Until(()=>Actor().Int("Vomiting")!=0,190,"bathroom route");
            EventRequire(Actor().Int("VomitPhase")==0&&FindMeal("BathroomDrown",id)==null,"Prompt during travel");
            Until(()=>Actor().Int("VomitPhase")==2,700,"bathroom arrival");
            Console.WriteLine("Bathroom "+Status());
            var option=FindMeal("BathroomDrown",id)??throw new Exception("Missing contextual prompt");
            EventRequire(!Use(option.Key,option.Site,id),"Remote bathroom action succeeded");
            Roundtrip();
            Go(option.At);
            if(drown){
                EventRequire(Use(option.Key,option.Site,id)&&!Use(option.Key,option.Site,id),"Bathroom hold was ignored or duplicated");
                EventRequire(root.Int("CanMove")==0&&mealMotion==DrownMotion&&Actor().Int("DeathType")==0,"Missing paired motion");
                Tick();Roundtrip();
                Until(()=>Target().Finished,90,"bathroom resolution");
                EventRequire(root.Int("CanMove")==1&&police.Int("DrownVictims")==1,"Bathroom controls or count");
            }else{
                Until(()=>Actor().Int("VomitPhase")==4,100,"washing up");
                EventRequire(!Use(option.Key,option.Site,id),"Stale bathroom prompt accepted");
                Until(()=>Actor().Int("Vomiting")==0,300,"recovery");
                EventRequire(Actor().Int("Drownable")==0&&Actor().Int("Routine")==1&&Actor().Int("DeathType")==0&&!Target().Finished,"Recovery did not return control");
            }
        }else if(kind=="Sedative"){
            Until(()=>Actor().Int("Sleepy")!=0,130,"sleepy");
            Until(()=>Target().Arrived&&Target().Current.Place=="InfirmaryBed",1200,"infirmary rest");
            Console.WriteLine($"Meal rest {Target().Position}, bed {At(Actor().Child("CurrentDestination"))}");
            if(pillow){
                var option=FindMeal("Pillow",id)??throw new Exception("Missing pillow at bed");
                Go(option.At);
                bool caught=args.Contains("caught");
                if(args.Contains("eyes")){
                    // Wait for the nurse's ordinary patrol to turn away.
                    if(caught)Until(()=>people[90].Position is {X: < -28,Z: < -14},250,"nurse facing the bed");
                    else Until(()=>people[90].Position is {X: < -27,Z: > -11},250,"nurse returning to the desk");
                }
                EventRequire(Use(option.Key,option.Site,id)&&!Use(option.Key,option.Site,id),"Pillow hold ignored or duplicated");
                Tick();Roundtrip();
                if(caught){
                    Until(()=>actionStations[option.Site].Script.Int("StationActor")==0,90,"interrupted pillow action");
                    EventRequire(!Target().Finished&&Actor().Int("DeathType")==0&&police.Int("Corpses")==0&&root.Int("Chased")!=0,
                        "Chase did not interrupt the interaction");
                    return;
                }
                Until(()=>Target().Finished&&root.Int("CanMove")==1,90,"pillow resolution");
            }else if(week5){
                EventClass();Tick();
                EventRequire(Actor().Int("Sleepy")!=0,"Afternoon lost sleepy state");
            }
        }else if(kind=="Headache"){
            Until(()=>Actor().Int("SeekingMedicine")!=0,160,"infirmary referral");
            if(args.Contains("cabinet")){
                var bottle=props[282010];
                EventRequire(ClosedMedicineDoor()&&LockedExhibit(bottle.Key)&&FindMeal("MealCabinet")==null,"Cabinet already accessible");
                Until(()=>!ClosedMedicineDoor(),1500,"nurse opening the cabinet");
                EventRequire(people[90].Script.Int("RetrievingMedicine")!=0,"Nurse did not open the door");
                CheckCabinetPickup();
                Roundtrip();
                CheckCabinetPickup();
                Go(At(bottle.Script.Child("transform")));
                Carry("Take",bottle.Key);
                EventRequire(inventory.Int("SedativePoisons")==1&&!OnFloor(bottle)&&FindMeal("MealCabinet")!=null,"Open cabinet pickup failed");
            }
            Until(()=>Actor().Int("SitInInfirmary")!=0,1500,"nurse handoff");
            Until(()=>Target().Arrived&&people[90].Script.Int("RetrievingMedicine")==0,300,"infirmary seat and nurse release");
            if(args.Contains("cabinet"))EventRequire(ClosedMedicineDoor()&&FindMeal("MealCabinet")==null,"Nurse did not relock the cabinet");
        }else Until(()=>Target().Finished,200,"poison resolution");
        if(kind=="Lethal"||drown||pillow){
            EventRequire(Actor().Int("DeathType")== (drown?3:pillow?13:7)&&fallenStudents.Count(s=>s.Id==id)==1,"Missing death or duplicate evidence");
            EventRequire(police.Int("Corpses")==1&&police.ArrayOf("CorpseList")[0]==Actor().Read("Ragdoll"),"Wrong incident registration");
            Roundtrip();
            Tick();
            EventRequire(Target().Finished&&police.Int("Corpses")==1&&FindMeal("BathroomDrown",id)==null,"Save replayed incident");
        }
        if(kind=="Lethal"&&id==11&&!classic){
            EventRequire(people[1].Script.Int("SenpaiWitnessingRivalDie")!=0,"Senpai missed the rooftop incident");
            Until(()=>people[1].Script.Int("WitnessRivalDiePhase")==5&&police.Int("Called")!=0,250,"witness report");
        }
        Console.WriteLine($"Meal verified {Status()} death={Actor().Int("DeathType")} sleepy={Actor().Int("Sleepy")} saved={save}");
    }
}
