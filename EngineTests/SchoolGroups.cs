using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void SchoolGroupTest(string[] args){
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        fuel=600000;
        if(args.Contains("friend"))Run("PlayerGlobals","SetStudentFriend",null,76,1);
        if(args.Contains("expelled"))Run("StudentGlobals","SetStudentExpelled",null,76,1);
        Run("DateGlobals","set_Week",null,1);
        Run("DateGlobals","set_Weekday",null,1);
        Run("GameGlobals","set_EightiesTutorial",null,0);
        Load("SchoolScene");
        Clock(30);
        PrepareRoutes(grid);
        bool classic=manager.Int("Eighties")!=0;
        void Place(Vector3 spot)=>root.Child("transform")["position"]=Values(spot);
        void Step(int n=1){
            for(int i=0;i<n;i++){Clock(6);AdvanceFrame(.2f);}
        }
        void Arrive(int id,int phase){
            var p=people[id];
            SetPhase(p,phase);
            p.Position=At(p.Destination!);p.Path.Clear();p.Next=0;
        }
        string Clip(int id)=>people[id].Script.Child("CharacterAnimation").Read("clip") as string??"";
        JsonElement Cast(int id)=>JsonSerializer.Deserialize<JsonElement>(SchoolEvents()).GetProperty("cast")
            .EnumerateArray().Single(a=>a.GetProperty("id").GetInt32()==id);
        string Subtitle()=>dialogueSubtitle.Child("Label").Read("text") as string??"";
        if(args.Contains("approach")){
            foreach(int id in new[]{76,81})Console.WriteLine($"Actor {id} / paired {people[id].Script.Int("Paired")} club {people[id].Script.Int("Club")} bullies {manager.Int("Bullies")}");
            var student=people[81].Script;
            Place(people[81].Position);
            Step();
            EventRequire(Clip(76)=="walkTough_00","Wrong delinquent gait");
            if(classic)EventRequire(Clip(81)=="f02_walkTough_00"&&student.Int("Phoneless")==1,"Wrong 1989 gait or phone");
            else{
                EventRequire(Clip(81)=="f02_walkTalk_00"&&Clip(82)=="f02_walkTalk_01"&&Cast(81).GetProperty("speechAge").GetSingle()>0,"Missing walking conversation");
                Step(54);
                EventRequire(Clip(81)=="f02_walkTalk_01","Musume did not turn toward the next student");
            }
            for(int n=0;n<700&&student.Int("Paired")!=0;n++)Step();
            EventRequire(student.Int("Paired")==0&&student.Int("Spawned")!=0&&student.Child("SpeechLines").Int("isPlaying")==0,"Pair did not split at gate");
            EventRequire(student.Child("SmartPhone").Int("active")==I(!classic),"Era-specific phone after pairing");
            return;
        }
        if(args.Contains("gossip")){
            schoolClock["HourTime"]=15.6f;schoolClock["PresentTime"]=936f;
            Arrive(81,6);Place(people[81].Position);
            var actor=people[81].Script;
            bool Topic()=>Truth(Run("StudentManagerScript","GetTopicLearnedByStudent",manager,19,81));
            Step(5);
            if(classic){
                EventRequire(actor.Int("Alone")==1&&actor.Int("Phoneless")!=0&&actor.Child("SmartPhone").Int("active")==0,"A 1989 student texted alone");
                return;
            }
            EventRequire(!Topic()&&Clip(81)=="f02_standTexting_00"&&Cast(81).GetProperty("phone").ValueKind==JsonValueKind.Object,"A missing conversation should not teach gossip");
            if(args.Contains("far"))Place(new Vector3(8,0,-11));
            Arrive(82,6);Step(92);
            EventRequire(Topic()==!args.Contains("far"),"Gossip opinion did not respect the three-metre limit");
            EventRequire(actor.Int("Alone")==0&&actor.ArrayOf("GossipAnims").Contains(Clip(81))&&actor.Child("SpeechLines").Int("isPlaying")!=0,"Missing native gossip gestures");
            people[82].Script["Routine"]=0;
            Step(4);
            EventRequire(actor.Int("Alone")==1&&Clip(81)=="f02_standTexting_00"&&actor.Child("SpeechLines").Int("isPlaying")==0,"Student kept gossiping with a distracted partner");
            return;
        }
        if(args.Contains("dojo")){
            var first=people[47];var second=people[49];
            var convo=manager.Child("ConvoManager");
            Place(new Vector3(12,4,23));
            for(int n=0;n<990&&convo.Int("BothCharactersInPosition")==0;n++)Step();
            Step(2);
            EventRequire(convo.Int("BothCharactersInPosition")==1&&Clip(47)=="Delinquent_CombatB"&&Clip(49)=="Yandere_CombatB","Partners never started their paired routine");
            EventRequire(first.Script.Num("DistanceToDestination")<.1f&&second.Script.Num("DistanceToDestination")<.1f,"Nav mesh cell blocked final placement");
            EventRequire(Cast(47).GetProperty("time").GetSingle()>0,"Paired motion did not advance");
            for(int i=0;i<51&&Clip(47)!="Delinquent_CombatC";i++)Step();
            Step(2);
            EventRequire(Clip(47)=="Delinquent_CombatC"&&Clip(49)=="Yandere_CombatC","Second exercise missing");
            if(args.Contains("solo")){
                second.Script["Routine"]=0;second.Paused=true;
                Step(40);
                EventRequire(convo.Int("BothCharactersInPosition")==0&&Clip(47)=="loopingKick","No solo practice after the partner left");
                return;
            }
            Place(first.Position);Step(2);
            EventRequire(dialogueSubtitle.ArrayOf("IntrusionReactions").Contains(Subtitle())&&convo.Int("BothCharactersInPosition")==0&&Clip(47)=="idle_20"&&Clip(49)=="f02_idle_20","Standing between partners did not interrupt the routine");
            Place(new Vector3(12,4,23));
            int before=manager.Int("MartialArtsPhase");
            for(int n=0;n<490&&manager.Int("MartialArtsPhase")==before;n++)Step();
            EventRequire(manager.Int("MartialArtsPhase")!=before&&Enumerable.Range(46,5).All(id=>!people[id].Arrived),"Class did not switch training stations");
            return;
        }

        var controller=GangVoices!;
        var radio=controller.Child("Radio");
        var center=At(controller.Child("transform"));
        Place(center);
        if(args.Contains("case"))root.Child("Container")["CelloCase"]=1;
        if(args.Contains("member"))root["Club"]=DialogueConstant("ClubType","Delinquent");
        if(args.Contains("route")){
            for(int i=0;i<1300&&!Enumerable.Range(76,5).All(id=>people[id].Arrived&&people[id].Phase==2);i++)Step();
        }else foreach(int id in Enumerable.Range(76,5))if(people.ContainsKey(id))Arrive(id,2);
        Step(3);
        if(!args.Contains("expelled")){
            var lead=people[76].Script;
            EventRequire(lead.Int("Alone")==0&&lead.ArrayOf("DelinquentAnims").Contains(Clip(76))&&Cast(76).GetProperty("speechAge").GetSingle()>0,"Group never started talking");
        }
        if(classic||args.Contains("member")||args.Contains("friend")||args.Contains("expelled")){
            Step(60);EventRequire(Subtitle()==""&&controller.Int("LastID")==0,"Forbidden gang line played");return;
        }
        int near=Enumerable.Range(76,5).Count(id=>Vector3.Distance(people[id].Position,At(radio.Child("transform")))<1.1f);
        EventRequire(near>0&&radio.Int("Proximity")==near&&radio.Child("MyAudio").Int("isPlaying")!=0,"Radio count does not match its 1.1 m radius");
        if(args.Contains("pause")){
            void NoChange(){
                float at=controller.Num("Timer");
                Step(40);EventRequire(controller.Num("Timer")==at&&Subtitle()=="","Voice timer advanced while ineligible");
            }
            root["CanMove"]=0;NoChange();root["CanMove"]=1;
            Place(center+new Vector3(0,0,6));NoChange();Place(center);
            people[78].Script["Threatened"]=1;NoChange();
            EventRequire(radio.Child("MyAudio").Int("isPlaying")==0,"Radio kept playing when a student was threatened");
            people[78].Script["Threatened"]=0;
        }
        if(args.Contains("resume")){
            float at=controller.Num("Timer");
            var view=JsonSerializer.Serialize(new float[]{center.X,center.Y,center.Z,0,0,3,0,1});
            var saved=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,view))!;
            Step(30);
            SchoolResume(1,saved);RefreshSchoolGrid(grid);
            controller=GangVoices!;radio=controller.Child("Radio");
            EventRequire(controller.Num("Timer")==at&&Cast(76).GetProperty("speechAge").GetSingle()>0,"Lost the group after restoring");
        }
        int previous=-1;
        string field=args.Contains("case")?"DelinquentCase":"DelinquentAnnoy";
        for(int turn=0;turn<3;turn++){
            int initial=controller.Int("LastID");
            for(int j=0;j<32&&(controller.Int("LastID")==initial||Subtitle()=="");j++)Step();
            int id=controller.Int("LastID");
            EventRequire(id!=previous&&Subtitle()==dialogueSubtitle.ArrayOf(field+"s")[id] as string,"Wrong or repeated delinquent line");
            var clip=(Slot)dialogueSubtitle.ArrayOf(field+"Clips")[id]!;
            var cues=JsonSerializer.Deserialize<JsonElement[]>(Dialogue())??[];
            var voice=cues.Single(c=>c.GetProperty("channel").GetString()=="subtitle");
            var point=voice.GetProperty("point");
            int speaker=dialogueSubtitle.Child("Speaker").Int("StudentID");
            EventRequire(speaker is >=76 and <=80&&point[1].GetSingle()>1.3f&&MathF.Abs(point[0].GetSingle()-people[speaker].Position.X)<.01f&&
                clip.Int("recording")>0&&voice.GetProperty("id").GetInt32()==clip.Int("recording"),"Wrong recording or location");
            Console.WriteLine($"{speaker} {Subtitle()}");
            previous=id;
        }
        foreach(int id in Enumerable.Range(77,4)){
            var p=people[id];p.Script["Routine"]=0;p.Paused=true;p.Position=Vector3.Zero;
        }
        Step(3);
        EventRequire(Clip(76)=="delinquentTexting_00"&&Cast(76).GetProperty("phone").ValueKind==JsonValueKind.Object,"Missing isolated delinquent phone");
    }
}
