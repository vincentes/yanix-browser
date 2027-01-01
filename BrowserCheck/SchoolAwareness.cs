using System.Text.Json;

sealed partial class Player
{
    // The game's alarm, witnesses and reputation are authoritative. A memory
    // changes later behaviour, never those values. Hearing a friend's account
    // does not make a second eyewitness.
    enum Incident {Uneasy,Listening,Trespass,Theft,Blood,Weapon}
    enum Reply {Pending,Reassured,Dismissed}
    sealed record Concern(int Week,int Day,int Source,Incident Kind,bool Told=false,Reply Answer=Reply.Pending);
    string ConcernKey(int id)=>$"Profile_{SchoolProfile}_Concern_{SchoolOwner}_{id}";

    void RestoreAttention(){
        exchanges.Clear();
        bool enabled=manager.Int("MissionMode")==0&&ValidSlot(SchoolProfile);
        foreach(var p in order){
            float delay=InitialDelay(p);
            p.Attention=new(){Delay=delay,NoticeDelay=delay,Scan=(p.Id*37%31)*.021f};
            if(!enabled||p.Id is <2 or >=90)continue;
            var key=ConcernKey(p.Id);
            if(preferences.Read(key) is not string saved)continue;
            Concern? memory=null;
            if(saved.Length<512){
                try{memory=JsonSerializer.Deserialize<Concern>(saved);}
                catch(JsonException){/* An optional memory must not prevent a file loading. */}
            }
            if(memory!=null&&memory.Week==manager.Int("Week")&&memory.Day<=SocialDay&&
                memory.Day>=SocialDay-(memory.Source==p.Id?6:1)&&memory.Source is >=2 and <90&&
                Enum.IsDefined(memory.Kind)&&Enum.IsDefined(memory.Answer))
                p.Attention.Memory=memory;
            else preferences.Remove(key);
        }
    }

    void KeepConcern(Resident p,Concern memory){
        p.Attention.Memory=memory;
        preferences[ConcernKey(p.Id)]=JsonSerializer.Serialize(memory);
    }
    void RememberSighting(Resident p){
        var s=p.Script;
        if(p.Id is <2 or >=90||manager.Int("MissionMode")!=0||!ValidSlot(SchoolProfile)||
            s.Int("Witness")==0||s.Int("YandereVisible")==0||s.Int("Teacher")!=0||
            root.Read("Mask")!=null||!SeesPlayer(p))return;
        // StudentWitnessType on entry to BecomeAlarmed. A suspicious pose
        // can be classified as Insanity even if the player's sanity is high.
        Incident? kind=s.Int("Witnessed") switch{
            2 or 3 or 26=>Incident.Blood,
            5=>Incident.Listening,
            6 or 12 or 13=>Incident.Uneasy,
            10 or 14=>Incident.Theft,
            15=>Incident.Trespass,
            18 or 19 or 20 or 21=>Incident.Weapon,
            _=>null
        };
        if(kind==null)return;
        var own=p.Attention;
        if(own.Memory is {} previous&&previous.Source==p.Id&&previous.Day==SocialDay&&
            previous.Kind>=kind.Value)return;
        KeepConcern(p,new(manager.Int("Week"),SocialDay,p.Id,kind.Value));
        own.Scan=1.25f;
        own.Delay=own.NoticeDelay;
    }

    // The social wheel is the player's chance to discuss a real incident.
    // Respect any existing grudge or apology, and never award repeat points.
    Beat? ConcernOpening(Context c){
        if(!people.TryGetValue(c.Id,out var p)||p.Attention.Memory is not {Answer:Reply.Pending} m)return null;
        bool direct=m.Source==c.Id;
        string source=people.TryGetValue(m.Source,out var friend)?FirstName(friend.Script):"Someone";
        string line=direct?m.Kind switch{
            Incident.Weapon=>"I saw what you were carrying. Why did you have that out?",
            Incident.Blood=>"Was that blood on you? Did you hurt yourself?",
            Incident.Trespass=>"I saw you in there. You know we’re supposed to stay out, right?",
            Incident.Theft=>"I saw you take that. Did you even ask first?",
            Incident.Listening=>"How much of our conversation did you hear?",
            _=>c.Friend?"I’ve been worried since I saw you. What happened?":
                c.Voice==Manner.Quiet?"You gave me a fright. Are you feeling okay?":"What was going on back there? You scared me."
        }:m.Kind switch{
            Incident.Weapon=>$"{source} said you had a weapon. Is that true?",
            Incident.Blood=>$"{source} thought you were bleeding. Are you okay?",
            Incident.Trespass=>$"{source} said you went somewhere off limits. What happened?",
            Incident.Theft=>$"{source} said you took something. I wanted to ask you myself.",
            Incident.Listening=>$"{source} thinks you were listening in. Were you?",
            _=>$"{source} was worried about you. Is everything all right?"
        };
        Beat Answer(Reply reply,string text,string mood){
            if(p.Attention.Memory==m)KeepConcern(p,m with{Answer=reply});
            return new(text,mood);
        }
        string reassure=m.Kind switch{
            Incident.Blood or Incident.Uneasy=>"I’m okay. Sorry I worried you.",
            Incident.Listening=>"I should’ve given you some privacy.",
            Incident.Trespass=>"I’ll stay out of there.",
            Incident.Theft=>"I’ll sort it out with the owner.",
            _=>"I’m sorry. I’ll put it away."
        };
        return new(line,m.Kind==Incident.Blood?"shy":"doubt",
            new(reassure,()=>Answer(Reply.Reassured,c.Friend?"Good. You know you can talk to me, right?":
                !direct?"Okay. I’m glad I asked you first.":m.Kind==Incident.Blood?"Good. The nurse is here if you need her.":
                "Okay. I’ll take your word for it.","calm")),
            new("It’s none of your business.",()=>Answer(Reply.Dismissed,
                c.Voice==Manner.Quiet?"Sorry. I’ll leave you alone.":"Fine. I’ll keep my distance.","upset")));
    }
}
