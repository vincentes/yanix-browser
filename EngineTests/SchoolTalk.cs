using System.Text.Json;

sealed partial class Player
{
    // Use the normal school scene, generated navigation, save state, subtitle
    // table and wheel. Position the actors on campus without modifying a file.
    public void SchoolTalkTest(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        bool classic=manager.Int("Eighties")!=0;
        ObservePlayer(0,0,-25,0,0,0,false,0,false,[]);
        if(args.Contains("roster")){
            int checkedCount=0;
            foreach(var q in order.Where(p=>p.Id is >=2 and <90)){
                PlaceWitness(q.Id,0,1,MathF.PI);
                if(TalkHidden(q))continue;
                var result=JsonSerializer.Deserialize<JsonElement>(SchoolDialogue(q.Id,"Open"));
                if(!result.TryGetProperty("page",out var page))continue;
                if(page.GetString()=="Wheel"){
                    SchoolDialogue(q.Id,"Tick");
                    checkedCount++;
                }
                SchoolDialogue(q.Id,"Cancel");
                TickFavor(q,1.1f);
                EventRequire(q.Script.Int("Waiting")==0,"Stuck student "+q.Id);
            }
            Console.WriteLine($"Open, wait and release on {checkedCount} students");
            EventRequire(checkedCount>60,"Few eligible students");
            return;
        }

        int id=int.Parse(args[1]);
        var p=people[id];
        var actor=p.Script;
        PlaceWitness(id,0,1,MathF.PI);
        bool club=args.Contains("club"),grudge=args.Contains("grudge");
        fuel=1000000;
        if(club){
            int code=DialogueConstant("StudentActionType","ClubAction");
            int phase=Array.FindIndex(p.Plan,x=>x.Code==code&&x.Target!=null);
            EventRequire(phase>=0,"No club route");
            SetPhase(p,phase);
            p.Position=At(p.Destination!);p.Transform["position"]=Values(p.Position);
            int c=actor.Int("Club");
            if(args.Contains("kicked"))Run("ClubGlobals","SetClubKicked",null,c,1);
            if(args.Contains("expel")){
                root["Club"]=c;
                Run("StudentGlobals","SetStudentGrudge",null,id+1,1);
            }
        }
        if(grudge){
            float was=rep.Num("PendingRep");
            Run("StudentGlobals","SetStudentGrudge",null,id,1);
            RestoreGrudge(actor);
            EventRequire(actor.Int("Grudge")!=0,"Grudge did not carry over");
            bool loss=actor.Int("Persona") is not (4 or 5 or 11)&&actor.Int("Club")!=14;
            EventRequire(rep.Num("PendingRep")==was-(loss?10:0),"Incorrect reputation loss");
        }
        if(args.Contains("high"))rep["Reputation"]=50f;
        JsonElement Press(string key)=>JsonSerializer.Deserialize<JsonElement>(SchoolDialogue(id,key));
        string Subtitle()=>dialogueSubtitle.Child("Label").Read("text")?.ToString()??"";
        void Spoken(){
            var cues=JsonSerializer.Deserialize<JsonElement[]>(Dialogue())??[];
            EventRequire(cues.Any(c=>c.GetProperty("channel").GetString()=="subtitle"&&c.GetProperty("id").GetInt32()>0&&
                c.GetProperty("point")[1].GetSingle()>1.25f&&c.GetProperty("duration").GetSingle()>0),"No recording for "+Subtitle());
        }
        void Release(){
            EventRequire(partner==null&&actor.Int("Waiting")!=0&&TalkHidden(p),"Missing release wait");
            for(int n=0;n<15;n++)TickFavor(p,.05f);
            EventRequire(actor.Int("Waiting")!=0,"Released prematurely");
            for(int n=0;n<8&&actor.Int("Waiting")!=0;n++)TickFavor(p,.05f);
            EventRequire(actor.Int("Waiting")==0&&actor.Int("Talking")==0&&actor.Int("Routine")!=0&&
                actor.Child("Pathfinding").Int("canMove")!=0&&!TalkHidden(p),"Failed to resume routine");
        }
        void InterruptReply(){
            int original=CurrentSpeech;
            EventRequire(original!=0,"Reply never started.");
            _=BrowserAudio();
            Press(args.Contains("skip")?"B":"A");
            var audio=JsonSerializer.Deserialize<JsonElement>(BrowserAudio());
            if(audio.ValueKind==JsonValueKind.Object)audio=audio.GetProperty("lines");
            EventRequire(audio.ValueKind==JsonValueKind.Array&&!audio.EnumerateArray().Any(line=>
                line.GetProperty("channel").GetString()=="subtitle"&&line.GetProperty("serial").GetInt32()==original),
                "Interrupted reply continued after the dialogue wheel closed.");
        }
        void Refused(JsonElement result){
            EventRequire(result.TryGetProperty("done",out _)&&partner==null&&dialogueSubtitle.Int("Timed")!=0&&
                dialogueSubtitle.Read("Speaker")==actor&&Subtitle().Length>0,"Refusal missing");
            var frame=JsonSerializer.Deserialize<JsonElement>(BrowserAudio());
            if(frame.ValueKind==JsonValueKind.Object)frame=frame.GetProperty("lines");
            var cue=frame.EnumerateArray().Single(c=>c.GetProperty("channel").GetString()=="subtitle");
            EventRequire(cue.GetProperty("speaker").GetInt32()==id,
                $"Refusal used speaker {cue.GetProperty("speaker")} instead of student {id} for {Subtitle()}.");
            var point=cue.GetProperty("point");
            var position=At(actor.Child("transform"));
            EventRequire(point.ValueKind==JsonValueKind.Array&&
                Math.Abs(point[0].GetSingle()-position.X)<.001f&&Math.Abs(point[2].GetSingle()-position.Z)<.001f&&
                Math.Abs(point[1].GetSingle()-position.Y-1.48f)<.001f,"Refusal not anchored to student's head.");
            if(cue.GetProperty("id").GetInt32()==0){
                var fill=cue.GetProperty("fill");
                EventRequire(fill.GetProperty("text").GetString()==Subtitle()&&fill.GetProperty("person").GetInt32()==id&&
                    fill.GetProperty("male").GetBoolean()==(actor.Int("Male")!=0)&&fill.GetProperty("classic").GetBoolean()==classic,
                    "Refusal caption and student's voice disagree.");
            }
            Console.WriteLine($"Refused {id} with {Subtitle()}");
        }
        if(args.Contains("busy")){
            string field=args[3];
            switch(field){
                case "class":schoolClock["Period"]=2;break;
                case "lunch":schoolClock["Period"]=3;actor["BusyAtLunch"]=1;break;
                case "blood":root["bloodiness"]=45f;break;
                case "paint":root["bloodiness"]=45f;root["Club"]=4;root["ClubAttire"]=1;break;
                case "low":root["sanity"]=20f;break;
                case "Bully":case "Graffiti":actor.ArrayOf("Actions")[p.Phase]=DialogueConstant("StudentActionType",field);break;
                case "mute":actor["CanTalk"]=0;break;
                default:actor[field]=1;break;
            }
            var result=Press("Open");
            switch(field){
                case "paint":EventRequire(result.GetProperty("page").GetString()=="Wheel","Art exception missing");break;
                case "blood":EventRequire(actor.Num("Alarm")==200&&partner==null,"Failed to notice blood");break;
                case "low":case "Private":case "Waiting":case "WitnessedCorpse":
                    EventRequire(TalkHidden(p)&&partner==null,"Protected prompt offered");break;
                case "InEvent":EventRequire(partner==null&&!string.IsNullOrEmpty(notification),"Event notice missing");break;
                default:Refused(result);break;
            }
            if(field=="class"&&actor.Int("Club")==14&&!classic)Spoken();
            return;
        }
        var first=Press("Open");
        if(args.Contains("bye")){
            EventRequire(first.GetProperty("page").GetString()=="Wheel","Missing ordinary conversation.");
            var player=Press("B");
            var firstLine=CurrentSpeech;
            EventRequire(player.GetProperty("page").GetString()=="Reply"&&speechChannels["subtitle"].Speaker==0,
                "Missing player's goodbye.");
            var student=Press("A");
            EventRequire(student.GetProperty("page").GetString()=="Reply"&&CurrentSpeech!=firstLine&&
                 speechChannels["subtitle"].Speaker==id,"Missing student's goodbye.");
            InterruptReply();
            Release();
            return;
        }
        if(args.Contains("idle")){
            for(int round=1;round<=2;round++){
                var wheelPage=round==1?first:Press("Open");
                EventRequire(wheelPage.GetProperty("page").GetString()=="Wheel","No normal wheel");
                if(args.Contains("high")&&actor.Int("Club")==13&&actor.Int("Persona")!=4)
                    EventRequire(wheelPage.GetProperty("clip").GetString()==actor.Read("CuteAnim") as string,"Bully ignored high reputation");
                int frames=0;
                while(partner!=null&&frames<110){
                    Press("Tick");
                    if(++frames==56)EventRequire(Subtitle().Length>0&&wheel.Child("Impatience").Num("fillAmount")>.5f,"No warning");
                }
                EventRequire(frames is 100 or 101&&actor.Int("Pestered")==round*5&&dialogueSubtitle.Int("Timed")!=0,"Wrong dismissal timing");
                EventRequire(speechChannels.TryGetValue("subtitle",out var final)&&final.Speaker==id,
                    "Automatic dismissal cut off the student's last line.");
                // SubtitleScript replaces DismissiveClips with LongestSilence in 1989.
                if(actor.Int("Club")==14&&!classic)Spoken();
                Release();
            }
            EventRequire(actor.Int("Ignoring")!=0,"Repeated delay ignored");
            Refused(Press("Open"));
            return;
        }
        if(grudge||args.Contains("kicked")||args.Contains("expel")){
            string kind=args.Contains("kicked")?"ClubGrudge":args.Contains("expel")?"ClubKick":club?"ClubUnwelcome":"PersonalGrudge";
            EventRequire(first.GetProperty("page").GetString()=="Reply"&&actor.Int("Interaction")==DialogueConstant("StudentInteractionType",kind)&&
                actor.Int("Warned")!=0&&Subtitle().Length>0,"Wrong initial response");
            Console.WriteLine($"Student {id} {kind} clip={actor.Child("CharacterAnimation").Read("clip")} duration={actor.Num("TalkTimer"):F2}");
            bool muted=classic&&actor.Int("Club")==14&&actor.Int("Male")!=0;
            if(club?!classic&&!args.Contains("kicked"):actor.Int("Persona") is not (4 or 11)&&id!=41&&!muted)Spoken();
            InterruptReply();
            Release();
            if(args.Contains("expel"))EventRequire(root.Int("Club")==0,"Retained club benefits");
            if(!club){
                Refused(Press("Open"));
                EventRequire(JsonSerializer.Deserialize<JsonElement>(PassingLine(id,"hello")).GetProperty("blocked").GetBoolean(),
                    "Quick greeting bypassed refusal");
            }
            return;
        }
        EventRequire(first.GetProperty("page").GetString()=="Wheel","No wheel");
        Press("Cancel");Release();
        EventRequire(Press("Open").GetProperty("page").GetString()=="Wheel","Normal student never spoke again");
    }
}
