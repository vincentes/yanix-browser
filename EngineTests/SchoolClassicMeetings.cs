using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void SchoolClassicMeetingTest(string[] args){
        int week=int.Parse(args[1]),day=int.Parse(args[2]);
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        void Open(int w,int d){
            fuel=600000;
            if(args.Contains("absent"))Run("StudentGlobals","SetStudentExpelled",null,w+10,1);
            if(args.Contains("eliminated"))Run("GameGlobals","set_RivalEliminationID",null,2);
            Run("DateGlobals","set_Week",null,w);
            Run("DateGlobals","set_Weekday",null,d);
            Load("SchoolScene");
            Clock(30);
            PrepareRoutes(grid);
        }
        Open(week,day);
        if(manager.Int("Eighties")==0||args.Contains("absent")||args.Contains("eliminated")){
            EventRequire(classicMeetings.Count==0,"Unavailable 1989 meeting was activated.");return;
        }
        EventRequire(classicMeetings.Count==2&&classicMeetings.All(m=>m.Int("EventDay")==day),"Missing morning or follow-up meeting.");
        int rivalId=10+week;
        bool far=args.Contains("far");
        void Follow(Slot item){
            bool morning=item.Num("StartTime")==0;
            bool late=args.Contains("late")&&!morning;
            bool sabotage=args.Contains("sabotage")&&!morning;
            int progress=manager.Int("SabotageProgress");
            if(sabotage)Run(ClassicEventType,"Sabotage",item);
            var center=At(item.Child("Epicenter"));
            var listener=Vec(center.X,center.Y,center.Z-(far?25:2));
            root.Child("transform")["position"]=listener;
            int previous=item.Int("SpeechPhase"),turns=0;
            var speakers=new HashSet<int>();
            for(int j=0;j<1800&&item.Int("enabled")!=0;j++){
                if(late&&item.Int("Phase")==0){
                    people[rivalId].Script["CurrentAction"]=DialogueConstant("StudentActionType","Sleep");
                    if(people[1].Script.Int("InEvent")!=0&&people[1].Script.Num("DistanceToDestination")<.5f)
                        schoolClock["PresentTime"]=1075.5f;
                }
                Clock(6);AdvanceFrame(.2f);
                int next=item.Int("SpeechPhase");
                if(previous==next)continue;
                var line=item.ArrayOf("SpeechText")[previous] as string;
                var caption=item.Child("EventSubtitle").Read("text") as string;
                if(!string.IsNullOrWhiteSpace(line)){
                    EventRequire(far?string.IsNullOrEmpty(caption):line==caption,"Caption did not obey its scripted range.");
                    EventRequire(currentClassicLine==item&&root.Int("Eavesdropping")==I(!far),"Lost the speaker or listening state.");
                    int side=I(item.ArrayOf("SpeakerID")[previous]);
                    int id=side==1?1:rivalId;
                    var actor=people[id].Script;
                    speakers.Add(id);
                    if(Pronounceable(line)&&previous+1<item.ArrayOf("SpeechTime").Length){
                        EventRequire(speechChannels.TryGetValue("classic-meeting",out var cue)&&
                            cue.Fill?.text==line&&cue.Fill.person==id&&cue.Fill.classic&&cue.Anchor==actor.Child("transform")&&cue.Clocked,
                            "Missing classic meeting voice on turn "+previous);
                    }
                    EventRequire(actor==item.ArrayOf("Speaker")[side]&&actor.Child("CharacterAnimation").Read("clip") as string==actor.ArrayOf("AnimationNames")[2] as string,"Wrong student gestured.");
                    foreach(int index in new[]{1,2}){
                        if(late&&index==2)continue;
                        var p=people[index==1?1:rivalId];
                        var mark=At((Slot)item.ArrayOf("Location")[index]!);
                        EventRequire(p.Script.Int("InEvent")!=0&&p.Pose==20&&Vector3.Distance(p.Position,mark)<.12f,"Student missed the meeting mark.");
                    }
                    turns++;
                }
                if(previous==1&&args.Contains("spy")){
                    var spy=CurrentObserver()??throw new InvalidOperationException("No observation prompt.");
                    root.Child("transform")["position"]=spy.Child("SpySpot").Child("position");
                    Observe("Start",.05f,0,0,0);
                    for(int k=0;k<29;k++)Observe("",.05f,0,0,0);
                    EventRequire(spy.Int("Phase")==2&&root.Int("CanMove")==0,"Observer camera did not engage.");
                    Observe("B",.05f,0,0,0);
                    root.Child("transform")["position"]=listener;
                }
                if(previous==1&&args.Contains("alarm")){
                    people[rivalId].Script["Alarmed"]=1;
                    AdvanceFrame(.2f);
                    EventRequire(item.Int("enabled")==0&&currentClassicLine==null&&actionAlarms.Any(disc=>disc.Int("NoScream")==1&&disc.Int("FocusOnYandere")==1),"Alarm did not interrupt and alert witnesses.");
                    AdvanceFrame(.2f);
                    return;
                }
                if(previous==2&&(args.Contains("files")||args.Contains("crossday"))){
                    for(int k=0;k<4;k++)AdvanceFrame(.2f);
                    float time=item.Num("Timer");
                    int eventId=item.Int("EventID");
                    var view=JsonSerializer.Serialize(new float[]{listener.Num("x"),listener.Num("y"),listener.Num("z"),0,0,3,0,1});
                    var encoded=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,view))!;
                    if(args.Contains("crossday"))Open(week==1?2:1,day==5?1:5);
                    else for(int i=0;i<32;i++)AdvanceFrame(.2f);
                    SchoolResume(1,encoded);RefreshSchoolGrid(grid);
                    item=classicMeetings.Single(e=>e.Int("EventID")==eventId);
                    EventRequire(currentClassicLine==item&&item.Int("SpeechPhase")==next&&Math.Abs(item.Num("Timer")-time)<.01f,"Failed to restore an ongoing line.");
                }
                previous=next;
            }
            Console.WriteLine($"Week {week} day {day} event {item.Int("EventID")}, {turns} turns, sabotaged {item.Int("Sabotaged")}");
            EventRequire(turns>0&&speakers.SetEquals((sabotage||late)&&day==4?[1]:[1,rivalId])&&item.Int("NaturalEnd")!=0&&item.Int("enabled")==0,"Did not finish the scripted meeting.");
            EventRequire(people[1].Script.Int("InEvent")==0&&people[rivalId].Script.Int("InEvent")==0&&root.Int("Eavesdropping")==0&&currentClassicLine==null,"Meeting did not release the participants.");
            EventRequire(manager.Int("SabotageProgress")==progress+I(sabotage||late),"Wrong sabotage outcome.");
        }
        if(args.Contains("skip")){
            for(int k=0;k<13;k++)AdvanceSchedule(5,schoolClock.Num("HourTime"));
            EventRequire(classicMeetings[0].Int("NaturalEnd")!=0&&people[1].Script.Int("InEvent")==0,"A time skip left the meeting open.");
        }
        else if(!args.Contains("class"))Follow(classicMeetings[0]);
        if(args.Contains("alarm")||args.Contains("morning"))return;
        if(!args.Contains("class")){
            var rival=people[rivalId].Script;
            EventRequire(day switch{
                1=>people[1].Script.Int("ExtraBento")!=0,
                2=>schoolbag.Int("BorrowedBook")!=0,
                3=>rival.Int("GiftBox")!=0,
                4=>people[rivalId].Plan[6].Action=="Sleep",
                5=>rival.Int("VisitSenpaiDesk")!=0,
                _=>false
            },"Morning consequence was lost.");
        }
        var follow=classicMeetings[1];
        EventClass();
        if(follow.Num("StartTime")>17){
            EventClass();
            schoolClock["PresentTime"]=1034.9f;
            Clock(1);
        }
        Follow(follow);
    }
}
