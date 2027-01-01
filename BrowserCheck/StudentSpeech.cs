// Keep game recordings and optional, locally narrated captions separate.
// Never guess a clip from a label string or read menu options aloud.
sealed partial class Player
{
    sealed record SpokenText(string text,int person,bool male,bool classic,string mood,string? lead,
        string cue="",string? before=null,bool timed=false);
    Dictionary<int,string>? speechKinds;
    int subtitleWrites,socialWrites;
    bool playerSpeaking;
    // The 1989 controller clears its mixed-gender group's shared voice
    // arrays. Keep the original male performances for the same roles and
    // words only. Never assign them to the additional female members.
    readonly Dictionary<(string cue,string text),Slot> sharedReactions=new();
    void RememberReactions(){
        sharedReactions.Clear();
        if(manager.Int("Eighties")==0||manager.Int("CustomMode")!=0)return;
        foreach(string field in dialogueSubtitle.Keys){
            if(!field.StartsWith("Delinquent",StringComparison.Ordinal)||!field.EndsWith("Clips",StringComparison.Ordinal))continue;
            string cue=field[..^5];
            if(dialogueSubtitle.Read(field) is not object?[] clips||
               dialogueSubtitle.Read(cue+"s") is not object?[] lines||clips.Length!=lines.Length)continue;
            for(int i=0;i<clips.Length;i++)
                if(clips[i] is Slot clip&&clip.Int("recording")>0&&clip.Num("length")>0&&lines[i] is string text&&Pronounceable(text))
                    sharedReactions.TryAdd((cue,text),clip);
        }
    }

    bool SharedReaction(Slot actor,string cue,string text){
        int id=actor.Int("StudentID");
        if(id is <76 or >80||actor.Int("Male")==0||actor.Int("Club")!=14||
           !sharedReactions.TryGetValue((cue,text),out var clip))return false;
        if(NewLine(clip,"subtitle") is not {} line)return false;
        line.Speaker=id;
        line.Anchor=actor.Read("transform") as Slot;
        line.Near=5;line.Far=15;
        return true;
    }

    int CurrentSpeech=>speechChannels.TryGetValue("subtitle",out var line)?line.Serial:0;

    static bool Pronounceable(string? line)=>line is {Length:>0 and <=480}&&line.Any(char.IsLetter);

    static int? WarmRecording(Slot? clip)=>clip!=null&&clip.Int("recording")>0&&clip.Num("length") is >0 and <=18?
        clip.Int("recording"):null;

    void PrepareReply(Slot track,string kind){
        if(partner==null||!speechChannels.TryGetValue("subtitle",out var line))return;
        var id=partner.Int("StudentID");
        var classic=manager.Int("Eighties")!=0;
        int? Hint(string field,int n)=>track.Read(field) is object?[] bank&&(uint)n<bank.Length?
            WarmRecording(bank[n] as Slot):null;
        if(kind=="ClubGreeting"){
            line.NextRecording=Hint("ClubFarewellClips",partner.Int("Club"));
            return;
        }
        var task="Task"+id+"Clips"+(classic?"Eighties":"");
        if(kind=="Greeting"){
            // A new task begins with TaskPhase 1 in both timelines.
            if(taskManager.Read("TaskStatus") is object?[] status&&(uint)id<status.Length&&I(status[id])==0)
                line.NextRecording=Hint(task,1);
            return;
        }
        // Find the active task by serialized recording number. Do not
        // guess a student's spoken text or speak a highlighted menu option.
        if(line.Number<=0||!kind.StartsWith("Task",StringComparison.Ordinal))return;
        bool Match(string key){
            if(track.Read(key) is not object?[] turns)return false;
            for(int i=0;i+1<turns.Length;i++)if(turns[i] is Slot spoken&&spoken.Int("recording")==line.Number){
                line.NextRecording=WarmRecording(turns[i+1] as Slot);
                return true;
            }
            return false;
        }
        if(Match(task)||!classic)return;
        // Many 1989 students share a recording bank.
        foreach(string field in track.Keys)
            if(field.StartsWith("TaskGenericEighties",StringComparison.Ordinal)&&
               field.Contains("Clips",StringComparison.Ordinal)&&Match(field))return;
    }

