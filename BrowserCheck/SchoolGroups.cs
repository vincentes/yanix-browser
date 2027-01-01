using System.Numerics;

sealed partial class Player
{
    Slot? GangVoices=>manager.Child("DelinquentVoices").Read("DelinquentVoicesScript") as Slot;
    void PrepareGroupStudent(Slot student){
        if(manager.Int("Eighties")!=0)ContactBlock("StudentScript","Start",student,0x201e,0x2038);
        if(student.Int("Slave")==0){
            if(student.Int("Club")==14)
                ContactBlock("StudentScript","Start",student,0x2fdc,0x3070);
            else if(student.Int("Club")==13)
                ContactBlock("StudentScript","Start",student,0x2df3,0x2efa);
        }
        ContactBlock("StudentScript","Start",student,student.Int("Club")==13?0x4a3d:0x49f5,0x4a5e);
    }

    // A save from before these controllers were enabled has a pointer from
    // StudentManager to an empty ConvoManager, and just the voice GameObject.
    // Restore only their original scene bindings. Current saves already
    // carry the conversation timers and animation cursors in the graph.
    void RestoreGroups(){
        if(manager.Child("ConvoManager").Read("MartialArtist")!=null&&GangVoices!=null)return;
        var records=data.GetProperty("data").GetProperty("SchoolScene");
        var locations=data.GetProperty("locations").GetProperty("SchoolScene");
        foreach(var pair in SchoolData.GetProperty("events").GetProperty("transforms").EnumerateObject()){
            var entry=records.GetProperty(pair.Name);
            var kind=entry.GetProperty("type").GetString()!;
            if(kind is not ("DelinquentVoicesScript" or "ConvoManagerScript" or "RadioScript"))continue;
            var script=Node(0,long.Parse(pair.Name));
            foreach(var field in entry.GetProperty("fields").EnumerateObject())script[field.Name]=Decode(field.Value);
            var metadata=locations.GetProperty(pair.Name);
            var transform=Node(0,pair.Value.GetInt64());
            var at=metadata.GetProperty("at");
            transform["position"]=Vec(at[0].GetSingle(),at[1].GetSingle(),at[2].GetSingle());
            transform["rotation"]=Rotation(at[3].GetSingle());
            var go=script.Child("m_GameObject");
            go["active"]=I(metadata.GetProperty("active").GetBoolean());
            go[kind]=script;
            script["enabled"]=script.Int("m_Enabled");
            script["gameObject"]=transform["gameObject"]=go;
            script["transform"]=go["transform"]=transform;
        }
        foreach(var p in order){
            var actor=p.Script;
            var animator=actor.Child("CharacterAnimation");
            foreach(var field in SchoolData.GetProperty("templates")[actor.Int("Male")].GetProperty("eventMotions").EnumerateObject())
                animator.Child(field.Name).TryAdd("length",field.Value.GetSingle());
            if(p.Phase==1&&p.Position.Z< -50&&!ReactionBusy(p))PrepareGroupStudent(actor);
            else{
                if(manager.Int("Eighties")!=0)actor["Phoneless"]=1;
                if(actor.Int("Club")==14&&actor.Int("Slave")==0)
                    ContactBlock("StudentScript","Start",actor,0x2fdc,0x3051);
            }
        }
        PrepareGroups();
    }

    void PrepareGroups(){
        var previous=fuel;
        try{
            fuel=300000;
            Run("ConvoManagerScript","Start",manager.Child("ConvoManager"));
            // DisableFemaleProps/DisableMaleProps choose an initial gesture
            // before the school day starts. Assign it here while the action
            // is still Spawn so a student alone cannot reveal gossip.
            foreach(var p in order)
                if(p.Plan.Any(a=>a.Action=="Gossip"))Run("StudentScript","PickRandomGossipAnim",p.Script);
            if(GangVoices is not Slot voices)return;
            voices["enabled"]=voices.Int("m_Enabled");
            Run("DelinquentVoicesScript","Start",voices);
            if(voices.Int("enabled")==0||voices.Read("Radio") is not Slot radio)return;
            var box=manager.Child("DelinquentRadio");
            var stand=box.Child("transform");
            stand["gameObject"]=box;
            box["active"]=1;
            radio.Child("transform")["parent"]=stand;
            radio["enabled"]=radio.Int("m_Enabled");
            radio.Child("Prompt")["Yandere"]=root;
            // The original stationary radio owns the proximity and alarm gate.
            // Keep its play/stop flag separate from the portable radio's clock.
            radio.Child("MyAudio")["episodeSource"]=1;
            Run("RadioScript","Start",radio);
            if(Truth(Run("StudentGlobals","GetStudentExpelled",null,76)))radio.Child("gameObject")["active"]=0;
        }finally{fuel=previous;}
    }

