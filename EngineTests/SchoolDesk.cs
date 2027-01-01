using System.Numerics;
using System.Text.Json;
sealed partial class Player
{
    public void SchoolDeskTest(string[] args){
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        int id=int.Parse(args[1]);
        fuel=1200000;
        Run("DateGlobals","set_Week",null,args.Contains("second")?2:1);
        Run("DateGlobals","set_Weekday",null,3);
        Run("GameGlobals","set_EightiesTutorial",null,0);
        if(id==10){
            Run("GameGlobals","set_ReputationsInitialized",null,1);
            Run("StudentGlobals","SetStudentReputation",null,id,-50);
        }
        Load("SchoolScene");Clock(30);
        bool classic=manager.Int("Eighties")!=0;
        var reps=manager.ArrayOf("StudentReps");
        if(args.Contains("slander")){
            reps[id]=-33f;
            Conversations.Strategy(this,SchoolData.GetProperty(classic?"old_topics":"topics"),id,-35);
            EventRequire(Number(reps[id])< -33.33333,"The actual conversation did not lower reputation");
            fuel=1000000;
            Run("StudentManagerScript","SaveReps",manager);
            Run("DateGlobals","set_Weekday",null,4);
            Load("SchoolScene");Clock(30);
            reps=manager.ArrayOf("StudentReps");
        }else if(id!=0)reps[id]=args.Contains("threshold")?-33f:-50f;
        if(args.Contains("excluded"))foreach(int skip in new[]{1,10,11,56,76,81,86,91})reps[skip]=-95f;
        if(args.Contains("task")){
            StartTasks();
            manager.Child("TaskManager").ArrayOf("TaskStatus")[36]=3;
        }
        if(args.Contains("absent"))manager["Bullies"]=0;
        PrepareRoutes(grid);
        var ids=Enumerable.Range(81,5).ToArray();
        int expected=args.Contains("threshold")||args.Contains("task")||args.Contains("absent")&&!classic||
            !classic&&id is 10 or 11?0:id;
        Console.WriteLine($"Target {manager.Int("VictimID")} count {manager.Int("Bullies")} group {At(manager.Child("BullyGroup"))}");
        EventRequire(manager.Int("Bully")==I(expected>0)&&manager.Int("VictimID")==expected,"Wrong reputation decision");
        if(expected!=0){
            var student=people[expected];
            var seat=At(student.Script.Child("Seat"));
            Console.WriteLine($"Student {expected} at {seat}, route {student.Plan[2].Action} / {student.Plan[4].Action} / {student.Plan[7].Action}");
            EventRequire(student.Script.Int("Bullied")==1&&student.Script.Int("BusyAtLunch")==1,"Target not marked busy");
            EventRequire(student.Script.Int("Rival")==1||student.Plan[2].Action=="Shamed","Morning did not change");
            EventRequire(Vector3.Distance(At(manager.Child("BullyGroup")),seat)<.34f,"Group far from seat");
            EventRequire((Angle(manager.Child("BullyGroup"))<0)==(seat.X>0),"Wrong side of desk");
            if(!classic)foreach(int n in ids){
                var at=At(people[n].Plan[2].Target!);
                EventRequire(Vector3.Distance(seat,at)<1.2f,"Late desk movement did not move markers");
            }
        }
        void Step(){Clock(6);AdvanceFrame(.2f);}
        JsonElement View()=>JsonSerializer.Deserialize<JsonElement>(SchoolEvents());
        void Resume(){
            var before=View().GetProperty("graffiti").GetRawText();
            var prior=people[81].Script;
            var clip=prior.Child("CharacterAnimation").Read("clip") as string;
            float cursor=prior.Child("CharacterAnimation").Child(clip!).Num("time");
            int phase=prior.Int("BullyPhase");
            var saved=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[10,0,-32,0,0,3,0,1]"))!;
            SchoolResume(1,saved);RefreshSchoolGrid(grid);
            var live=people[81].Script;
            EventRequire(live.Int("BullyPhase")==phase&&before==View().GetProperty("graffiti").GetRawText()&&
                Math.Abs(live.Child("CharacterAnimation").Child(clip!).Num("time")-cursor)<.0001f,"Save lost the active desk state");
        }
        if(args.Contains("decision"))return;
        if(id==10)Console.WriteLine($"Friend {people[10].Plan[2].Action} {people[10].Script.Read("WalkAnim")}");
        var completed=new HashSet<(int,int)>();
        bool sad=false,ready=false;
        for(int i=0;i<2800;i++){
            Step();
            if(expected>0){
                var a=people[expected].Script;
                if(a.Int("DeskMotion")!=0&&a.Child("CharacterAnimation").Read("clip") as string==a.Read("SadSitAnim") as string)sad=true;
            }
            if(!classic)foreach(int n in ids){
                var p=people[n];var a=p.Script;
                if(p.Phase<2)continue;
                int phase=a.Int("GraffitiPhase");
                if(!completed.Add((n,phase)))continue;
                if(n==81&&phase==2&&args.Contains("resume"))Resume();
                if(n==81&&phase==1&&args.Contains("alarm")){
                    a["Alarm"]=100f;
                    fuel=600000;
                    CheckReactionAlarm(p);
                    EventRequire(a.Int("Alarmed")==1&&a.Int("KilledMood")==1&&I(manager.ArrayOf("NoBully")[1])==1,"Witness ignored morning disturbance");
                    Run("StudentManagerScript","UpdateGraffiti",manager);
                    EventRequire(((Slot)manager.ArrayOf("Graffiti")[1]!).Int("active")==0,"Interrupted panel appeared on time skip");
                    return;
                }
                var anim=a.Child("CharacterAnimation");
                if(phase>0){
                    float time=anim.Child("f02_bullyDesk_00").Num("time");
                    EventRequire(anim.Read("clip") as string=="f02_bullyDesk_00"&&
                        MathF.Abs(time-(phase switch{1=>0f,2=>8f,3=>9.66666f,_=>11.333f}))<.22f,"Wrong desk gesture clock");
                }
                Console.WriteLine($"Morning {n} phase {phase} at {p.Position} {p.Current.Action} / {anim.Read("clip")}");
            }
            if(classic?(expected==0||sad):ids.All(n=>people[n].Current.Action=="Patrol")&&(expected==0||sad)){
                ready=true;break;
            }
        }
        EventRequire(ready,"Morning route did not end");
        if(id==10)EventRequire(people[10].Plan[2].Action=="Shamed","Unprotected Raibaru did not change schedule");
        if(expected==0||classic){
            EventRequire(DeskView()==null,"Unexpected writing");
            return;
        }
        var view=View();
        EventRequire(view.GetProperty("graffiti").GetProperty("mask").GetInt32()==62,"Some desk panels are missing");
        EventClass();
        var seen=new HashSet<int>();
        bool erasers=false,dust=false,reacted=false,ended=false,guarded=false;
        bool distraction=args.Contains("interrupt"),missing=args.Contains("unavailable");
        if(distraction)people[expected].Script["Distracted"]=1;
        if(missing)people[expected].Script["Tranquil"]=1;
        if(args.Contains("guard")){
            var observer=people[1];
            observer.Paused=true;
            observer.Position=At(manager.Child("BullyGroup"))+new Vector3(0,0,1);
        }
        for(int i=0;i<1600;i++){
            Step();
            var leader=people[81].Script;
            int phase=leader.Int("BullyPhase");
            if(args.Contains("guard")&&!guarded&&leader.Num("BullyTimer")>=12){
                EventRequire(phase==0&&leader.Child("Eraser").Int("active")==0,"Ignored Senpai");
                people[1].Paused=false;
                people[1].Position=At(manager.Child("BullyGroup"))+new Vector3(0,0,18);
                guarded=true;
            }
            if(seen.Add(phase)){
                if(phase==2&&args.Contains("resume"))Resume();
                Console.WriteLine($"Lunch {phase} at {people[81].Position} / {leader.Child("CharacterAnimation").Read("clip")}");
                if(phase==2&&args.Contains("class")){
                    EventClass();AdvanceFrame(.1f);
                    Console.WriteLine($"After class hour={schoolClock.Num("HourTime")} action={people[81].Current.Action} routine={people[expected].Script.Int("Routine")} held={leader.Child("Scrubber").Int("active")} dust={leader.Num("DeskDustAge")}");
                    EventRequire(people[expected].Script.Int("Routine")==1&&people[81].Current.Action!="Bully"&&leader.Num("DeskDustAge")==0&&
                        leader.Child("Eraser").Int("active")==0&&leader.Child("Scrubber").Int("active")==0,"Class retained erasers or held student");
                    return;
                }
            }
            if(phase is 1 or 2){
                erasers|=leader.Child("Eraser").Int("active")!=0&&leader.Child("Scrubber").Int("active")!=0;
                var v=people[expected].Script;
                reacted|=v.Int("Routine")==0&&v.Child("CharacterAnimation").Read("clip") as string==v.Read("BullyVictimAnim") as string;
                dust|=leader.Num("DeskDustAge")>0;
            }
            if(i>20&&ids.All(n=>people[n].Current.Action!="Bully")){
                ended=true;break;
            }
        }
        foreach(int n in ids)Console.WriteLine($"Finish {n} {people[n].Current.Action}");
        if(distraction||missing){
            EventRequire(!erasers&&!dust&&!reacted&&ended,"Interrupted scene continued");
            if(distraction)EventRequire(I(manager.ArrayOf("NoBully")[1])==1,"Distraction was not recorded");
            return;
        }
        EventRequire(guarded==args.Contains("guard")&&erasers&&dust&&reacted&&ended&&people[expected].Script.Int("Routine")==1,"Lunch did not complete");
    }
}
