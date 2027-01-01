using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void SchoolAmbientTest(string[] args){
        int week=args.Contains("second")?2:1;
        int day=int.Parse(args[1]);
        fuel=400000;
        if(args.Contains("grudge"))Run("StudentGlobals","SetStudentGrudge",null,2,1);
        if(args.Contains("police"))Run("GameGlobals","set_PoliceYesterday",null,1);
        Run("DateGlobals","set_Week",null,week);
        Run("DateGlobals","set_Weekday",null,day);
        Load("SchoolScene");
        Clock(30);
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        PrepareRoutes(grid);
        if(manager.Int("Eighties")!=0){EventRequire(ambient.Count==0,"Modern conversations leaked to 1989.");return;}
        EventRequire(ambient.Count==(week==2?1:day==1?3:2),"Wrong number of conversations scheduled.");
        bool cleaning=args.Contains("clean"),lunch=args.Contains("lunch");
        var pair=ambient.Single(p=>cleaning?p.Script.Num("StartTime")>16:lunch?p.Script.Num("StartTime") is >12 and <14:p.Script.Int("Sitting")!=0);
        var item=pair.Script;
        var center=At(((Slot)item.ArrayOf("EventLocation")[1]!).Child("parent"));
        var text=item.ArrayOf("EventSpeech");
        if(args.Contains("grudge"))EventRequire(item.Int("GrudgeConversation")!=0&&item.Child("GrudgeReaction").Read("EventSpeech")==text,"Sister grudge override missing.");
        else if(args.Contains("police"))EventRequire(item.Child("PoliceReaction").Read("EventSpeech")==text,"Police override missing.");
        else if(week==2)EventRequire(item.Child("SisterScripts").Read("Week2Day"+day)==text,"Second-week script missing.");
        bool silent=week==2&&!args.Contains("police")&&!args.Contains("grudge");
        if(lunch||cleaning)EventClass();
        if(cleaning)EventClass();
        void Move(float distance,float floor=0,bool hidden=false)=>ObservePlayer(center.X,center.Y+floor,center.Z+distance,MathF.PI,0,0,false,0,false,hidden?[pair.A,pair.B]:[]);
        Move(7);
        var lines=new HashSet<int>();
        int speaker=-1;
        bool interrupted=false,checkedRange=false,resumed=false;
        JsonElement[] Voices()=>(JsonSerializer.Deserialize<JsonElement[]>(Dialogue())??[])
            .Where(q=>q.GetProperty("speaker").ValueKind==JsonValueKind.Number&&pair.Includes(q.GetProperty("speaker").GetInt32())).ToArray();
        for(int j=0;j<4500&&item.Int("enabled")!=0;j++){
            Clock(6);AdvanceFrame(.2f);
            if(args.Contains("seen")&&item.Int("EventOn")!=0&&item.Int("Spoken")==0&&people[pair.A].Script.Int("Private")!=0){
                // This check belongs to the approach branch. Once both
                // speakers reach their marks the listener may stand nearby.
                Move(3);
                AdvanceFrame(.1f);
                EventRequire(item.Int("enabled")==0&&Voices().Length==0,"A visible player did not interrupt their approach.");
                interrupted=true;
                break;
            }
            int phase=item.Int("EventPhase");
            if(item.Int("enabled")==0||item.Int("Spoken")==0||item.Num("Timer")<.18f||!lines.Add(phase))continue;
            var who=AmbientSpeaker(item)??throw new InvalidOperationException("No student in this speaking turn");
            speaker=who.Int("StudentID");
            var clip=(Slot)item.ArrayOf("EventClip")[phase]!;
            var stage=JsonSerializer.Deserialize<JsonElement>(SchoolEvents());
            EventRequire(stage.GetProperty("line").GetString()==(string)text[phase]!&&Math.Abs(stage.GetProperty("scale").GetSingle()-.6f)<.02f,"Caption text or falloff incorrect.");
            var cast=stage.GetProperty("cast").EnumerateArray().Where(p=>pair.Includes(p.GetProperty("id").GetInt32())).ToArray();
            EventRequire(cast.Length==2&&cast.All(member=>people[member.GetProperty("id").GetInt32()].Script.Int("Private")!=0),"Missing private conversation.");
            if(item.Int("Sitting")!=0){
                foreach(var member in cast){
                    int sign=member.GetProperty("id").GetInt32()==pair.A?1:-1;
                    var pose=member.GetProperty("seated");
                    EventRequire(pose[0].GetSingle()==sign*15&&pose[4].GetSingle()==sign*5,$"Seated posture not restored each frame. {member.GetProperty("id")}: {pose}");
                }
            }
            if(day==1&&lunch&&phase==13)EventRequire(who.Child("CharacterAnimation").Read("clip") as string=="jojoPose_00","Missing Monday gesture.");
            if(silent){
                EventRequire(clip.Int("recording")==0&&Math.Abs(clip.Num("length")-((phase<=2)?3:10))<.001f,"A silent timing placeholder was treated as an actual recording.");
                var all=JsonSerializer.Deserialize<JsonElement>(Dialogue(includeCaptions:true));
                var cue=all.EnumerateArray().Single(v=>v.GetProperty("speaker").ValueKind==JsonValueKind.Number&&v.GetProperty("speaker").GetInt32()==speaker);
                EventRequire(cue.GetProperty("fill").GetProperty("text").GetString()==(string?)text[phase]&&
                    cue.GetProperty("clock").GetBoolean()&&cue.GetProperty("duration").GetSingle()==clip.Num("length"),"Week 2 local cue timing or words changed.");
            }
            else{
                var line=Voices().Single();
                EventRequire(line.GetProperty("speaker").GetInt32()==speaker&&line.GetProperty("id").GetInt32()==clip.Int("recording"),"Wrong recorded speaker.");
                EventRequire(line.GetProperty("reach").GetSingle()==10&&line.GetProperty("near").GetSingle()==5&&Math.Abs(line.GetProperty("point")[1].GetSingle()-center.Y-1.48f)<.1f,"Wrong voice range or origin.");
            }
            if(phase!=1)continue;
            if(args.Contains("resume")){
                var view=JsonSerializer.Serialize(new float[]{center.X,center.Y,center.Z+7,0,0,3,0,1});
                var saved=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,view))!;
                int recording=clip.Int("recording");
                float cursor=item.Num("Timer");
                for(int j2=0;j2<15;j2++)AdvanceFrame(.2f);
                SchoolResume(1,saved);
                RefreshSchoolGrid(grid);
                var restored=Voices().Single();
                EventRequire(restored.GetProperty("id").GetInt32()==recording&&Math.Abs(restored.GetProperty("time").GetSingle()-cursor)<.02f,"A mid-line load lost the recording or cursor.");
                resumed=true;
            }
            if(args.Contains("range")){
                Move(4,0,true);AdvanceFrame(.05f);
                EventRequire(item.Int("enabled")!=0&&root.Int("Eavesdropping")==item.Int("Private"),"Near-listener rules failed.");
                Move(3,4,true);AdvanceFrame(.05f);
                EventRequire(Voices().Single().GetProperty("gain").GetSingle()==0&&string.IsNullOrEmpty(item.Child("EventSubtitle").Read("text") as string),"Voice or caption leaked to another floor.");
                Move(5.6f);AdvanceFrame(.05f);
                EventRequire(Voices().Single().GetProperty("gain").GetSingle()>0&&root.Int("Eavesdropping")==0,"Voice did not recover.");
                Move(7);
                checkedRange=true;
            }
            if(args.Contains("alarm")||args.Contains("noticed")){
                if(args.Contains("noticed"))root["Noticed"]=1;
                else people[pair.A].Script["Alarmed"]=1;
                AdvanceFrame(.1f);
                EventRequire(item.Int("enabled")==0&&Voices().Length==0,"Interruption left the conversation running.");
                interrupted=true;
            }
        }
        EventRequire(item.Int("enabled")==0&&(interrupted||speaker>0&&lines.Count==text.Length-1),"Conversation did not reach its native ending.");
        EventRequire(interrupted==(args.Contains("alarm")||args.Contains("seen")||args.Contains("noticed"))&&checkedRange==args.Contains("range")&&resumed==args.Contains("resume"),"A requested branch never ran.");
        foreach(int id in new[]{pair.A,pair.B}){
            var a=people[id].Script;
            EventRequire(a.Int("Private")==0&&a.Int("InEvent")==0&&a.Int("AmbientSeat")==0,"Event did not release a student.");
        }
        if(args.Contains("grudge"))EventRequire(manager.Child("Police").Child("EndOfDay").Int("GrudgeConversationHappened")==1,"Grudge conversation was not remembered.");
        Console.WriteLine($"Week {week} day {day}, students {pair.A}/{pair.B}, {lines.Count} turns");
    }
}