    // These calls can be silent. Preserve a previous subtitle's owner until
    // the controller actually starts another line.
    void GroupLine(string type,string method,Slot source,Slot speaker){
        var track=dialogueSubtitle;
        var old=(track.Read("Speaker"),track.Read("StudentID"));
        var before=(track.Num("Timer"),track.Child("Label").Read("text"));
        track["Speaker"]=speaker;
        track["StudentID"]=speaker.Int("StudentID");
        Run(type,method,source);
        if(before.Equals((track.Num("Timer"),track.Child("Label").Read("text")))){
            track["Speaker"]=old.Item1;
            track["StudentID"]=old.Item2;
        }else StudentFarewell();
    }

    void TickGangVoices(Vector3 listener){
        if(GangVoices is not Slot voices||voices.Int("enabled")==0||voices.Child("gameObject").Int("active")==0||
           voices.Read("Radio") is not Slot radio||radio.Int("enabled")==0||radio.Child("gameObject").Int("active")==0||
           manager.Child("DelinquentRadio").Int("active")==0)return;
        var source=At(radio.Child("transform"));
        if(Vector3.DistanceSquared(listener,source)>=121)return;
        Run("RadioScript","Update",radio);
        if(radio.Child("MyAudio").Int("isPlaying")==0||manager.Child("DelinquentRadio").Int("active")==0)return;
        // Unlike event lines, the group clips have no individual actor ID.
        // Anchor them to an actual member standing at the radio.
        Slot? nearest=null;
        float best=float.MaxValue;
        for(int id=76;id<=80;id++){
            if(!people.TryGetValue(id,out var p)||p.Finished||Vector3.DistanceSquared(p.Position,source)>=1.1f*1.1f)continue;
            float gap=Vector3.DistanceSquared(p.Position,listener);
            if(gap<best){best=gap;nearest=p.Script;}
        }
        if(nearest!=null)GroupLine("DelinquentVoicesScript","Update",voices,nearest);
    }

    // Navigation targets the nearest walkable cell. The original last step
    // converges on the exact transform (the sparring check allows just 10 cm).
    void GroupMark(Resident p,float dt){
        if(p.Destination is not Slot target||p.Current.Place=="Follow")return;
        float squared=Vector3.DistanceSquared(p.Position,At(target));
        if(squared<=1e-6f||squared>1)return;
        var controller=p.Script.Child("MyController");
        var prior=(inSchoolEvent,fuel,delta,scale,controller.Read("eventActor"),controller.Read("enabled"));
        try{
            inSchoolEvent=true;fuel=10000;delta=Math.Min(dt,.2f);scale=1;
            p.Transform["position"]=Values(p.Position);
            controller["enabled"]=1;
            controller["eventActor"]=p.Transform;
            Run("StudentScript","MoveTowardsTarget",p.Script,target.Child("position"));
            p.Position=At(p.Transform);
        }finally{
            (inSchoolEvent,fuel,delta,scale,controller["eventActor"],controller["enabled"])=prior;
        }
    }

    bool SocialAction(Resident p){
        if(p.Current.Action is "Socialize" or "Gossip")return true;
        if(p.Current.Action!="Follow"||!people.TryGetValue(p.Leader,out var leader))return false;
        var friend=leader.Script;
        return leader.Arrived&&!ReactionBusy(leader)&&leader.Current.Action!="Clean"&&friend.Int("Alone")==0&&
            friend.Int("Meeting")==0&&friend.Int("Confessing")==0&&Vector3.DistanceSquared(p.Position,leader.Position)<2.45f;
    }

    // Run the original Socializing, Gossip and ClubAction branches once
    // navigation has delivered the student to the scheduled destination.
    void GroupAction(Resident p,float dt,bool training){
        var actor=p.Script;
        var animator=actor.Child("CharacterAnimation");
        bool starting=actor.Int("GroupMotion")==0;
        string clip=animator.Read("clip") as string??"";
        var state=animator.Child(clip);
        float length=state.Num("length");
        if(!starting)state["time"]=state.Num("time")+dt;
        bool complete=length>0&&state.Num("time")>=length;
        if(!training&&!starting&&!complete&&actor.Num("GroupDelay")>dt){
            actor["GroupDelay"]=actor.Num("GroupDelay")-dt;
            return;
        }
        actor["GroupDelay"]=actor.Num("DistanceToPlayer")<8?.1f:.33f;
        if(training)ContactBlock("StudentScript","UpdateRoutine",actor,0x5b65,0x5bec);
        else if(p.Current.Action=="Gossip"){
            ContactBlock("StudentScript","UpdateRoutine",actor,0x4c42,0xe8cd);
        }else{
            if(string.IsNullOrEmpty(actor.Read("RandomAnim") as string))ContactBlock("StudentScript","Start",actor,0x4152,0x415e);
            ContactBlock("StudentScript","UpdateRoutine",actor,0x474b,0x4c18);
        }
        if(complete)state["time"]=state.Num("time")%length;
        actor["GroupMotion"]=1;
    }

