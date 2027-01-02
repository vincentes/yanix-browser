using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void WaitForCampusTime(int hour,int minutes,bool retro=false,bool allowDayEnd=false){
        int minute=hour*60+minutes;
        PassTime("Open");
        int[] digits=[minute/60,minute%60/10,minute%10];
        for(int i=1;i<=3;i++){
            if(i!=1)PassTime("Right");
            int Read()=>(int)Number(timetable.ArrayOf("Digits")[i]);
            for(int k=0;k<20&&Read()!=digits[i-1];k++)PassTime(Read()<digits[i-1]?"Up":"Down");
        }
        EventRequire(timetable.Int("TargetTime")==minute,"Time chooser reached "+timetable.Int("TargetTime")+" for "+minute);
        PassTime("A");
        EventRequire(schoolClock.Int("TimeSkip")!=0,"Wait failed to start");
        for(int i=0;i<180&&schoolClock.Int("TimeSkip")!=0&&!dayEnded;i++){
            if(retro)SchoolCabinet("Retro","",150);
            else PassTime("Tick");
        }
        if(dayEnded&&allowDayEnd)return;
        Console.WriteLine($"Waited until {hour}:{minutes:00} with {(retro?"handheld":"clock")}");
        EventRequire(Math.Abs(schoolClock.Num("PresentTime")-minute)<.1f&&schoolClock.Int("TimeSkip")==0&&
            root.Int("CanMove")==1,"Wait did not release player at selected minute");
    }

    public void TestContextActions(string[] args){
        if(args.Contains("gate")){TestGateActions(args);return;}
        if(args.Contains("idol")){TestIdolActions(args);return;}
        bool classic=manager.Int("Eighties")!=0,observe=args.Contains("observe");
        bool retro=args.Contains("retro"),wait=args.Contains("wait")||retro;
        string mode=args.Skip(1).FirstOrDefault(s=>s is not ("--classic" or "save" or "observe" or "wait" or "retro"))??"all";
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        void Tick(){
            if(observe&&(contextAction!=null||poolTrip.Int("Murdering")!=0||fallingObjects.Values.Any(x=>x.Script.Int("InFlight")!=0))){
                var eye=At(root.Child("transform"));
                ObservePlayer(eye.X,eye.Y,eye.Z,Angle(root.Child("transform")),0,0,false,0,false,
                    order.Where(p=>MathF.Abs(p.Position.Y-eye.Y)>2||!nav!.CanWalk(p.Position,eye,true)).Select(p=>p.Id).ToArray());
            }
            Clock(6);AdvanceFrame(.2f);
        }
        void Until(Func<bool> test,int limit,string reason){
            for(int i=0;i<limit&&!test();i++)Tick();
            EventRequire(test(),reason+" at "+schoolClock.Num("HourTime")+" action "+contextAction);
        }
        int visitor=args.Contains("current")?11:23;
        void Start(int id=11,int week=1,int day=3,bool solo=false){
            fuel=1000000;
            Run("DateGlobals","set_Week",null,week);
            Run("DateGlobals","set_Weekday",null,day);
            Run("GameGlobals","set_EightiesTutorial",null,0);
            Run("StudentGlobals","SetStudentPhotographed",null,id,1);
            // A prior campaign result can leave the rival unaccompanied.
            if(!classic)Run("StudentGlobals","SetStudentExpelled",null,10,I(solo));
            Run("ClassGlobals","set_PhysicalGrade",null,1);
            Load("SchoolScene");Clock(30);PrepareRoutes(grid);
        }
        void WaitAt(int hour,int minutes)=>WaitForCampusTime(hour,minutes,retro);
        void Go(Vector3 point){
            int tile=nav!.Nearest(point);
            EventRequire(tile>=0,"No connected tile for "+point);
            var pos=nav.Point(tile);
            Move(pos.X,pos.Y,pos.Z,MathF.Atan2(point.X-pos.X,point.Z-pos.Z),0,0,false,.03f);
            SchoolWitnesses(pos.X,pos.Y,pos.Z,0,order.Where(p=>MathF.Abs(p.Position.Y-pos.Y)>2).Select(p=>p.Id).ToArray());
        }
        void Take(int id){
            Go(At(props[id].Script.Child("transform")));
            Carry("Take",id);
            EventRequire(Equipped==props[id].Script,"Could not equip "+props[id].Name);
        }
        void Lift(){
            Go(At(Heavy.Child("transform")));
            SchoolWeight(true,0,6.166667f);
            for(int i=0;i<66&&LiftingWeight;i++)SchoolWeight(false,.1f,6.166667f);
            EventRequire(root.Read("PickUp")==Heavy&&root.Int("CanMove")==1,"Weight lift failed");
        }
        void Resume(){
            if(!args.Contains("save"))return;
            var before=contextAction;
            var pos=At(root.Child("transform"));
            ResumeWitnessFrame([pos.X,pos.Y,pos.Z,0]);
            EventRequire(before==contextAction&&(before==null||root.Int("CanMove")==0),"Action lost on resume");
        }
        CampusAction? Find(string command,int site=0)=>CurrentCampusActions().FirstOrDefault(a=>a.Key==command&&(site==0||a.Site==site));
        bool Use(CampusAction a)=>JsonSerializer.Deserialize<JsonElement>(CampusActions(a.Key,a.Site,a.Target)).GetProperty("ok").GetBoolean();
        void PressHere(string command,int site=0){
            var action=Find(command,site)??throw new Exception($"No {command}, available {CampusActions("List",0,0)}");
            Go(new(0,0,-65));
            EventRequire(!Use(action),"Remote prompt accepted "+command);
            Go(action.At);
            if(command is "PullBookcase" or "PushBookcase" or "PoolChair"){
                var eye=At(root.Child("transform"));
                SchoolWitnesses(eye.X,eye.Y,eye.Z,0,order.Where(other=>MathF.Abs(other.Position.Y-eye.Y)>2||
                    !nav!.CanWalk(other.Position,eye,true)).Select(o=>o.Id).ToArray());
            }
            EventRequire(Use(action),$"Failed action {command} {notification}");
            EventRequire(!Use(action),"Stale prompt accepted "+command);
            Tick();Resume();
            if(command=="DrainPool")EventRequire(campusDarkness is >0 and <1,"missing pool transition");
            if(command=="RoofPush"){
                Until(()=>people[action.Target].Finished,22,"Push animation never released the body");
                EventRequire(contextAction!=null&&root.Int("CanMove")==0,"Player left before completing gesture");
                Resume();
            }
            Until(()=>contextAction==null,110,"Stuck "+command);
            EventRequire(root.Int("CanMove")==1,"Movement not returned "+command);
        }
        void Incident(int id,int type){
            var p=people[id];
            EventRequire(p.Finished&&p.Script.Int("DeathType")==type&&fallenStudents.Count(a=>a==p)==1&&
                police.Int("Deaths")==1&&police.Int("Corpses")==1&&police.ArrayOf("CorpseList")[0]==p.Script.Read("Ragdoll"),$"Wrong incident for {id} type {p.Script.Int("DeathType")} at {p.Position} list {police.Int("Corpses")}");
            Resume();Tick();
            if(type==6){
                var t=root.Child("transform");
                var at=At(t);
                float[] frame=[at.X,at.Y,at.Z,Angle(t)];
                for(int k=0;k<22;k++)Handling(0,0,.1f,frame);
                EventRequire(people[id].Position.Y<.5f,"Fall stopped at "+people[id].Position);
            }
            EventRequire(people[id].Finished&&police.Int("Deaths")==1&&police.Int("Corpses")==1,"Replayed a completed incident");
        }
        void Letter(int id,int destination){
            void Note(string key)=>SchoolNote(key);
            void Choose(int index){
                Note("A");
                for(int i=1;i<index;i++)Note("Down");
                Note("A");
            }
            Go(At(lockerFinder.Child("transform"))-Vector3.UnitY);
            Note("Find");
            SchoolPhone("Open");
            int columns=directory.Int("Columns");
            for(int i=0;i<(id-1)/columns;i++)SchoolPhone("Down");
            for(int i=0;i<(id-1)%columns;i++)SchoolPhone("Right");
            SchoolPhone("A");SchoolPhone("A");
            TickLockerFinder(.1f);
            EventRequire(selectedLocker.Read("Student")==people[id].Script,"Wrong locker");
            Go(At(selectedLocker.Child("transform"))-Vector3.UnitY);
            if(id==manager.Int("RivalID")&&mode!="roofnote"){
                if(classic)police.Child("EndOfDay")["LearnedAboutPhotographer"]=1;
                else {
                    var info=police.Child("EndOfDay").ArrayOf("LearnedRival1Info");
                    info[1]=info[2]=1;
                }
            }
            Note("Compose");
            int subject=id==manager.Int("RivalID")?10:people[id].Script.Int("Persona") switch{
                1=>1,2=>2,3=>3,4=>1,5=>7,6=>5,10=>6,12=>7,13=>3,15=>3,16=>7,17=>4,_=>8};
            Choose(subject);Note("Down");Choose(destination);Note("Down");Choose(args.Contains("later")?5:wait&&destination!=7?3:1);Note("X");
            EventRequire(selectedLocker.Int("NoteLeft")==1&&selectedLocker.Int("Success")==1,"Note failed "+id);
            if(wait){
                WaitAt(7,destination==7?4:id==11?33:32);
                // At 7:04 the visitor is still walking to the fountain.
                EventRequire(people[id].Script.Int("Meeting")!=0&&(destination==7||people[id].Script.Num("MeetTimer")>0),
                    "Wait skipped meeting for "+id);
            }
            Until(()=>people[id].Script.Num("MeetTimer")>1,args.Contains("later")?6400:2400,"No meeting for "+id);
            Console.WriteLine($"Note accepted by {id} at {people[id].Position}, destination {destination}");
        }
        int checkedCases=0;
        void Case(string name,Action test){
            if(mode!="all"&&mode!=name)return;
            Console.WriteLine("Checking "+name);
            test();
            if(name!="witness")EventRequire(contextAction==null&&root.Int("CanMove")==1&&
                campusPose==null&&root.Int("Attacking")==0,"Player remained locked "+name);
            checkedCases++;
            Console.WriteLine("Passed "+name);
        }
        if(mode=="roofnote")Case("roofnote",()=>{
            PrepareRoofMeeting(classic);
            EventRequire(Find("RoofNote")==null,"Early note prompt");
            Letter(11,9);
            PressHere("RoofPush");Incident(11,6);
            TestRoofNote(args);
        });
        Case("roof",()=>{
            Start(21);Letter(21,9);
            EventRequire(Find("FountainDrown")==null&&Find("FanCover")==null,"Wrong rooftop options");
            PressHere("RoofPush");Incident(21,6);
            EventRequire(police.Int("SuicideID")==21,"No roof report");
            if(lesson.Int("LanguageGrade")+lesson.Int("LanguageBonus")==0)
                EventRequire(RoofShoePairs.Single().Int("id")==21&&Find("RoofNote")==null,"Missing shoes or unearned note");
        });
        Case("clean",()=>{
            Start();
            EventClass();EventClass();
            if(wait){
                WaitAt(15,34);
                EventRequire(Find("RoofPush")!=null,"Wait skipped cleaning");
            }
            Until(()=>Find("RoofPush")!=null,1500,"No roof cleaner");
            var cleaner=Find("RoofPush")!.Target;
            EventRequire(people[cleaner].Script.Int("CleaningRole")==5,"Wrong cleaning role");
            Console.WriteLine($"Rooftop reached by {cleaner} at {people[cleaner].Position}");
            manager["RoofFenceUp"]=1;
            EventRequire(Find("RoofPush")==null,"Fence ignored");
            manager["RoofFenceUp"]=0;
            PressHere("RoofPush");Incident(cleaner,6);
        });
        Case("fountain",()=>{
            Start(visitor,solo:visitor==11);Letter(visitor,7);
            EventRequire(Find("RoofPush")==null,"Wrong fountain options");
            PressHere("FountainDrown");Incident(visitor,3);
            EventRequire(police.Int("DrownVictims")==1&&Find("DrainPool")==null,"Fountain mistaken for pool");
        });
        Case("fan",()=>{
            Start(solo:true);Letter(11,9);
            EventRequire(Find("FanCover")==null,"Fan without tool");
            Take(278513);
            EventRequire(Find("RoofPush")==null,"Armed push");
            if(classic){EventRequire(Find("FanCover")==null,"Modern fan in 1989");return;}
            PressHere("FanCover");Incident(11,8);
            EventRequire(people[11].Script.Child("Ragdoll").Int("Decapitated")==1&&Find("FanCover")==null,"Fan unfinished");
        });
        if(!classic&&observe)Case("witness",()=>{
            Start();Letter(11,9);Take(278513);
            var fan=Find("FanCover")??throw new Exception("Fan unavailable with companion");
            Go(fan.At);
            EventRequire(Use(fan),"Fan prompt failed with companion");
            Until(()=>people[10].Script.Int("WitnessedMurder")!=0,100,"Companion failed to intervene");
            Until(()=>root.Int("Chased")!=0||manager.Int("Stop")!=0,45,"Witness did not start pursuit");
        });
        Case("weight",()=>{
            Start(visitor,solo:visitor==11);Letter(visitor,8);
            Lift();
            EventRequire(Find("DropWeight",EastDrop)==null,"East edge exposed");
            PressHere("DropWeight",NorthDrop);
            Until(()=>FreeWeight&&Heavy.Child("Prompt").Int("enabled")==1,25,"Weight did not land");
            EventRequire(Vector3.Distance(At(Heavy.Child("transform")),people[visitor].Position)<.7f,"Weight prompt and dropped prop separated");
            Incident(visitor,10);
            Lift();
            EventRequire(Find("DropWeight",NorthDrop)!=null,"Recovered weight cannot be used");
        });
        Case("air",()=>{
            Start(visitor,solo:visitor==11);Letter(visitor,10);
            EventRequire(Find("DropAirUnit")==null,"No wrench required");
            Take(278707);
            PressHere("DropAirUnit");Incident(visitor,10);
            EventRequire(Find("DropAirUnit")==null,"Air unit usable twice");
            Lift();EventRequire(Find("DropWeight",EastDrop)!=null,"East drop point not exposed");
            PressHere("DropWeight",EastDrop);
            Until(()=>FreeWeight&&Heavy.Child("Prompt").Int("enabled")==1,25,"East weight did not land");
            EventRequire(police.Int("Deaths")==1,"Fallen student struck twice");
        });
        Case("rope",()=>{
            Start();
            EventRequire(Find("CutRope")==null,"No blade required");
            if(wait)WaitAt(7,16);
            Take(277223);
            var p=people[29];
            if(wait)EventRequire(manager.Int("DramaPhase")==2&&p.Arrived,"Wait skipped rehearsal");
            Until(()=>manager.Int("DramaPhase")==2&&p.Arrived&&Vector3.Distance(p.Position,new(43.85f,1.375f,72))<.6f,
                2200,"No stage rehearsal");
            Console.WriteLine($"Stage reached by {p.Id} at {p.Position}");
            PressHere("CutRope");
            if(wait)WaitAt(7,17);
            Until(()=>people[29].Finished,20,"Sandbag missed");Incident(29,10);
        });
        Case("late",()=>{
            Start();EventClass();EventClass();
            var p=people[29];
            if(wait)WaitAt(16,10);
            Until(()=>p.Current.Action=="Club"&&manager.Int("DramaPhase")==2&&p.Arrived,4300,"After-school rehearsal never started");
            EventRequire(Vector3.Distance(p.Position,new(43.85f,1.375f,72))<.6f,"After-school stage mark unavailable");
            Until(()=>manager.Int("DramaPhase")==3,2100,"No backstage transition");
            Until(()=>manager.Int("DramaPhase")==2,2400,"Rehearsal did not repeat");
        });
        Case("miss",()=>{
            Start();
            Take(277223);
            PressHere("CutRope");
            Until(()=>fallingObjects.Values.All(a=>a.Script.Int("InFlight")==0),25,"Sandbag never landed");
            EventRequire(Find("CutRope")==null&&police.Int("Corpses")==0&&police.Int("Deaths")==0,"Empty stage registered a hit");
        });
        Case("dodge",()=>{
            Start();EventClass();EventClass();
            Take(277223);
            // Controlled collision test for the protected actor.
            var bag=fallingObjects[275476].Script;
            var p=people[1];
            var at=At(bag.Child("transform"));
            p.Position=new(at.X,1.375f,at.Z);p.Paused=true;
            PressHere("CutRope");
            Until(()=>people[1].Script.Int("Dodging")!=0,20,"Protected actor did not react");
            people[1].Paused=false;
            Until(()=>people[1].Script.Int("Dodging")==0,20,"Dodge did not end");
            EventRequire(!people[1].Finished&&police.Int("Deaths")==0&&
                people[1].Script.Child("Pathfinding").Int("canMove")==1,"Dodge left actor frozen");
        });
        Case("shelf",()=>{
            Start(13,classic?3:1);
            PressHere("PullBookcase");
            if(wait)WaitAt(7,10);
            var p=people[classic?13:4];
            if(classic){
                Until(()=>p.Current.Action=="Patrol"&&p.Arrived&&p.Waypoint==1,2000,"No reader at the shelf");
                Console.WriteLine($"Library reached by {p.Id} at {p.Position}");
            }else{
                Until(()=>p.Current.Action=="Read"&&p.Arrived,1600,"Reader did not reach library");
                var push=Find("PushBookcase")!;
                Go(push.At);
                EventRequire(SeesPlayer(p)&&!Use(push)&&root.Int("CanMove")==1,"Bookcase moved while watched");
                Go(new(-28.25f,4,11.25f));
                var pos=At(root.Child("transform"));
                SchoolWitnesses(pos.X,pos.Y,pos.Z,0,order.Where(o=>!nav!.CanWalk(o.Position,pos,true)).Select(o=>o.Id).ToArray());
                Giggle(pos.X,pos.Y,pos.Z,1);
                EventRequire(HearingBusy(p),"Reader did not investigate");
                for(int j=0;j<32&&root.Int("Laughing")!=0;j++)LaughStep(false,.1f);
                Go(new(-19,4,14));
                Until(()=>p.Script.Int("InvestigationPhase")==2,110,"Reader did not approach shelf");
            }
            PressHere("PushBookcase");Incident(p.Id,10);
            EventRequire(Find("PullBookcase")==null&&Find("PushBookcase")==null,"Bookcase reusable");
        });
        if(classic)Case("chair",()=>{
            TestMealActions(args.Contains("save")?["mealactions","week5","--classic","save"]:["mealactions","week5","--classic"]);
            EventRequire(Find("PoolChair")==null,"Premature chair");
            if(wait){
                WaitAt(16,15);
                EventRequire(Find("PoolChair")!=null,"Wait skipped chair");
            }
            Until(()=>Find("PoolChair")!=null,5300,"No sleeping chair");
            PressHere("PoolChair");Incident(15,3);
            EventRequire(!VisibleBody(people[15].Script.Child("Ragdoll")),"Chair body exposed underwater");
            PressHere("DrainPool");
            EventRequire(Find("DrainPool")==null&&VisibleBody(people[15].Script.Child("Ragdoll")),"Pool recovery failed");
        });
        else Case("pool",()=>{
            Start(11,1,4,solo:true);
            EventRequire(!people.ContainsKey(10)&&poolTrip.Int("enabled")!=0,"Solo event unavailable");
            EventClass();
            Go(At(PoolMark(1))+Vector3.UnitZ*4);
            if(wait){
                WaitAt(13,10);
                EventRequire(poolTrip.Int("Phase")==6,"Wait skipped pool");
            }
            Until(()=>poolTrip.Int("Phase")==6,5800,"No sleeping pool event");
            EventRequire(!CanStartPool&&StartPool()=="null","Pool accepted without weight");
            Until(()=>poolTrip.Num("Timer")>.5f,15,"Missing sleep timer");
            Resume();
            EventRequire(poolTrip.Int("Phase")==6&&people[11].Script.Int("Blind")!=0,"Sleep did not resume");
            Lift();Go(At(PoolMark(1)));Tick();
            EventRequire(CanStartPool&&StartPool()=="null","Pool accepted far from spot");
            Go(At(PoolMark(2)));StartPool();
            EventRequire(poolTrip.Int("Murdering")!=0&&root.Int("CanMove")==0,"Pool action failed");
            Tick();Resume();
            EventRequire(poolTrip.Int("Murdering")!=0&&root.Int("CanMove")==0,"Player moved during pool event");
            Until(()=>poolTrip.Int("Murdering")==0,180,"Pool event did not complete");
            EventRequire(poolTrip.Int("OsanaDrowned")!=0&&root.Int("CanMove")==1&&
                police.Child("EndOfDay").Int("PoolEvent")!=0,"Pool action interrupted");
            EventRequire(!VisibleBody(people[11].Script.Child("Ragdoll")),"Pool body exposed underwater");
            PressHere("DrainPool");
            EventRequire(poolTrip.Int("OsanaDrowned")==0&&Find("DrainPool")==null&&
                VisibleBody(people[11].Script.Child("Ragdoll")),"Recovery did not finish");
            Incident(11,3);
        });
        EventRequire(checkedCases>0,"Unknown or unavailable context action "+mode);
        Console.WriteLine($"Passed {checkedCases} context checks {(classic?"1989":"modern")}");
    }
}
