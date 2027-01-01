using System.Text.Json;

// Run only in the offline engine test process on a fresh school day. No saves,
// player-provided names, live captions or text services are used by the exporter.
sealed partial class Player {
    internal void ExportBrowserVoices(string destination){
        bool classic=manager.Int("Eighties")!=0;
        var lines=new HashSet<(int person,string text,string mood,string cue,int rank)>();
        var cast=new Dictionary<int,object>();
        var requests=new Dictionary<int,string>();
        void Line(int person,string? text,string mood,string cue,int rank){
            if(Pronounceable(text))lines.Add((person,text!,mood,cue,rank));
        }
        void Turn(int rank){
            if(!speechChannels.TryGetValue("subtitle",out var channel)||channel.Fill is not {} v)return;
            Line(v.person,v.text,v.mood,v.cue,rank);
            Line(0,v.lead,"normal","PlayerTurn",rank);
        }
        void Visit(int id,Beat beat,int rank){
            Line(id,beat.Line,beat.Mood,"Social",rank);
            foreach(var a in beat.Answers){
                Line(0,a.Text,"normal","PlayerTurn",rank);
                Visit(id,a.Choose(),rank);
            }
        }
        var batch=pupils.Where(s=>s.Int("StudentID") is >=1 and <=100).ToArray();
        foreach(var s in batch){
            var c=ConversationContext(s);
            cast[c.Id]=new{male=s.Int("Male")!=0,persona=s.Int("Persona"),voice=c.Voice.ToString(),topic=c.Topic,club=s.Int("Club")};
        }
        // Sample the greeting, passing remarks and task opener. Stop before
        // accepting any request or recording a conversation choice.
        var hour=schoolClock.Num("HourTime");
        foreach(var s in batch){
            int id=s.Int("StudentID");
            if(id is <2 or >=90)continue;
            foreach(var action in new[]{"hello","wave","praise","tease"}){
                preferences.Remove(MemoryKey(id));
                foreach(var time in new[]{7f,7f,7f,14f}){
                    schoolClock["HourTime"]=time;
                    if(time==14)preferences.Remove(MemoryKey(id));
                    int serial=nextLine;
                    PassingLine(id,action);
                    if(serial!=nextLine)Turn(0);
                }
            }
            int previousFriend=s.Int("Friend");
            foreach(var memory in new[]{new Rapport{Confided=SocialDay},new Rapport{Betrayed=true},new Rapport()}){
                Remember(id,memory);
                s["Friend"]=1;
                int prior=nextLine;
                PassingLine(id,"hello");
                if(nextLine!=prior)Turn(1);
            }
            s["Friend"]=previousFriend;
            preferences.Remove(MemoryKey(id));
            schoolClock["HourTime"]=hour;
            var wheel=JsonSerializer.Deserialize<JsonElement>(SchoolDialogue(id,"Open"));
            Turn(0);
            if(wheel.TryGetProperty("enabled",out var options)&&options.GetArrayLength()>1&&options[1].GetBoolean()){
                SchoolDialogue(id,"Select2");
                SchoolDialogue(id,"A");
                Turn(0);
            }
            SchoolDialogue(id,"Cancel");
            var task=JsonSerializer.Deserialize<JsonElement>(SchoolDialogue(id,"Open"));
            if(task.TryGetProperty("enabled",out var actions)&&actions.GetArrayLength()>4&&actions[4].GetBoolean()){
                SchoolDialogue(id,"Select5");
                int prior=nextLine;
                SchoolDialogue(id,"A");
                if(prior!=nextLine&&speechChannels.TryGetValue("subtitle",out var active)&&active.Fill is {} request&&
                   request.person==id){
                    requests[id]=request.text;
                    Turn(4);
                }
            }
            SchoolDialogue(id,"Cancel");
        }
        // Each branch below starts with an independent memory. Replaying the
        // selected path prevents a sibling choice from changing the next one.
        foreach(var s in batch){
            int id=s.Int("StudentID");
            if(id is <2 or >=90)continue;
            var c=ConversationContext(s);
            int today=SocialDay;
            void Explore(Rapport memory,int rank=3,bool friend=false,float time=7){
                schoolClock["HourTime"]=time;
                var initial=JsonSerializer.Serialize(memory);
                void At(int[] path){
                    fuel=500000;
                    var fresh=JsonSerializer.Deserialize<Rapport>(initial)!;
                    var beat=Opening(c with{Memory=fresh,Friend=friend});
                    foreach(var i in path)beat=beat.Answers[i].Choose();
                    Line(id,beat.Line,beat.Mood,"Social",rank);
                    for(int n=0;n<beat.Answers.Length;n++){
                        Line(0,beat.Answers[n].Text,"normal","PlayerTurn",rank);
                        At([..path,n]);
                    }
                }
                At([]);
            }
            Explore(new(),0);
            Explore(new(){LastHello=today},1);
            Explore(new(){LastTalk=today,Talks=1,Praise=1},1);
            Explore(new(){Talks=2,Praise=2},2);
            Explore(new(){Talks=1,LastTalk=today,Topic=c.Topic,Stance=1,LastTopicDay=today,AskedWhy=true});
            Explore(new(){Talks=2,LastTalk=today-1,Topic=c.Topic,Stance=-1,LastTopicDay=today-1,AskedWhy=true});
            Explore(new(){Hurt=true},1);
            Explore(new(){Betrayed=true});
            Explore(new(){Plans=true,LastTalk=today-1});
            Explore(new(){Confided=today,LastTalk=today,Talks=1,Promise=true});
            Explore(new(){Confided=today,LastTalk=today,Talks=1});
            Explore(new(){Confided=today-1,Promise=true});
            Explore(new(){Confided=today-1});
            Explore(new(){Confided=today-1,CheckedIn=true,Talks=1});
            Explore(new(){Confided=today-1,CheckedIn=true,Plans=true},3,true);
            Explore(new(),2,true);
            Explore(new(),2,false,8.4f);
            Explore(new(),2,false,13.1f);
            if(people.TryGetValue(id,out var resident)){
                foreach(var kind in Enum.GetValues<Incident>()){
                    foreach(var friend in new[]{false,true}){
                        resident.Attention.Memory=new(manager.Int("Week"),today,id,kind);
                        if(ConcernOpening(c with{Friend=friend}) is Beat b)Visit(id,b,1);
                    }
                }
                resident.Attention.Memory=null;
            }
            preferences.Remove(MemoryKey(id));
        }
        foreach(var text in SchoolData.GetProperty("choices").GetProperty("ComplimentButton").EnumerateArray())
            Line(0,text.GetString(),"normal","PlayerTurn",1);

        // Keep the actual array indices so the desktop tool can skip entries
        // that already have a recording, even inside a partially voiced bank.
        static object Banks(Slot source)=>source.Where(kv=>kv.Value is object?[] a&&
            a.Any(v=>v is string || v is Slot clip&&clip.Int("recording")>0))
            .ToDictionary(kv=>kv.Key,kv=>((object?[])kv.Value!).Select(v=>v switch{
                Slot clip when clip.Int("recording")>0=>(object)clip.Int("recording"),
                string text=>text,_=>null
            }).ToArray());
        var recovered=sharedReactions.Keys.GroupBy(pair=>pair.cue).ToDictionary(
            group=>group.Key,group=>group.Select(pair=>pair.text).ToArray());
        var result=new{classic,cast,requests,recovered,turns=lines.Select(v=>new{v.person,v.text,v.mood,v.cue,v.rank}),
            subtitles=Banks(dialogueSubtitle),persona=Banks(dialogueSubtitle.Child("PersonaSubtitle")),social=Banks(social),
            timed=EventVoices(classic)};
        File.WriteAllText(destination,JsonSerializer.Serialize(result));
        Console.WriteLine($"Collected {lines.Count} dialogue turns for {cast.Count} speakers.");
    }

