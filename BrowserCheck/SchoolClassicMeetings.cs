sealed partial class Player
{
    // The classic scene has one meeting before class and one at lunch
    // or after school. The portal also addresses these same controllers
    // when class starts or the player leaves early.
    const string ClassicEventType="GenericRivalEventScript";
    readonly List<Slot> classicMeetings=[];
    Slot? currentClassicLine;

    void PrepareClassicMeetings(bool restoring=false){
        classicMeetings.Clear();
        currentClassicLine=null;
        if(!items.ContainsKey(ClassicEventType))return;
        bool standard=manager.Int("Eighties")!=0&&manager.Int("CustomMode")==0&&manager.Int("MissionMode")==0;
        int rival=manager.Int("RivalID");
        var students=manager.ArrayOf("Students");
        foreach(string group in new[]{"MorningGenericEvents","LunchGenericEvents","FinalGenericEvents"}){
            foreach(var item in portal.ArrayOf(group).OfType<Slot>()){
                if(!standard||students[1]==null||students[rival]==null||item.Child("gameObject").Int("active")==0){
                    item["enabled"]=0;
                    continue;
                }
                if(item.Int("enabled")==0)continue;
                if(restoring){classicMeetings.Add(item);continue;}
                fuel=500000;
                Run(ClassicEventType,"Start",item);
                if(item.Int("enabled")==0)continue;
                foreach(var mark in item.ArrayOf("Location").OfType<Slot>())
                    mark["eulerAngles"]=Vec(0,Angle(mark)*180/MathF.PI,0);
                // The first call binds both participants even when class
                // is selected before the first movement frame.
                Run(ClassicEventType,"Update",item);
                if(item.Int("enabled")!=0)classicMeetings.Add(item);
            }
        }
    }

    Slot? ClassicMeetingAt(float hour){
        foreach(var item in classicMeetings)
            if(item.Int("enabled")!=0&&hour>item.Num("StartTime"))return item;
        return null;
    }

    // No serialized voice clips are attached to these stock meetings. An
    // optional speech backend can follow their actual cue sheets, including
    // sabotage branches and a restore partway through the current line.
    partial void ClassicMeetingSpeech(Slot meeting,Slot? speaker,string text,float seconds,float elapsed);
    void ClassicLine(Slot? item){
        if(currentClassicLine!=null&&currentClassicLine!=item)ClassicMeetingSpeech(currentClassicLine,null,"",0,0);
        currentClassicLine=item;
        if(item==null)return;
        int turn=item.Int("SpeechPhase")-1;
        var times=item.ArrayOf("SpeechTime");
        if(turn<=0||turn>=times.Length)return;
        var text=item.ArrayOf("SpeechText")[turn] as string??"";
        float start=Convert.ToSingle(times[turn]);
        float duration=turn+1<times.Length?Convert.ToSingle(times[turn+1])-start:0;
        float elapsed=Math.Max(0,item.Num("Timer")-start);
        int side=I(item.ArrayOf("SpeakerID")[turn]);
        var speaker=item.ArrayOf("Speaker")[side] as Slot;
        if(duration>elapsed&&!string.IsNullOrWhiteSpace(text)&&speaker!=null)
            ClassicMeetingSpeech(item,speaker,text,duration,elapsed);
        else ClassicMeetingSpeech(item,null,"",0,0);
    }

    void TickClassicMeeting(float dt){
        var item=ClassicMeetingAt(schoolClock.Num("HourTime"));
        if(currentClassicLine!=null&&currentClassicLine!=item)ClassicLine(null);
        if(item==null||dt<=0||schoolClock.Int("Period")==0)return;
        if(!people.TryGetValue(1,out var senpai)||!people.TryGetValue(manager.Int("RivalID"),out var rival))return;
        var prior=(inSchoolEvent,delta,scale,key,fuel);
        inSchoolEvent=true;delta=dt;scale=1;key="";fuel=1200000;
        try{
            EventParticipant(senpai,dt);
            EventParticipant(rival,dt);
            // Sabotage() sets 12 even on Thursday, whose entire second
            // sequence has five entries. Keep the real end marker.
            if(item.Int("Sabotaged")!=0)item["EndPhase"]=item.ArrayOf("SpeechTime").Length;
            int cursor=item.Int("SpeechPhase");
            Run(ClassicEventType,"Update",item);
            if(item.Int("Teleport")!=0&&item.Int("enabled")!=0){
                foreach(var actor in item.ArrayOf("Speaker").OfType<Slot>())
                    if(actor.Int("InEvent")!=0&&actor.Int("EntrancePose")==0)PlaceAtEntrance(people[actor.Int("StudentID")]);
            }
            if(item.Int("enabled")==0)ClassicLine(null);
            else if(cursor!=item.Int("SpeechPhase"))ClassicLine(item);
        }finally{
            (inSchoolEvent,delta,scale,key,fuel)=prior;
        }
    }
}
