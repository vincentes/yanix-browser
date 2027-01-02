using System.Numerics;

sealed partial class Player
{
    void TestRobotActions(){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        bool ProgramRobot()=>IndirectCall("AssignRobot",RobotSite,0).GetProperty("ok").GetBoolean();
        EventRequire(schoolRobot==null&&!ProgramRobot(),"robot available before first task");
        if(manager.Int("Eighties")!=0){EventRequire(RobotView()==null,"robot in classic mode");return;}
        void CheckView(int stage,bool active,bool ready){
            var view=IndirectRead(System.Text.Json.JsonSerializer.Serialize(RobotView()));
            EventRequire(view.GetProperty("stage").GetInt32()==stage&&view.GetProperty("active").GetBoolean()==active&&
                view.GetProperty("ready").GetBoolean()==ready,"wrong robot visibility");
        }
        CheckView(0,false,false);
        for(int i=0;i<610;i++){Clock(6);AdvanceFrame(.2f);}
        var actor=people[65];
        AskStudent(actor,"Open Select5 A A A A A A");
        EventRequire(I(taskManager.ArrayOf("TaskStatus")[65])==1,"robot assignment not accepted");
        var battery=devicePickups.Values.Single(p=>p.Script.Int("CarBattery")!=0);
        IndirectStand(nav!.Point(nav.Nearest(At(battery.Script.Child("transform")))));
        EventRequire(IndirectCall("TakeDevice",battery.Key).GetProperty("ok").GetBoolean(),"battery not offered");
        for(int i=0;i<12;i++)AdvanceFrame(.2f);
        IndirectStand(actor.Position+Vector3.UnitZ*.8f);
        StepCampusActions(.1f);
        EventRequire(IndirectCall("DropDevice",battery.Key).GetProperty("ok").GetBoolean(),"battery not dropped");
        for(int i=0;i<3;i++)AdvanceFrame(.1f);
        AskStudent(actor,"Open Select5 A A A");
        EventRequire(endOfDay.Int("RobotComplete")==1,"task did not complete");
        SaveIndirectTest();
        EventRequire(endOfDay.Int("RobotComplete")==1,"saved task lost");
        TestFollowingMorning();
        EventRequire(schoolRobot!=null&&manager.Int("RobotPhase")==1&&people[65].Script.ArrayOf("AnimationNames")[0] as string=="f02_carefreeTalk_00","no next-day robot");
        CheckView(1,true,true);
        EventRequire(!ProgramRobot(),"out of range");
        var position=schoolRobot!.Position;
        IndirectStand(nav!.Point(nav.Nearest(position+Vector3.UnitZ*.95f)));
        EventRequire(ProgramRobot(),"robot not available");
        SchoolPhone("Open");SchoolPhone("A");
        EventRequire(PhonePage()=="Students","protected student on robot picker");
        SchoolPhone("B");
        EventRequire(PhonePage()==""&&directory.Int("RobotTargeting")==0&&RobotReady,"cancel lost robot");
        EventRequire(ProgramRobot(),"robot could not be retried");
        foreach(var button in new[]{"Open","Down","Down","A","B","B"})SchoolPhone(button);
        EventRequire(PhonePage()==""&&ProgramRobot(),"robot unavailable after backing out of profile");
        foreach(var button in new[]{"Open","Down","Down","A","A"})SchoolPhone(button);
        EventRequire(schoolRobot.Script.Int("Hunting")==1&&schoolRobot.Script.Read("TargetStudent")==people[11].Script,"failed to select");
        CheckView(1,true,false);
        bool saved=false;
        for(int i=0;i<1800&&!people[11].Finished;i++){
            Clock(6);AdvanceFrame(.2f);
            if(i==12||!saved&&schoolRobot.Script.Int("ImpalePhase")>=2){
                saved|=i!=12;
                SaveIndirectTest();
                EventRequire(schoolRobot!.Script.Read("TargetStudent")==people[11].Script,"lost target");
            }
        }
        CheckView(2,true,false);
        EventRequire(people[11].Finished&&saved&&manager.Int("RobotDestroyed")==1&&police.Int("RobotMurder")==1&&
            people[11].Script.Child("Ragdoll").Int("RobotDeath")==1&&police.Int("Corpses")==1&&!ProgramRobot(),"wrong robot outcome");
    }
}
