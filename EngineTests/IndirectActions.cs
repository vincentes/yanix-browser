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
    JsonElement ConcludeSchool(){
        if(schoolClock.Num("HourTime")<15.5f){
            PassTime("Open");
            for(int n=0;n<10;n++)PassTime("Up");
            PassTime("A");
            for(int n=0;n<85&&schoolClock.Int("TimeSkip")!=0;n++)PassTime("Tick");
        }
        var result=JsonSerializer.Deserialize<JsonElement>(EndSchool("Gate"));
        if(result.TryGetProperty("evidence",out _))result=JsonSerializer.Deserialize<JsonElement>(EndSchool("Confirm"));
        for(int n=0;n<60&&scene=="SchoolScene";n++){
            result=JsonSerializer.Deserialize<JsonElement>(EndSchool("Continue"));
            if(result.TryGetProperty("end",out var end)&&end.GetBoolean())break;
        }
        EventRequire(scene is "CalendarScene" or "HomeScene","could not leave school");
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
    void TestSchoolGossip(int victim,int goal){
        var reps=manager.ArrayOf("StudentReps");
        var interests=SchoolData.GetProperty(manager.Int("Eighties")==0?"topics":"old_topics");
        IdentifyForAssignment(victim);
        int count=0;
        foreach(var listener in order){
            if(listener.Id<=1||listener.Id is 4 or 37||listener.Id>=90||listener.Id==victim||listener.Script.Int("Club")==14||
                listener.Script.Int("Gossiped")!=0||listener.Script.Int("Indoors")==0||TalkHidden(listener))continue;
            int id=listener.Id;
            var profile=interests[id-1];
            int opinion=Enumerable.Range(1,25).FirstOrDefault(i=>profile.GetProperty(i.ToString()).GetString() is "1" or "2");
            if(opinion==0)continue;
            IndirectStand(listener.Position+Pos(Facing(listener.Yaw)));
            JsonElement Input(string key)=>SayAt(id,key);
            var wheel=Input("Open");
            if(!wheel.TryGetProperty("page",out var opened)||opened.GetString()!="Wheel"||!wheel.GetProperty("enabled")[2].GetBoolean()){
                if(partner!=null)Input("Cancel");
                continue;
            }
            Input("Select3");
            Input("A");
            int columns=directory.Int("Columns");
            for(int n=0;n<(victim-1)/columns;n++)Input("Down");
            for(int n=0;n<(victim-1)%columns;n++)Input("Right");
            Input("A");
            var choice=Input("A");
            if(!choice.TryGetProperty("page",out var page)||page.GetString()!="Topics"){
                if(partner!=null)Input("Cancel");continue;
            }
            int from=choice.GetProperty("selected").GetInt32();
            for(int n=0;n<((opinion-1)/5-(from-1)/5+5)%5;n++)Input("Down");
            for(int n=0;n<((opinion-1)%5-(from-1)%5+5)%5;n++)Input("Right");
            if((topics.Int("Positive")!=0)!=(profile.GetProperty(opinion.ToString()).GetString()=="1"))Input("X");
            double before=Number(reps[victim]);
            Input("A");
            for(int i=0;i<6&&partner!=null;i++)Input("A");
            if(partner!=null)Input("Cancel");
            if(Number(reps[victim])<before)count++;
            if(Number(reps[victim])<=goal)break;
        }
        Console.WriteLine($"Gossip {count} final score {Number(reps[victim])}");
        EventRequire(Number(reps[victim])<=goal,"reputation did not reach target");
    }
    void TestFollowingMorning(){
        Campaign.Travel(this,ConcludeSchool(),true);
        EventRequire(scene=="HomeScene","no morning after report");
        Campaign.Travel(this,IndirectRead(Depart()),true);
        EventRequire(scene=="SchoolScene","no departure");
        Clock(6);
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
    }
    void TestFragileInvitation(int id,int target){
        var actor=people[id].Script;
        void Stand(Slot s){
            var at=At(s.Child("transform"));
            IndirectStand(new Vector3(at.X+.46f,0,at.Z));
        }
        EventRequire(actor.Int("Bullied")==1&&manager.Int("VictimID")==id,"reputation not carried to next day");
        EventRequire(I(gallery.ArrayOf("BullyPhoto")[1])==target,"missing photo prerequisite");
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
        Choose(7);Note("Down");Choose(8);Note("Down");Choose(3);Note("X");
        EventRequire(selectedLocker.Int("NoteLeft")==1&&selectedLocker.Int("Success")==1,"letter rejected");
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
    void EarnGrade(){
        for(int period=0;period<8&&lesson.Int("BiologyGrade")==0;period++){
            if(schoolClock.Num("HourTime")>=15.5f)TestFollowingMorning();
            var report=IndirectRead(ClassChoice("Attend"));
            EventRequire(report.TryGetProperty("points",out var points),"class unavailable");
            for(int i=0;i<5&&report.GetProperty("selected").GetInt32()!=0;i++)report=IndirectRead(ClassChoice("Down"));
            for(int i=0;i<points.GetInt32();i++)ClassChoice("Right");
            report=IndirectRead(ClassChoice("A"));
            for(int i=0;i<10&&!report.GetProperty("done").GetBoolean();i++)report=IndirectRead(ClassChoice("A"));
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
        TakeSchoolItem(282010);TakeSchoolItem(277622);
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

    public void TestIndirectActions(string[] args){
        string test=args.Skip(1).FirstOrDefault(a=>!a.StartsWith("-"))??"natural";
        Console.WriteLine("Testing indirect "+test);
        if(test=="case"){TestWeaponMethods([..args,"checklist","storecase"]);return;}
        if(test=="casehome"){TestCaseDay();return;}
        if(test=="natural"){TestNaturalCase();return;}
        if(test is "fragile" or "gossip"){
            PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
            bool classic=manager.Int("Eighties")!=0;
            for(int i=0;i<610;i++){Clock(6);AdvanceFrame(.2f);}
            TestSchoolGossip(5,classic?30:-35);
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
