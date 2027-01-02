using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void TestIdolActions(string[] args){
        bool classic=manager.Int("Eighties")!=0;
        bool late=args.Contains("late"),retro=args.Contains("retro"),wait=args.Contains("wait")||retro;
        fuel=1000000;
        Run("DateGlobals","set_Week",null,classic&&!args.Contains("early")?6:1);
        Run("DateGlobals","set_Weekday",null,args.Contains("friday")?5:1);
        Run("GameGlobals","set_EightiesTutorial",null,0);
        if(args.Contains("absent"))Run("StudentGlobals","SetStudentExpelled",null,16,1);
        Load("SchoolScene");Clock(30);PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if(!classic||args.Contains("early")||args.Contains("absent")){
            EventRequire(!IdolWeek&&!CurrentCampusActions().Any(a=>a.Key.StartsWith("Stage")),"Stage prompts outside week 6");
            return;
        }
        EventRequire(IdolWeek&&people[16].Plan[7].Action=="Perform"&&people[52].Plan[2].Action=="Perform","Missing stage schedule");
        void Stand(Vector3 at){
            var tile=nav!.Nearest(at);
            EventRequire(tile>=0,"Outside walkable area "+at);
            var pos=nav.Point(tile);
            ObservePlayer(pos.X,pos.Y,pos.Z,MathF.Atan2(at.X-pos.X,at.Z-pos.Z),0,0,false,0,false,
                order.Where(p=>MathF.Abs(p.Position.Y-pos.Y)>2||!nav.CanWalk(p.Position,pos,true)).Select(p=>p.Id).ToArray());
        }
        void Save(){
            if(!args.Contains("save"))return;
            var pos=At(root.Child("transform"));
            ResumeWitnessFrame([pos.X,pos.Y,pos.Z,0]);
            EventRequire(IdolWeek&&Math.Abs(people[52].Plan[2].Until-8.25f)<.001f,"Lost or repeated stage schedule");
        }
        bool Use(string cmd,int site)=>JsonSerializer.Deserialize<JsonElement>(CampusActions(cmd,site,0)).GetProperty("ok").GetBoolean();
        void Missing(string cmd,int site)=>EventRequire(!CurrentCampusActions().Any(a=>a.Key==cmd&&a.Site==site)&&!Use(cmd,site),"Unexpected "+cmd);
        void Action(string cmd,int site){
            var a=CurrentCampusActions().Single(a=>a.Key==cmd&&a.Site==site);
            Stand(a.At);
            Console.WriteLine($"{cmd} {a.Site} at {a.At} from {playerPosition}");
            EventRequire(Use(cmd,site),"Failed "+cmd+" "+notification);
        }
        void Tick(){Clock(6);AdvanceFrame(.2f);}
        void Until(Func<bool> test,int limit,string reason){
            for(int i=0;i<limit&&!test();i++)Tick();
            var p=people[16];
            Console.WriteLine($"Stage {schoolClock.Num("HourTime")} {p.Current.Action} {p.Position} {p.Arrived} {p.Script.Int("DeviceMotion")} {p.Script.Int("ContextRoutine")}");
            EventRequire(test(),reason);
        }
        Missing("StageOutlet",StageOutlet);Missing("StagePower",StagePower);Missing("StageWater",StageWater);
        Action("TakeDevice",276298);
        EventRequire(!Use("StageOutlet",StageOutlet),"Remote stage activation");
        Action("StageOutlet",StageOutlet);
        Save();
        Missing("StageOutlet",StageOutlet);Missing("StageStrip",StageStrip);Missing("TakeDevice",276298);
        if(args.Contains("watched"))WaitForCampusTime(7,45,retro);
        Stand(At(props[278513].Script.Child("transform")));
        Carry("Take",278513);
        EventRequire(Equipped==props[278513].Script,"Missing tool");
        if(args.Contains("watched")){
            Stand(CurrentCampusActions().Single(a=>a.Site==StageStrip).At);
            EventRequire(order.Any(SeesPlayer)&&!Use("StageStrip",StageStrip),"Witness failed to prevent tampering");
            EventRequire(StageObject(StageOutlet,1).Int("active")==1&&StageObject(StagePower,1).Int("active")==0,
                "Blocked action altered the stage");
            return;
        }
        Action("StageStrip",StageStrip);
        Save();
        Missing("StageStrip",StageStrip);Missing("StagePower",StagePower);
        WaterAction(new(25.5f,0,-29.9f),"Y","Carry");
        Missing("StageWater",StageWater);
        WaterAction(new(24.9f,0,-30.8f),"A","Fill Bucket");
        Action("StageWater",StageWater);
        EventRequire(root.Child("PickUp").Child("Bucket").Int("Full")==0,"Unspent bucket");
        Carry("Menu",1);Tick();
        Save();
        Missing("StageWater",StageWater);
        EventRequire(campusProps[157166][4]==0&&JsonSerializer.SerializeToElement(DeviceView()).EnumerateArray().Any(d=>
            d.GetProperty("site").GetInt32()==StageTrigger&&!d.GetProperty("live").GetBoolean()),"Missing unpowered stage water");
        Action("StagePower",StagePower);
        bool HasCurrent()=>JsonSerializer.SerializeToElement(DeviceView()).EnumerateArray().Any(d=>
            d.GetProperty("site").GetInt32()==StageTrigger&&d.GetProperty("live").GetBoolean());
        EventRequire(StageLive&&HasCurrent(),"Missing stage effect");
        Action("StagePower",StagePower);
        EventRequire(!StageLive&&!HasCurrent(),"Switch failed to reset");
        if(args.Contains("armed")){
            Action("StagePower",StagePower);
            Save();
            if(wait)WaitForCampusTime(7,30,retro,true);
            else Until(()=>people[16].Script.Int("DeviceMotion")==5,2800,"Stage contact missed");
        }else{
            if(late||wait)WaitForCampusTime(late?16:7,late?10:45,retro);
            Until(()=>people[16].Script.Int("ContextRoutine")==1,4700,"Rival never reached the microphone");
            EventRequire(people[16].Script.Child("CharacterAnimation").Read("clip") as string=="f02_vocalSingA_00","Missing singer");
            EventRequire(people[16].Script.Int("Dying")==0,"Inactive stage contact");
            if(args.Contains("friday"))EventRequire(people[16].Script.Int("VisitSenpaiDesk")==0&&
                manager.Child("FridayTestNotes").Int("active")==1,"Friday desk visit incomplete");
            Action("StagePower",StagePower);
            Save();
            Until(()=>people[16].Script.Int("DeviceMotion")==5,30,"Missing stage reaction");
            Save();
        }
        Until(()=>people[16].Finished,70,"Stage did not finish");
        Save();
        EventRequire(root.Int("CanMove")==1&&campusLoss==null&&people[16].Script.Int("DeathType")==5&&
            police.Int("Deaths")==1&&police.Int("Corpses")==1&&manager.Int("RivalEliminated")==1,"Stage outcome not registered");
    }
}
