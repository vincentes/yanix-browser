using System.Text.Json;
using System.Numerics;

sealed partial class Player
{
    public void TestCakeSetup(bool friday)
    {
        Run("DateGlobals","set_Week",null,2);
        Run("DateGlobals","set_Weekday",null,friday?5:4);
    }
    public void TestCake(string[] args)
    {
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        JsonElement Step(string buttons="",bool seen=false)=>
            JsonSerializer.Deserialize<JsonElement>(SchoolCake(buttons,.05f,28.37f,0,-15f,0,seen));
        Console.WriteLine($"Cake setup week {manager.Int("Week")} day {Run("DateGlobals","get_Weekday",null)} rival {manager.Int("RivalID")} morning {cakeMorning.Int("enabled")} episode {cakeEvent.Int("enabled")} time {schoolClock.Num("HourTime")}");
        if(args.Contains("early")||args.Contains("--classic")){
            if(Step().ValueKind!=JsonValueKind.Null)throw new Exception("Unexpected cake");
            return;
        }
        HashSet<int> heard=[];
        var first=Step();
        Console.WriteLine("Cake initial "+first);
        if(first.ValueKind==JsonValueKind.Null||first.GetProperty("available").GetBoolean())throw new Exception("Cake unavailable");
        void SaveAndResume(){
            var before=SchoolEvents();
            string value=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[28.37,0,-15,0,0,3,0,1]"))!;
            Advance(.03f);
            SchoolResume(1,value);
            if(before!=SchoolEvents())throw new Exception("Friday actor state changed");
        }
        void Lunch(bool changed){
            EventClass();
            int score=manager.Int("SabotageProgress");
            var script=changed?cakeChanged:cakeNormal;
            Console.WriteLine($"Cake lunch {changed} start {schoolClock.Num("HourTime")} active {script.Child("gameObject").Int("active")} {script.Int("enabled")}");
            for(int i=0;i<900&&script.Int("Done")==0;i++){
                var p=people[1];
                if(i%120==0)Console.WriteLine($"Cake lunch {i} phase {script.Int("Phase")} at {p.Position} in {p.Script.Int("InEvent")} clip {p.Script.Child("CharacterAnimation").Read("clip")}");
                Advance(.2f);Clock(6);
                if(args.Contains("voices"))CheckEpisodeVoice([script],heard);
            }
            if(script.Int("Done")==0||manager.Int("SabotageProgress")!=score+I(changed))
                throw new Exception("Lunch did not finish correctly");
            Console.WriteLine("Cake lunch passed");
        }
        int prev=-1;
        if(args.Contains("skip")){
            PassTime("Open");PassTime("Up");PassTime("A");
            for(int k=0;k<12&&schoolClock.Int("TimeSkip")!=0;k++)PassTime("Tick");
        }else for(int i=0;i<2500&&cakeEvent.Int("Done")==0;i++){
            var actor=people[manager.Int("RivalID")];
            int phase=cakeMorning.Int("Phase")*10+cakeEvent.Int("Phase");
            if(phase!=prev||i%200==0){
                Console.WriteLine($"Cake {i} hour {schoolClock.Num("HourTime")} event {phase} at {actor.Position} actor {actor.Phase} {actor.Current.Action} in {actor.Script.Int("InEvent")} bag {manager.Int("BagPlaced")} vis {sculpture.Child("m_GameObject").Int("active")} {actor.Script.Child("CharacterAnimation").Read("clip")}");
                prev=phase;
            }
            if(args.Contains("near")){
                var at=actor.Position;
                root.Child("transform")["position"]=Vec(at.X+1.8f,at.Y,at.Z+1.3f);
            }
            if(args.Contains("save")&&(i==90||i==990||i==1040))SaveAndResume();
            Clock(6);Advance(.2f);
            if(args.Contains("voices"))CheckEpisodeVoice([cakeEvent],heard);
        }
        if(args.Contains("voices")&&!args.Contains("skip"))EventRequire(heard.Count>=2,"Missing Friday speech");
        if(cakeEvent.Int("Done")==0||manager.Int("BagPlaced")==0)throw new Exception("Cake event incomplete");
        bool trap=args.Contains("water");
        if(trap)TestWaterDelivery(args);
        else for(int i=0;i<700&&people[12].Script.Int("BakeSalePhase")<2;i++){Clock(6);Advance(.2f);}
        Console.WriteLine($"Cake served at {people[12].Position}, phase {people[12].Script.Int("BakeSalePhase")}, target {people[12].Current.Action}");
        if(!trap&&people[12].Script.Int("BakeSalePhase")<2&&!args.Contains("skip"))throw new Exception("Never left the kitchen");
        var state=Step();
        Console.WriteLine($"Cake available {state}");
        if(!state.GetProperty("available").GetBoolean())throw new Exception("Decoration unavailable");
        JsonElement Hold(bool seen=false){
            var s=Step();
            for(int i=0;i<14;i++){
                s=Step("A",seen);
                if(s.GetProperty("active").GetBoolean()||s.GetProperty("held").GetSingle()==1)break;
            }
            return s;
        }
        if(args.Contains("normal")){Lunch(false);return;}
        state=Hold(true);
        if(sculpture.Int("Phase")!=0)throw new Exception("Overlooked witness");
        state=Hold();
        if(sculpture.Int("Phase")!=1)throw new Exception("Sculpture still attached");
        state=Hold();
        Console.WriteLine("Cake open "+state);
        if(!state.GetProperty("active").GetBoolean()||controls.Int("Show")==0||controls.Child("transform").Child("localPosition").Num("y")< -535f)throw new Exception("Controller not active");
        Step("");Step("B");
        if(sculpture.Int("Phase")!=1)throw new Exception("Empty exit changed phase");
        Hold();Step("");
        foreach(string direction in new[]{"Right,Up","Left,Down"}){
            for(int i=0;i<18;i++)Step(direction);
            state=Step("A");Step("");
            Console.WriteLine("Cake place "+state);
        }
        state=Step("B");
        if(state.GetProperty("active").GetBoolean()||sculpture.Int("Phase")!=2||icing.Int("DollopsDropped")!=2||root.Int("CanMove")==0)
            throw new Exception("Decoration did not finish");
        if(args.Contains("save"))SaveAndResume();
        if(!trap){
            state=Hold();
            if(state.GetProperty("active").GetBoolean())throw new Exception("Posted without a phone");
            if(args.Contains("changed")&&!args.Contains("skip"))TestPhonePickup(people[12]);
            else inventory["RivalPhone"]=1;
        }
        state=Hold();
        Console.WriteLine("Cake camera "+state);
        if(!state.GetProperty("active").GetBoolean())throw new Exception("No photo");
        for(int i=0;i<250&&state.GetProperty("active").GetBoolean();i++)state=Step();
        Console.WriteLine("Cake finish "+state);
        if(!state.GetProperty("success").GetBoolean()||root.Int("CanMove")==0||people[12].Script.Read("EventToSabotage")!=cakeChanged)
            throw new Exception("Photo incomplete");
        if(args.Contains("changed")){
            if(!args.Contains("skip"))TestPhoneReturn(people[12]);
            else cakeChanged.Child("gameObject")["active"]=1;
            Lunch(true);
        }
        Console.WriteLine("Cake passed");
    }
}