    void CaptionChanged(string method,Slot caption,int type,int serial){
        bool persona=method=="PersonaSubtitleScript.UpdateLabel";
        var track=persona?caption.Read("Subtitle") as Slot:caption;
        if(track==null||track!=dialogueSubtitle||track.Child("Label").Read("text") is not string text)return;
        speechKinds??=module.GetType("SubtitleType").Fields.Where(f=>f.HasConstant)
            .ToDictionary(f=>I(f.Constant),f=>f.Name);
        string kind=persona?"Persona":speechKinds.GetValueOrDefault(type,"");
        if(serial!=nextLine){
            if(!persona)PrepareReply(track,kind);
            return; // The controller already chose a recording.
        }
        if(kind is "" or "InfoNotice" or "Dying")return;
        if(kind=="Custom"&&RecordedNote(track,serial))return;
        // Custom, TaskInquiry and SendToLocker are shared by both sides.
        // UpdateTalking owns player statements. The track can still have
        // the previous student's transform when the speaker changes.
        // The student's busy, class and lunch refusals also end in
        // "Apology". Keep these and StopFollowing on the student's voice.
        bool studentApology=kind is "EventApology" or "ClassApology" or "SadApology" or "StopFollowApology";
        bool player=playerSpeaking||kind=="Greeting"||kind.StartsWith("Player",StringComparison.Ordinal)||
            kind.EndsWith("Apology",StringComparison.Ordinal)&&!studentApology;
        var who=track.Read("Speaker") as Slot;
        if(who==null||who.Int("StudentID")==0){
            int n=track.Int("StudentID");
            who=partner??(people.TryGetValue(n,out var p)?p.Script:null);
        }
        if(!player&&who==null)return;
        if(!player&&who!=null&&SharedReaction(who,kind,text))return;
        string mood=kind switch{
            "Greeting" or "StudentFarewell" or "PlayerCompliment" or "Forgiving"=>"happy",
            "Dismissive" or "Impatience" or "GrudgeWarning" or "RepeatReaction"=>"upset",
            "Persona" or "LessDismissive" or "IntrusionReaction" or "SuspiciousReaction"=>"doubt",
            _ when kind.Contains("Murder")||kind.Contains("Blood")||kind.Contains("Corpse")||
                kind.Contains("Weapon")||kind.Contains("Terror")||kind.Contains("Limb")=>"alert",
            _ when kind.EndsWith("Apology",StringComparison.Ordinal)||kind.Contains("Fear")=>"shy",
            _=>"normal"
        };
        SayText(player?null:who,text,mood,cue:kind);
        if(serial!=nextLine)PrepareReply(track,kind);
    }

    partial void ClassicMeetingSpeech(Slot meeting,Slot? speaker,string text,float seconds,float elapsed){
        const string channel="classic-meeting";
        Silence(channel);
        if(speaker==null||seconds<=elapsed)return;
        var source=new Slot{{"clip",new Slot{{"length",seconds}}},{"isPlaying",1}};
        int next=meeting.Int("SpeechPhase");
        if(TimedCaption(channel,source,speaker,text,TurnBefore(meeting.ArrayOf("SpeechText"),next-1)) is not Utterance line)return;
        line.Timeline=meeting;
        line.Offset=meeting.Num("Timer")-elapsed;
        line.Near=4;line.Far=19;
        if(next+1<meeting.ArrayOf("SpeechTime").Length)
            line.Upcoming=TimedSpeaker(meeting,"SpeechText","SpeakerID","Speaker",next);
    }

    // What the other person just said gives the reading its context.
    static string? TurnBefore(object?[] lines,int turn)=>
        turn>0&&turn<=lines.Length&&lines[turn-1] is string text&&Pronounceable(text)?text:null;

    // Request one line ahead while this actor is speaking. No playback occurs
    // until the corresponding controller actually reaches that turn.
    SpokenText? TimedSpeaker(Slot owner,string texts,string turns,string cast,int next){
        var lines=owner.ArrayOf(texts);
        var order=owner.ArrayOf(turns);
        var actors=owner.ArrayOf(cast);
        if((uint)next>=lines.Length||next>=order.Length||lines[next] is not string text||!Pronounceable(text))return null;
        int side=I(order[next]);
        if((uint)side>=actors.Length||actors[side] is not Slot speaker)return null;
        return new SpokenText(text,speaker.Int("StudentID"),speaker.Int("Male")!=0,manager.Int("Eighties")!=0,"normal",null,
            "Event",TurnBefore(lines,next),true);
    }

    Utterance? TimedCaption(string channel,Slot source,Slot speaker,string text,string? before){
        if(!Pronounceable(text)||source.Read("clip") is not Slot clip||clip.Num("length")<=0||
           clip.Int("recording")!=0)return null;
        int id=speaker.Int("StudentID");
        var line=new Utterance{
            Number=0,Serial=++nextLine,Speaker=id,Source=source,Clocked=true,
            Anchor=speaker.Child("transform"),Duration=clip.Num("length"),
            Fill=new SpokenText(text,id,speaker.Int("Male")!=0,manager.Int("Eighties")!=0,"normal",null,"Event",before,true)
        };
        speechDirty=true;
        return speechChannels[channel]=line;
    }

    void SayText(Slot? person,string text,string mood,string? lead=null,string cue="Social"){
        if(!Pronounceable(text))return;
        int id=person?.Int("StudentID")??0;
        if(id is <0 or >100)return;
        if(!Pronounceable(lead))lead=null;
        var line=new Utterance{
            Number=0,Serial=++nextLine,Speaker=id,
            Fill=new SpokenText(text,id,person!=null&&person.Int("Male")!=0,manager.Int("Eighties")!=0,mood,lead,cue,lead),
            Duration=0,Anchor=person?.Read("transform") as Slot,Near=5,Far=15
        };
        speechChannels["subtitle"]=line;
        speechDirty=true;
    }

    void EndUnrecordedSpeech(){
        if(speechChannels.TryGetValue("subtitle",out var current)&&current.Fill!=null)Silence("subtitle");
    }
}
