using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    // A clip is eligible only through its serialized reference in a speaking
    // controller. The browser never receives a filesystem path or bank offset.
    sealed class Utterance
    {
        public required int Number,Serial;
        public float Offset,Gain=1,Pitch=1,Pan,Near,Far,Duration;
        public Slot? Source,Owner,Anchor,Meeting,Timeline;
        public float[]? Position;
        public bool Clocked;
        public int? Speaker;
        public int? NextRecording;
        public SpokenText? Fill,Upcoming;
        public string? Effect;
    }

    static int nextLine;
    readonly Dictionary<string,Utterance> speechChannels=new();
    readonly Dictionary<Slot,string> voiceSources=new();
    bool speechDirty=true;
    readonly Dictionary<(string,long),Slot> studentRecordings=new();

    void PrepareDialogue(){
        speechChannels.Clear();voiceSources.Clear();speechDirty=true;
        studentRecordings.Clear();
        BindControllerSounds();
        if(!data.TryGetProperty("dialogue",out var index)||!index.TryGetProperty(scene,out var entries))return;
        foreach(var pair in entries.GetProperty("clips").EnumerateObject()){
            var ids=pair.Name.Split('-');
            var clip=Node(int.Parse(ids[0]),long.Parse(ids[1]));
            clip["recording"]=pair.Value[0].GetInt32();
            clip["length"]=pair.Value[1].GetSingle();
        }
        if(scene=="SchoolScene"&&data.TryGetProperty("rival",out var rival)&&rival.TryGetProperty("effects",out var effects)){
            foreach(var pair in effects.EnumerateObject()){
                var ids=pair.Name.Split('-');
                var fx=Node(int.Parse(ids[0]),long.Parse(ids[1]));
                fx["effectName"]=pair.Value.GetString();
                fx["length"]=rival.GetProperty("audio").GetProperty(pair.Name).GetSingle();
            }
        }
        if(entries.TryGetProperty("students",out var banks)){
            foreach(var bank in banks.EnumerateObject())
                foreach(var reference in bank.Value.EnumerateObject()){
                    long id=long.Parse(reference.Name);
                    studentRecordings[(bank.Name,id)]=Node(reference.Value.GetInt32(),id);
                }
        }
        foreach(var pair in entries.GetProperty("sources").EnumerateObject()){
            var src=Node(0,long.Parse(pair.Name));
            var values=pair.Value;
            src["clip"]=Node(values[0].GetInt32(),values[1].GetInt64());
            src["volume"]=values[2].GetSingle();
            src["pitch"]=values[3].GetSingle();
        }
    }

    string VoiceChannel(Slot source){
        if(!voiceSources.TryGetValue(source,out var channel))
            voiceSources[source]=channel="source"+voiceSources.Count;
        return channel;
    }

    void Silence(string channel){
        if(speechChannels.Remove(channel))speechDirty=true;
    }

    void Speak(Slot? clip,string channel,float offset=0,float gain=1,float pan=0,float pitch=1){
        NewLine(clip,channel,offset,gain,pan,pitch);
    }

    Utterance? NewLine(Slot? clip,string channel,float offset=0,float gain=1,float pan=0,float pitch=1){
        if(clip==null||clip.Int("recording")==0&&clip.Read("effectName") is not string){Silence(channel);return null;}
        var line=new Utterance{Number=clip.Int("recording"),Serial=++nextLine,Duration=clip.Num("length"),
            Offset=offset,Gain=gain,Pan=pan,Pitch=pitch,Effect=clip.Read("effectName") as string};
        speechChannels[channel]=line;
        speechDirty=true;
        return line;
    }

    void PlaySpokenSource(Slot source){
        // LaughFrame owns these four transitions and the release envelope.
        if(scene=="SchoolScene"&&inHearing&&source==root.Read("MyAudio"))return;
        if(source.Read("clip") is not Slot clip||clip.Int("recording")==0){
            if(voiceSources.TryGetValue(source,out var old))Silence(old);
            return;
        }
        var line=NewLine(clip,VoiceChannel(source))!;
        line.Source=source;
        // Idle mission menus advance in batches between selections. A
        // greeting plays from the start even after the camera settles.
        line.Clocked=script!="MissionModeMenuScript"||root.Int("Phase")==4||root.Int("Phase")==2&&root.Int("Selected")==5;
    }

    void StopSpokenSource(Slot source){
        if(voiceSources.TryGetValue(source,out var channel))Silence(channel);
    }

    // A native student reaction can be attached to its speaker or stay
    // behind at the point of the incident. Both follow the school clock.
    void PlayStudentSound(Slot person,Slot clip,float offset,bool follow){
        if(clip.Int("recording")==0)return;
        var at=person.Child("transform");
        var position=Sum(at.Child("position"),Vec(0,1,0));
        var owner=SoundObject(position);
        person["TimeRespectingAudioSource"]=owner;
        var src=owner.Child("AudioSource");
        src["clip"]=clip;
        src["time"]=offset;
        src["isPlaying"]=src["eventTimer"]=1;
        var line=NewLine(clip,"student-"+VoiceChannel(person))!;
        line.Source=src;line.Owner=owner;line.Clocked=true;
        if(follow)line.Anchor=at;
        else line.Position=Coords(position);
        line.Near=3;line.Far=15;
        line.Speaker=person.Int("StudentID");
    }

    void SpeakSubtitle(Slot subtitle,Slot? clip,Slot owner){
        var line=NewLine(clip,"subtitle");
        if(line==null)return;
        line.Owner=owner;
        if(playerSpeaking){line.Speaker=0;return;}
        if(subtitle.Read("Speaker") is Slot speaker&&speaker.Read("transform") is Slot t){
            line.Speaker=speaker.Int("StudentID");
            line.Anchor=t;
            line.Near=5;
            line.Far=15;
        }
    }

    void SpeakEvent(object?[] args){
        if(args[0] is not Slot clip)return;
        var target=args[4] is FieldAddress field ? field.Target : calling;
        var owner=new Slot();
        var source=owner.Child("AudioSource");
        source["clip"]=clip;
        source["time"]=0f;
        source["isPlaying"]=1;
        if(args[4] is FieldAddress output)output.Target[output.Key]=owner;
        if(calling!=null){
            calling["VoiceClip"]=owner;
            calling["CurrentClipLength"]=clip.Num("length");
        }
        // The helper draws from the controller's own audio object. Keep the
        // cursor and location with that object so a mid-sentence save restores
        // the same recording even when the catalog is reordered.
        source["linePosition"]=args[1];
        source["speechNear"]=args[2];
        source["speechFar"]=args[3];
        source["eventTimer"]=I(calling==null);
        BindEventVoice(target,owner,source);
    }

    void BindEventVoice(Slot? target,Slot owner,Slot source){
        string channel=target==null?"event":"event-"+VoiceChannel(target);
        var speaker=AmbientSpeaker(target);
        var line=NewLine(source.Read("clip") as Slot,channel);
        // The sisters' second-week audio slots are silent 3 s and 10 s
        // timing marks. A local voice uses that same source and game clock.
        if(line==null&&target!=null&&speaker!=null&&target.Read("EventSpeech") is object?[] turns&&
           target.Int("EventPhase") is int phase&&(uint)phase<turns.Length&&turns[phase] is string text)
        {
            line=TimedCaption(channel,source,speaker,text,TurnBefore(turns,phase));
            if(line!=null&&phase+1<turns.Length&&target.ArrayOf("EventClip") is var clips&&phase+1<clips.Length&&
               clips[phase+1] is Slot next&&next.Int("recording")==0&&next.Num("length")>0)
                line.Upcoming=TimedSpeaker(target,"EventSpeech","EventSpeaker","EventStudent",phase+1);
        }
        if(line==null)return;
        // Queue only the next serialized take from this sequence. Silent
        // timing clips and non-speech references have no recording number.
        int turn=target?.Int("EventPhase")??-1;
        if(target?.Read("EventClip") is object?[] takes&&
           (uint)turn<takes.Length&&turn+1<takes.Length&&takes[turn]==source.Read("clip")&&
           takes[turn+1] is Slot upcoming)
            line.NextRecording=WarmRecording(upcoming);
        if(speaker!=null){
            line.Speaker=speaker.Int("StudentID");
            line.Anchor=speaker.Child("transform");
        }
        line.Owner=owner;
        line.Source=source;
        line.Clocked=true;
        line.Near=source.Num("speechNear");
        line.Far=source.Num("speechFar");
        // The starting position is outside the old point-source cutoff.
        // At the two outdoor meetings, use the scripted 19 m listening
        // radius for the end of the acoustic fade. Keep the original
        // source fields and the much closer eavesdropping check intact.
        if(target!=null&&scene=="SchoolScene"&&(target==GateMorning||target==GateAfter||target==friendMeeting)&&line.Far>=8)
            line.Meeting=target;
        if(source.Read("linePosition") is Slot at)line.Position=Coords(at);
    }

    // A single edited recording spans the conversation. Use the script's
    // current speaker to move it between mouths without restarting playback.
    // Week 1 uses baked animation and has no Speaker array. These are the
    // corresponding actor turns, indexed like the five shipped cue sheets.
    static readonly string[] morningCast=["","02121212221212","021212212","02121212121","021212121212","0212121212"];
    Slot? MeetingSpeaker(Slot? meeting){
        if(meeting!=null&&meeting==friendMeeting)return FriendSpeaker(meeting);
        if(meeting==null||meeting!=GateMorning)return null;
        int i=Math.Max(1,meeting.Int("SpeechPhase")-1);
        int who=0;
        if(meeting.Read("Speaker") is object?[] speakers&&i<speakers.Length)
            who=I(speakers[i]);
        else if(meeting.Int("RivalID")==11&&meeting.Int("EventDay") is int day and >=1 and <=5&&
            meeting.Read("SpeechTime") is object?[] times&&times.Length==morningCast[day].Length&&i<times.Length)
            who=morningCast[day][i]-'0';
        return who switch {1=>meeting.Read("Senpai") as Slot,2=>meeting.Read("Rival") as Slot,_=>null};
    }

    void StepDialogue(float dt){
        foreach(var line in speechChannels.Values){
            if(line.Source is not Slot source||source.Int("eventTimer")==0||source.Int("isPlaying")==0)continue;
            source["time"]=source.Num("time")+dt;
            if(source.Num("time")>=line.Duration)source["isPlaying"]=0;
        }
    }

    void RestoreDialogue(){
        // A local recording number is only valid for the current install.
        foreach(var slot in pointers.Values)slot.Remove("recording");
        PrepareDialogue();
        foreach(var item in pointers.Values){
            if(item.Read("VoiceClip") is not Slot owner||owner.Int("destroyed")==1||
               owner.Read("AudioSource") is not Slot source||source.Int("isPlaying")==0||
               source.Read("linePosition") is not Slot)continue;
            BindEventVoice(item,owner,source);
        }
    }

    // The long recordings for choreographed events have one continuous time
    // cursor. Subtitle changes on that timeline are not new audio cues.
    public string Dialogue(bool includeCaptions=false){
        if(!speechDirty&&speechChannels.Count==0)return "null";
        speechDirty=false;
        var result=new List<object>();
        foreach(var (channel,line) in speechChannels){
            if(line.Fill!=null&&!includeCaptions)continue;
            var src=line.Source;
            if(line.Owner?.Int("destroyed")==1||src?.Int("destroyed")==1||
               src?.Read("clip") is Slot clip&&clip.Int("recording")!=line.Number||
               line.Clocked&&src?.Read("isPlaying") is not null&&src.Int("isPlaying")==0){
                speechChannels.Remove(channel);
                continue;
            }
            float time=line.Timeline!=null?Math.Max(0,line.Timeline.Num("Timer")-line.Offset):
                line.Clocked&&src!=null?src.Num("time"):line.Offset;
            if(line.Clocked&&time>=line.Duration){speechChannels.Remove(channel);continue;}
            float gain=src?.ContainsKey("volume")==true?src.Num("volume"):line.Gain;
            float pitch=src?.ContainsKey("pitch")==true?src.Num("pitch"):line.Pitch;
            var talking=MeetingSpeaker(line.Meeting);
            var anchor=talking?.Read("transform") as Slot??line.Anchor;
            float[]? point=anchor?.Read("position") is Slot xyz?Coords(xyz):line.Position;
            float? facing=null;
            if(anchor!=null&&point!=null&&point!=line.Position){
                point[1]+=1.48f;
                if(anchor.Read("rotation") is Slot turn&&turn.ContainsKey("yaw"))facing=turn.Num("yaw");
            }
            float reach=line.Meeting!=null?19:line.Far;
            // Both gate scripts also write the distance-dependent subtitle
            // scale into volume. Apply distance once in the spatializer
            // and retain deliberate mute or independent source fades.
            if(line.Meeting is Slot gate&&gain>0&&Math.Abs(gain-gate.Num("Scale"))<.001f)gain=1;
            result.Add(new {channel,serial=line.Serial,id=line.Number,fill=line.Fill,upcoming=line.Upcoming,nextRecording=line.NextRecording,effect=line.Effect,time,clock=line.Clocked,
                gain,pitch,pan=line.Pan,point,near=line.Near,far=line.Far,reach,facing,speaker=talking?.Int("StudentID")??line.Speaker,duration=line.Duration});
        }
        return JsonSerializer.Serialize(result);
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string Dialogue()=>live?.BrowserAudio()??"null";
}

