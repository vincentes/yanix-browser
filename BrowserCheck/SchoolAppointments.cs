using System.Numerics;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    // Run the original StudentScript.UpdateRoutine slices. The first guard
    // checks for a plate, an event and whether the student has changed. The
    // second is the ordinary appointment branch, before the bake sale queue.
    FavorRange? dueNote,waitNote,fetchNote;
    void PrepareMeetings(){
        if(dueNote!=null)return;
        PrepareFavorRanges();
        var code=favorRoutine!.Body.Instructions;
        Instruction Read(string name)=>code.First(i=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference f&&f.Name==name);
        FavorRange Guard(string field){
            var check=Read(field);
            return new(check.Previous,(Instruction)check.Next.Operand);
        }
        var due=Read("MeetTime");
        dueNote=new(due.Previous,(Instruction)due.Next.Next.Operand);
        var leave=code.Single(i=>i.Operand is MethodReference{Name:"StopMeeting"});
        waitNote=new(Read("MeetTimer").Previous,(Instruction)leave.Next.Operand);
        fetchNote=Guard("SentToLocker");
    }

    // Modern rivals call SpawnTimeRespectingAudioSource immediately before
    // updating the caption with SubtitleType.Custom. The recording was
    // started outside SubtitleScript, during this call to NoteLocker.Update.
    Slot? noteReader;
    int firstNoteVoice;
    bool RecordedNote(Slot track,int serial)=>noteReader!=null&&track.Read("Speaker")==noteReader&&
        serial>firstNoteVoice&&speechChannels.Values.Any(line=>line.Serial==serial&&line.Number>0&&
            line.Speaker==noteReader.Int("StudentID")&&line.Owner==noteReader.Read("TimeRespectingAudioSource"));

    Slot SpawnPaper(Slot source,Slot at){
        var paper=new Slot();
        var t=paper.Child("transform");
        t["gameObject"]=paper;
        t["position"]=at;
        t["rotation"]=Rotation(0);
        if(source==selectedLocker.Read("Ball")){
            var rigid=paper.Child("Rigidbody");
            rigid["paper"]=1;
            rigid["velocity"]=Vec(0,0,0);
            paper["student"]=selectedLocker.Int("StudentID");
            selectedLocker["DiscardSerial"]=selectedLocker.Int("DiscardSerial")+1;
            selectedLocker["DiscardedPaper"]=paper;
        }
        return paper;
    }

    void TickLockerFinder(float dt){
        if(manager.Int("LockerReady")==0)return;
        var source=lockerFinder;
        float distance=LockerDistance(source);
        source.Child("Prompt")["DistanceSqr"]=distance;
        bool marked=selectedLocker.Child("gameObject").Int("active")!=0&&lockerArrow.Int("active")!=0;
        if(!marked&&distance>=5&&source.Read("TargetedStudent")==null)return;
        var before=(fuel,delta);
        fuel=50000;delta=dt;
        try{
            if(marked){
                var arrow=lockerArrow.Child("transform");
                Run("FloatScript","Update",arrow.Child("FloatScript"));
                arrow["turn"]=(arrow.Num("turn")+arrow.Num("spin")*dt)%(2*MathF.PI);
            }
            Run("FindStudentLockerScript","Update",source);
        }finally{(fuel,delta)=before;}
    }

    bool TickReading(Resident p,float dt){
        var s=p.Script;
        var locker=selectedLocker;
        if(locker.Read("Student")!=s||locker.Child("gameObject").Int("active")==0||
           locker.Int("CanLeaveNote")==0&&locker.Int("NoteLeft")==0&&locker.Int("CheckingNote")==0)return false;
        var previous=(inSchoolEvent,scale,delta,fuel);
        try{
            inSchoolEvent=true;scale=1;fuel=500000;
            var anim=s.Child("CharacterAnimation");
            bool reading=locker.Int("CheckingNote")!=0;
            EventParticipant(p,0);
            if(locker.Int("NoteLeft")!=0&&!reading){
                // Both length comparisons are evaluated, even for the idle
                // clip. Unity rewinds each one-shot at the end of playback.
                var lengths=SchoolData.GetProperty("templates")[s.Int("Male")].GetProperty("eventMotions");
                foreach(string field in new[]{"KeepNoteAnim","TossNoteAnim"}){
                    string name=(string)s[field]!;
                    var state=anim.Child(name);
                    state["time"]=0f;
                    state["length"]=lengths.GetProperty(name).GetSingle();
                }
                s.Child("Character")["Animation"]=anim;
            }
            do{
                delta=Math.Clamp(dt,0,.1f);
                dt-=delta;
                if(reading&&anim.Read("clip") is string clip)
                    anim.Child(clip)["time"]=locker.Num("Timer")+delta;
                int phase=locker.Int("Phase");
                noteReader=s;
                firstNoteVoice=nextLine;
                Run("NoteLockerScript","Update",locker);
                noteReader=null;
                bool active=locker.Int("CheckingNote")!=0;
                if(active&&phase!=locker.Int("Phase")&&dialogueSubtitle.Read("Speaker")==s)StudentFarewell();
                if(!reading&&!active)return false;
                p.Position=At(p.Transform);
                p.Yaw=Angle(p.Transform);
                p.Pose=20;
                if(!active){
                    p.Pose=0;
                    if(s.Int("Attacked")!=0||s.Int("Electrified")!=0||s.Int("Electrocuted")!=0)return false;
                    s.Remove("NoteTarget");
                    if(s.Int("Meeting")==0)ResumeStudent(p);
                    return true;
                }
                reading=true;
            }while(dt>.0001f);
            return true;
        }finally{noteReader=null;(inSchoolEvent,scale,delta,fuel)=previous;}
    }

    bool TickAppointment(Resident p,float dt){
        var s=p.Script;
        bool sent=s.Int("SentToLocker")!=0;
        if(!sent&&lockerFinder.Read("TargetedStudent")!=s){
            if(s.Remove("NoteTarget")&&s.Int("Meeting")==0&&!ReactionBusy(p))ResumeStudent(p);
            return false;
        }
        if(s.Int("Talking")!=0||s.Int("BakeSale")!=0||s.Int("ChangingShoes")!=0||
           s.Int("InEvent")!=0||s.Int("Alarmed")!=0||s.Int("Fleeing")!=0)return false;
        PrepareMeetings();
        if(!sent&&s.Num("MeetTime")>0&&schoolClock.Num("HourTime")>s.Num("MeetTime")){
            SaleFrame(p,dueNote!,0);
        }
        if(!sent&&s.Int("Meeting")==0)return false;
        if(s.Read(sent?"MyLocker":"MeetSpot") is not Slot stop)return false;
        if(s.Read("NoteTarget")!=stop){
            s["NoteTarget"]=stop;
            p.Next=0;p.Arrived=false;p.SteerTimer=0;p.Path.Clear();
        }
        var path=s.Child("Pathfinding");
        s["CurrentDestination"]=path["target"]=stop;
        if(sent)SaleFrame(p,fetchNote!,0);
        var target=At(stop);
        float gap=sent?.12f:.2f;
        if(Vector3.DistanceSquared(p.Position,target)>gap*gap){
            SteerFavor(p,target,dt,gap,Math.Max(path.Num("speed"),p.Speed));
            return true;
        }
        p.Arrived=true;
        p.Position=target;
        p.Yaw=Turn(p.Yaw,Angle(stop),dt);
        if(sent){p.Pose=0;return true;}
        p.Pose=20;
        if(s.Num("MeetTimer")+dt>60f)dialogueSubtitle["Speaker"]=s;
        bool arrived=s.Num("MeetTimer")==0;
        SaleFrame(p,waitNote!,dt);
        if(arrived&&PendingHelp() is Slot offer)PrepareHelp(offer);
        if(s.Int("Meeting")==0){
            StudentFarewell();
            s.Remove("NoteTarget");
            p.Pose=0;
            ResumeStudent(p);
        }
        return true;
    }
}
