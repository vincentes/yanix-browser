using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void TestGateActions(string[] args){
        bool classic=manager.Int("Eighties")!=0,retro=args.Contains("retro");
        if(args.Contains("wednesday")){
            fuel=300000;
            Run("DateGlobals","set_Weekday",null,3);
            Load("SchoolScene");Clock(30);
        }
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        Resident Late()=>people[7];
        Slot Actor()=>Late().Script;
        float Width()=>GateController.Child("RightGate").Child("localPosition").Num("x");
        void Tick(){Clock(6);AdvanceFrame(.2f);}
        void Until(Func<bool> test,int limit,string why){
            for(int i=0;i<limit&&!test();i++)Tick();
            EventRequire(test(),$"{why} at {schoolClock.Num("HourTime")} gate={Width()} student={Late().Position}");
        }
        void Save(){
            if(!args.Contains("save"))return;
            int stage=GateController.Int("Arrival"),tripping=Actor().Int("Tripping");
            var at=At(root.Child("transform"));float gate=Width();
            ResumeWitnessFrame([at.X,at.Y,at.Z,0]);
            EventRequire(stage==GateController.Int("Arrival")&&tripping==Actor().Int("Tripping")&&
                Width()==gate&&root.Int("CanMove")==1,"Gate state changed on restore");
        }
        bool Use(string key)=>JsonSerializer.Deserialize<JsonElement>(CampusActions(key,SchoolGate,0)).GetProperty("ok").GetBoolean();
        void Toggle(bool close){
            var key=close?"GateClose":"GateOpen";
            var a=CurrentCampusActions().Single(a=>a.Site==SchoolGate&&a.Key==key);
            for(float held=0;held<a.Hold;held+=.2f)Tick();
            EventRequire(Use(key)&&!Use(key)&&GateController.Int("Closed")==I(close)&&
                GateController.Child("EmergencyDoor").Int("enabled")==I(!close),"Gate switch "+key);
        }
        EventRequire(!Use("GateClose"),"Remote switch operation");
        var button=nav!.Point(nav.Nearest(gateButton));
        ObservePlayer(button.X,button.Y,button.Z,0,0,0,false,0,false,[]);
        Save();
        if(args.Contains("class")){
            EventClass();
            Tick();
            EventRequire(!Late().Finished&&Actor().Child("gameObject").Int("active")==1&&Late().Current.Action=="Eat"&&
                GateController.Int("Arrival")==0&&Vector3.Distance(Late().Position,At(Actor().Child("Seat")))<1.5f,"Late arrival persisted through class");
            return;
        }
        if(args.Contains("staff")){
            WaitForCampusTime(7,30,retro);
            Toggle(true);
            Save();
            Until(()=>GateController.Int("StaffRoute")==1,10,"Gate switch did not attract staff");
            Until(()=>GateController.Int("ManuallyAdjusted")==0,420,"Staff did not reset switch");
            Until(()=>Width()==7,36,"Gate failed to reopen");
            EventRequire(GateController.Int("StaffRoute")==0&&police.Int("Deaths")==0,"Staff lost their route");
            return;
        }
        if(classic){
            EventRequire(GateController.Int("Arrival")==0&&Actor().Child("gameObject").Int("active")!=0,"Delayed 1989 student");
            Toggle(true);Save();
            Until(()=>!GateMoving,40,"Gate did not close");
            EventRequire(MathF.Abs(Width()-2.325f)<.001f&&GateController.Int("Crushing")==0,"Closed gate still active");
            Toggle(false);
            Until(()=>!GateMoving,40,"Gate did not reopen");
            EventRequire(Width()==7&&police.Int("Deaths")==0,"Unexpected 1989 incident");
            return;
        }
        EventRequire(GateController.Int("Arrival")==1&&Actor().Child("gameObject").Int("active")==0,"Premature late arrival");
        if(args.Contains("pass")){
            WaitForCampusTime(8,10,retro);
            EventRequire(Actor().Int("Tripped")==1&&Actor().Int("Tripping")==0&&Actor().Int("ContextMotion")==0&&
                !Late().Finished&&GateController.Int("Closed")==1&&!GateMoving&&police.Int("Deaths")==0,"Clock skipped gate or student");
            return;
        }
        WaitForCampusTime(7,args.Contains("wait")||retro?54:53,retro);
        Until(()=>GateController.Int("Arrival")==2,120,"Clock did not activate student");
        EventRequire(!Late().Finished&&Actor().Child("gameObject").Int("active")==1&&schoolClock.Int("LateStudent")==0,"Late actor not active");
        Save();
        Until(()=>Actor().Int("Tripping")!=0,160,"Late student missed the gate");
        EventRequire(schoolClock.Num("HourTime") is >7.92f and <7.93f,"Time skip changed the arrival window");
        EventRequire(Actor().Child("CharacterAnimation").Read("clip") as string==GateTrip,"Missing trip motion");
        Console.WriteLine($"Gate trip at {schoolClock.Num("HourTime")} {Late().Position}");
        if(args.Contains("miss")){
            Until(()=>Actor().Child("CharacterAnimation").Child(GateTrip).Num("time")>=2,20,"Motion stalled");
            Toggle(true);Save();
            Until(()=>!GateMoving&&Actor().Int("Tripped")==1,40,"No recovery");
            EventRequire(Actor().Int("ContextMotion")==0&&Actor().Int("Blind")==0&&Actor().Int("Routine")==1&&
                !Late().Finished&&police.Int("Deaths")==0,"Late gate contact incorrectly registered");
            return;
        }
        Toggle(true);
        Until(()=>Width()<5,18,"Gate did not move");
        Save();
        Until(()=>Late().Finished,23,"Gate did not register contact");
        Until(()=>!GateMoving,4,"Gate did not settle");
        Save();
        EventRequire(Actor().Int("DeathType")==10&&Actor().Child("Ragdoll").Int("Decapitated")==1&&
            police.Int("Deaths")==1&&police.Int("Corpses")==1&&fallenStudents.Single()==Late(),"Gate outcome lost or doubled");
        EventRequire(root.Int("CanMove")==1&&campusLoss==null&&GateController.Int("Crushing")==0,"Gate did not release control");
    }
}