    // The nav route supplies the forward movement. Musume alternates which
    // companion she faces, then the group disperses at the native Z=-50 gate.
    void ApproachGroup(Resident p,float dt){
        var actor=p.Script;
        if(actor.Int("Paired")!=0)
            ContactBlock("StudentScript","UpdateRoutine",actor,p.Position.Z< -50?0x04a3:0x0515,0x0554);
        var animator=actor.Child("CharacterAnimation");
        if(actor.Read("WalkAnim") is not string clip||clip.Length==0)return;
        var state=animator.Child(clip);
        if(state.Num("length")<=0)return;
        state["time"]=(state.Num("time")+dt)%state.Num("length");
        animator["clip"]=clip;
        actor["GroupMotion"]=1;
    }

    static object? GroupPhone(Resident p){
        var actor=p.Script;
        if(actor.Int("GroupMotion")==0||actor.Int("Phoneless")!=0||actor.Child("SmartPhone").Int("active")==0)return null;
        if(actor.Child("CharacterAnimation").Read("clip") is not string name||
           !name.Contains("Texting")&&p.Id!=36&&p.Pose!=1)return null;
        return WitnessPhone(p)??new{original=true};
    }

    void TickGroups(float dt){
        if(dt<=0||root.Int("Noticed")!=0||manager.Int("GameOverIminent")!=0||OverheadShot)return;
        var prior=(fuel,delta,scale);
        try{
            fuel=800000;delta=dt;scale=1;
            var listener=At(root.Child("transform"));
            var convo=manager.Child("ConvoManager");
            int phase=manager.Int("MartialArtsPhase");
            var pair=convo.ArrayOf("MartialArtist");
            bool training=convo.Int("BothCharactersInPosition")!=0;
            Slot? instructor=null;
            foreach(var p in order){
                var actor=p.Script;
                bool artist=p.Id==I(pair[1])||p.Id==I(pair[2]);
                bool practice=artist&&p.Current.Action=="Club"&&actor.Int("ClubAttire")!=0;
                bool approaching=p.Pose==1&&p.Phase==1&&(actor.Int("Paired")!=0||
                    actor.Int("Club")==13&&actor.Child("SmartPhone").Int("active")!=0);
                bool ready=(approaching||p.Pose==4&&p.Arrived&&(practice||SocialAction(p)))&&
                    actor.Int("Routine")!=0&&!ReactionBusy(p)&&!HearingBusy(p)&&!ProximityBusy(p)&&actor.Int("Distracted")==0;
                if(artist||ready){
                    actor["DistanceToPlayer"]=Vector3.Distance(p.Position,listener);
                    if(artist){
                        actor["DistanceToDestination"]=practice&&p.Destination!=null?Vector3.Distance(p.Position,At(p.Destination)):100f;
                        if(instructor==null||p.Id==I(pair[1]))instructor=actor;
                        training|=practice;
                    }
                }
                if(ready){
                    if(approaching)ApproachGroup(p,dt);
                    else GroupAction(p,dt,practice);
                    actor["SpeechAge"]=actor.Child("SpeechLines").Int("isPlaying")==0?0f:actor.Num("SpeechAge")+dt;
                }
                else if(actor.Int("GroupMotion")!=0){
                    actor["GroupMotion"]=0;
                    actor["SpeechAge"]=0f;
                    actor.Child("SpeechLines")["isPlaying"]=0;
                    if(actor.Int("InEvent")==0&&actor.Int("PhoneMotion")==0&&!ReactionBusy(p))actor.Child("SmartPhone")["active"]=0;
                }
            }
            if(training&&instructor!=null){
                GroupLine("ConvoManagerScript","LateUpdate",convo,instructor);
                if(manager.Int("MartialArtsPhase")!=phase){
                    for(int id=46;id<=50;id++)
                        if(people.TryGetValue(id,out var p)&&p.Current.Action=="Club"&&!ReactionBusy(p))Destination(p);
                }
            }
            TickGangVoices(listener);
        }finally{(fuel,delta,scale)=prior;}
    }
}
