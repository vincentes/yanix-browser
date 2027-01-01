using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    Slot? Headmaster=>items.GetValueOrDefault("HeadmasterScript");

    void PrepareOffice(){
        if(Headmaster is not Slot h||!SchoolData.TryGetProperty("office",out var office))return;
        h["StudentManager"]=manager;
        h["Yandere"]=root;
        h["enabled"]=1;
        var t=h.Child("transform");
        t["gameObject"]=h.Child("m_GameObject");
        var go=h.Child("m_GameObject");
        h["gameObject"]=go;
        go["active"]=1;
        var seat=h.Child("Chair");
        seat["localPosition"]=Vec(0,0,office.GetProperty("seat").GetSingle());
        var a=h.Child("MyAnimation");
        foreach(var part in office.GetProperty("clips").EnumerateObject()){
            a.Child(part.Name)["length"]=part.Value.GetSingle();
        }
        a["defaultClip"]=a["clip"]="HeadmasterType";
        h.Child("MyAudio")["officeAudio"]=1;
        h.Child("HeadmasterSubtitle")["text"]="";
        h.Child("TazerEffectTarget")["position"]=Sum(t.Child("position"),Vec(0,1,0));
        var saved=fuel;
        try{
            fuel=250000;
            Run("HeadmasterScript","Start",h);
        }finally{fuel=saved;}
        h["officeStarted"]=1;
    }

    void BindOfficeVoice(Slot source){
        var line=NewLine(source.Read("clip") as Slot,"office");
        if(line==null||Headmaster is not Slot h)return;
        line.Source=source;
        line.Anchor=h.Child("transform");
        line.Clocked=true;
        line.Near=5;
        line.Far=12;
    }
    void RestoreOffice(){
        if(Headmaster is not Slot h)return;
        if(h.Int("officeStarted")==0)PrepareOffice();
        var src=h.Child("MyAudio");
        if(src.Int("isPlaying")!=0)BindOfficeVoice(src);
    }
    static void OfficeMotion(Slot a,float dt){
        if(a.Read("clip") is not string name)return;
        var state=a.Child(name);
        state["time"]=state.Num("time")+dt*(state.ContainsKey("speed")?state.Num("speed"):1);
    }

    object? OfficeFrame(float dt,ref object? contact,ref string? loss){
        if(Headmaster is not Slot h||h.Int("officeStarted")==0||h.Child("gameObject").Int("active")==0)return null;
        var src=h.Child("MyAudio");
        if(src.Int("isPlaying")!=0){
            float time=src.Num("time")+dt;
            src["time"]=time;
            if(time>=src.Child("clip").Num("length"))src["isPlaying"]=0;
        }
        var t=h.Child("transform");
        var at=At(t);
        bool nearby=MathF.Abs(playerPosition.Y-at.Y)<3&&Vector3.DistanceSquared(playerPosition,at)<576;
        // Update still clears the label at the door. Continue advancing
        // the active sound even when the player leaves the floor.
        if(!nearby&&h.Int("officeVisible")==0)return null;
        h["officeVisible"]=I(nearby);
        var a=h.Child("MyAnimation");
        var hero=root.Child("CharacterAnimation");
        bool caught=h.Int("Shooting")!=0||lossPanel.Int("Headmaster")!=0;
        var saved=(fuel,delta,key,scale,inSchoolEvent);
        try{
            fuel=750000;delta=dt;key="";scale=1;inSchoolEvent=true;
            OfficeMotion(a,dt);
            if(caught)OfficeMotion(hero,dt);
            if(!caught&&h.Int("enabled")!=0){
                foreach(string name in new[]{"f02_swingB_00","f02_readyToFight_00"}){
                    var state=hero.Child(name);
                    if(!state.ContainsKey("length"))
                        state["length"]=data.GetProperty("schoolLoss").GetProperty("clips").GetProperty(name).GetSingle();
                }
            }
            if(h.Int("enabled")!=0&&loss==null&&!SchoolLost)Run("HeadmasterScript","Update",h);
        }finally{(fuel,delta,key,scale,inSchoolEvent)=saved;}
        if(h.Int("Shooting")!=0||lossPanel.Int("Headmaster")!=0){
            var motion=hero.Read("clip") as string;
            contact=new {freeze=true,stopAiming=true,position=Coordinates(playerPosition),
                yaw=root.Child("transform").Child("rotation").Num("yaw"),
                clip=motion,time=hero.Child(motion??"").Num("time"),loop=motion=="f02_readyToFight_00"};
            if(h.Int("enabled")==0&&lossPanel.Int("Headmaster")!=0)loss??="Headmaster";
        }
        if(!nearby)return null;
        var clip=a.Read("clip") as string;
        var seat=SchoolData.GetProperty("office");
        var chair=seat.GetProperty("chair");
        return new {
            at=Coordinates(at),yaw=t.Child("rotation").Num("yaw"),clip,time=a.Child(clip??"").Num("time"),
            blend=a.Num("blend"),look=h.Int("LookAtPlayer")!=0,raised=h.Child("Tazer").Int("active")!=0,
            chair=new[]{chair[0].GetSingle(),chair[1].GetSingle(),
                chair[2].GetSingle()+h.Child("Chair").Child("localPosition").Num("z")-seat.GetProperty("seat").GetSingle()},
            subtitle=h.Child("HeadmasterSubtitle").Read("text") as string??"",
            shock=h.Int("sparks")>0
        };
    }
}
