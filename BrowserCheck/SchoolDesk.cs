using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // Frame three in StudentManager.Update follows the students' Start calls.
    // DetermineVictim owns the reputation threshold, protected students, task
    // exceptions, rival availability and all changes to the target's schedule.
    void PrepareDesk(){
        if(manager.Int("DeskReady")!=0)return;
        manager["DeskReady"]=1;
        BindDeskVoices();
        foreach(var entry in manager.ArrayOf("Graffiti").OfType<Slot>())entry["active"]=0;
        if(manager.Int("Eighties")==0&&manager.Int("Bullies")==0)return;
        var before=fuel;
        try{
            fuel=650000;
            if(Number(manager.ArrayOf("StudentReps")[36])< -33.33333f)StartTasks();
            var group=manager.Child("BullyGroup");
            var from=At(group);
            var original=Angle(group);
            Run("StudentManagerScript","DetermineVictim",manager);
            if(manager.Int("Bully")==0)return;
            // Scene points are flattened for navigation. Apply the parent's
            // translation and half-turn to both sets of marks just once.
            var angle=group.Read("eulerAngles") is Slot e?e.Num("y")*MathF.PI/180:original;
            var spin=Quaternion.CreateFromAxisAngle(Vector3.UnitY,angle-original);
            group["rotation"]=Rotation(angle);
            foreach(var point in manager.ArrayOf("GraffitiSpots").Concat(manager.ArrayOf("BullySpots")).OfType<Slot>().Distinct()){
                var at=At(group)+Vector3.Transform(At(point)-from,spin);
                point["position"]=Vec(at.X,at.Y,at.Z);
                point["rotation"]=Rotation(Angle(point)+angle-original);
            }
        }finally{fuel=before;}
    }

    // Older student snapshots had no per-prefab speaker arrays. Resolve
    // only missing entries through the scene's existing recording index.
    void BindDeskVoices(){
        var prefab=SchoolData.GetProperty("templates")[0];
        JsonElement bank=default;
        if(data.TryGetProperty("dialogue",out var lines)&&lines.TryGetProperty("SchoolScene",out var sceneVoices)&&
           sceneVoices.TryGetProperty("students",out var voices))
            voices.TryGetProperty(prefab.GetProperty("source").GetString()!,out bank);
        foreach(int id in Enumerable.Range(81,5)){
            if(manager.ArrayOf("Students")[id] is not Slot actor||actor.Int("Club")!=13)continue;
            foreach(string field in new[]{"BullyGiggles","BullyLaughs"}){
                if(actor.Read(field) is object?[])continue;
                var entries=prefab.GetProperty("StudentScript").GetProperty(field);
                actor[field]=entries.EnumerateArray().Select(refValue=>{
                    long key=refValue.GetProperty("m_PathID").GetInt64();
                    return key!=0&&bank.ValueKind==JsonValueKind.Object&&bank.TryGetProperty(key.ToString(),out var map)
                        ?Node(map.GetInt32(),key):null;
                }).ToArray();
            }
        }
    }

    void RestoreDesk(){
        if(manager.Int("DeskReady")!=0)return;
        PrepareDesk();
        foreach(var p in order){
            var actor=p.Script;
            var animation=actor.Child("CharacterAnimation");
            foreach(var motion in SchoolData.GetProperty("templates")[actor.Int("Male")].GetProperty("eventMotions").EnumerateObject())
                animation.Child(motion.Name).TryAdd("length",motion.Value.GetSingle());
            if(actor.Int("Bullied")==0&&p.Current.Action is not ("Graffiti" or "Bully"))continue;
            p.Plan=Schedule(actor);
            if(!p.Finished&&!ReactionBusy(p))SetPhase(p,p.Phase);
        }
    }

    object? DeskView(){
        if(manager.Int("Bully")==0||manager.Int("Bullies")==0)return null;
        int mask=0;
        var panels=manager.ArrayOf("Graffiti");
        for(int i=1;i<panels.Length;i++)
            if(panels[i] is Slot panel&&panel.Int("active")!=0)mask|=1<<i;
        return mask==0?null:new{mask,at=Location(manager.Child("BullyGroup"))};
    }

    // Jumping to the next lesson can bypass the cleanup at BullyPhase 4.
    // Drop both hand props and release only the student held by this routine.
    void ReleaseDesk(Slot actor){
        actor["DeskLeader"]=0;
        actor["DeskDustAge"]=0f;
        actor.Child("BullyDust")["isPlaying"]=0;
        actor.Child("Eraser")["active"]=actor.Child("Scrubber")["active"]=0;
        if(people.TryGetValue(manager.Int("VictimID"),out var victim)&&
           !ReactionBusy(victim)&&!HearingBusy(victim)&&!ProximityBusy(victim))
            victim.Script["Routine"]=1;
    }

    void DeskWalk(Resident p,float dt){
        var actor=p.Script;
        if(actor.Int("Bullied")==0&&actor.Read("WalkAnim") as string!=actor.Read("BulliedWalkAnim") as string)return;
        var animation=actor.Child("CharacterAnimation");
        animation["clip"]=actor.Read("WalkAnim");
        StepClip(animation,dt);
        actor["DeskMotion"]=1;
    }

    // Advance the original Graffiti, Bully and Shamed branches. In particular
    // the leader checks Senpai's distance before reaching for the erasers,
    // and the other four react to the leader's phase rather than a shared clock.
    bool TickDesk(Resident p,float dt){
        var actor=p.Script;
        bool target=actor.Int("Bullied")!=0&&actor.Int("Routine")==0&&
            people.TryGetValue(81,out var leader)&&leader.Script.Int("DeskLeader")!=0;
        if(!target&&p.Current.Action is not ("Graffiti" or "Bully" or "Shamed"))return false;
        if(ReactionBusy(p)||HearingBusy(p)||ProximityBusy(p))return false;
        if(!target&&actor.Int("Routine")==0)return false;
        var anim=actor.Child("CharacterAnimation");
        if(target){
            StepClip(anim,dt);
            actor["DeskMotion"]=1;
            p.Pose=20;
            return true;
        }
        GroupMark(p,dt);
        EventParticipant(p,0);
        var old=(delta,scale,fuel,inSchoolEvent);
        var track=dialogueSubtitle;
        var speaker=(track.Read("Speaker"),track.Read("StudentID"));
        var prior=(track.Num("Timer"),track.Child("Label").Read("text"));
        try{
            delta=dt;scale=1;fuel=500000;inSchoolEvent=true;
            StepClip(anim,dt);
            track["Speaker"]=actor;
            track["StudentID"]=p.Id;
            int first=p.Current.Action switch{"Graffiti"=>0x9ebd,"Bully"=>0xa109,_=>0x4dcf};
            ContactBlock("StudentScript","UpdateRoutine",actor,first,0xe8cd);
        }finally{
            (delta,scale,fuel,inSchoolEvent)=old;
            if(prior.Equals((track.Num("Timer"),track.Child("Label").Read("text"))))
                (track["Speaker"],track["StudentID"])=speaker;
        }
        if(p.Id==81&&actor.Int("BullyPhase")==1)actor["DeskLeader"]=1;
        if(actor.Read("BullyDust") is Slot dust)
            actor["DeskDustAge"]=dust.Int("isPlaying")!=0?actor.Num("DeskDustAge")+dt:0f;
        if(actor.ArrayOf("ScheduleBlocks")[p.Phase] is Slot row&&row.Read("action") as string!=p.Current.Action){
            p.Plan=Schedule(actor);
            SetPhase(p,p.Phase);
            return true;
        }
        actor["DeskMotion"]=1;
        p.Pose=20;
        return true;
    }
}

