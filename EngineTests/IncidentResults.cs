using System.Text.Json;

sealed partial class Player
{
    // Run an actual action controller first. The rest of this test verifies
    // the handoff to the objective, evidence, calendar and spawn controllers.
    public void TestIncidentResults(string[] args){
        bool classic=manager.Int("Eighties")!=0,dispose=args.Contains("dispose");
        bool arrest=args.Contains("arrest");
        bool challenge=args.Contains("mission"),multi=args.Contains("multi"),wrong=args.Contains("wrong"),
             weapon=args.Contains("weapon"),collateral=args.Contains("collateral");
        string method=args.Skip(1).FirstOrDefault(x=>x is not("save" or "weapon" or "dispose" or "--classic" or "mission" or "multi" or "wrong" or "collateral" or "current" or "arrest"))??"lethal";
        if(method is "assign" or "counter" or "robot" or "other" or "fragile"){
            TestIndirectResults(method,classic,args.Contains("save"),dispose);
            return;
        }
        bool current=method=="attack"||args.Contains("current");
        // Verify the first rival's result independently from generic student evidence.
        string[] subject=current?["current","save"]:[];
        int student=current?11:method switch{
            "fan" or "pool" or "roofnote"=>11,"lethal" or "pillow" or "drown"=>challenge?(classic?67:6):11,
            "rival"=>12,"gate"=>7,"idol"=>16,"chair"=>15,"shelf"=>classic?13:4,"rope"=>29,"roof" or "shock"=>21,
            "door"=>46,"cooler" or "water"=>24,"battery" or "spill"=>25,"exhibit" or "freezer"=>21,_=>23
        };
        int death=method switch{
            "fan" or "attack"=>8,"gate" or "rope" or "shelf" or "air" or "weight" or "exhibit"=>10,"roof" or "roofnote"=>6,
            "idol" or "power" or "battery" or "water" or "spill" or "loose" or "shock"=>5,"door" or "cooler"=>1,
            "rival"=>classic?1:11,"pillow"=>13,"lethal"=>7,"freezer"=>12,_=>3
        };
        if(challenge){
            fuel=1000000;
            Run("MissionModeGlobals","set_MissionMode",null,1);
            Run("MissionModeGlobals","set_MissionTarget",null,collateral?22:student);
            Run("MissionModeGlobals","set_MissionDifficulty",null,weapon||dispose||collateral?2:1);
            if(weapon){
                // 12 and 13 double as IDs of weapons unrelated to these actions.
                Run("MissionModeGlobals","SetMissionCondition",null,2,1);
                Run("MissionModeGlobals","set_MissionRequiredWeapon",null,death);
            }else if(dispose){
                Run("MissionModeGlobals","SetMissionCondition",null,2,3);
                Run("MissionModeGlobals","set_MissionRequiredDisposal",null,wrong?5:4);
            }else if(collateral)Run("MissionModeGlobals","SetMissionCondition",null,2,4);
            if(multi){
                Run("MissionModeGlobals","set_MultiMission",null,1);
                preferences["MissionModeTarget1"]=student;
                int slot=wrong?0:Array.IndexOf(new[]{8,3,7,5,1,6,10},death);
                EventRequire(slot>=0,"No such method in the multi-mission menu");
                preferences["MissionModeMethod1"]=slot;
            }
            Load("SchoolScene");Clock(30);
            EventRequire(mission.Int("Phase")==2&&mission.Child("ExitPortal").Int("active")==0,"Mission not armed");
        }
        switch(method){
            case "attack":TestWeaponMethods(["weaponmethods","current",..args.Skip(2)]);break;
            case "roofnote":TestContextActions(["contextactions","roofnote","observe",..args.Skip(2)]);break;
            case "pillow":case "drown":case "lethal":
                TestMealActions(challenge?["mealactions",method,"tray"]:["mealactions",method]);break;
            case "power":case "battery":case "door":case "cooler":case "water":case "spill":case "loose":case "shock":case "rival":
                TestDeviceActions(["deviceactions",method,"results",..subject]);break;
            case "freezer":case "exhibit":TestCampusActions(["campusactions",method,..subject],student);break;
            default:
                // Student 8 sees the early fountain meeting in the 1989 schedule.
                TestContextActions(classic&&method=="fountain"?["contextactions",method,"later",..subject]
                    :["contextactions",method,..subject]);
                break;
        }
        bool rival=student==manager.Int("RivalID");
        Slot Actor()=>people[student].Script;
        Slot Body()=>Actor().Child("Ragdoll");
        void Verify(bool cleared){
            EventRequire(people[student].Finished&&fallenStudents.Single()==people[student]&&Actor().Int("DeathType")==death&&
                Body().Int("StudentID")==student&&Body().Read("Student")==Actor(),"Incident lost or assigned to another student");
            EventRequire(police.Int("Deaths")==1&&police.Int("Corpses")==I(!cleared)&&VisibleBody(Body())!=cleared&&
                Body().Int("Disposed")==I(cleared)&&Actor().Int("Removed")==I(cleared),"Evidence not synchronized");
            if(cleared)EventRequire(police.Int("DrownVictims")==0&&police.Int("HiddenCorpses")==0,"Stale evidence count");
            else EventRequire(police.ArrayOf("CorpseList")[0]==Body(),"Missing or mismatched evidence slot");
            if(!challenge)EventRequire(manager.Int("RivalEliminated")==I(rival),"Misattributed rival outcome");
        }
        void Checkpoint(bool cleared){
            Clock(1);Verify(cleared);
            if(!args.Contains("save")||challenge)return;
            var t=root.Child("transform");var at=At(t);
            ResumeWitnessFrame([at.X,at.Y,at.Z,Angle(t)]);
            Clock(1);Verify(cleared);
        }
        Checkpoint(false);
        if(dispose){
            if(challenge)EventRequire(mission.Int("TargetDead")==1&&mission.Child("ExitPortal").Int("active")==0,
                "Mission exit opened before the required disposal");
            DisposeIncident(people[student]);
            Checkpoint(true);
        }
        if(challenge){
            var result=JsonSerializer.Deserialize<JsonElement>(MissionButton("Exit"));
            int alarm=weapon?2:collateral?5:wrong?(dispose?4:18):0;
            EventRequire(result.GetProperty("phase").GetInt32()==4&&result.GetProperty("alarm").GetInt32()==alarm&&
                result.GetProperty("failed").GetBoolean()==(alarm!=0),"Incorrect mission outcome "+result);
            if(alarm==0)EventRequire(result.GetProperty("done").GetBoolean()&&
                result.GetProperty("checking").EnumerateArray().All(v=>!v.GetBoolean()),"Mission objective still pending");
            if(weapon)EventRequire(Actor().Int("DeathCause")==death,"Mission changed incident metadata");
            Console.WriteLine($"Mission verified {method} student={student} alarm={alarm}");
            return;
        }
        if(root.Num("bloodiness")>0){
            var station=facilities.Values.First(p=>p.Type=="YandereShowerScript");
            int clothes=police.Int("BloodyClothing");
            Facility(station.Key,0,[]);
            Facility(station.Key,0,[]);
            EventRequire(root.Num("bloodiness")==0&&police.Int("BloodyClothing")==clothes-1,"Uniform counted after changing");
        }
        if(root.Num("sanity")<40){
            Giggle(3,0,-56,1);
            for(int i=0;i<260&&root.Int("Laughing")!=0;i++)LaughStep(root.Num("sanity")<54&&i%2==0,.05f);
        }
        int specific=!rival?0:method switch{
            "attack"=>1,"freezer"=>21,"exhibit" or "weight" or "air"=>6,"door" or "cooler"=>5,
            "battery" or "spill" or "power" or "loose" or "water"=>8,"fountain"=>7,"roofnote"=>17,"fan"=>10,"pool"=>16,"drown" or "chair"=>7,"pillow"=>22,"lethal"=>15,
            "rival"=>classic?5:20,"idol"=>8,"shelf"=>6,_=>throw new InvalidOperationException(method)
        };
        int resultID=!rival?0:dispose?11:method=="roofnote"&&!args.Contains("skip")?10:method is "drown" or "roofnote" or "attack" or "fountain"?1:12;
        int day=I(Run("DateGlobals","get_Weekday",null));
        if(!dayEnded&&schoolClock.Num("HourTime")<15.5f)WaitForCampusTime(16,0,allowDayEnd:true);
        var next=ConcludeSchool(expectArrest:arrest);
        if(arrest)return;
        void CheckCalendar(){
            fuel=500000;
            int outcome=I(Run("GameGlobals","get_RivalEliminationID",null)),detail=I(Run("GameGlobals","get_SpecificEliminationID",null));
            EventRequire(outcome==resultID&&detail==specific,$"Wrong calendar method {outcome}/{detail}, expected {resultID}/{specific}");
            EventRequire(Truth(Run("StudentGlobals","GetStudentDead",null,student))&&
                Truth(Run("StudentGlobals","GetStudentMissing",null,student))==dispose&&I(Run("PlayerGlobals","get_Kills",null))==1,
                "Incorrect student status or kill count");
        }
        CheckCalendar();
        EventRequire(I(Run("StudentGlobals","get_MemorialStudents",null))==I(!dispose)&&
            (dispose||I(Run("StudentGlobals","get_MemorialStudent1",null))==student),"Incorrect memorial");
        Campaign.Travel(this,next,true);
        EventRequire(scene=="HomeScene"&&I(Run("DateGlobals","get_Weekday",null))==day+1,"Calendar did not advance");
        CheckCalendar();
        Campaign.Travel(this,JsonSerializer.Deserialize<JsonElement>(Depart()),true);
        EventRequire(scene=="SchoolScene","Could not return to school");
        Clock(6);PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        EventRequire(!people.ContainsKey(student)&&manager.Int("RivalEliminated")==I(rival)&&
            police.Int("Deaths")==0&&police.Int("Corpses")==0&&fallenStudents.Count==0,"Stale next-day state");
        if(method=="roofnote")EventRequire(!RoofShoePairs.Any()&&police.Int("SuicideNote")==0,"Stale next-day rooftop state");
        Console.WriteLine($"Calendar verified {method} student={student} result={resultID}/{specific} cleared={dispose}");
    }

