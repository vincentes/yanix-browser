using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    static void EventRequire(bool condition,string reason){
        if(!condition)throw new InvalidOperationException(reason);
    }
    void EventClass(){
        JsonElement Click(string button)=>JsonSerializer.Deserialize<JsonElement>(ClassChoice(button));
        var current=Click("Attend");
        EventRequire(current.TryGetProperty("points",out var points),"Class unexpectedly blocked.");
        for(int j=0;j<points.GetInt32();j++)Click("Right");
        for(int k=0;k<10;k++)if(Click("A").GetProperty("done").GetBoolean())return;
        throw new InvalidOperationException("Class did not finish.");
    }

    void LunchEventTest(string[] args){
        if(args.Contains("fast")){
            PassTime("Open");PassTime("Right");PassTime("Up");PassTime("A");
            for(int k=0;k<8&&schoolClock.Int("TimeSkip")!=0;k++)PassTime("Tick");
            Console.WriteLine($"Skipped to {schoolClock.Num("HourTime")}, meal {mondayLunch.Int("Phase")} / {mondayLunch.Int("Finished")}");
            EventRequire(mondayLunch.Int("Finished")!=0&&manager.Int("SabotageProgress")==I(args.Contains("alternate"))&&people[1].Script.Int("Vomiting")==0,"Skipping lunch lost the scripted result.");
            return;
        }
        int phase=-1;
        string Status(Resident p)=>$"{p.Id} {p.Position} dist{p.Script.Num("DistanceToDestination")} {p.Script.Int("InEvent")}/{p.Script.Int("EventRouting")} pose{p.Pose}";
        var lunch=mondayLunch;
        var lines=new HashSet<string>();
        bool broken=args.Contains("alternate");
        bool saved=false,witnessed=false,observed=false;
        int peak=0;
        var progress=manager.Int("SabotageProgress");
        if(broken)EventRequire(((Slot)lunch.ArrayOf("Bento")[1]!).Int("Poison")!=0,"The desk choice was not retained.");
        root.Child("transform")["position"]=Vec(0,12,-31);
        for(int i=0;i<2000&&lunch.Int("enabled")!=0;i++){
            Clock(6);Advance(.2f);
            if(lunch.Int("Phase")==4&&lunch.Num("Timer")>9){
                if(args.Contains("spy")&&!observed){
                    var spy=CurrentObserver()??throw new InvalidOperationException("Missing observation prompt.");
                    var point=spy.Child("SpySpot");
                    var xyz=At(point);
                    root.Child("transform")["position"]=Vec(xyz.X+.45f,xyz.Y,xyz.Z);
                    var state=Observe("Start",.04f,0,0,0);
                    for(int j=0;j<31;j++){state=Observe("",.04f,0,0,0);Advance(.04f);}
                    Console.WriteLine("Camera "+state);
                    EventRequire(spy.Int("Phase")==2&&root.Int("CanMove")==0,"The observation gesture did not reach the camera.");
                    state=Observe("",.03f,.7f,-2f,.12f);
                    Console.WriteLine("Orbit "+state);
                    EventRequire(spy.Child("Orbit").Num("x")>180&&spy.Child("Orbit").Num("y")>0&&spy.Child("Orbit").Num("distance")<2,"Orbit input lost.");
                    if(!args.Contains("auto"))Observe("B",.04f,0,0,0);
                    observed=true;
                }
                if(args.Contains("interrupt")){
                    EventClass();Advance(.2f);
                    Console.WriteLine($"Class interruption phase {phase} finished {lunch.Int("Finished")} progress {manager.Int("SabotageProgress")-progress}");
                    EventRequire(lunch.Int("Finished")!=0&&manager.Int("SabotageProgress")==progress+I(broken),"Class interruption lost event outcome.");
                    return;
                }
                if(args.Contains("files")&&!saved){
                    var before=SchoolEvents();
                    var state=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new float[]{0,12,-31,0,0,3,0,1})))!;
                    for(int k=0;k<140;k++)Advance(.2f);
                    SchoolResume(1,state);
                    var after=SchoolEvents();
                    EventRequire(before==after,"Restoring a meal changed the event or its props.");
                    saved=true;
                }
                witnessed|=people[11].Script.Child("Bento").Int("active")!=0;
            }
            if(phase!=lunch.Int("Phase")||i%300==0){
                peak=Math.Max(peak,order.Count(p=>p.Script.Int("MealStarted")!=0));
                phase=lunch.Int("Phase");
                Console.WriteLine($"Phase {phase} at {schoolClock.Num("HourTime")} timer {lunch.Num("Timer")}\n {Status(people[1])}\n {Status(people[11])}\n {Status(people[10])}");
            }
            string line=lunch.Child("EventSubtitle").Read("text")?.ToString()??"";
            if(line!=""&&lunch.Num("Scale")>.5f)lines.Add(line);
        }
        Console.WriteLine($"Lunch ended {lunch.Int("Finished")}/{lunch.Int("Sabotaged")} lines {lines.Count} progress {manager.Int("SabotageProgress")-progress}");
        if(args.Contains("spy"))EventRequire(observed&&lunch.Child("Spy").Int("Phase")==0&&root.Int("CanMove")!=0,"Camera did not release the player.");
        Console.WriteLine($"Observed {peak} simultaneous meals, restored={saved}.");
        EventRequire(witnessed&&peak>8&&(!args.Contains("files")||saved),"Lunch props missing.");
        EventRequire(phase==7&&lunch.Int("Finished")!=0&&lines.Count>5,"Rooftop lunch did not finish.");
        EventRequire(lunch.Int("Sabotaged")==I(broken)&&manager.Int("SabotageProgress")==progress+I(broken),"Unexpected lunch outcome.");
        if(broken){
            var person=people[1];
            EventRequire(person.Script.Int("Vomiting")!=0,"Missing follow-up.");
            int last=-1;
            for(int j=0;j<1200&&person.Script.Int("Vomiting")!=0;j++){
                Clock(6);Advance(.2f);
                if(last!=person.Script.Int("VomitPhase")){
                    last=person.Script.Int("VomitPhase");
                    Console.WriteLine($"Follow-up {last} {person.Position} {person.Script.Child("CharacterAnimation").Read("clip")}");
                }
            }
            EventRequire(person.Script.Int("Vomiting")==0&&person.Script.Int("Routine")==1,"Follow-up did not resolve.");
        }
        EventRequire(people[1].Script.Int("InEvent")==0&&people[10].Script.Int("InEvent")==0&&people[11].Script.Int("InEvent")==0,"Events did not release all three students.");
    }

    public void SchoolEventTest(string[] args){
        var index=Array.IndexOf(args,"date");
        if(index>=0){
            fuel=400000;
            if(args.Contains("mic"))Run("PlayerGlobals","set_DirectionalMic",null,1);
            if(args.Contains("meeting")&&args.Contains("loner")){
                Run("GameGlobals","set_ReputationsInitialized",null,1);
                Run("StudentGlobals","SetStudentReputation",null,10,-40);
            }
            if(args.Contains("meeting")&&args.Contains("alternate"))Run("StudentGlobals","SetStudentExpelled",null,81,1);
            Run("DateGlobals","set_Week",null,int.Parse(args[index+1]));
            Run("DateGlobals","set_Weekday",null,int.Parse(args[index+2]));
            Load("SchoolScene");
            Clock(30);
        }
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        EventRequire((SchoolSale()=="true")==(manager.Int("Eighties")==0&&manager.Int("Week")==2&&people.ContainsKey(12)),"Sale visible in the wrong week.");
        if(manager.Int("Eighties")==0&&manager.Int("Week")==2&&people.ContainsKey(11))EventRequire(people[10].Leader==11,"Raibaru followed the wrong student in week 2.");
        if(args.Contains("bag")){TestSchoolbag(args);return;}
        if(args.Contains("meeting")){TestFriendMeeting(args);return;}
        if(args.Contains("weekly")){VerifyRivalWeek(args);return;}
        if(args.Contains("friday")){FridayCheck(args);return;}
        if(args.Contains("contact")){ContactTest(args);return;}
        if(args.Contains("lockers")){LockerTest(args);return;}
        if(args.Contains("crossday")){CrossDayTest();return;}
        if(args.Contains("after")){AfternoonTest(args);return;}
        if(args.Contains("gate")){MorningTest(args);return;}
        if(manager.Int("Eighties")!=0||index>=0){
            EventRequire(mondayDesk.Int("enabled")==0&&mondayPlaza.Int("enabled")==0&&mondayLunch.Int("enabled")==0,"Monday events enabled on the wrong day.");
            if(args.Contains("plaza"))ThursdayConversation();
            if(args.Contains("book"))BookTest(args);
            if(args.Contains("ordinary")){
                EventClass();
                int peak=0;
                for(int i=0;i<430;i++){
                    Clock(6);Advance(.2f);
                    peak=Math.Max(peak,order.Count(p=>p.Script.Int("MealStarted")!=0));
                }
                EventRequire(peak>10,"Students did not start lunch.");
                EventClass();
                Advance(.2f);Advance(.2f);
                EventRequire(!order.Any(p=>p.Script.Int("MealStarted")!=0),"Lunch continued after class.");
                Console.WriteLine($"Lunch peak {peak}, afternoon {schoolClock.Num("HourTime")}.");
            }
            return;
        }
        if(args.Contains("tour")){ConversationTest(args);return;}
        bool available()=>facilities.Values.Any(p=>p.Type=="BentoScript"&&FacilityAvailable(p));
        EventRequire(!available(),"Lunch visible before the desk event.");
        EventRequire(people[11].Plan[2].Action=="PlaceBag","No bag placement in the morning schedule.");
        if(args.Contains("startup")){
            schoolClock["Period"]=0;
            Advance(.03f);Advance(.03f);Advance(.03f);
            EventRequire(mondayDesk.Int("enabled")!=0,"Event canceled before the first clock tick.");
            Clock(1);
        }
        bool saved=false,close=args.Contains("near");
        var desk=new HashSet<string>();
        var plaza=new HashSet<string>();
        int threshold=args.Contains("early")?0:args.Contains("during")?420:args.Contains("middle")?1340:2400;
        if(args.Contains("skip")){
            PassTime("Open");PassTime("Up");PassTime("A");
            for(int k=0;k<10&&schoolClock.Int("TimeSkip")!=0;k++)PassTime("Tick");
            EventRequire(available()&&mondayDesk.Int("Finished")!=0&&mondayPlaza.Int("enabled")==0,"Missed event progression during time skip.");
            Console.WriteLine($"Skipped to {schoolClock.Num("HourTime")} after phase {mondayPlaza.Int("EventPhase")}.");
            return;
        }
        for(int i=0;i<threshold;i++){
            Clock(6);
            var actor=people[11];
            if(close){
                var p=actor.Position;
                root.Child("transform")["position"]=Vec(p.X+1.6f,p.Y,p.Z+1.3f);
            }
            Advance(.2f);
            var label=mondayDesk.Child("EventSubtitle");
            string line=label.Read("text")?.ToString()??"";
            float scale=label.Child("transform").Child("localScale").Num("x");
            if(MorningDue||FriendMeetingDue(schoolClock.Num("HourTime")))continue;
            // EndEvent clears text and can leave the previous scale on the shared label.
            if(!close&&line.Length>0)EventRequire(scale==0,$"Subtitle visible outside event range. frame={i}, scale={scale}, length={line.Length}, at={At(root.Child("transform"))}, actor={actor.Position}.");
            if(line!=""&&scale>0){
                var set=mondayDesk.Int("enabled")!=0?desk:plaza;
                if(set.Add(line))Console.WriteLine($"Heard {(set==desk?"desk":"plaza")} #{set.Count} at {schoolClock.Num("HourTime")}");
                if(!saved&&args.Contains("save")&&set.Count==2&&set==(args.Contains("plaza")?plaza:desk)){
                    var before=SchoolEvents();
                    var state=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new float[]{actor.Position.X+1.6f,actor.Position.Y,actor.Position.Z+1.3f,0,0,3,0,1})))!;
                    for(int k=0;k<110;k++)Advance(.2f);
                    SchoolResume(1,state);
                    EventRequire(before==SchoolEvents(),"The restored event does not match its saved frame.");
                    saved=true;
                }
            }
            if(mondayDesk.Int("Finished")!=0&&mondayPlaza.Int("enabled")==0)break;
        }
        if(args.Contains("save"))EventRequire(saved,"Did not reach the save point.");
        if(threshold==2400){
            EventRequire(mondayDesk.Int("Finished")!=0&&mondayPlaza.Int("EventPhase")==mondayPlaza.ArrayOf("EventSpeech").Length,"Conversation did not finish.");
            EventRequire(!close||desk.Count==4&&plaza.Count==6,"Dialogue incomplete.");
            EventRequire(available()&&people[11].Script.Int("InEvent")==0&&people[10].Script.Int("InEvent")==0,"Desk objects or characters not released.");
        }
        if(args.Contains("alternate")){
            Carry("Take",281834);
            Facility(280419,0,[]);
        }
        EventClass();
        Console.WriteLine($"Lunch {schoolClock.Num("HourTime")} period {schoolClock.Int("Period")} with events {mondayDesk.Int("enabled")}/{mondayPlaza.Int("enabled")}");
        EventRequire(mondayDesk.Int("enabled")==0,"Morning controller stayed enabled after class.");
        if(args.Contains("lunch"))LunchEventTest(args);
    }
}
