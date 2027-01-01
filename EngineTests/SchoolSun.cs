using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void SchoolPoolRoutineTest(string[] args){
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        fuel=600000;
        int day=int.Parse(args[1]);
        int week=args.Contains("--classic")?5:1;
        Run("DateGlobals","set_Week",null,week);
        Run("DateGlobals","set_Weekday",null,day);
        Run("GameGlobals","set_EightiesTutorial",null,0);
        Load("SchoolScene"); Clock(30);PrepareRoutes(grid);
        bool classic=manager.Int("Eighties")!=0;
        int[] ids=classic?[15]:[81,82,83,84,85];
        bool target=args.Contains("target"),witness=args.Contains("witness");
        if(!classic){
            if(target)manager["VictimID"]=10;
            if(witness)foreach(int id in ids){
                people[id].Script["LunchRivalWitness"]=1;
                people[id].Script["LunchRivalWitnessSpot"]=manager.ArrayOf("LunchRivalWitnessSpots")[id-81];
            }
            EventClass();
        }
        if(args.Contains("sleep"))people[ids[0]].Script["Sleepy"]=1;
        if(args.Contains("return")){
            var member=people[ids[0]];
            var actor=member.Script;
            // The sign tells StudentManager to cancel a morning schedule.
            var block=(Slot)actor.ArrayOf("ScheduleBlocks")[2]!;
            block["action"]=block["destination"]="Sunbathe";
            fuel=600000;Run("StudentScript","GetDestinations",actor);
            member.Plan=Schedule(actor);
        }
        var stages=new HashSet<(int,int)>();
        bool left=false,restored=false,checkedFx=false;
        int MaxPhase(Resident p)=>p.Script.Int("SunbathePhase");
        JsonElement View()=>JsonSerializer.Deserialize<JsonElement>(SchoolEvents());
        JsonElement Entry(int id)=>View().GetProperty("cast").EnumerateArray().Single(p=>p.GetProperty("id").GetInt32()==id);
        for(int i=0;i<5800;i++){
            Clock(6);AdvanceFrame(.2f);
            if(!classic&&witness){
                if(!ids.All(id=>people[id].Current.Action=="SitAndEatBento"))continue;
                foreach(int id in ids){
                    var p=people[id];
                    EventRequire(p.Current.Place=="LunchRivalWitnessSpot"&&p.Destination==p.Script.Read("LunchRivalWitnessSpot"),
                        "Lunch witness left assigned seat for pool");
                }
                return;
            }
            if(!classic&&i==27&&target&&day!=4){
                foreach(int id in ids){
                    var p=people[id];
                    Console.WriteLine($"Conditional schedule id={id} witness={witness} target={target} action={p.Current.Action}");
                    EventRequire(p.Current.Action=="Patrol","Lunch substitution ignored the target");
                }
                return;
            }
            if(left&&ids.All(id=>!PoolRegular(people[id].Script)))break;
            if(left)continue;
            foreach(int id in ids){
                var p=people[id];var actor=p.Script;
                int phase=MaxPhase(p);
                if(phase==0||!stages.Add((id,phase)))continue;
                Console.WriteLine($"Student {id} phase {phase} at {p.Position} wear {actor.Int("Schoolwear")} / {actor.Child("CharacterAnimation").Read("clip")}");
                EventRequire(p.Current.Action=="Sunbathe","Unexpected schedule");
                if(phase==1){
                    EventRequire(Vector3.Distance(p.Position,At(PoolLocker(actor)!))<.5f,"Wrong private locker");
                    var effects=View().GetProperty("pool").GetProperty("effects").EnumerateArray();
                    EventRequire(effects.Any(row=>row.GetProperty("steam").GetBoolean()),"No changing effect");
                    checkedFx=true;
                }
                if(phase==2){
                    EventRequire(actor.Int("Schoolwear")==2&&actor.Read("CurrentDestination")==manager.ArrayOf("SunbatheSpots")[id],"Wrong chair assignment");
                    var outfit=Entry(id).GetProperty("pool");
                    EventRequire(outfit.GetProperty("swim").GetBoolean(),"Wrong outfit");
                    if(!classic)EventRequire(outfit.GetProperty("pattern").GetInt32()==id-80,"Missing individual texture");
                }
            }
            if(!ids.All(id=>MaxPhase(people[id])==3))continue;
            for(int j=0;j<6;j++)AdvanceFrame(.2f);
            foreach(int id in ids){
                var p=people[id];var actor=p.Script;
                var spot=(Slot)manager.ArrayOf("SunbatheSpots")[id]!;
                EventRequire(Vector3.Distance(p.Position,At(spot))<.35f,"Arrived on the wrong chair");
                string clip=actor.Int("Sleepy")==0?"f02_sunbatheLoop_00":"f02_sunbatheSleep_00";
                EventRequire(Entry(id).GetProperty("clip").GetString()==clip,"Wrong gesture on arrival");
            }
            if(args.Contains("resume")){
                var saved=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[-30,4,76,0,0,3,0,1]"))!;
                SchoolResume(1,saved);RefreshSchoolGrid(grid);
                AdvanceFrame(.1f);
                EventRequire(ids.All(id=>people[id].Script.Int("PoolRoutine")==1&&Entry(id).GetProperty("pool").GetProperty("swim").GetBoolean()),"Save lost coordinates or clothing");
                restored=true;
            }
            if(args.Contains("return")){
                var p=people[ids[0]];var actor=p.Script;
                fuel=600000;Run("StudentManagerScript","ForgetAboutSunbathing",manager,p.Id);
                EventRequire(actor.Int("MustChangeClothing")!=0&&actor.Read("CurrentDestination")==PoolLocker(actor),"StudentManager did not redirect");
                actor["PoolReturn"]=1;p.Phase=actor.Int("Phase");p.Plan=Schedule(actor);
                p.Wait=p.Next=0;p.Arrived=false;p.Path=[];
                ids=[ids[0]];
            }else if(args.Contains("class")){
                EventClass();AdvanceFrame(.1f);
                EventRequire(ids.All(id=>people[id].Script.Int("Schoolwear")==1&&!PoolRegular(people[id].Script)),"Class skipped with summer clothing");
                return;
            }else{
                float next=classic?8.01f:13.38f;
                schoolClock["HourTime"]=next;schoolClock["PresentTime"]=next*60;
            }
            left=true;
        }
        EventRequire(left&&checkedFx&&restored==args.Contains("resume"),"Students did not finish their pool routine");
        foreach(int id in ids){
            var p=people[id];var actor=p.Script;
            EventRequire(!PoolRegular(actor)&&actor.Int("MustChangeClothing")==0&&actor.Int("Schoolwear")==1&&actor.Int("Blind")==0,"Pool return failed");
            EventRequire(actor.Int("ChangeClothingPhase")==3&&p.Current.Action=="Sit","Missed class after changing");
        }
    }
}
