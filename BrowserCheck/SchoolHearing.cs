using System.Numerics;
using System.Text.Json;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    JsonElement SoundData=>data.GetProperty("hearing");
    sealed record SoundTrigger(string Type,Slot Script,Vector3 Center,Vector3 Extent)
    {
        public HashSet<int> Entered {get;}=[];
    }
    readonly List<SoundTrigger> hearingDiscs=[];
    readonly List<Slot> actionAlarms=[];
    readonly Slot soundMarker=new();
    Slot? hearingListener;
    bool inHearing;
    FavorRange? investigate;

    void ResetHearing()
    {
        hearingDiscs.Clear();actionAlarms.Clear();
        PrepareFavorRanges();
        if(investigate==null){
            // UpdateRoutine contains several tests for Investigating. The one
            // that enters the actual search starts with the seated pose blend.
            var check=favorRoutine!.Body.Instructions.Single(i=>i.OpCode.Code==Code.Ldfld&&
                i.Operand is FieldReference{Name:"Investigating"}&&
                i.Next.Next.Next.Operand is MethodReference{Name:"BlendOutOfSittingAnim"});
            investigate=new(check.Previous,(Instruction)check.Next.Operand);
        }
        PrepareLaughter();
        PrepareRadio();
    }

    static Vector3 SoundVector(JsonElement row)=>new(row[0].GetSingle(),row[1].GetSingle(),row[2].GetSingle());
    static Slot SoundPoint(Vector3 at)=>Vec(at.X,at.Y,at.Z);
    static Slot SoundObject(Slot pos){
        var body=new Slot{{"position",pos},{"rotation",Rotation(0)}};
        var game=new Slot{{"transform",body},{"active",1}};
        body["gameObject"]=game;
        return game;
    }

    bool IsSoundObject(object? source)=>source!=null&&
        (source==soundMarker||source==hearingListener?.Read("EmptyGameObject")||source==root.Read("GiggleDisc")||source==root.Read("AlarmDisc"));

    Slot SpawnSoundObject(object? source,Slot pos,bool defer=false)
    {
        var game=SoundObject(pos);
        if(source==soundMarker||source==hearingListener?.Read("EmptyGameObject"))return game;
        bool giggle=source==root.Read("GiggleDisc");
        string name=giggle?"GiggleScript":"AlarmDiscScript";
        var meta=SoundData.GetProperty(giggle?"giggle":"alarm");
        var body=game.Child("transform");
        var disc=game.Child(name);
        disc["transform"]=body;disc["gameObject"]=game;disc["enabled"]=1;
        body["localScale"]=SoundPoint(SoundVector(meta.GetProperty("scale")));
        foreach(var property in meta.GetProperty("values").EnumerateObject())disc[property.Name]=Decode(property.Value);
        if(giggle)disc["EmptyGameObject"]=soundMarker;
        disc["Originator"]=disc["Student"]=disc["SourceRadio"]=disc["Giggle"]=null;
        if(!defer)QueueSound(name,disc,meta);
        return game;
    }

    Slot QueueActionAlarm(Slot position){
        // Object.Instantiate returns before the source has assigned Originator,
        // Shocking, NoScream, and any custom scale. Dispatch on the next frame.
        var game=SoundObject(SoundPoint(Pos(position)));
        var disc=game.Child("AlarmDiscScript");
        disc["gameObject"]=game;disc["transform"]=game["transform"];
        game.Child("transform")["localScale"]=SoundPoint(SoundVector(SoundData.GetProperty("alarm").GetProperty("scale")));
        actionAlarms.Add(disc);
        return game;
    }

    void EmitReactionDisc(Slot disc,Resident? origin)
    {
        var saved=(fuel,inHearing);
        try{
            fuel=250000;inHearing=true;
            var meta=SoundData.GetProperty("alarm");
            var t=disc.Child("transform");
            if(t.Read("position")==null)t["position"]=SoundPoint((origin?.Position??playerPosition)+Vector3.UnitY);
            if(t.Read("localScale") is not Slot size||size.Num("x")==0)
                t["localScale"]=SoundPoint(SoundVector(meta.GetProperty("scale")));
            var go=disc.Child("gameObject");
            go["active"]=1;go["transform"]=t;go["AlarmDiscScript"]=disc;
            t["gameObject"]=go;
            foreach(var field in meta.GetProperty("values").EnumerateObject())
                if(!disc.ContainsKey(field.Name))disc[field.Name]=Decode(field.Value);
            // SpawnSmallAlarmDisc leaves Originator unset. Only use the
            // sender for placement unless the source script named them.
            disc.TryAdd("Originator",null);
            QueueSound("AlarmDiscScript",disc,meta);
        }finally{(fuel,inHearing)=saved;}
    }

    int alarmChannel;
    void PlayAlarmReaction(Slot alarm,Slot clip,Slot at){
        if(clip.Int("recording")==0||I(Run("GameGlobals","get_HideKillingAnims",null))!=0)return;
        // The clip outlives its one-frame trigger. Allow simultaneous
        // reactions and cap the number of active voices in large crowds.
        var owner=SoundObject(at);
        var source=owner.Child("AudioSource");
        source["clip"]=clip;
        source["isPlaying"]=source["eventTimer"]=1;
        source["time"]=0f;
        var line=NewLine(clip,"reaction-"+(alarmChannel++%8),gain:.5f)!;
        line.Position=Coords(at);
        line.Near=5;line.Far=10;
        line.Source=source;line.Owner=owner;line.Clocked=true;
        if(alarm.Read("Student") is Slot student)student["DeathScream"]=owner;
    }

    void QueueSound(string name,Slot disc,JsonElement meta,Slot? size=null){
        if(name=="AlarmDiscScript"){
            if(meta.TryGetProperty("voices",out var clips)){
                foreach(var field in clips.EnumerateObject())disc[field.Name]=Decode(field.Value);
            }else disc["Silent"]=1;
            // The original long alarm expects a valid originating student.
            if(disc.Int("Long")!=0&&disc.Read("Originator")==null)disc["Long"]=0;
        }
        Run(name,"Start",disc);
        var body=disc.Child("transform");
        var scale=Pos(body.Child("localScale"));
        var center=At(body)+scale*SoundVector(meta.GetProperty("center"));
        var extent=Vector3.Abs(scale*(size!=null?Pos(size):SoundVector(meta.GetProperty("size"))))*.5f;
        hearingDiscs.Add(new(name,disc,center,extent));
    }

    bool SoundOverlap(SoundTrigger disc,Resident p){
        var body=SoundData.GetProperty("colliders")[p.Script.Int("Male")];
        var center=p.Position+SoundVector(body.GetProperty("center"));
        float radius=body.GetProperty("radius").GetSingle();
        float skin=body.GetProperty("skin").GetSingle();
        var segment=new Vector3(0,Math.Max(0,body.GetProperty("height").GetSingle()*.5f-radius),0);
        var gap=Vector3.Max(Vector3.Zero,Vector3.Abs(center-disc.Center)-disc.Extent-segment);
        return gap.LengthSquared()<=(radius+skin)*(radius+skin);
    }

    int TriggerHearing(SoundTrigger disc)
    {
        int accepted=0;
        var wave=disc.Script;
        bool giggle=disc.Type=="GiggleScript";
        if(giggle&&wave.Int("Distracted")!=0)return 0;
        // Dispatch one entry for each overlapping character controller. Unity
        // does not guarantee callback order, so use distance to break ties.
        foreach(var p in order.Where(p=>!p.Paused&&!p.Finished&&!disc.Entered.Contains(p.Id)&&SoundOverlap(disc,p))
                  .OrderBy(p=>Vector3.DistanceSquared(disc.Center,p.Position))){
            var actor=p.Script;
            disc.Entered.Add(p.Id);
            if(actor.Int("enabled")==0||ReactionBusy(p)&&actor.Int("InEvent")==0)continue;
            var other=actor.Child("gameObject");
            other["layer"]=9;other["StudentScript"]=actor;
            EventParticipant(p,0);
            actor["YandereVisible"]=I(SeesPlayer(p));
            var prior=actor.Read("Giggle");
            int mode=actor.Int("TurnOffRadio");
            float alarm=actor.Num("Alarm");
            fuel=700000;
            var current=hearingListener;
            try{
                hearingListener=actor;
                // The trigger object is shared by the crowd. A listener on
                // lunch duty must not prevent the next student from hearing.
                wave["StudentIsBusy"]=0;
                Run(disc.Type,"OnTriggerEnter",wave,new Slot{{"gameObject",other}});
            }finally{hearingListener=current;}
            if(actor.Int("Investigating")!=0&&actor.Read("Giggle")!=prior||
               actor.Int("TurnOffRadio")!=0&&mode==0){
                actor["SoundRoute"]=1;
                p.Path.Clear();p.Next=0;p.Arrived=false;p.SteerTimer=0;
                accepted++;
            }
            if(actor.Num("Alarm")>=100&&actor.Num("Alarm")>alarm){
                CheckReactionAlarm(p);
                accepted++;
            }
            if(wave.Int("Distracted")!=0)break;
        }
        return accepted;
    }

    int DispatchSounds(){
        int accepted=0;
        for(int n=hearingDiscs.Count-1;n>=0;n--)accepted+=TriggerHearing(hearingDiscs[n]);
        return accepted;
    }

    int EmitNoise(Vector3 at,bool bangSnap=true){
        var saved=(inHearing,inSchoolEvent,fuel);
        inHearing=inSchoolEvent=true;fuel=1000000;
        try{
            var go=SpawnSoundObject(root.Read("GiggleDisc"),SoundPoint(at));
            go.Child("GiggleScript")["BangSnap"]=I(bangSnap);
            return DispatchSounds();
        }finally{(inHearing,inSchoolEvent,fuel)=saved;}
    }

    void AdvanceHearing(float dt){
        if(dt<=0)return;
        var saved=(inHearing,inSchoolEvent,fuel,delta);
        inHearing=inSchoolEvent=true;fuel=1000000;delta=dt;
        try{
            root["AnnoyingGiggleTimer"]=Math.Max(0,root.Num("AnnoyingGiggleTimer")-dt);
            root["PotentiallyAnnoyingTimer"]=Math.Max(0,root.Num("PotentiallyAnnoyingTimer")-dt);
            foreach(var alarm in actionAlarms)EmitReactionDisc(alarm,null);
            actionAlarms.Clear();
            TickRadio(dt);
            AdvanceClouds();
            for(int n=hearingDiscs.Count-1;n>=0;n--){
                var disc=hearingDiscs[n];
                TriggerHearing(disc);
                Run(disc.Type,"Update",disc.Script);
                if(disc.Script.Child("gameObject").Int("destroyed")!=0)hearingDiscs.RemoveAt(n);
            }
        }finally{(inHearing,inSchoolEvent,fuel,delta)=saved;}
    }

    static bool HearingBusy(Resident p)=>p.Script.Int("Investigating")!=0||p.Script.Int("TurnOffRadio")!=0;

    void CancelHearing(Resident p){
        var actor=p.Script;
        var saved=fuel;fuel=300000;
        try{
            if(actor.Int("Investigating")!=0)Run("StudentScript","StopInvestigating",actor);
            if(actor.Int("TurnOffRadio")!=0){
                if(actor.Read("Radio") is Slot radio&&radio.Read("Victim")==actor)radio["Victim"]=null;
                Run("StudentScript","ForgetRadio",actor);
            }
            actor["SoundRoute"]=0;
            actor["SoundClip"]=null;
        }finally{fuel=saved;}
    }

    bool TickHearing(Resident p,float dt,float hour)
    {
        var actor=p.Script;
        if(!HearingBusy(p)&&actor.Int("SoundRoute")==0)return false;
        var saved=(inHearing,inSchoolEvent,fuel,delta);
        try{
            inSchoolEvent=inHearing=true;fuel=800000;delta=dt;
            EventParticipant(p,0);
            if(actor.Int("Investigating")!=0){
                FavorFrame(p,investigate!,dt);
                // Unity returns a Vector3 by value. Keep the stuck detector's
                // sample separate from the position written by the next step.
                if(actor.Read("LastPosition")==p.Transform.Read("position"))actor["LastPosition"]=SoundPoint(p.Position);
            }
            else if(actor.Int("TurnOffRadio")!=0)Run("StudentScript","UpdateTurningOffRadio",actor);
            if(!HearingBusy(p)){
                actor["SoundRoute"]=0;actor["SoundClip"]=null;
                actor.Child("Pathfinding")["canMove"]=actor.Child("Pathfinding")["canSearch"]=1;
                if(actor.Int("Routine")!=0)ResumeStudent(p);
                return false;
            }
            actor["SoundRoute"]=1;
            p.Yaw=Angle(p.Transform);
            if(actor.Child("Pathfinding").Int("canMove")!=0&&actor.Read("CurrentDestination") is Slot dest){
                float gap=actor.Int("TurnOffRadio")!=0?.45f:Math.Max(.2f,actor.Num("InvestigationDistance")-.05f);
                SteerFavor(p,At(dest),dt,gap);
            }
            var anim=actor.Child("CharacterAnimation");
            if(anim.Read("clip") is string clip&&clip.Length>0){
                var time=actor.Read("SoundClip") as string==clip?actor.Num("SoundAge")+dt:0f;
                actor["SoundClip"]=clip;actor["SoundAge"]=time;
                ReactionPose(p,clip,time);
            }
            return true;
        }finally{(inHearing,inSchoolEvent,fuel,delta)=saved;}
    }
}
