using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void SchoolNoteTest(string[] args){
        int id=int.Parse(args[1]);
        bool unknown=args.Contains("unknown"),send=args.Contains("send"),refuse=args.Contains("refuse");
        bool reject=args.Contains("reject"),restore=args.Contains("save"),full=args.Contains("crowd");
        int spot=args.Contains("roof")?9:args.Contains("behind")?8:args.Contains("class")?4:7;
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        fuel=1000000;
        Run("DateGlobals","set_Week",null,args.Contains("second")?2:args.Contains("--classic")&&id is >11 and <=20?id-10:1);
        Run("DateGlobals","set_Weekday",null,args.Contains("friday")?5:3);
        Run("GameGlobals","set_EightiesTutorial",null,0);
        if(!unknown)Run("StudentGlobals","SetStudentPhotographed",null,id,1);
        Load("SchoolScene");Clock(30);PrepareRoutes(grid);
        bool classic=manager.Int("Eighties")!=0;
        Resident P()=>people[id];
        Slot S()=>P().Script;
        Slot L()=>selectedLocker;
        Slot N()=>noteWindow!;
        string Text()=>dialogueSubtitle.Child("Label").Read("text") as string??"";
        JsonElement Note(string key)=>JsonSerializer.Deserialize<JsonElement>(SchoolNote(key));
        JsonElement Phone(string key)=>JsonSerializer.Deserialize<JsonElement>(SchoolPhone(key));
        void Stand(Slot source){
            var v=At(source.Child("transform"));
            root.Child("transform")["position"]=Vec(v.X+.46f,0,v.Z);
        }
        void Hour(float hour){schoolClock["HourTime"]=hour;schoolClock["PresentTime"]=hour*60;}
        void Advance(float dt=.1f){
            if(full){Clock((int)Math.Round(dt*30));AdvanceFrame(dt);return;}
            Hour(schoolClock.Num("HourTime")+dt/360);
            delta=dt;fuel=900000;
            TickLockerFinder(dt);TickStudentSpeech();StepDialogue(dt);
            TickResident(P(),dt,schoolClock.Num("HourTime"));
            CrowdPositions();
        }
        void Resume(){
            float age=L().Num("Timer"),timer=S().Num("MeetTimer");
            var view=JsonSerializer.Serialize(new float[]{4,0,-31,0,0,3,0,1});
            var save=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,view))!;
            if(args.Contains("cold")){
                // Load through a fresh scene with no portraits cached in the directory.
                Load("SchoolScene");PrepareRoutes(grid);
            }
            SchoolResume(1,save);RefreshSchoolGrid(grid);
            EventRequire(L().Read("Student")==S()&&Math.Abs(L().Num("Timer")-age)<.0001f&&
                Math.Abs(S().Num("MeetTimer")-timer)<.0001f,"Load lost appointment state");
        }

        if(send)for(int k=0;k<520;k++)Advance();
        EventRequire(!Note("Find").GetProperty("finding").GetBoolean(),"Remote locker prompt");
        Stand(lockerFinder);
        EventRequire(Note("Find").GetProperty("finding").GetBoolean(),"Finder did not open");
        EventRequire(Phone("Open").GetProperty("page").GetString()=="Students","No portrait directory");
        int cols=directory.Int("Columns");
        for(int j=0;j<(id-1)/cols;j++)Phone("Down");
        for(int j=0;j<(id-1)%cols;j++)Phone("Right");
        EventRequire(directory.Int("StudentID")==id,"Wrong highlighted student");
        var info=Phone("A");
        // The title initializes the 1989 directory. StudentInfoMenu.Start also
        // identifies the current rival even in a new modern profile.
        if(unknown&&!classic&&id!=manager.Int("RivalID")||args.Contains("excluded")){
            EventRequire(PhonePage()=="Students","Restricted student selected");
            Phone("B");
            EventRequire(PhonePage()==""&&directory.Int("FindingLocker")==0,"Cancel left the finder open");
            return;
        }
        EventRequire(info.GetProperty("page").GetString()=="Student","No profile page");
        Phone("A");TickLockerFinder(.1f);
        var at=At(S().Child("MyLocker"));
        at.Y+=1.355f;
        float distance=Vector3.Distance(at,At(L().Child("transform")));
        EventRequire(PhonePage()==""&&L().Read("Student")==S()&&lockerArrow.Int("active")==1&&
            L().Child("gameObject").Int("active")!=0&&Math.Abs(distance-.33333f)<.001f,"Locker did not follow student selection");
        if(restore)Resume();
        Stand(L());
        if(args.Contains("private")){
            if(classic)police.Child("EndOfDay")["LearnedAboutPhotographer"]=1;
            else{
                var learned=police.Child("EndOfDay").ArrayOf(args.Contains("second")?"LearnedRival2Info":"LearnedRival1Info");
                learned[1]=learned[2]=1;
            }
        }
        EventRequire(Note("Compose").GetProperty("show").GetBoolean()&&root.Int("CanMove")==0,"Paper did not open");
        void Choose(int i){
            Note("A");
            for(int j=1;j<i;j++)Note("Down");
            EventRequire(N().Int("SubSlot")==i,"Selection did not track");
            if(N().Int("Slot")==2){
                EventRequire(N().Child(i>7?"Private":"NotPrivate").Int("active")==1&&
                    ((Slot)N().ArrayOf("MapIcons")[i]!).Int("enabled")==1,"Missing privacy hint or pin");
            }
            Note("A");
        }
        if(args.Contains("cancel")){
            Choose(10);EventRequire(N().Int("Selecting")==1,"Locked subject was selected");
            Note("B");Note("X");
            EventRequire(N().Int("Show")==1&&N().Int("Selecting")==0,"Incomplete letter submitted");
            Hour(8);Note("Up");Choose(1);
            EventRequire(N().Int("Selecting")==1,"Expired time selectable");
            Note("B");Note("B");
            EventRequire(N().Int("Show")==0&&L().Int("NoteLeft")==0&&root.Int("CanMove")!=0,"Cancel consumed the note");
            return;
        }
        if(args.Contains("bully")){
            S()["Bullied"]=1;
            PhotoSummary("{\"1\":[1,0,0,0,0,81]}");
        }
        int subject=args.Contains("bully")?7:args.Contains("private")?10:reject?6:id==2?classic?7:8:S().Int("Persona") switch{
            1=>1,2=>2,3=>3,4=>1,5=>7,6=>5,10=>6,12=>7,13=>3,15=>3,16=>7,17=>4,_=>8};
        bool late=args.Contains("late"),friday=args.Contains("friday");
        Choose(subject);Note("Down");Choose(spot);Note("Down");Choose(friday?10:late?1:3);
        Console.WriteLine($"Student {id}, persona {S().Int("Persona")}, topic {subject}, destination {spot}");
        var finish=Note("X");
        EventRequire(L().Int("NoteLeft")!=0&&root.Int("CanMove")!=0&&!finish.GetProperty("show").GetBoolean()&&
            lockerArrow.Int("active")==0&&lockerFinder.Read("TargetedStudent")==S(),"Letter not left");
        bool success=L().Int("Success")!=0;
        EventRequire(success==(!reject&&!friday),"Wrong response to note");
        if(restore)Resume();
        if(args.Contains("friend")){
            S()["Friend"]=1;
            S().Child("Reputation")["Reputation"]=100f;
        }
        if(send){
            JsonElement Talk(string key)=>JsonSerializer.Deserialize<JsonElement>(SchoolDialogue(id,key));
            var speaker=At(S().Child("transform"));
            root.Child("transform")["position"]=Vec(speaker.X+1,speaker.Y,speaker.Z);
            var open=Talk("Open");
            EventRequire(wheel.Child("LockerWindow").Int("active")==1,"No locker reminder");
            var say=Talk("B");
            EventRequire(say.GetProperty("page").GetString()=="Reply"&&root.Int("Interaction")==
                DialogueConstant("YandereInteractionType","SendingToLocker"),"B did not reach the native reminder");
            var reply=Talk("A");
            Console.WriteLine("Reminder "+reply.GetProperty("line"));
            for(int i=0;i<4&&partner!=null;i++)Talk("A");
            if(refuse){
                EventRequire(S().Int("SentToLocker")==0&&L().Int("NoteLeft")==1&&S().Int("Routine")==1,"Refusal consumed note");
                return;
            }
            EventRequire(S().Int("SentToLocker")!=0,"Not sent to locker");
            Stand(L());
        }
        if(args.Contains("alarm")){
            S()["Alarmed"]=1;
            TickLockerFinder(.1f);
            EventRequire(lockerFinder.Read("TargetedStudent")==null&&lockerFinder.Child("Prompt").Int("enabled")==1,"Alarm did not release directory");
            return;
        }
        if(args.Contains("skip")){
            bool expire=args.Contains("expire");
            PassTime("Open");timetable["TargetTime"]=expire?454:451;PassTime("A");
            for(int i=0;i<9&&schoolClock.Int("TimeSkip")!=0;i++)PassTime("Tick");
            Console.WriteLine($"Skipped to {schoolClock.Num("HourTime")}, at {P().Position} meeting {S().Int("Meeting")} waiting {S().Num("MeetTimer")} target {S().Num("MeetTime")} letter {L().Int("NoteLeft")} routine {S().Int("Routine")} destination {At(S().Child("CurrentDestination"))}");
            EventRequire(L().Int("NoteLeft")==0&&S().Int("Meeting")==I(!expire)&&
                (expire?lockerFinder.Read("TargetedStudent")==null:S().Num("MeetTimer")>0),"Missed skipped meeting");
            return;
        }
        bool held=false;
        int voices=0,phase=1;
        for(int k=0;k<1800&&L().Int("NoteLeft")!=0;k++){
            Advance(full?.2f:.1f);
            if(L().Int("CheckingNote")==0)continue;
            if(!held&&L().Num("Timer")>4){
                EventRequire(L().Child("NewNote").Child("transform").Read("parent")==S().Read("LeftHand"),"Letter not attached");
                EventRequire(S().Child("CharacterAnimation").Read("clip")==S().Read(success?"KeepNoteAnim":"TossNoteAnim"),"Wrong note clip");
                held=true;
                if(restore)Resume();
            }
            int now=L().Int("Phase");
            if(now!=phase&&now<=3){
                float expected=now==2?2.333333f:success?10.166667f:9.666667f;
                EventRequire(Math.Abs(expected-L().Num("Timer"))<.22f,"Wrong gesture timing");
                var spoken=speechChannels.Values.Where(line=>line.Speaker==id&&line.Number>0).ToArray();
                Console.WriteLine($"At {L().Num("Timer")} {Text()} ({string.Join(',',spoken.Select(line=>line.Number))})");
                EventRequire(spoken.Length==1&&!speechChannels.Values.Any(l=>l.Fill?.person==id),"Recording missing or duplicated");
                voices++;
            }
            phase=now;
        }
        Console.WriteLine($"Read at {P().Position}, phase {P().Phase}, checking {S().Int("CheckingNote")}, meeting {S().Int("Meeting")}");
        EventRequire(voices==2&&held&&L().Int("NoteLeft")==0&&S().Int("CheckingNote")==0&&S().Int("InEvent")==0,"Student stuck at locker");
        if(!success){
            EventRequire(S().Num("MeetTime")==0&&lockerFinder.Read("TargetedStudent")==null,"Rejection failed");
            var rigid=L().Child("DiscardedPaper").Child("Rigidbody");
            EventRequire(Math.Abs(rigid.Child("velocity").Num("y")-2)<.0001f,"Paper was not tossed");
            return;
        }
        EventRequire(S().Read("MeetSpot")==manager.Child("MeetSpots").ArrayOf("List")[spot]&&
            (late?S().Int("Meeting")==1:S().Num("MeetTime")==7.5f),"Bad appointment");
        if(!late){
            for(int k=0;k<180;k++)Advance();
            Hour(7.51f);
        }
        bool arrived=false;
        for(int k=0;k<1500&&lockerFinder.Read("TargetedStudent")!=null;k++){
            Advance(full?.2f:.1f);
            if(!arrived&&S().Num("MeetTimer")>2){
                var point=At(S().Child("MeetSpot"));
                EventRequire(Vector3.Distance(point,P().Position)<.4f&&S().Int("Meeting")==1,"Missed meeting position");
                EventRequire(S().Int("Drownable")==I(spot==7)&&S().Int("Pushable")==I(spot==9),"Wrong meeting behavior");
                if(args.Contains("bully")){
                    VerifyHelp(args,manager.Child("FragileOfferHelp"));
                    return;
                }
                if(spot>7&&id==manager.Int("RivalID")){
                    var offer=manager.Child(classic?"EightiesOfferHelp":"OsanaOfferHelp");
                    EventRequire(offer.Read("Student")==S()&&offer.Int("enabled")==1&&offer.Child("Prompt").Int("enabled")==1&&
                        At(offer.Child("transform"))==At((Slot)offer.ArrayOf("Locations")[spot-6]!),"No private appointment");
                    if(full&&restore){
                        // Resume with the normal morning routine and the full
                        // crowd advancing before the player can press the prompt.
                        Resume();
                        for(int i=0;i<20;i++)Advance();
                        offer=manager.Child(classic?"EightiesOfferHelp":"OsanaOfferHelp");
                        EventRequire(PendingHelp()==offer,"Restored appointment interrupted");
                    }
                    if(args.Contains("offer")){VerifyHelp(args,offer);return;}
                }
                arrived=true;
                Console.WriteLine($"Arrived {P().Position} {S().Child("CharacterAnimation").Read("clip")}");
                if(restore)Resume();
            }
        }
        Console.WriteLine($"At {P().Position}, destination {At(S().Child("CurrentDestination"))}, phase {P().Phase}, timer {S().Num("MeetTimer")} {Text()}");
        EventRequire(arrived&&lockerFinder.Read("TargetedStudent")==null&&S().Int("Meeting")==0&&S().Int("Routine")!=0,"Did not resume");
    }
}
