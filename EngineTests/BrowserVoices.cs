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
        // Sample the real interaction controller, including the player greeting
        // and passing lines. Traversing the social wheel never clicks a task.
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
        var result=new{classic,cast,requests,turns=lines.Select(v=>new{v.person,v.text,v.mood,v.cue,v.rank}),
            subtitles=Banks(dialogueSubtitle),persona=Banks(dialogueSubtitle.Child("PersonaSubtitle")),social=Banks(social)};
        File.WriteAllText(destination,JsonSerializer.Serialize(result));
        Console.WriteLine($"Collected {lines.Count} dialogue turns for {cast.Count} speakers.");
    }
}
