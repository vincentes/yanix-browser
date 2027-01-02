using System.Numerics;

sealed partial class Player
{
    const int RobotSite=279483;
    const string RobotScript="RobotChanScript";
    Resident? schoolRobot;

    void PrepareRobot(bool restored){
        schoolRobot=null;
        if(manager.Int("Eighties")!=0||!data.GetProperty("locations").GetProperty("SchoolScene")
             .TryGetProperty(RobotSite.ToString(),out var sceneRobot)||!sceneRobot.GetProperty("active").GetBoolean())return;
        var bot=manager.Child("RobotChan");
        if(!restored||bot.Int("CampusReady")==0){
            // StudentManager.Start selects one of three states before
            // the science club's own student starts her daily routine.
            manager["RobotPhase"]=Truth(Run("GameGlobals","get_RobotDestroyed",null))?2:
                I(Run("GameGlobals","get_RobotComplete",null));
            if(manager.Int("RobotPhase")!=0&&people.TryGetValue(65,out var creator)){
                var owner=creator.Script;
                if(owner.ArrayOf("AnimationNames").Length<3)owner["AnimationNames"]=new object?[3];
                ContactBlock("StudentScript","Start",owner,0x1cc3,0x1ea4);
            }
            var t=Node(0,sceneRobot.GetProperty("tid").GetInt64());
            var at=sceneRobot.GetProperty("at");
            var go=bot.Child("m_GameObject");
            bot["gameObject"]=t["gameObject"]=go;
            bot["transform"]=go["transform"]=t;
            go["active"]=1;go[RobotScript]=bot;
            t["position"]=Vec(at[0].GetSingle(),at[1].GetSingle(),at[2].GetSingle());
            t["rotation"]=Rotation(at[3].GetSingle());
            t["eulerAngles"]=Vec(0,180,0);
            var prompt=PreparePrompt(bot.Child("Prompt"));
            prompt["Yandere"]=root;prompt["enabled"]=1;
            bot.Child("MyAudio")["loop"]=1;
            bot.Child("MyController")["enabled"]=1;
            bot.Child("Pathfinding")["speed"]=1f;
            bot.Child("MyHead")["localScale"]=Vec(1,1,1);
            bot.Child("Heart").Child("gameObject")["active"]=0;
            bot.Child("BodyPart").Child("Prompt")["enabled"]=0;
            var anim=bot.Child("MyAnim");
            foreach(string clip in bot.ArrayOf("AnimNames").OfType<string>())anim.Child(clip)["length"]=9.958333f;
            anim.Child("f02_robotKillA_00")["length"]=20.3f;
            anim.Child("f02_fallBack_00")["length"]=1.25f;
            anim.Child("f02_properIdle_00")["length"]=2f;
            anim.Child("f02_properWalk_00")["length"]=1.333333f;
            anim["clip"]=bot.Read("IdleAnim");
            Run(RobotScript,"Start",bot);
            bot["CampusReady"]=1;
        }
        if(bot.Child("gameObject").Int("active")==0)return;
        var tr=bot.Child("transform");
        schoolRobot=new Resident{Script=bot,Transform=tr,Speed=1f,Position=At(tr),Yaw=Angle(tr),Plan=[]};
    }
    object? RobotView(){
        if(manager.Int("Eighties")!=0||manager.Read("RobotChan") is not Slot component||component.Int("CampusReady")==0)return null;
        int stage=manager.Int("RobotDestroyed")!=0?2:manager.Int("RobotPhase");
        if(schoolRobot is not {} actor){
            return new{stage,phase=0,active=false,ready=false,at=new[]{15.31f,8.5f,28.875f},yaw=-MathF.PI,clip="",time=0f};
        }
        var bot=actor.Script;
        var anim=bot.Child("MyAnim");
        var clip=anim.Read("clip") as string??"f02_properIdle_00";
        return new{stage,ready=RobotReady,at=Coordinates(actor.Position),yaw=actor.Yaw,clip,time=anim.Child(clip).Num("time"),
            phase=bot.Int("ImpalePhase"),active=bot.Child("gameObject").Int("active")!=0};
    }
    bool RobotReady=>schoolRobot is {} bot&&manager.Int("RobotDestroyed")==0&&bot.Script.Int("Hunting")==0&&
        bot.Script.Int("ImpalePhase")==0&&bot.Script.Child("Prompt").Int("enabled")!=0&&Equipped==null&&root.Read("PickUp")==null;
    bool UseRobot(){
        if(!RobotReady)return false;
        StartDirectory();
        if(started.Add("StudentInfoMenuScript"))Run("StudentInfoMenuScript","Start",directory);
        var previous=(checkingSight,manager.Read("YandereVisible"));
        try{
            checkingSight=true;
            manager["YandereVisible"]=I(order.Any(p=>SeesPlayer(p)));
            Press(schoolRobot!.Script,RobotScript,0);
        }finally{(checkingSight,manager["YandereVisible"])=previous;}
        if(directory.Int("RobotTargeting")==0)return false;
        PhoneFrame("");
        return phone.Int("Show")!=0;
    }
    void StepRobot(float dt){
        if(schoolRobot is not {} actor)return;
        var bot=actor.Script;
        var anim=bot.Child("MyAnim");
        StepClip(anim,dt);
        if(bot.Int("ImpalePhase")>=5)return;
        var target=bot.Read("TargetStudent") as Slot;
        if(target!=null&&bot.Int("ImpalePhase")!=0)StepClip(target.Child("CharacterAnimation"),dt);
        Run(RobotScript,"Update",bot);
        if(target==null||!people.TryGetValue(target.Int("StudentID"),out var p)){
            actor.Yaw=bot.Child("transform").Child("eulerAngles").Num("y")*(MathF.PI/180);
            actor.Transform["rotation"]=Rotation(actor.Yaw);
            return;
        }
        int phase=bot.Int("ImpalePhase");
        if(phase==0){
            if(bot.Child("Pathfinding").Int("canMove")!=0){
                SteerFavor(actor,p.Position,dt,.8f,1f);
                actor.Transform["position"]=Values(actor.Position);
                actor.Transform["rotation"]=Rotation(actor.Yaw);
            }
            return;
        }
        if(phase==6){
            target["Hunted"]=0;
            return;
        }
        actor.Yaw=Angle(actor.Transform);
        p.Position=At(p.Transform);p.Yaw=Angle(p.Transform);p.Pose=20;
        target["IndirectMotion"]=3;
        if(phase==5){
            FinishCampusIncident(p.Id,8,fallMotion:bot.Read("ImpaleAnim") as string);
            RegisterRobotPart(bot,p);
        }
    }
}
