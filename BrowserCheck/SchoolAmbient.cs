using System.Text.Json;

sealed partial class Player
{
    const string AmbientType="AmbientEventScript";
    // These pairs are independent of the rival cast. An absent rival should
    // not prevent other students from having their scheduled conversations.
    sealed record AmbientPair(Slot Script,int A,int B){
        public bool Includes(int id)=>A==id||B==id;
    }
    readonly List<AmbientPair> ambient=[];
    static readonly string[] seatedJoints=["Spine","Neck","Head","LeftEye","RightEye"];

    void PrepareAmbient(JsonElement assets,bool restoring=false){
        ambient.Clear();
        if(!assets.TryGetProperty("ambient",out var centers))return;
        foreach(var entry in centers.EnumerateObject()){
            var item=Node(0,long.Parse(entry.Name));
            if(item.Int("enabled")==0||item.Child("gameObject").Int("active")==0)continue;
            var center=Node(0,entry.Value.GetInt64());
            foreach(var mark in item.ArrayOf("EventLocation").OfType<Slot>())mark["parent"]=center;
            if(!restoring)Run(AmbientType,"Start",item);
            if(item.Int("enabled")==0)continue;
            var ids=item.ArrayOf("StudentID");
            ambient.Add(new(item,I(ids[1]),I(ids[2])));
        }
        ambient.Sort((left,right)=>left.Script.Num("StartTime").CompareTo(right.Script.Num("StartTime")));
    }

    // An investigation starts stationary, then enables the pathfinder.
    // A scheduled chat must not steal the target on that first walking frame.
    bool CanJoinAmbient(Resident p)=>!HearingBusy(p)&&!ReactionBusy(p)&&!ProximityBusy(p)&&p.Script.Int("Following")==0;

    AmbientPair? AmbientAt(float hour){
        if(schoolClock.Int("Period")==0)return null;
        foreach(var pair in ambient){
            var item=pair.Script;
            if(item.Int("enabled")==0)continue;
            if(item.Int("EventOn")!=0)return pair;
            float start=item.Num("StartTime");
            if(hour<=start)break;
            if(hour>start+(item.Int("Sitting")!=0?1f:.5f)){
                // The clock can jump over a scene entirely when class ends.
                item["enabled"]=0;
                continue;
            }
            if(people.TryGetValue(pair.A,out var a)&&people.TryGetValue(pair.B,out var b)&&
               CanJoinAmbient(a)&&CanJoinAmbient(b))
                return pair;
        }
        return null;
    }

    static Slot? AmbientSpeaker(Slot? item){
        if(item?.Read("gameObject") is not Slot go)return null;
        if(go.Read(PoolScript)==item)return item.Read("Rival") as Slot;
        if(go.Read(AmbientType)!=item&&go.Read(OfferType)!=item)return null;
        int phase=item.Int("EventPhase");
        var turns=item.ArrayOf("EventSpeaker");
        if(phase<=0||phase>=turns.Length)return null;
        return item.ArrayOf("EventStudent")[I(turns[phase])] as Slot;
    }

    static float[]? SeatedPose(Slot actor){
        if(actor.Int("AmbientSeat")==0)return null;
        return seatedJoints.Select(b=>actor.Child(b).Child("transform").Child("localEulerAngles").Num("y")).ToArray();
    }

    void TickAmbient(float dt){
        if(dt<=0||AmbientAt(schoolClock.Num("HourTime")) is not AmbientPair pair)return;
        var item=pair.Script;
        if(root.Int("Noticed")!=0&&item.Int("EventOn")==0)return;
        if(!people.TryGetValue(pair.A,out var a)||!people.TryGetValue(pair.B,out var b))return;
        var prior=(inSchoolEvent,delta,scale,key,fuel);
        inSchoolEvent=true;delta=dt;scale=1;key="";fuel=1000000;
        try{
            EventParticipant(a,dt);
            EventParticipant(b,dt);
            Run(AmbientType,"Update",item);
            // A change of floors mutes the voice. The original label is
            // shared with the rest of the cast, so clear only our own line.
            if(item.Int("enabled")!=0&&item.Int("Spoken")!=0&&item.Read("VoiceClip") is Slot voice){
                var audio=voice.Child("AudioSource");
                var label=item.Child("EventSubtitle");
                if(audio.ContainsKey("volume")&&audio.Num("volume")==0&&Equals(label.Read("text"),item.ArrayOf("EventSpeech")[item.Int("EventPhase")]))
                    label["text"]=string.Empty;
            }
            bool seated=item.Int("enabled")!=0&&item.Int("RotateSpine")!=0;
            a.Script["AmbientSeat"]=b.Script["AmbientSeat"]=I(seated);
            if(seated){
                // LateUpdate adds turns to bones that the animation system
                // rewrites every frame. Pass only these offsets to the rig.
                foreach(string joint in seatedJoints){
                    a.Script.Child(joint).Child("transform")["localEulerAngles"]=Vec(0,0,0);
                    b.Script.Child(joint).Child("transform")["localEulerAngles"]=Vec(0,0,0);
                }
                Run(AmbientType,"LateUpdate",item);
            }
        }finally{(inSchoolEvent,delta,scale,key,fuel)=prior;}
    }

    void TickAmbientPair(AmbientPair? pair,float dt,float hour){
        if(pair==null)return;
        if(people.TryGetValue(pair.A,out var a))TickResident(a,dt,hour);
        if(people.TryGetValue(pair.B,out var b))TickResident(b,dt,hour);
    }
}