    void TestIndirectResults(string method,bool classic,bool save,bool dispose){
        TestIndirectActions(["indirectactions",method]);
        int[] ids=method switch{
            "robot"=>[11],"fragile"=>[4,5],"other"=>[11,21],"counter"=>classic?[10,24]:[24],_=>[11,24]
        };
        bool rival=ids.Contains(manager.Int("RivalID"));
        if(save)SaveIndirectTest();
        EventRequire(ids.SequenceEqual(fallenStudents.Select(p=>p.Id).Order())&&
            police.Int("Deaths")==ids.Length&&police.Int("Corpses")==ids.Length&&
            ids.All(id=>police.ArrayOf("CorpseList").Take(ids.Length).Contains(people[id].Script.Read("Ragdoll"))),
            "Missing or duplicate indirect incident");
        int cleared=0;
        if(dispose){
            cleared=((Slot)police.ArrayOf("CorpseList")[0]!).Int("StudentID");
            DisposeIncident(people[cleared]);
            if(save)SaveIndirectTest();
            // The next incident writes at Corpses. A stale slot here would
            // replace the other student even though that body is still present.
            var list=police.ArrayOf("CorpseList");
            int count=police.Int("Corpses");
            EventRequire(count==ids.Length-1&&list[count]==null&&ids.Where(id=>id!=cleared)
                .All(id=>list.Take(count).Contains(people[id].Script.Read("Ragdoll"))),"Remaining evidence overwritten");
        }
        if(!dayEnded&&schoolClock.Num("HourTime")<15.5f)WaitForCampusTime(16,0,allowDayEnd:true);
        var next=ConcludeSchool();
        fuel=500000;
        int detail=rival?(method=="robot"?1:14):0;
        int result=rival&&cleared==11?11:detail;
        EventRequire(I(Run("PlayerGlobals","get_Kills",null))==ids.Length&&
            I(Run("StudentGlobals","get_MemorialStudents",null))==ids.Length-I(dispose)&&
            ids.All(id=>Truth(Run("StudentGlobals","GetStudentDead",null,id))&&Truth(Run("StudentGlobals","GetStudentMissing",null,id))==(id==cleared)),
            "Indirect outcome lost on day end");
        EventRequire(I(Run("GameGlobals","get_RivalEliminationID",null))==result&&
            I(Run("GameGlobals","get_SpecificEliminationID",null))==detail,"Wrong indirect attribution");
        Campaign.Travel(this,next,true);
        Campaign.Travel(this,JsonSerializer.Deserialize<JsonElement>(Depart()),true);
        Clock(6);PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        EventRequire(!ids.Any(people.ContainsKey)&&fallenStudents.Count==0&&manager.Int("RivalEliminated")==I(rival)&&
            I(Run("StudentGlobals","get_StudentSlave",null))==0&&I(Run("StudentGlobals","get_FragileSlave",null))==0,
            "Indirect event repeated the following day");
        Console.WriteLine($"Calendar verified {method} students={string.Join(",",ids)} result={result}/{detail}");
    }

