using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void SchoolSleuthTest(string[] args){
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        bool grudge=args.Contains("grudge"),tenth=args.Contains("tenth");
        bool fresh=args[1]=="fresh";
        float mood=fresh?1:float.Parse(args[1])/100;
        fuel=1200000;
        Run("DateGlobals","set_Week",null,tenth?10:1);
        Run("DateGlobals","set_Weekday",null,3);
        Run("GameGlobals","set_EightiesTutorial",null,0);
        if(!fresh){
            Run("SchoolGlobals","set_SchoolAtmosphereSet",null,1);
            Run("SchoolGlobals","set_SchoolAtmosphere",null,mood);
        }
        if(grudge)Run("StudentGlobals","SetStudentGrudge",null,57,1);
        Load("SchoolScene");Clock(30);PrepareRoutes(grid);
        bool classic=manager.Int("Eighties")!=0;
        Resident P()=>people[57];
        Slot S()=>P().Script;
        int Phase()=>manager.Int("SleuthPhase");
        string Clip(int id=57)=>people[id].Script.Child("CharacterAnimation").Read("clip") as string??"";
        void Step(int count=1){for(int i=0;i<count;i++){Clock(6);AdvanceFrame(.2f);}}
        void Hour(float hour){schoolClock["HourTime"]=hour;schoolClock["PresentTime"]=hour*60;}
        JsonElement Cast()=>JsonSerializer.Deserialize<JsonElement>(SchoolEvents()).GetProperty("cast")
            .EnumerateArray().Single(e=>e.GetProperty("id").GetInt32()==57);
        void Resume(){
            var actor=S();string clip=Clip();
            int phase=Phase(),id=actor.Int("SleuthID");
            float cursor=actor.Child("CharacterAnimation").Child(clip).Num("time");
            float timer=manager.Num("SleuthTimer");
            var view=JsonSerializer.Serialize(new float[]{4,0,-31,0,0,3,0,1});
            var save=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,view))!;
            SchoolResume(1,save);RefreshSchoolGrid(grid);
            EventRequire(Phase()==phase&&S().Int("SleuthID")==id&&Clip()==clip&&
                Math.Abs(S().Child("CharacterAnimation").Child(clip).Num("time")-cursor)<.001f&&
                Math.Abs(timer-manager.Num("SleuthTimer"))<.001f,"Save lost a watch target or animation timer");
        }
        bool active=mood<=.8f||grudge||classic&&tenth;
        EventRequire(Math.Abs(manager.Num("Atmosphere")-mood)<.001f&&Math.Abs(S().Num("Paranoia")-(2-mood))<.001f,
            "Incorrect starting atmosphere or paranoia");
        EventRequire(S().Int("Sleuthing")==I(active),"Incorrect sleuth activation");
        EventRequire(people[56].Script.Int("Sleuthing")==I(!classic&&mood<=.8f),"Club leader exception ignored");
        Console.WriteLine($"Mood {mood}, range {S().Num("VisionDistance")}, photography phase {Phase()}, role {P().Plan[2].Action}");
        if(!active){
            if(mood<=.9f)EventRequire(S().Read("CameraAnims")==S().Read("HeroAnims")&&S().Read("WalkAnim") as string==S().Read("ParanoidWalkAnim") as string,"Missed caution at 90 percent");
            if(args.Contains("decision"))return;
            if(classic){
                var writer=people[37];
                var report=writer.Script;
                bool office=false,outside=false,returned=false;
                for(int i=0;i<3400&&!returned;i++){
                    Step();
                    if(!writer.Arrived||writer.Phase!=2)continue;
                    if(Clip(37).Contains("onComputer")){
                        office=true;
                        returned=outside;
                    }
                    if(Clip(37).Contains("thinking")&&writer.Position.Y<1)outside=true;
                }
                Console.WriteLine($"Newspaper office={office}, field={outside}, returned={returned}, final {writer.Position} {Clip(37)}");
                EventRequire(office&&outside&&returned,"Newspaper patrol failed to return to the office");
            }else{
                for(int i=0;i<1600&&!Clip().Contains("carefreeTalk");i++)Step();
                EventRequire(Cast().GetProperty("clubSeat").GetBoolean()&&S().Num("SpeechAge")>0&&Clip().Contains("carefreeTalk"),"Normal seated club meeting missing");
            }
            return;
        }
        EventRequire(S().Int("Phoneless")==0&&S().Int("Indoors")==1&&
            Math.Abs(S().Child("Countdown").Num("Speed")-.075f)<.00001f,"Camera or shoe state not initialized");
        EventRequire((S().Read("SmartPhone")==S().Read("RetroCamera"))==classic,"Camera model disagrees with era");
        if(args.Contains("photo")){TestWitnessPhoto(args);return;}
        if(args.Contains("decision"))return;
        if(grudge){
            EventRequire(P().Plan[2].Action=="Stalk"&&P().Plan[4].Action=="Stalk"&&P().Plan[7].Action=="Stalk","Grudge still uses normal timetable");
            for(int i=0;i<520&&!P().Arrived;i++)Step();
            var player=root.Child("transform");
            EventRequire(P().Arrived&&P().Destination==player&&Clip().Contains("sleuthIdle"),"Did not watch player");
            if(args.Contains("save")){Resume();player=root.Child("transform");}
            player["position"]=Values(P().Position+Vector3.UnitX);
            Step(2);
            EventRequire(S().Int("StalkerFleeing")==1&&manager.ArrayOf("FleeSpots").Contains(P().Destination)&&P().Pose==2,"Did not retreat from player");
            player["position"]=Values(P().Position+Vector3.UnitX*23);
            Step(2);
            EventRequire(S().Int("StalkerFleeing")==0&&P().Destination==player,"Did not reacquire player");
            return;
        }
        if(classic&&tenth){
            EventRequire(people[2].Script.Int("Sleuthing")==1&&P().Plan[2].Action=="Guard"&&P().Plan[7].Action=="Guard"&&P().Plan[2].Until==8.25f,"Week 10 assignments missing");
            Step(300);
            if(args.Contains("save"))Resume();
            var rival=people[20];var guard=P();
            EventRequire(Math.Abs(Vector3.Distance(At(guard.Destination!),rival.Position)-5f)<.34f,"Guard did not track rotated offset");
            rival.Position=new(12,0,44);rival.Transform["position"]=Values(rival.Position);
            TickSleuth(guard,.2f);
            EventRequire(S().Child("Pathfinding").Int("canMove")==0&&Clip().Contains("Wait"),"Guard entered a private room");
            rival.Position=new(12,0,34);rival.Transform["position"]=Values(rival.Position);
            TickSleuth(guard,.2f);
            EventRequire(S().Child("Pathfinding").Int("canMove")==1,"Guard never resumed");
            return;
        }
        EventRequire(P().Plan[2].Action=="Sleuth"&&P().Plan[4].Action=="Sleuth"&&P().Plan[7].Action=="Sleuth","Sleuth assignments missing");
        if(classic)EventRequire(Phase()==3&&people[37].Script.Int("Sleuthing")==1,"No 1989 newspaper patrol");
        bool first=false,second=false,scan=false,advanced=false,restored=false;
        int target=0;
        for(int i=0;i<2800&&!advanced;i++){
            Step();
            if(Phase()<3&&Clip().Contains("sleuthTalk")&&P().Arrived&&P().Destination==S().Read("CurrentDestination")){
                if(Phase()==1)first=true;
                if(Phase()==2)second=true;
                EventRequire(S().Num("SpeechAge")>0&&S().Child("SmartPhone").Int("active")==0,"Phone still held during a meeting");
                if(!restored&&args.Contains("group-save")&&Phase()==2){Resume();restored=true;}
                if(args.Contains("alarm")){
                    S()["Alarm"]=100f;fuel=600000;CheckReactionAlarm(P());
                    EventRequire(S().Int("Alarmed")==1,"Group ignored alarm");
                    Step();
                    EventRequire(S().Int("SleuthMotion")==0,"Group gesture persisted through alarm");
                    return;
                }
            }
            if(!scan&&Phase()==3&&Clip().Contains("sleuthScan")&&P().Arrived){
                scan=true;
                target=S().Int("SleuthID");
                EventRequire(Cast().GetProperty("phone").GetProperty("retro").GetBoolean()==classic,"Missing camera in scanning pose");
                if(args.Contains("save")){Step(4);Resume();restored=true;}
            }
            if(scan&&target!=S().Int("SleuthID"))advanced=true;
        }
        Console.WriteLine($"First meeting {first}, second {second}, scan {scan}, target {target} -> {S().Int("SleuthID")}");
        EventRequire((classic||first&&second)&&scan&&advanced,"Missing photography stage");
        EventRequire(!args.Any(o=>o.EndsWith("save"))||restored,"Restore was not exercised");
        if(args.Contains("room")){
            var destination=P().Destination!;
            destination["position"]=Vec(24,1,-33);
            S()["LockerRoomCheckTimer"]=4.99f;
            TickSleuth(P(),.2f);
            EventRequire(P().Destination!=destination,"Did not release a private target");
        }
        if(args.Contains("class")){
            Hour(8.5f);Step();
            EventRequire(P().Current.Action=="Sit"&&S().Child("SmartPhone").Int("active")==0&&SleuthPhone(P())==null,"Camera leaked into class");
            Hour(13.1f);Step();
            EventRequire(P().Current.Action=="Sleuth"&&P().Destination==S().Read("SleuthTarget"),"Lunch target not reacquired");
            Hour(16.3f);Step();
            Hour(16.76f);Step();
            EventRequire(Phase()==4&&P().Destination==manager.Child("Clubs").ArrayOf("List")[57],"Did not return to club at 16:45");
        }
    }
}
