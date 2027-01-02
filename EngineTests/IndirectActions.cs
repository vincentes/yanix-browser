using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    JsonElement IndirectCall(string cmd="List",int site=0,int id=0)=>JsonSerializer.Deserialize<JsonElement>(CampusActions(cmd,site,id));
    void SaveIndirectTest(){
        var at=At(root.Child("transform"));
        string state=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new[]{at.X,at.Y,at.Z,0,0,3,0,1})))!;
        SchoolResume(1,state);
    }
    void IndirectStand(Vector3 at)=>ObservePlayer(at.X,at.Y,at.Z,0,0,0,false,0,false,[]);
    JsonElement ConcludeSchool(bool expectStory=false,bool expectArrest=false){
        if(!dayEnded&&schoolClock.Num("HourTime")<15.5f){
            PassTime("Open");
            for(int n=0;n<10;n++)PassTime("Up");
            PassTime("A");
            for(int n=0;n<85&&schoolClock.Int("TimeSkip")!=0;n++)PassTime("Tick");
        }
        var result=JsonSerializer.Deserialize<JsonElement>(EndSchool(dayEnded?"Results":"Gate"));
        if(result.TryGetProperty("evidence",out _))result=JsonSerializer.Deserialize<JsonElement>(EndSchool("Confirm"));
        for(int n=0;n<60&&scene=="SchoolScene";n++){
            result=JsonSerializer.Deserialize<JsonElement>(EndSchool("Continue"));
            if(result.TryGetProperty("end",out var end)&&end.GetBoolean())break;
        }
        if(expectArrest){
            EventRequire(scene=="SchoolScene"&&result.GetProperty("end").GetBoolean()&&
                result.GetProperty("cause").GetString()=="EndOfDay"&&endOfDay.Int("GameOver")==1&&
                endOfDay.Int("Phase")==100,"Missing investigation loss "+result);
            return result;
        }
        EventRequire(expectStory?scene=="SuicideScene":scene is "CalendarScene" or "HomeScene","could not leave school from "+scene);
        fuel=500000;
        return result;
    }
    internal void TestCaseDay(){
        TestWeaponMethods(["weaponmethods","checklist","storecase","nextday"]);
        ConcludeSchool();
        EventRequire(scene=="CalendarScene"&&I(Run("StudentGlobals","get_Prisoners",null))==1&&I(Run("StudentGlobals","get_Prisoner1",null))==24&&
            I(Run("StudentGlobals","GetStudentKidnapped",null,24))!=0,"missing overnight result");
    }
    void TestCaseHandOff(int id){
        var at=At(tranqCase!.Child("transform"));
        Console.WriteLine($"Testing case {id} at {at}");
        IndirectStand(at-Vector3.UnitX*.5f);
        EventRequire(!IndirectCall("StoreCaptive",276584,id).GetProperty("ok").GetBoolean(),"back of case");
        IndirectStand(at+Vector3.UnitX*.5f);
        EventRequire(!IndirectCall("StoreCaptive",276584,id+1).GetProperty("ok").GetBoolean(),"wrong student");
        EventRequire(IndirectCall("StoreCaptive",276584,id).GetProperty("ok").GetBoolean(),"case interaction");
        EventRequire(tranqCase.Int("Occupied")==1&&tranqCase.Int("VictimID")==id&&root.Int("CanMove")==0,"case did not start");
        for(int i=0;i<25;i++)StepCampusActions(.1f);
        SaveIndirectTest();
        for(int i=0;i<66;i++)StepCampusActions(.1f);
        EventRequire(tranqCase.Int("Open")==0&&tranqCase.Int("Animate")==0&&tranqCase.Int("VictimID")==id&&
            root.Int("CanMove")!=0&&root.Int("Dragging")==0&&HeldStudent==null&&!VisibleBody(people[id].Script.Child("Ragdoll")),"case did not close");
        EventRequire(police.Int("Corpses")==0&&Pools.Length==0,"counted as a death");
        EventRequire(!IndirectCall("StoreCaptive",276584,id).GetProperty("ok").GetBoolean(),"reused case");
    }


    void IdentifyForAssignment(int id){
        if(I(manager.ArrayOf("StudentPhotographed")[id])!=0)return;
        var p=people[id];
        IndirectStand(p.Position+Pos(Facing(p.Yaw)));
        SchoolCamera("Open",0);
        SchoolCamera("Snap",id);
        SchoolCamera("Review",0);
        SchoolCamera("X",0);
        SchoolPhone("B");
        SchoolCamera("Close",0);
        EventRequire(I(manager.ArrayOf("StudentPhotographed")[id])!=0,"camera could not identify student "+id);
    }

    internal void TestSchoolAssignment(int id,int target=11){
        Console.WriteLine($"Testing assignment {id}/{target}");
        var p=people[id];
        var s=p.Script;
        EventRequire(s.Int("Slave")==1&&s.Int("FragileSlave")==0&&p.Current.Action=="Slave"&&s.Int("IndirectMotion")==1,
            "missing next-day student");
        bool Give()=>IndirectCall("AssignTarget",0,id).GetProperty("ok").GetBoolean();
        IndirectStand(p.Position);
        EventRequire(!Give(),"empty hands accepted");
        if(target!=11)IdentifyForAssignment(target);
        var w=props.Values.First(prop=>prop.Type=="WeaponScript"&&prop.Script.Int("Concealable")!=0&&prop.Script.Int("Type")==1&&OnFloor(prop));
        var pickup=At(w.Script.Child("transform"));
        IndirectStand(nav!.Point(nav.Nearest(pickup)));
        Carry("Take",w.Key);
        EventRequire(Equipped==w.Script&&!Give(),"out-of-range assignment");
        void Open(){
            IndirectStand(nav!.Point(nav.Nearest(p.Position)));
            EventRequire(Give(),"missing picker");
            SchoolPhone("Open");
            EventRequire(PhonePage()=="Students"&&directory.Int("Targeting")==1,"wrong selection page");
        }
        Open();
        SchoolPhone("A");
        EventRequire(PhonePage()=="Students","ineligible student accepted");
        SchoolPhone("B");
        StepCampusActions(.1f);
        EventRequire(PhonePage()==""&&s.Int("Hunting")==0&&Equipped==w.Script&&directory.Int("Targeting")==0,"cancel consumed item");
        Open();
        SchoolPhone("Down");SchoolPhone("Down");SchoolPhone("A");SchoolPhone("B");
        EventRequire(PhonePage()=="Students"&&directory.Int("Targeting")==1,"back closed selection");
        SchoolPhone("Close");
        EventRequire(PhonePage()==""&&s.Int("Hunting")==0&&Equipped==w.Script&&directory.Int("Targeting")==0,"close consumed item");
        Open();
        int columns=directory.Int("Columns");
        for(int i=0;i<(target-1)/columns;i++)SchoolPhone("Down");
        for(int i=0;i<(target-1)%columns;i++)SchoolPhone("Right");
        EventRequire(directory.Int("StudentID")==target,"wrong highlighted student");
        SchoolPhone("A");
        EventRequire(PhonePage()=="Student"&&profile.Int("CurrentStudent")==target,"could not inspect target");
        SchoolPhone("A");
        EventRequire(PhonePage()==""&&s.Int("Hunting")!=0&&s.Read("HuntTarget")==people[target].Script&&s.Read("MyWeapon")==w.Script&&
            Equipped==null&&w.Script.Int("AssignmentOwner")==id&&!OnFloor(w)&&w.Script.Int("FingerprintID")==id&&!Give(),"weapon transfer or target selection failed");
        CheckAssignmentSequence(id,target,false);
        EventRequire(OnFloor(props[w.Key])&&Vector3.Distance(people[id].Position,At(props[w.Key].Script.Child("transform")))<1.1f,"item did not return to the floor");
    }

    void CheckAssignmentSequence(int id,int target,bool fragile){
        bool walking=false,paired=false,failed=false;
        for(int i=0;i<1800&&!people[id].Finished;i++){
            Clock(6);AdvanceFrame(.2f);
            var s=people[id].Script;
            int phase=s.Int("MurderSuicidePhase");
            failed|=phase==9;
            if(!walking&&phase==1||!paired&&phase is 3 or 9){
                walking=true;paired|=phase is 3 or 9;
                SaveIndirectTest();
                EventRequire(people[id].Script.Read("HuntTarget")==people[target].Script,"target lost on reload");
            }
        }
        var source=people[id];var recipient=people[target];
        EventRequire(source.Finished&&source.Script.Int("DeathType")==8&&source.Script.Read("MyWeapon")==null&&
            manager.Int("MurderTakingPlace")==0&&walking&&paired,"event never finished");
        EventRequire(recipient.Finished!=failed&&recipient.Script.Int("IndirectMotion")==0&&police.Int("Corpses")== (failed?1:2),"target or evidence outcome");
        if(!failed)EventRequire(recipient.Script.Int("MurderedByStudent")==1&&recipient.Script.Int("MurderedByFragile")==I(fragile)&&
            recipient.Script.Int("DeathType")==8,"wrong assignment outcome");
        for(int i=0;i<8;i++)StepCampusActions(.2f);
        EventRequire(police.Int("Corpses")== (failed?1:2),"duplicate evidence");
    }
    static JsonElement IndirectRead(string raw)=>JsonSerializer.Deserialize<JsonElement>(raw);
    JsonElement SayAt(int id,string input)=>IndirectRead(SchoolDialogue(id,input));
    void AskStudent(Resident p,string sequence){
        IndirectStand(p.Position+Pos(Facing(p.Yaw)));
        foreach(var button in sequence.Split(' '))SayAt(p.Id,button);
    }
    void TakeSchoolItem(int key){
        var at=At(props[key].Script.Child("transform"));
        IndirectStand(nav!.Point(nav.Nearest(at)));
        Carry("Take",key);
    }
    void CompleteFriendTask(Resident p){
        AskStudent(p,"Open Select5 A A A A A A");
        if(manager.Int("Eighties")!=0){
            var station=workstations.Values.First(w=>WorkButton(w)>=0);
            var at=At(station.Script.Child("transform"));
            IndirectStand(nav!.Point(nav.Nearest(at)));
            var work=IndirectRead(SchoolWork(station.Key,0));
            for(int i=0;i<40&&work.GetProperty("busy").GetBoolean();i++)work=IndirectRead(SchoolWork(station.Key,6));
        }else TakeSchoolItem(282554);
        for(int i=0;i<12;i++)AdvanceFrame(.2f);
        AskStudent(p,"Open Select5 A A A");
        for(int i=0;i<12;i++)AdvanceFrame(.2f);
        EventRequire(p.Script.Int("Friend")==1,"task did not unlock favor");
    }

    void TestPhotoFavor(int speaker,int listener){
        var p=people[speaker];
        var actor=p.Script;
        IdentifyForAssignment(listener);
        CompleteFriendTask(p);
        AskStudent(p,"Open Select6 A Select4 A");
        for(int i=0;i<(listener-1)/5;i++)SayAt(speaker,"Down");
        for(int i=0;i<(listener-1)%5;i++)SayAt(speaker,"Right");
        SayAt(speaker,"A");SayAt(speaker,"A");
        for(int i=0;i<6&&partner!=null;i++)SayAt(speaker,"A");
        EventRequire(actor.Int("Distracting")!=0,"no distraction");
        for(int i=0;i<1200&&actor.Int("Distracting")!=0&&actor.Child("BullyPhotoCollider").Int("active")==0;i++){
            Clock(6);AdvanceFrame(.2f);
        }
        EventRequire(actor.Int("Distracting")!=0&&actor.Child("BullyPhotoCollider").Int("active")!=0,"missing photo window");
        IndirectStand(p.Position+Pos(Facing(p.Yaw)));
        SchoolCamera("Open",0);SchoolCamera("Snap",speaker);SchoolCamera("Review",0);
        var result=IndirectRead(SchoolCamera("A",0));
        SchoolCamera("Close",0);
        EventRequire(result.GetProperty("flags")[5].GetInt32()==speaker,"wrong photo destination");
    }
    void ComplimentStudent(Resident listener,Func<string,JsonElement> Input){
        Input("Select2");
        Input("A");
        for(int i=0;i<6&&social.Int("Selected")!=3;i++)Input("Down");
        var complimentPage=Input("A");
        if(complimentPage.GetProperty("page").GetString()=="Compliment"){
            int idx=listener.Script.Int("Persona")-1,begin=complimentPage.GetProperty("selected").GetInt32()-1;
            for(int i=0;i<(idx/3-begin/3+6)%6;i++)Input("Down");
            for(int i=0;i<(idx%3-begin%3+3)%3;i++)Input("Right");
            Input("A");
        }
        Input("B");
    }

    void TestSchoolGossip(int victim,int goal,int? stopAt=null){
        var reps=manager.ArrayOf("StudentReps");
        var interests=SchoolData.GetProperty(manager.Int("Eighties")==0?"topics":"old_topics");
        IdentifyForAssignment(victim);
        int count=0;
        foreach(var listener in order){
            if(listener.Id<=1||listener.Id is 4 or 37||listener.Id>=90||listener.Id==victim||listener.Script.Int("Club")==14||
                listener.Script.Int("Gossiped")!=0||listener.Script.Int("Indoors")==0||TalkHidden(listener))continue;
            int id=listener.Id;
            var profile=interests[id-1];
            // Early conversations preserve the player's standing. Later
            // sessions benefit from the class grade earned on previous days.
            if(goal<=-100&&lesson.Int("PsychologyGrade")==0&&profile.GetProperty("19").GetString()=="1")continue;
            int opinion=Enumerable.Range(1,25).FirstOrDefault(i=>profile.GetProperty(i.ToString()).GetString() is "1" or "2");
            if(opinion==0)continue;
            IndirectStand(listener.Position+Pos(Facing(listener.Yaw)));
            JsonElement Input(string key)=>SayAt(id,key);
            var wheel=Input("Open");
            if(!wheel.TryGetProperty("page",out var opened)||opened.GetString()!="Wheel"||!wheel.GetProperty("enabled")[2].GetBoolean()){
                if(partner!=null)Input("Cancel");
                continue;
            }
            if(goal<=-100&&wheel.GetProperty("enabled")[1].GetBoolean()){
                ComplimentStudent(listener,Input);
                if(partner==null)continue;
            }
            Input("Select3");
            Input("A");
            int columns=directory.Int("Columns");
            // The gossip picker remembers the previous selection.
            int rows=(victim-1)/columns-directory.Int("Row"),cols=(victim-1)%columns-directory.Int("Column");
            for(int n=0;n<Math.Abs(rows);n++)Input(rows>0?"Down":"Up");
            for(int n=0;n<Math.Abs(cols);n++)Input(cols>0?"Right":"Left");
            EventRequire(directory.Int("StudentID")==victim,"gossip selection moved");
            Input("A");
            var choice=Input("A");
            if(!choice.TryGetProperty("page",out var page)||page.GetString()!="Topics"){
                if(partner!=null)Input("Cancel");continue;
            }
            EventRequire(this.wheel.Int("Victim")==victim,"gossiping about a different student");
            int from=choice.GetProperty("selected").GetInt32();
            for(int n=0;n<((opinion-1)/5-(from-1)/5+5)%5;n++)Input("Down");
            for(int n=0;n<((opinion-1)%5-(from-1)%5+5)%5;n++)Input("Right");
            if((topics.Int("Positive")!=0)!=(profile.GetProperty(opinion.ToString()).GetString()=="1"))Input("X");
            double before=Number(reps[victim]);
            Input("A");
            for(int i=0;i<6&&partner!=null;i++)Input("A");
            if(partner!=null)Input("Cancel");
            if(Number(reps[victim])<before)count++;
            if(Number(reps[victim])<=(stopAt??goal))break;
        }
        Console.WriteLine($"Gossip {count} final score {Number(reps[victim])}");

    }
    void TestFollowingMorning(){
        Campaign.Travel(this,ConcludeSchool(),true);
        EventRequire(scene=="HomeScene","no morning after report");
        Campaign.Travel(this,IndirectRead(Depart()),true);
        EventRequire(scene=="SchoolScene","no departure");
        Clock(6);
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
    }
    void LeavePrivateNote(int id,int subject){
        var actor=people[id].Script;
        void Stand(Slot s){
            var at=At(s.Child("transform"));
            IndirectStand(new Vector3(at.X+.46f,0,at.Z));
        }
        Stand(lockerFinder);
        JsonElement Note(string input)=>IndirectRead(SchoolNote(input));
        EventRequire(Note("Find").GetProperty("finding").GetBoolean(),"locker finder unavailable");
        SchoolPhone("Open");
        for(int j=0;j<(id-1)/5;j++)SchoolPhone("Down");
        for(int j=0;j<(id-1)%5;j++)SchoolPhone("Right");
        SchoolPhone("A");SchoolPhone("A");TickLockerFinder(.1f);
        EventRequire(selectedLocker.Read("Student")==actor,"wrong locker selected");
        Stand(selectedLocker);
        EventRequire(Note("Compose").GetProperty("show").GetBoolean(),"compose unavailable");
        void Choose(int slot){
            Note("A");
            for(int j=1;j<slot;j++)Note("Down");
            Note("A");
        }
        Choose(subject);Note("Down");Choose(8);Note("Down");Choose(3);Note("X");
        EventRequire(selectedLocker.Int("NoteLeft")==1&&selectedLocker.Int("Success")==1,"letter rejected");
    }

    void TestFragileInvitation(int id,int target){
        var actor=people[id].Script;
        EventRequire(actor.Int("Bullied")==1&&manager.Int("VictimID")==id,"reputation not carried to next day");
        EventRequire(I(gallery.ArrayOf("BullyPhoto")[1])==target,"missing photo prerequisite");
        LeavePrivateNote(id,7);
        PassTime("Open");PassTime("Right");PassTime("Up");PassTime("Up");PassTime("Up");PassTime("A");
        for(int i=0;i<12&&schoolClock.Int("TimeSkip")!=0;i++)PassTime("Tick");
        for(int i=0;i<1500&&lockerFinder.Read("TargetedStudent")==actor&&actor.Num("MeetTimer")<=2;i++){Clock(6);AdvanceFrame(.2f);}
        var offer=manager.Child("FragileOfferHelp");
        EventRequire(PendingHelp()==offer&&offer.Read("Student")==actor,"no private meeting");
        var point=At(offer.Child("transform"));
        IndirectStand(point-Vector3.UnitY+Vector3.UnitX*.25f);
        SchoolHelp("Begin");
        EventRequire(liveHelp==offer,"offer refused");
        int turns=offer.ArrayOf("EventSpeech").Length;
        for(int i=1;i<turns;i++){
            for(int j=0;j<4;j++)TickSchoolEvents(.05f);
            SchoolHelp("A");
            if(i==2){
                EventRequire(PhonePage()=="Gallery"&&gallery.Int("NamingBully")==1,"gallery did not open");
                SchoolPhone("Open");SchoolPhone("A");
                EventRequire(PhonePage()==""&&endOfDay.Int("FragileTarget")==target,"wrong gallery result");
            }
        }
        EventRequire(liveHelp==null&&endOfDay.Int("FragileSlave")==id,"story outcome not recorded");
        TestFollowingMorning();
        EventRequire(people[id].Script.Int("FragileSlave")==1&&people[id].Script.Read("HuntTarget")==people[target].Script,"next day event missing");
        CheckAssignmentSequence(id,target,true);
    }
    void StudyForOutcome(int subject){
        var report=IndirectRead(ClassChoice("Attend"));
        EventRequire(report.TryGetProperty("points",out var points),"class unavailable");
        for(int i=0;i<5&&report.GetProperty("selected").GetInt32()!=subject;i++)report=IndirectRead(ClassChoice("Down"));
        for(int i=0;i<points.GetInt32();i++)ClassChoice("Right");
        report=IndirectRead(ClassChoice("A"));
        for(int i=0;i<10&&!report.GetProperty("done").GetBoolean();i++)report=IndirectRead(ClassChoice("A"));
        EventRequire(report.GetProperty("done").GetBoolean(),"class remained open");
    }

    void TestReputationOutcome(bool severe,bool week8){
        if(week8){
            fuel=900000;
            Run("DateGlobals","set_Week",null,8);
            Run("DateGlobals","set_Weekday",null,1);
            Run("GameGlobals","set_EightiesTutorial",null,0);
            Load("SchoolScene");Clock(30);
            EventRequire(manager.Int("Eighties")==1&&manager.Int("Week")==8&&manager.Int("RivalID")==18,"Wrong week or rival ID");
        }
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        int goal=severe?-150:-100;
        for(int day=1;day<=4;day++){
            int id=manager.Int("RivalID");
            for(int i=0;i<680;i++){Clock(6);AdvanceFrame(.2f);}
            // Stay above the -100 nonfatal threshold until the last school day of this test.
            TestSchoolGossip(id,goal,week8&&severe&&day==3?-90:null);
            bool done=Number(manager.ArrayOf("StudentReps")[id])<=goal;
            StudyForOutcome(4);StudyForOutcome(4);
            if(done){
                ConcludeSchool(severe);
                EventRequire(I(Run("GameGlobals","get_RivalEliminationID",null))==(severe?9:8)&&
                    I(Run("GameGlobals","get_SpecificEliminationID",null))==(severe?19:4),"wrong reputation result");
                if(severe){
                    EventRequire(scene=="SuicideScene","missing follow-up scene");
                    for(int i=0;i<8&&scene=="SuicideScene";i++)Tick("",120,1f/30);
                }
                EventRequire(scene=="HomeScene","missing home transition");
                return;
            }
            TestFollowingMorning();
        }
        EventRequire(false,"could not reach reputation outcome");
    }
    void EarnGrade(){
        for(int period=0;period<8&&lesson.Int("BiologyGrade")==0;period++){
            if(schoolClock.Num("HourTime")>=15.5f)TestFollowingMorning();
            StudyForOutcome(0);
        }
        EventRequire(lesson.Int("BiologyGrade")>0,"grade not earned");
        TestFollowingMorning();
    }
    internal int TestNaturalCase(){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        EarnGrade();
        bool classic=manager.Int("Eighties")!=0;
        int id=classic?22:4;
        var p=people[id];var actor=p.Script;
        for(int i=0;i<610;i++){Clock(6);AdvanceFrame(.2f);}
        CompleteFriendTask(p);
        TakeSchoolSedative();TakeSchoolItem(277622);
        Carry("Menu",1);
        AskStudent(p,"Open Select6 A Select1 A");
        for(int i=0;i<6&&partner!=null;i++)SayAt(id,"A");
        EventRequire(actor.Int("Following")!=0&&root.Read("Follower")==actor,"no live follower");
        var site=At(tranqDetector!.Child("transform"));
        IndirectStand(nav!.Point(nav.Nearest(site)));
        for(int i=0;i<1400&&actor.Int("Following")!=0&&Vector3.Distance(site,p.Position)>1.45f;i++){Clock(6);AdvanceFrame(.2f);}
        var pos=p.Position-Pos(Facing(p.Yaw))*.78f;
        Move(pos.X,pos.Y,pos.Z,p.Yaw,0,0,false,.03f);
        int slot=Array.IndexOf(root.ArrayOf("Weapon"),props[277622].Script);
        EventRequire(slot>0&&actor.Int("Following")==1,"lost follower");
        Carry("Slot",slot);
        Encounter(id,[],null,true);
        EventRequire(liveAttack!=null&&Equipped?.Int("Type")==5,"checklist not accepted");
        for(int i=0;i<260&&liveAttack!=null;i++)EncounterStepInput(.05f,false);
        EventRequire(p.Finished&&actor.Int("Tranquil")==1&&police.Int("Corpses")==0,"wrong game handoff");
        Carry("Menu",1);
        var atHero=At(root.Child("transform"));
        float[] frame=[atHero.X,atHero.Y,atHero.Z,p.Yaw];
        var limbs=Enumerable.Repeat(new[]{p.Position.X,.1f,p.Position.Z},4).SelectMany(v=>v).ToArray();
        Handling(id,1,0,[..frame,..limbs]);
        EventRequire(HeldStudent==actor.Read("Ragdoll"),"cannot drag after checklist");
        TestCaseHandOff(id);
        ConcludeSchool();
        EventRequire(scene=="CalendarScene"&&I(Run("StudentGlobals","get_Prisoners",null))==1&&I(Run("StudentGlobals","get_Prisoner1",null))==id,"lost at day end");
        return id;
    }

    void CompleteFirstRivalTask(Resident p){
        int id=p.Id;
        bool classic=manager.Int("Eighties")!=0;
        AskStudent(p,"Open Select5 A A A A A A");
        EventRequire(I(taskManager.ArrayOf("TaskStatus")[id])==1,"task not accepted");
        if(classic){
            foreach(var site in new[]{277140,279995}){
                var at=At(workstations[site].Script.Child("transform"));
                IndirectStand(nav!.Point(nav.Nearest(at)));
                var work=IndirectRead(SchoolWork(site,0));
                for(int i=0;i<40&&work.GetProperty("busy").GetBoolean();i++)work=IndirectRead(SchoolWork(site,6));
            }
        }else TakeSchoolItem(277477);
        for(int i=0;i<12;i++)AdvanceFrame(.2f);
        AskStudent(p,"Open Select5 A A A");
        for(int i=0;i<12;i++)AdvanceFrame(.2f);
        EventRequire(p.Script.Int("Friend")==1,"not friends");
    }

    void TestBoxHelp(bool refused){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        for(int i=0;i<610;i++){Clock(6);AdvanceFrame(.2f);}
        int id=11;
        var p=people[id];
        if(!refused)CompleteFirstRivalTask(p);
        void StandAt(Slot s)=>IndirectStand(nav!.Point(nav.Nearest(At(s.Child("transform")))));
        bool Use(string key,int site=CarryBox,int target=0)=>IndirectCall(key,site,target).GetProperty("ok").GetBoolean();
        var box=FrameBox!;
        StandAt(box);
        EventRequire(!Use("CloseBox")&&!Use("TakeDevice"),"box already active");
        StandAt(deviceSupplies[281190].Script);
        EventRequire(Use("TakeTape",281190)&&inventory.Int("MaskingTape")==1,"no tape");
        StandAt(box);
        EventRequire(Use("CloseBox")&&BoxClosed&&campusProps.ContainsKey(134766)&&!Use("InsertCutter")&&!Use("TakeDevice"),"wrong close");
        TakeSchoolItem(279019);
        StandAt(box);
        EventRequire(Use("InsertCutter")&&Equipped==null&&box.Read("MyCutter")==props[279019].Script&&!OnFloor(props[279019]),"no insertion");
        EventRequire(Use("TakeDevice")&&BoxedTool==279019,"missing carry");
        for(int i=0;i<10;i++)AdvanceFrame(.1f);
        SaveIndirectTest();
        box=FrameBox!;
        p=people[id];
        EventRequire(root.Read("PickUp")==box.Read("PickUp")&&box.Read("MyCutter")==props[279019].Script,"lost item");
        EventRequire(!Use("AskBoxHelp",CarryBox,id),"remote");
        void Help(int actorId,bool shouldHelp){
            p=people[actorId];
            var place=p.Position+Pos(Facing(p.Yaw));
            IndirectStand(place);
            EventRequire(Use("AskBoxHelp",CarryBox,actorId)&&!Use("AskBoxHelp",CarryBox,actorId),"missing or repeated help");
            int revision=campusRevision;
            bool sawTransfer=false;
            for(int i=0;i<180&&root.Read("BoxHelper")!=null;i++){
                AdvanceFrame(.1f);
                if(!sawTransfer&&ToolHolder(props[279019].Script)==actorId){
                    EventRequire(campusRevision>revision&&BoxedTool==0,"stale box handoff");
                    SaveIndirectTest();
                    revision=campusRevision;
                    sawTransfer=true;
                    p=people[actorId];box=FrameBox!;
                    EventRequire(ToolHolder(props[279019].Script)==actorId&&!OnFloor(props[279019])&&root.Int("CanMove")==0,"lost transfer");
                }
            }
            for(int i=0;i<15&&p.Script.Int("Waiting")!=0;i++)AdvanceFrame(.1f);
            EventRequire(root.Read("BoxHelper")==null&&root.Int("CanMove")==1&&p.Script.Int("IndirectMotion")==0&&
                p.Script.Int("Talking")==0&&shouldHelp==sawTransfer,"missing release");
            EventRequire(BoxedTool==279019&&(!sawTransfer||campusRevision>revision),"lost boxed item");
            EventRequire((box.Child("PickUp").Read("StuckBoxCutter")==null)==shouldHelp,"wrong response");
        }
        Help(id,!refused);
        if(refused){
            EventRequire(props[279019].Script.Int("FingerprintID")==100&&props[279019].Script.Int("InBox")==1,"accidental transfer");
            id=21;
            Help(id,true);
        }
        var item=props[279019].Script;
        EventRequire(item.Int("FingerprintID")==id&&item.Int("InBox")==0&&root.Int("CanMove")==1&&p.Script.Int("IndirectMotion")==0,"help not done");
        EventRequire(Use("DropDevice")&&BoxedTool==0&&OnFloor(props[279019]),"cannot drop");
        EventRequire(Use("TakeDevice")&&!OnFloor(props[279019])&&Use("DropDevice"),"duplicated item");
        AdvanceFrame(.1f);
        EventRequire(OnFloor(props[279019]),"cannot retrieve item");
        if(refused){
            TakeSchoolItem(279019);
            EventRequire(Equipped==item&&item.Int("FingerprintID")==100,"stale identification");
            return;
        }
        var gear=wearables[277774];
        StandAt(gear.Body);
        WearableAction(gear.Id,0,[]);
        EventRequire(root.Int("Gloved")==1,"coat not on");
        TakeSchoolItem(279019);
        EventRequire(Equipped==item&&item.Int("FingerprintID")==id,"not registered");
        var student=people[24];
        var pos=student.Position-Pos(Facing(student.Yaw))*.78f;
        Move(pos.X,pos.Y,pos.Z,student.Yaw,0,0,false,.03f);
        Encounter(student.Id,[],null,true);
        EventRequire(liveAttack!=null,"missing live encounter");
        for(int i=0;i<260&&liveAttack!=null;i++)EncounterStepInput(.05f,false);
        EventRequire(student.Finished&&police.Int("Corpses")==1&&item.Int("FingerprintID")==id&&item.Int("MurderWeapon")==1,"wrong evidence");
        Carry("Drop",0);
        for(int i=0;i<42&&root.Int("Gloved")!=0;i++)WearFrame(true,false,.04f,1.2f);
        EventRequire(root.Int("Gloved")==0&&OnFloor(props[279019]),"could not leave item");
        WearableAction(gear.Id,3,[]);
        EventRequire(root.Read("PickUp")==gear.Pickup,"cannot carry coat");
        var washer=Node(0,277201);
        var nearby=At(washer.Child("transform"))-Vector3.UnitZ;
        IndirectStand(nearby);
        WaterAction(nearby,"Y","Insert");
        for(int i=0;i<50;i++)TickCleanup(.05f);
        WaterAction(nearby,"A","Activate");
        for(int i=0;i<660&&washer.Int("Washing")==1;i++)TickCleanup(.1f);
        EventRequire(washer.Int("Washing")==0&&gear.Pickup!.Int("Evidence")==0&&police.Int("BloodyClothing")==0,"wash did not complete");
        SaveIndirectTest();
        EventRequire(props[279019].Script.Int("FingerprintID")==id&&props[279019].Script.Int("MurderWeapon")==1,"lost evidence");
        var next=ConcludeSchool();
        EventRequire(Truth(Run("StudentGlobals","GetStudentArrested",null,id))&&
            I(Run("GameGlobals","get_RivalEliminationID",null))==3&&I(Run("GameGlobals","get_SpecificEliminationID",null))==11,"missing result");
        Campaign.Travel(this,next,true);
        EventRequire(scene=="HomeScene","no home");
        Campaign.Travel(this,IndirectRead(Depart()),true);
        EventRequire(scene=="SchoolScene","no new morning");
        Clock(6);
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        EventRequire(!people.ContainsKey(id)&&!people.ContainsKey(24),"still at school");

    }

    void BuyRivalInformation(bool closeDirectly){
        var services=phone.Child("ServiceMenu");
        const int info=10;
        int cost=I(services.ArrayOf("ServiceCosts")[info]);
        foreach(var bug in CurrentCampusActions().Where(a=>a.Key=="PlantBug").ToArray()){
            if(inventory.Int("PantyShots")>=cost)break;
            if(bug.Site==281629)Move(2.65f,0,-.05f,-MathF.PI/2,0,0,false,.03f);
            else if(bug.Site==281628)Move(-12,8,24.644f,MathF.PI,0,0,false,.03f);
            else IndirectStand(nav!.Point(nav.Nearest(bug.At)));
            EventRequire(IndirectCall("PlantBug",bug.Site).GetProperty("ok").GetBoolean(),"service points");
        }
        int points=inventory.Int("PantyShots");
        EventRequire(points>=cost,"insufficient points");
        foreach(string button in new[]{"Open","A","Right","A"})SchoolPhone(button);
        EventRequire(PhonePage()=="Services","no service list");
        for(int i=1;i<info;i++)SchoolPhone("Down");
        EventRequire(services.Int("Selected")==info,"wrong service");
        var result=IndirectRead(SchoolPhone("A"));
        var reply=result.GetProperty("message");
        var text=reply.GetProperty("text").GetString();
        var learned=endOfDay.ArrayOf("LearnedRival1Info");
        EventRequire(PhonePage()=="TextMessage"&&reply.GetProperty("height").GetInt32()==216&&!string.IsNullOrWhiteSpace(text)&&
            text==serviceMessages.ArrayOf("DarkSecrets")[1] as string&&Truth(learned[1])&&Truth(learned[2]),"missing information");
        EventRequire(inventory.Int("PantyShots")==points-cost,"wrong service charge");
        if(!closeDirectly){
            SchoolPhone("B");
            EventRequire(PhonePage()=="Services"&&phone.Int("Sideways")==1,"wrong message return");
            SchoolPhone("A");
            EventRequire(PhonePage()=="Services"&&inventory.Int("PantyShots")==points-cost,"duplicate service");
        }
        SchoolPhone("Close");
        EventRequire(PhonePage()==""&&serviceMessages.Child("gameObject").Int("active")==0&&root.Int("CanMove")==1,"stale phone message");
    }

    void TestServiceMessage(){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if(manager.Int("Eighties")!=0){
            SchoolPhone("Open");SchoolPhone("A");
            EventRequire(PhonePage()=="Ideas","wrong classic phone app");
            SchoolPhone("Close");
            return;
        }
        var at=At(root.Child("transform"));
        var save=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new[]{at.X,at.Y,at.Z,0,0,3,0,1})))!;
        BuyRivalInformation(false);
        SchoolResume(1,save);
        BuyRivalInformation(true);
        SaveIndirectTest();
        SchoolPhone("Open");
        EventRequire(PhonePage()=="Phone"&&Truth(endOfDay.ArrayOf("LearnedRival1Info")[2]),"reply did not survive save");
        SchoolPhone("Close");
    }

    Resident EarnFirstRivalTrust(){
        const int id=11;
        EventRequire(manager.Int("RivalID")==id,"expected the first rival");
        var p=people[id];
        for(int i=0;i<610;i++){Clock(6);AdvanceFrame(.2f);}
        CompleteFirstRivalTask(p);
        var reputation=p.Script.Child("Reputation");
        foreach(var listener in order){
            if(listener.Id<=1||listener.Id>=90||listener.Id==id||listener.Script.Int("Club")==14||
                listener.Script.Int("Indoors")==0||TalkHidden(listener))continue;
            IndirectStand(listener.Position+Pos(Facing(listener.Yaw)));
            JsonElement Press(string key)=>SayAt(listener.Id,key);
            var open=Press("Open");
            if(!open.TryGetProperty("page",out var sel)||sel.GetString()!="Wheel"||!open.GetProperty("enabled")[1].GetBoolean()){
                if(partner!=null)Press("Cancel");
                continue;
            }
            ComplimentStudent(listener,Press);
            if(partner!=null)Press("Cancel");
            if(reputation.Num("PendingRep")+reputation.Num("Reputation")>=12)break;
        }
        TestFollowingMorning();
        p=people[id];
        for(int i=0;i<610;i++){Clock(6);AdvanceFrame(.2f);}
        EventRequire(p.Script.Int("Friend")==1&&p.Script.Child("Reputation").Num("Reputation")>=10,"lost friendship or reputation");
        return p;
    }

    void TestStoryPath(bool betray){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        bool classic=manager.Int("Eighties")!=0;
        var p=EarnFirstRivalTrust();
        int id=p.Id;
        var actor=p.Script;
        if(classic){
            for(int k=0;k<2700&&!BagAvailable;k++){Clock(6);AdvanceFrame(.2f);}
            EventRequire(BagAvailable,"no bag");
            var seat=At(schoolbag.Child("transform"));
            IndirectStand(nav!.Point(nav.Nearest(seat)));
            foreach(var cmd in new[]{"Open","A","Down","Down","A","A"})InspectRivalBag(cmd,[]);
            EventRequire(schoolbag.Int("ShowDiary")!=0&&manager.Int("EmbarassingSecret")!=0,"no diary");
            foreach(var cmd in new[]{"B","B","Up","A","Up","A"})InspectRivalBag(cmd,[]);
            EventRequire(root.Int("CanMove")==1,"bag still open");
        }else BuyRivalInformation(false);
        LeavePrivateNote(id,10);
        if(actor.Int("Indoors")!=0){
            AskStudent(p,"Open B A");
            for(int i=0;i<4&&partner!=null;i++)SayAt(id,"A");
            EventRequire(actor.Int("SentToLocker")!=0,"no reminder");
        }
        for(int k=0;k<1800&&selectedLocker.Int("NoteLeft")!=0;k++){Clock(6);AdvanceFrame(.2f);}
        EventRequire(selectedLocker.Int("NoteLeft")==0&&actor.Read("MeetSpot")!=null,"letter unread");
        WaitForCampusTime(7,30);
        for(int i=0;i<1500&&lockerFinder.Read("TargetedStudent")==actor&&actor.Num("MeetTimer")<=2;i++){Clock(6);AdvanceFrame(.2f);}
        var offer=manager.Child(classic?"EightiesOfferHelp":"OsanaOfferHelp");
        EventRequire(PendingHelp()==offer&&offer.Read("Student")==actor,"no private meeting");
        var point=At(offer.Child("transform"));
        IndirectStand(point-Vector3.UnitY+Vector3.UnitX*.25f);
        SchoolHelp("Begin");
        EventRequire(liveHelp==offer,"offer refused");
        int turns=offer.ArrayOf("EventSpeech").Length;
        for(int i=1;i<turns&&liveHelp!=null;i++){
            for(int j=0;j<4;j++)TickSchoolEvents(.05f);
            SchoolHelp("A");
        }
        EventRequire(liveHelp==null&&endOfDay.Int("StealthMissionUnlocked")==1,"story mission not unlocked");
        ConcludeSchool();
        EventRequire(scene=="HomeScene"&&Night&&Truth(Run("GameGlobals","get_StealthMissionUnlocked",null)),"missing home");
        JsonElement Input(string command)=>IndirectRead(Bedroom(command));
        Input("Sites");Input("Intro");var door=Input("Open:1");
        for(int i=0;i<8&&door.GetProperty("selected").GetInt32()!=4;i++)door=Input("Down");
        EventRequire(door.GetProperty("selected").GetInt32()==4,"missing exit");
        Input("A");
        EventRequire(scene==(classic?"AsylumScene":"StalkerHouseScene"),"wrong mission");
        TestRivalMission(classic,betray);
    }

    // Anchor movement at each installed prompt, as in StealthTests. All
    // interaction, unlock and scene transitions use the original controllers.
    void TestRivalMission(bool classic,bool betray){
        var destination=scene;
        var hero=StealthActor;
        var prompts=SideGroup("StalkerPromptScript");
        void Frame(string button="",int count=1,string held=""){
            while(count>0&&scene==destination){
                SideFrame(button,held,Math.Min(count,180),1/30f,0,0,0,0);
                button="";count-=180;
            }
        }
        Frame("",65,"X");Frame("",40);
        void Activate(int code){
            var action=prompts.Single(x=>x.Int("ID")==code&&(!classic||code!=1||x.Int("BagID")==1));
            EventRequire(SideEnabled(action)&&hero.Int("CanMove")!=0,"missing prompt "+code);
            var at=WorldPart(action.Child("transform")).Position;
            if(classic&&code==1){
                var guard=SideGroup("EvilPhotographerScript").First(p=>p.Int("Photographer")!=0);
                // Use the installed side mission pickup, aim and throw controls.
                var pickup=prompts.First(p=>p.Int("ID")==2&&SideEnabled(p));
                MovePart(hero.Child("transform"),"position",Values(WorldPart(pickup.Child("transform")).Position-Vector3.UnitY*.9f));
                Frame("A");Frame("",1);
                // Approach the first objective from the side of the room.
                MovePart(hero.Child("transform"),"position",Values(at+new Vector3(3.35f,-1.15f,2.1f)));
                MovePart(hero.Child("MainCamera").Child("transform"),"eulerAngles",Vec(0,-90,0));
                Frame("",3,"Click1");
                Frame("Click0",1,"Click1");
                Frame("",60);
                EventRequire(hero.Int("Pebbles")==9&&guard.Int("Distracted")!=0&&hero.Int("CanMove")!=0,"missed distraction");
            }
            MovePart(hero.Child("transform"),"position",Values(at-Vector3.UnitY*.9f));
            Frame("A");Frame("",6);
            EventRequire(!SideGroup("HeartbrokenScript").Any(SideEnabled),"lost mission");
        }
        Activate(1);
        if(!classic){
            for(int i=0;i<130&&hero.Int("CanMove")==0;i++)Frame("",5);
            Activate(2);Activate(3);Activate(4);
        }else EventRequire(hero.Int("BagsToBurn")==0,"unfinished mission");
        Activate(5);Frame("",125);
        for(int i=0;i<280&&scene=="PhoneScene";i++)Tick("A",60,1f/30);
        EventRequire(scene=="LivingRoomScene","no decision "+scene);
        bool chose=false;
        for(int i=0;i<460&&scene=="LivingRoomScene";i++){
            bool deciding=root.Int("WaitingForInput")!=0||root.Int("Phase")==100;
            chose|=deciding;
            Tick(deciding&&betray?"B":"A",30,1/30f,true);
        }
        int kind=I(Run("GameGlobals","get_RivalEliminationID",null)),specific=I(Run("GameGlobals","get_SpecificEliminationID",null));
        EventRequire(chose&&kind==(betray?11:4)&&specific==(betray?3:2),"wrong decision");
        for(int i=0;i<280&&scene=="GenocideScene";i++)Tick("A",60,1/30f,true);
        EventRequire(scene=="CalendarScene","wrong rollover "+scene);
        for(int i=0;i<6&&scene=="CalendarScene";i++)Tick(i==0?"":"A",150,1f/30);
        EventRequire(scene=="HomeScene","no morning");
        Campaign.Travel(this,IndirectRead(Depart()),true);
        EventRequire(scene=="SchoolScene","failed departure");
        Clock(6);
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        EventRequire(people.ContainsKey(11)!=betray&&I(Run("StudentGlobals","get_Prisoners",null))==I(betray),"wrong next day");
        EventRequire(betray?I(Run("StudentGlobals","get_Prisoner1",null))==11:I(Run("StudentGlobals","GetStudentFriendship",null,11))==100,"missing saved outcome");
        Console.WriteLine($"Story decision {kind}/{specific} verified next morning");
    }

    public void TestIndirectActions(string[] args){
        string test=args.Skip(1).FirstOrDefault(a=>!a.StartsWith("-"))??"natural";
        Console.WriteLine("Testing indirect "+test);
        if(test=="service"){TestServiceMessage();return;}
        if(test is "befriend" or "betray"){TestStoryPath(test=="betray");return;}
        if(test is "frame" or "declined"){TestBoxHelp(test=="declined");return;}
        if(test=="robot"){TestRobotActions();return;}
        if(test is "ruined" or "reputation"){TestReputationOutcome(test=="reputation",args.Contains("week8"));return;}
        if(test=="case"){TestWeaponMethods([..args,"checklist","storecase"]);return;}
        if(test=="casehome"){TestCaseDay();return;}
        if(test=="natural"){TestNaturalCase();return;}
        if(test is "fragile" or "gossip"){
            PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
            bool classic=manager.Int("Eighties")!=0;
            for(int i=0;i<610;i++){Clock(6);AdvanceFrame(.2f);}
            int goal=classic?30:-35;
            TestSchoolGossip(5,goal);
            EventRequire(Number(manager.ArrayOf("StudentReps")[5])<=goal,"failed gossip");
            if(test=="fragile"&&!classic)TestPhotoFavor(4,81);
            var value=Number(manager.ArrayOf("StudentReps")[5]);
            TestFollowingMorning();
            EventRequire(Number(manager.ArrayOf("StudentReps")[5])==value,"overnight reputation loss");
            if(classic){
                EventRequire(!order.Any(p=>p.Script.Int("Persona")==11)&&PendingHelp()==null,"unexpected fragile event");
            }else if(test=="fragile")TestFragileInvitation(5,4);
            return;
        }
        if(test is not ("assign" or "other" or "counter"))throw new ArgumentException(test);
        // Isolate the different rigs and the protected target. HomeRoutes also
        // enters TestSchoolAssignment through the actual home controller.
        int id=test=="other"?21:24;
        fuel=500000;
        Run("StudentGlobals","set_StudentSlave",null,id);
        Load("SchoolScene");Clock(6);PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        TestSchoolAssignment(id,test=="counter"?10:11);
    }
}
