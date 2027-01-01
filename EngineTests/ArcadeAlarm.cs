using System.Text.Json;

sealed partial class Player
{
    void TestAlarmSetup(bool friend)
    {
        var evt=manager.Child("OsanaThursdayAfterClassEvent");
        Run("DateGlobals","set_Weekday",null,evt.Int("EventDay"));
        var clock=items["ClockScript"];
        clock["HourTime"]=16.25f;
        clock["PresentTime"]=975f;
        fuel=3000000;scale=1;delta=.05f;
        evt["enabled"]=1;
        Run("OsanaThursdayAfterClassEventScript","Start",evt);
        var rival=people[evt.Int("RivalID")];
        evt["Rival"]=rival.Script;
        evt["Friend"]=friend?people[evt.Int("FriendID")].Script:null;
        var target=data.GetProperty("roofAlarm").GetProperty("location")[1];
        rival.Position=new(target[0].GetSingle(),target[1].GetSingle(),target[2].GetSingle());
        rival.Yaw=0;rival.Paused=true;
        rival.Transform["position"]=Vec(rival.Position.X,rival.Position.Y,rival.Position.Z);
        rival.Transform["rotation"]=Rotation(0);
        var actor=rival.Script;
        actor["Clock"]=clock;
        actor.Child("Prompt")["Label"]=new Slot[]{new(),new(),new(),new()};
        actor.Child("Prompt")["HideButton"]=new object[]{0,0,0,0};
        actor.Child("Prompt")["Yandere"]=root;
        actor.Child("Ragdoll").Child("Zs");
        actor["InEvent"]=1;actor["Routine"]=0;
        var anim=actor.Child("CharacterAnimation").Child((string)evt.ArrayOf("EventAnim")[1]!);
        anim["time"]=17f;anim["length"]=17f;
        var prop=actor.Child("SmartPhone");
        prop["active"]=1;
        var phone=prop.Child("transform");
        phone["localPosition"]=Vec(.01f,.005f,.01f);
        phone["localEulerAngles"]=Vec(0,-160,165);
        phone["parent"]=actor.Child("ItemParent");
        evt["Phase"]=4;
        for(int i=0;i<2;i++)Run("OsanaThursdayAfterClassEventScript","Update",evt);
        if(evt.Int("Phase")!=6||evt.Child("PhoneMinigame").Child("Prompt").Int("enabled")==0)
            throw new Exception("Rooftop alarm not enabled");
    }
    public void TestAlarm(string[] args)
    {
        if(data.TryGetProperty("scan",out var grid))PrepareRoutes(grid.GetBytesFromBase64());
        if(SchoolAlarm("A",.05f,0,12,-29,0)!="null")throw new Exception("Early alarm");
        if(manager.Int("Eighties")!=0){Console.WriteLine("Alarm disabled in 1989");return;}
        TestAlarmSetup(args.Contains("friend"));
        var evt=manager.Child("OsanaThursdayAfterClassEvent");
        var game=manager.Child("PickpocketMinigame");
        JsonElement Step(string button="")=>JsonSerializer.Deserialize<JsonElement>(SchoolAlarm(button,.05f,0,12,-28.72f,MathF.PI));
        var state=Step();
        Console.WriteLine("Alarm start "+state);
        if(!state.GetProperty("available").GetBoolean())throw new Exception("Alarm prompt missing");
        for(int i=0;i<13&&!state.GetProperty("active").GetBoolean();i++)state=Step("A");
        Console.WriteLine("Alarm closeup "+state);
        if(!state.GetProperty("active").GetBoolean()||root.Int("CanMove")!=0)throw new Exception("No camera");
        int presses=0;
        for(int i=0;i<190&&state.GetProperty("active").GetBoolean();i++){
            string input="";
            if(game.Int("ButtonID")>0&&!args.Contains("idle")){
                input=(string)game["CurrentButton"]!;
                if(args.Contains("wrong"))input=input=="A"?"B":"A";
                presses++;
            }
            state=Step(input);
            if(input!="")Console.WriteLine($"Alarm {presses} {input} body {state.GetProperty("phone")} off {state.GetProperty("off")}");
        }
        Console.WriteLine($"Alarm end {presses} {state} reputation {rep.Num("PendingRep")} notices {SchoolNotice("")}");
        if(state.GetProperty("active").GetBoolean()||root.Int("CanMove")==0||root.Int("Caught")!=0||root.Int("Pickpocketing")!=0)
            throw new Exception("Control not restored");
        if(args.Contains("idle")||args.Contains("wrong")){
            var rival=evt.Child("Rival");
            if(evt.Int("enabled")!=0||evt.Int("Sabotaged")!=0||rival.Int("Alarmed")==0||rep.Num("PendingRep")>=0)
                throw new Exception("Missed alarm");
            for(int i=0;i<135;i++){
                if(args.Contains("hear"))ReactionFrame(.05f,[0,12,-28.72f,MathF.PI,0,0,0,0,0],[]);
                else AdvanceRoofAlarm(.05f);
            }
            if(rival.Int("Alarmed")!=0||root.Num("TheftTimer")!=0)throw new Exception("Still alarmed");
            Console.WriteLine("Alarm recovered");
        }else{
            if(presses!=5||evt.Int("Sabotaged")==0||!state.GetProperty("off").GetBoolean()||Step().GetProperty("available").GetBoolean())
                throw new Exception("Alarm still active");
            Run("PortalScript","EndFinalEvents",items["PortalScript"]);
            Console.WriteLine("Alarm sabotage progress "+manager.Int("SabotageProgress"));
            if(manager.Int("SabotageProgress")<1)throw new Exception("No credit");
        }
    }
}
