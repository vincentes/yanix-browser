sealed partial class Player
{
    void PrepareRoofMeeting(bool classic){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        for(int i=0;i<610;i++){Clock(6);AdvanceFrame(.2f);}
        if(classic){
            for(int i=0;i<2100&&!BagAvailable;i++){Clock(6);AdvanceFrame(.2f);}
            EventRequire(BagAvailable,"Missing bag");
            var at=At(schoolbag.Child("transform"));
            var pos=nav!.Point(nav.Nearest(at));
            IndirectStand(pos);
            string Observers()=>SchoolWitnesses(pos.X,pos.Y,pos.Z,0,MealBlindSpots(pos));
            for(int i=0;i<1200&&Observers()!="[]";i++){Clock(6);AdvanceFrame(.2f);}
            EventRequire(Observers()=="[]","Desk remained occupied");
            foreach(var button in "Open A Down Down A A B B Up A Up A".Split(' '))InspectRivalBag(button,[]);
            EventRequire(manager.Int("EmbarassingSecret")==1&&root.Int("CanMove")==1,"Diary not read");
        }
        for(int period=0;period<8&&lesson.Int("LanguageGrade")==0;period++){
            if(schoolClock.Num("HourTime")>=15.5f){
                TestFollowingMorning();
                for(int i=0;i<610;i++){Clock(6);AdvanceFrame(.2f);}
            }
            if(!classic&&Number(manager.ArrayOf("StudentReps")[10])>-34)TestSchoolGossip(10,-34);
            StudyForOutcome(2);
            Console.WriteLine($"Study {period}: {lesson.Int("Language")} at {schoolClock.Num("HourTime")}");
        }
        EventRequire(lesson.Int("LanguageGrade")>0,"No Language grade");
        TestFollowingMorning();
        if(classic){
            EventRequire(manager.Int("EmbarassingSecret")==1&&endOfDay.Int("LearnedAboutPhotographer")!=0,"Diary information was lost overnight");
        }else{
            EventRequire(people[11].Script.Read("Follower")==null,"Companion still following");
            BuyRivalInformation(false);
        }
    }

    void TestRoofNote(string[] args){
        var s=RoofShoePairs.Single();
        int id=s.Int("id");
        var at=At(s.Child("transform"));
        Console.WriteLine($"Shoes {id} location {at} grade {lesson.Int("LanguageGrade")} at {schoolClock.Num("HourTime")}");
        EventRequire(id==11&&police.Int("SuicideID")==11&&police.Int("SuicideNote")==0&&s.Child("Note").Int("active")==0,"Missing shoes or early note");
        bool Put()=>IndirectCall("RoofNote",RoofNoteSite,id).GetProperty("ok").GetBoolean();
        EventRequire(!Put(),"Remote note accepted");
        var point=nav!.Point(nav.Nearest(at));
        Move(point.X,point.Y,point.Z,MathF.Atan2(at.X-point.X,at.Z-point.Z),0,0,false,.03f);
        void VerifyFrame(bool placed){
            var list=IndirectCall();
            var row=list.GetProperty("frame").GetProperty("roofShoes").EnumerateArray().Single();
            EventRequire(row.GetProperty("id").GetInt32()==id&&row.GetProperty("note").GetBoolean()==placed&&
                row.GetProperty("position").EnumerateArray().Select(v=>v.GetSingle()).SequenceEqual(Coordinates(at))&&
                MathF.Abs(row.GetProperty("yaw").GetSingle()-Angle(s.Child("transform")))<.001f,"Shoe view out of sync");
            EventRequire(list.GetProperty("options").EnumerateArray().Any(o=>o.GetProperty("key").GetString()=="RoofNote")!=placed,"Wrong note prompt");
        }
        VerifyFrame(false);
        if(args.Contains("skip"))return;
        EventRequire(Put()&&!Put(),"Note unavailable or duplicated");
        if(args.Contains("save"))SaveIndirectTest();
        VerifyFrame(true);
        EventRequire(police.Int("SuicideNote")==1&&RoofShoePairs.Single().Child("Note").Int("active")==1&&!Put(),"Note lost on save");
    }
}
