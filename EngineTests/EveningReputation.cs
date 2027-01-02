sealed partial class Player
{
    public void TestEveningReputation(string[] args){
        int week=args.Contains("week2")?2:1;
        int id=10+week;
        bool miss=args.Contains("miss"),severe=args.Contains("severe");
        bool threshold=args.Contains("threshold")||severe;
        fuel=600000;
        Run("DateGlobals","set_Week",null,week);
        Run("DateGlobals","set_Weekday",null,1);
        Load("SchoolScene");Clock(30);
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        double Score()=>Number(manager.ArrayOf("StudentReps")[id]);
        bool Pending()=>Truth(Run("StudentGlobals","get_UpdateRivalReputation",null));
        EventRequire(manager.Int("Eighties")==0&&manager.Int("RivalID")==id&&!Pending(),"Wrong beginning of week");
        // The services controller sets its fourth price on the first visit.
        int cost=week*10;
        foreach(var bug in CurrentCampusActions().Where(a=>a.Key=="PlantBug").ToArray()){
            if(inventory.Int("PantyShots")>=cost)break;
            IndirectStand(nav!.Point(nav.Nearest(bug.At)));
            EventRequire(IndirectCall("PlantBug",bug.Site).GetProperty("ok").GetBoolean(),"Service points unavailable");
        }
        foreach(string button in "Open A Right A Down Down Down A Close".Split(' '))SchoolPhone(button);
        EventRequire(manager.Int("EmbarassingSecret")==1&&inventory.Int("PantyShots")==0,"Service purchase failed");
        if(threshold){
            // Stay clear of the first threshold until the post takes effect.
            for(int day=1;day<=4;day++){
                for(int i=0;i<680;i++){Clock(6);AdvanceFrame(.2f);}
                TestSchoolGossip(id,-150,-70);
                StudyForOutcome(4);StudyForOutcome(4);
                if(Score()<=-50||day==4)break;
                TestFollowingMorning();
            }
            EventRequire(Score() is <=-50 and >-100,"Incorrect pre-post reputation "+Score());
        }
        double before=Score();
        ConcludeSchool();
        EventRequire(scene=="HomeScene"&&Night,"No evening after class");
        var actions="Open:3 A A A Down Down "+(week==2?"Right ":"")+"A A Right A Up "+(week==2?"Up ":"")+
            "A Right A Up "+(miss?"Up Up ":week==2?"Up ":"")+"A";
        foreach(var button in actions.Split(' '))Bedroom(button);
        var state=IndirectRead(Bedroom("X"));
        var computer=room.Child("HomeInternet");
        float timer=computer.Num("Timer");
        EventRequire(state.GetProperty("posting").GetBoolean()&&timer is >0 and <.05f,"Post did not start at the first frame");
        Bedroom("B");
        EventRequire(computer.Num("Timer")==timer,"Back advanced or dismissed the post");
        bool skip=args.Contains("skip");
        if(skip){
            Bedroom("A");
            EventRequire(computer.Num("Timer")-timer is >2f and <2.05f,"Confirm did not advance the post");
        }
        EventRequire(computer.Int("Posted")==1&&computer.Int("Student")==id&&computer.Int("Success")==I(!miss),"Incorrect post");
        int frames=0;
        while(frames<450&&state.GetProperty("posting").GetBoolean()){
            state=IndirectRead(Bedroom("Step:5"));
            frames+=5;
        }
        int expectedFrames=(miss?5:13)*30-(skip?60:0);
        EventRequire(Math.Abs(frames-expectedFrames)<5&&Pending()!=miss&&computer.Int("PostSequence")==0,"Post duration or result incorrect "+frames);
        Bedroom("B");Bedroom("B");
        Campaign.Travel(this,IndirectRead(Sleep()),true);
        Campaign.Travel(this,IndirectRead(Depart()),true);
        Clock(6);
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        double expected=before-(miss?0:50);
        EventRequire(Score()==expected,"Wrong score on arrival "+Score()+" expected "+expected);
        if(args.Contains("save"))SaveIndirectTest();
        EventRequire(Score()==expected,"Post applied twice on resume");
        Console.WriteLine($"Week {week} before {before} after {Score()}");
        if(!threshold){
            TestFollowingMorning();
            EventRequire(!Pending()&&Score()==expected,"Post repeated the following morning");
            return;
        }
        if(severe){
            for(int i=0;i<680;i++){Clock(6);AdvanceFrame(.2f);}
            TestSchoolGossip(id,-150);
        }
        StudyForOutcome(4);StudyForOutcome(4);
        ConcludeSchool(severe);
        EventRequire(!Pending()&&I(Run("GameGlobals","get_RivalEliminationID",null))==(severe?9:8)&&
            I(Run("GameGlobals","get_SpecificEliminationID",null))==(severe?19:4)&&
            preferences.Int(severe?"Suicide":"Bully")==1,"Missing end-of-day result");
        if(severe)for(int i=0;i<8&&scene=="SuicideScene";i++)Tick("",120,1f/30);
        EventRequire(scene=="HomeScene","No return home");
    }
}
