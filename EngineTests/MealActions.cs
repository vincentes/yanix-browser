using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void TestHeadacheBench(){
        foreach(int material in new[]{13,14}){
            var item=props.Values.Single(p=>p.Type=="CraftableItemScript"&&p.Script.Int("ID")==material);
            var pos=nav!.Point(nav.Nearest(At(item.Script.Child("transform"))));
            Move(pos.X,pos.Y,pos.Z,0,0,0,false,.03f);
            Carry("Take",item.Key);
        }
        float[] pose=[26,4,-9.42f,0];
        JsonElement Step(string input)=>JsonSerializer.Deserialize<JsonElement>(SchoolWorkbench(input,.05f,pose,[]));
        var frame=Step("");
        for(int i=0;i<30&&!frame.GetProperty("show").GetBoolean();i++)frame=Step("A");
        EventRequire(frame.GetProperty("show").GetBoolean(),"Missing workbench");
        foreach(string button in new[]{"","Down","Down","A","Down","A","X"}){Step(button);frame=Step("");}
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
                ReactionFrame(.2f,[pos.X,pos.Y,pos.Z,Angle(t),0,0,0,0,0],order.Where(s=>MathF.Abs(s.Position.Y-pos.Y)>2).Select(s=>s.Id).ToArray());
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
            SchoolWitnesses(pos.X,pos.Y,pos.Z,0,order.Where(s=>MathF.Abs(s.Position.Y-pos.Y)>2).Select(s=>s.Id).ToArray());
        }
        void Roundtrip(){
            if(!save)return;
            var pos=At(root.Child("transform"));
            string snapshot=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,
                JsonSerializer.Serialize(new float[]{pos.X,pos.Y,pos.Z,0,0,3,0,1})))!;
            var before=mealMotion;
            for(int i=0;i<6;i++)Tick();
            SchoolResume(1,snapshot);
            EventRequire(before==mealMotion,"Save lost the player gesture");
        }
        if(week4||week5||kind is "Lethal" or "Headache"){
            fuel=600000;
            if(week4||week5){Run("DateGlobals","set_Week",null,week4?4:5);Run("DateGlobals","set_Weekday",null,1);}
            if(kind is "Lethal" or "Headache")Run("ClassGlobals","set_ChemistryGrade",null,kind=="Lethal"?1:2);
            Load("SchoolScene");Clock(30);
        }
        PrepareRoutes(grid);
        int id=manager.Int("RivalID");
        Resident Target()=>people[id];
        Slot Actor()=>Target().Script;
        string Status()=>$"{id} {Target().Current.Action} at {Target().Position}, reaction {Actor().Int("MealReaction")}, motion {Actor().Child("CharacterAnimation").Read("clip")}";
        EventRequire(inventory.Int(stock)==0&&FindMeal(key,id)==null,"Unowned supply available");
        if(kind=="Lethal"){
            var lab=FindMeal("MealLab")??throw new Exception("Missing Chemistry pickup");
            EventRequire(!Use(lab.Key,lab.Site,0),"Remote pickup succeeded");
            Go(lab.At);
            EventRequire(Use(lab.Key,lab.Site,0)&&!Use(lab.Key,lab.Site,0),"Lab pickup count");
            Roundtrip();
            EventRequire(FindMeal("MealLab")==null,"Lab supply respawned");
        }else if(kind=="Headache"){
            TestHeadacheBench();
        }else{
            if(manager.Int("MissionMode")==0)EventRequire(FindMeal("MealLab")==null,"Lab available without Chemistry");
            var item=props[kind=="Emetic"?281834:282010];
            Go(At(item.Script.Child("transform")));
            Carry("Take",item.Key);Carry("Take",item.Key);
        }
        EventRequire(inventory.Int(stock)==1,"Pickup failed "+stock);
        Console.WriteLine($"Meal {kind} acquired in {(classic?1989:2026)}, week {manager.Int("Week")}");
        if(!tray&&!week4){
            if(classic){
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
                EventRequire(Use(option.Key,option.Site,id)&&!Use(option.Key,option.Site,id),"Pillow hold ignored or duplicated");
                Tick();Roundtrip();
                Until(()=>Target().Finished&&root.Int("CanMove")==1,90,"pillow resolution");
            }else if(week5){
                EventClass();Tick();
                EventRequire(Actor().Int("Sleepy")!=0,"Afternoon lost sleepy state");
            }
        }else if(kind=="Headache"){
            Until(()=>Actor().Int("SeekingMedicine")!=0,160,"infirmary referral");
            Until(()=>Actor().Int("SitInInfirmary")!=0,1500,"nurse handoff");
            Until(()=>Target().Arrived&&people[90].Script.Int("RetrievingMedicine")==0,300,"infirmary seat and nurse release");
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