    // At setup time the actors' transforms have not yet been assigned. Read
    // the controller's speaking order and cast IDs, just as the event does
    // once they arrive. Never fill a background conversation over a live take.
    List<object> EventVoices(bool classic){
        var results=new List<object>();
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        for(int day=1;day<=5;day++){
            fuel=600000;
            Run("DateGlobals","set_Week",null,classic?1:2);
            Run("DateGlobals","set_Weekday",null,day);
            Load("SchoolScene");
            Clock(30);
            PrepareRoutes(grid);
            void Turns(Slot owner,string script,string cast,string clocks,int first,int second){
                var texts=owner.ArrayOf(script);
                var speakers=owner.ArrayOf(cast);
                var times=owner.ArrayOf(clocks);
                for(int i=1;i<Math.Min(texts.Length,Math.Min(times.Length,speakers.Length));i++){
                    if(texts[i] is not string text||!Pronounceable(text))continue;
                    float seconds=classic?(i+1<times.Length?Convert.ToSingle(times[i+1])-Convert.ToSingle(times[i]):0):
                        times[i] is Slot clip&&clip.Int("recording")==0?clip.Num("length"):0;
                    if(seconds<=0)continue;
                    int person=I(speakers[i])==1?first:second;
                    if(!people.TryGetValue(person,out var p))continue;
                    results.Add(new{day,person,male=p.Script.Int("Male")!=0,text,seconds});
                }
            }
            foreach(var meeting in classicMeetings)
                Turns(meeting,"SpeechText","SpeakerID","SpeechTime",1,manager.Int("RivalID"));
            foreach(var pair in ambient)
                Turns(pair.Script,"EventSpeech","EventSpeaker","EventClip",pair.A,pair.B);
        }
        return results;
    }
}
