using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    // Only durable facts go in the profile. A choice is valid only for the
    // current speaker and screen, and never gets serialized into a save.
    sealed class Rapport {
        public int Day {get;set;}
        public int Earned {get;set;}
        public int Quick {get;set;}
        public int Talks {get;set;}
        public int LastTalk {get;set;}
        public int LastHello {get;set;}
        public int Praise {get;set;}
        public int Stance {get;set;}
        public int Topic {get;set;}
        public int LastTopicDay {get;set;}
        public int Confided {get;set;}
        public bool Promise {get;set;}
        public bool CheckedIn {get;set;}
        public bool Betrayed {get;set;}
        public bool Apologized {get;set;}
        public bool Hurt {get;set;}
        public bool Plans {get;set;}
        public bool AskedWhy {get;set;}
        public bool Rehearsed {get;set;}
    }
    sealed record Answer(string Text,Func<Beat> Choose);
    sealed record Beat(string Line,string Mood,params Answer[] Answers);
    Beat? conversation;
    Slot? conversationPartner;
    int SocialDay=>manager.Int("Week")*7+schoolClock.Int("Weekday")+1;
    string MemoryKey(int id)=>$"Profile_{SchoolProfile}_Conversation_{SchoolOwner}_{id}";
    Rapport Remember(int id){
        var memory=preferences.Read(MemoryKey(id)) is string s?JsonSerializer.Deserialize<Rapport>(s)??new():new Rapport();
        if(memory.Day!=SocialDay){
            memory.Day=SocialDay;
            memory.Quick=memory.Earned=0;
        }
        return memory;
    }
    void Remember(int id,Rapport record)=>preferences[MemoryKey(id)]=JsonSerializer.Serialize(record);
    int Affinity(int id)=>Convert.ToInt32(social.ArrayOf("StudentFriendships")[id]);
    bool Familiar(Slot who){
        int id=who.Int("StudentID");
        return who.Int("Friend")!=0||Affinity(id)>=MathF.Round(Convert.ToSingle(social.ArrayOf("StudentThresholds")[id])*100);
    }
    void RespondToChoice(int id,Rapport memory,int change){
        // Repeating a safe line cannot farm a friendship in one afternoon.
        if(change>0){
            change=Math.Min(change,Math.Max(0,15-memory.Earned));
            memory.Earned+=change;
        }
        if(change!=0){
            int value=Math.Clamp(Affinity(id)+change,0,100);
            social.ArrayOf("StudentFriendships")[id]=value;
            Run("StudentGlobals","SetStudentFriendship",null,id,value);
            rep["PendingRep"]=Math.Clamp(rep.Num("PendingRep")+Math.Clamp(change*.1f,-2f,1f),-100f,100f);
        }
        Remember(id,memory);
    }
    enum Manner {Quiet,Outgoing,Wary,Curious,Proud}
    static Manner VoiceOf(Slot person)=>person.Int("Persona") switch{
        1 or 4 or 8 or 11=>Manner.Quiet,
        5 or 12 or 13 or 15=>Manner.Wary,
        2 or 9 or 10=>Manner.Curious,
        3 or 7 or 14 or 16=>Manner.Proud,
        _=>Manner.Outgoing
    };
    static string FirstName(Slot person)=>(person.Read("Name")?.ToString()??"my friend").Split(' ')[0];
    static Beat Praise(Rapport m,Manner voice,out int score){
        m.Praise++;
        score=m.Praise switch {1=>voice==Manner.Proud?5:voice==Manner.Wary?0:3,2=>0,_=>-2};
        if(m.Praise>=3){
            m.Hurt=true;
            return new("You keep saying that. Do you even mean it?","upset");
        }
        if(m.Praise==2)return new("You said that last time, too.","doubt");
        return voice switch {
            Manner.Proud=>new("Finally, somebody noticed. I practiced all weekend.","happy"),
            Manner.Quiet=>new("You saw that? Oh. Thanks.","shy"),
            Manner.Wary=>new("What do you want from me?","doubt"),
            Manner.Curious=>new("I tried it a different way this time. You could tell?","happy"),
            _=>new("You just made my day!","happy")
        };
    }

    public string PassingLine(int id,string action){
        fuel=300000;
        if(scene!="SchoolScene"||partner!=null||id is <2 or >=90||
           manager.ArrayOf("Students")[id] is not Slot who||who.Int("Alarmed")!=0||
           who.Int("NoTalk")!=0||who.Int("CanTalk")==0||who.Int("Grudge")!=0||who.Int("Warned")!=0||
           who.Int("Ignoring")!=0||Equipped!=null||
           people.TryGetValue(id,out var at)&&(HearingBusy(at)||ReactionBusy(at)||!CanOpenConversation(at)))
            return "{\"blocked\":true}";
        var voice=VoiceOf(who);
        var m=Remember(id);
        int points=0;
        int bit=action switch{"hello"=>1,"praise"=>2,"tease"=>4,"wave"=>8,_=>throw new ArgumentException(nameof(action))};
        bool repeated=(m.Quick&bit)!=0;
        m.Quick|=bit;
        Beat reply;
        if(m.Betrayed&&!m.Apologized)reply=new("I know what you told people.","upset");
        else if(m.Hurt)reply=new("Can we talk properly for a second?","doubt");
        else if(action=="praise")reply=Praise(m,voice,out points);
        else if(repeated)reply=new(action=="tease"?"It was funnier the first time.":"We just saw each other!","doubt");
        else if(action=="tease"){
            bool joke=voice==Manner.Outgoing||Familiar(who);
            points=joke?2:-3;
            m.Hurt=!joke;
            reply=joke?new("Race you to class, then. Loser buys lunch.","happy"):
                new("I’m actually trying to get somewhere.","upset");
        }else if(action=="wave"){
            points=voice==Manner.Quiet?2:1;
            reply=voice==Manner.Quiet?new("Oh, hey…","shy"):new("See you around!","happy");
        }else{
            points=1;
            m.LastHello=SocialDay;
            reply=m.Confided>0&&!m.CheckedIn?new("Hey. Got a minute later?","shy"):
                Familiar(who)?new("There you are! I was hoping I’d see you.","happy"):
                schoolClock.Num("HourTime")<12?new("Morning!","happy"):new("Hey, how’s it going?","happy");
        }
        RespondToChoice(id,m,points);
        SayText(who,reply.Line,reply.Mood,action switch{
            "hello"=>"Hey, good to see you.","tease"=>"Slow down! Training for a race?",
            "praise"=>"You made that look easy.",_=>null});
        return JsonSerializer.Serialize(new{line=reply.Line,mood=reply.Mood,voice=CurrentSpeech,name=who.Read("Name")});
    }

    public string Conversation(int id,int pick){
        if(scene!="SchoolScene"||partner==null||partner.Int("StudentID")!=id||DialogueMode()!="Social")
            throw new InvalidOperationException("No active social conversation.");
        fuel=500000;
        string? selectedLine=null;
        if(pick==0){
            conversationPartner=partner;
            conversation=Opening(ConversationContext(partner));
        }else{
            if(partner!=conversationPartner||conversation==null||pick<1||pick>conversation.Answers.Length)
                throw new ArgumentOutOfRangeException(nameof(pick));
            selectedLine=conversation.Answers[pick-1].Text;
            conversation=conversation.Answers[pick-1].Choose();
        }
        var beat=conversation;
        SayText(partner,beat.Line,beat.Mood,selectedLine);
        return JsonSerializer.Serialize(new{line=beat.Line,mood=beat.Mood,voice=CurrentSpeech,options=beat.Answers.Select(a=>a.Text)});
    }

    sealed record Context(Slot Person,int Id,Rapport Memory,Manner Voice,bool Friend,string Interest,int Topic);
    Context ConversationContext(Slot who){
        int id=who.Int("StudentID");
        var m=Remember(id);
        var names=topics.ArrayOf("TopicNames");
        var rows=manager.Child("JSON").ArrayOf("topics");
        var likes=rows.ElementAtOrDefault(id) is Slot row?row.Read("topics") as object?[]:null;
        bool Likes(int i)=>i>0&&i<names.Length&&Convert.ToInt32(likes?.ElementAtOrDefault(i))==2;
        int topic=m.Topic;
        if(topic<=0||topic>=names.Length){
            int club=who.Int("Club");
            topic=club<=11&&Likes(club)?club:Enumerable.Range(1,names.Length-1).FirstOrDefault(Likes);
        }
        return new(who,id,m,VoiceOf(who),Familiar(who),topic>0?names[topic]?.ToString()??"reading":"reading",topic);
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string Conversation(int id,int pick)=>live!.Conversation(id,pick);
    [JSInvokable] public static string PassingLine(int id,string action)=>live!.PassingLine(id,action);
}