    void DisposeIncident(Resident p){
        // Use the active station and its club benefit in each school.
        var station=chippers.Values.Single(s=>s.Script.Int("Acid")==1);
        root["Club"]=8;fuel=1200000;
        Run("ClubManagerScript","ActivateClubBenefit",clubs);
        if(root.Read("PickUp")!=null||Equipped!=null)Carry("Menu",1);
        var at=p.Position;
        float[] frame=[at.X,at.Y,at.Z-.4f,0];
        Handling(p.Id,3,0,frame);
        for(int i=0;i<110&&HandlingPhase!=null;i++)Handling(0,-1,1f/30,frame);
        EventRequire(HeldStudent==p.Script.Read("Ragdoll")&&root.Int("Carrying")!=0,"Cannot lift after incident");
        at=At(station.Script.Child("transform"));
        frame=[at.X-.4f,at.Y,at.Z,MathF.PI/2];
        Handling(0,-1,.05f,frame);
        Handling(station.Key,-1,0,frame);
        Handling(station.Key,3,0,frame);
        for(int i=0;i<200;i++){
            var view=JsonSerializer.Deserialize<JsonElement>(Handling(0,-1,1f/30,frame));
            if(view.GetProperty("action") is {ValueKind:JsonValueKind.Object} motion){
                var pos=motion.GetProperty("position");
                frame=[pos[0].GetSingle(),pos[1].GetSingle(),pos[2].GetSingle(),motion.GetProperty("yaw").GetSingle()];
            }
            TickDisposal(1f/30);
        }
        EventRequire(HeldStudent==null&&root.Int("CanMove")!=0&&station.Script.Int("Victims")==1,"Station did not release player");
    }
}
