using System.Numerics;

sealed partial class Player
{
    // Every student owns one copy of the installed marker prefab. Visibility,
    // color, vertical scale and expiry remain under the source controllers.
    void ResetReactionUI(){
        int saved=fuel;
        try{
            fuel=800000;
            if(manager.Int("Eighties")!=0){
                Run("StudentManagerScript","YellowifyLabel",manager,dialogueSubtitle.Child("Label"));
                Run("StudentManagerScript","YellowifyLabel",manager,manager.Child("EventSubtitle"));
            }
            var effects=root.Child("CameraEffects");
            effects["Yandere"]=root;
            var observer=manager.Child("WitnessCamera");
            observer["Yandere"]=root;
            observer["Show"]=0;
            observer["WitnessTimer"]=0f;
            observer.Child("transform")["parent"]=null;
            Run("WitnessCameraScript","Start",observer);
            var panel=root.Child("DetectionPanel");
            panel["alpha"]=1f;
            var panels=data.GetProperty("panels").GetProperty("SchoolScene");
            var prefabs=panels.GetProperty("prefabs");
            var rows=prefabs.GetProperty("Detection");
            var timer=prefabs.GetProperty("ReportTimer").EnumerateArray().First(n=>n.GetProperty("name").GetString()=="Timer");
            var fill=timer.GetProperty("widgets")[0].GetProperty("fill").GetSingle();
            var speed=panels.GetProperty("reaction").GetProperty("chase").GetProperty("speed").GetSingle();
            var color=rows[1].GetProperty("widgets")[0].GetProperty("c");
            foreach(var p in order){
                var a=p.Script;
                a["Subtitle"]=dialogueSubtitle;
                a["CameraEffects"]=effects;
                a["WitnessCamera"]=observer;
                a.Child("WitnessPOV")["resident"]=p.Id;
                a.Child("ChaseCamera")["resident"]=p.Id;
                var countdown=a.Child("Countdown");
                // Some personas override the prefab's speed in StudentScript.Start.
                countdown.TryAdd("Speed",speed);
                countdown.Child("Sprite")["fillAmount"]=fill;
                countdown.Child("gameObject")["active"]=0;
                a.Child("SmartPhone").Child("transform")["parent"]=a.Child("ItemParent");
                var marker=a.Child("DetectionMarker");
                var go=marker.Child("gameObject");
                go["active"]=1;
                go["DetectionMarkerScript"]=marker;
                var tr=marker.Child("transform");
                go["transform"]=tr;
                tr["parent"]=panel.Child("transform");
                tr["position"]=Vec(playerPosition.X,playerPosition.Y+100,playerPosition.Z);
                marker["Target"]=p.Transform;
                var tex=marker.Child("Tex");
                tex["enabled"]=1;
                tex["color"]=p.Id==1?new Slot{{"r",1f}}:
                    new Slot{{"r",color[0].GetSingle()},{"g",color[1].GetSingle()},{"b",color[2].GetSingle()}};
                Run("DetectionMarkerScript","Start",marker);
            }
        }finally{fuel=saved;}
    }

    void ReactionSpeech(Resident p,string kind,int id=0,float duration=3){
        int saved=fuel;
        try{
            fuel=300000;
            var track=dialogueSubtitle;
            track["Speaker"]=p.Script;
            track["StudentID"]=p.Id;
            Run("SubtitleScript","UpdateLabel",track,DialogueConstant("SubtitleType",kind),id,duration);
            if(track.Num("Timer")>0)StudentFarewell();
        }finally{fuel=saved;}
    }

    object? WitnessView(){
        var observer=manager.Child("WitnessCamera");
        var lens=observer.Child("MyCamera");
        if(observer.Int("Show")==0&&lens.Int("enabled")==0)return null;
        Run("WitnessCameraScript","Update",observer);
        var tr=observer.Child("transform");
        if(lens.Int("enabled")==0||tr.Read("parent") is not Slot pov)return null;
        var rect=lens.Child("rect");
        return new {id=pov.Int("resident"),z=tr.Child("localPosition").Num("z"),
            x=rect.Num("x"),y=rect.Num("y"),w=rect.Num("width"),h=rect.Num("height")};
    }

    object? ChaseView(){
        if(manager.Read("ChaseCamera") is not Slot camera||camera.Int("active")==0||
           !people.TryGetValue(camera.Int("resident"),out var p)||p.Finished)return null;
        var counter=p.Script.Child("Countdown");
        if(counter.Child("gameObject").Int("active")==0)return null;
        // Several witnesses may send a photo in parallel. The manager selects
        // one chase camera, while each reporter keeps their own world timer.
        var others=reactions.Keys.Where(id=>id!=p.Id).Select(id=>people[id])
            .Where(q=>!q.Finished&&q.Script.Child("Countdown").Child("gameObject").Int("active")!=0)
            .Select(q=>new{id=q.Id,fill=q.Script.Child("Countdown").Child("Sprite").Num("fillAmount")});
        return new{id=p.Id,fill=counter.Child("Sprite").Num("fillAmount"),others};
    }

    static object? WitnessPhone(Resident p){
        var s=p.Script;
        if(s.Read("SmartPhone") is not Slot phone||phone.Int("active")==0||s.Int("Phoneless")!=0)return null;
        var t=phone.Child("transform");
        if(t.Read("parent")==null||t.Read("localPosition") is not Slot at||t.Read("localEulerAngles") is not Slot angles)return null;
        return new{at=Coords(at),angles=Coords(angles),retro=phone==s.Read("RetroCamera"),flash=s.Child("CameraFlash").Int("active")!=0};
    }

    float[]? ReactionStreaks(){
        var effects=root.Child("CameraEffects");
        var white=effects.Child("Streaks");
        var red=effects.Child("MurderStreaks");
        if(white.Child("color").Num("a")<=0&&red.Child("color").Num("a")<=0&&effects.Int("VibrationCheck")==0)return null;
        // The rooftop event advances this same camera when its minigame exits.
        if(arcade==null&&roofAlarm?.AlarmRaised!=true)Run("CameraEffectsScript","Update",effects);
        return [white.Child("color").Num("a"),red.Child("color").Num("a")];
    }

    object ReactionUI(float dt){
        var saved=(fuel,delta,scale);
        try{
            fuel=800000;
            delta=Math.Clamp(dt,0,.2f);
            scale=1;
            var markers=new List<float[]>();
            var panel=root.Child("DetectionPanel");
            foreach(var p in order){
                var a=p.Script;
                if(p.Finished||a.Read("DetectionMarker") is not Slot marker)continue;
                var tex=marker.Child("Tex");
                if(a.Num("Alarm")==0&&tex.Child("color").Num("a")==0)continue;
                Run("StudentScript","UpdateDetectionMarker",a);
                var color=tex.Child("color");
                float alpha=panel.Num("alpha")*color.Num("a");
                if(alpha<=0||tex.Int("enabled")==0||marker.Child("gameObject").Int("active")==0)continue;
                marker.Child("transform")["position"]=Vec(playerPosition.X,playerPosition.Y+100,playerPosition.Z);
                Run("DetectionMarkerScript","Update",marker);
                var offset=p.Position-playerPosition;
                markers.Add([p.Id,MathF.Atan2(offset.X,offset.Z),tex.Child("transform").Child("localScale").Num("y"),
                    alpha,color.Num("r"),color.Num("g"),color.Num("b")]);
            }
            // Native student methods call UpdateLabel directly. Use the HUD
            // controller's existing clock to avoid ticking the same line twice.
            var track=dialogueSubtitle;
            bool showLine=track.Num("Timer")>0&&root.Int("Talking")==0;
            if(showLine&&track.Int("Timed")==0)StudentFarewell();
            return new{markers,witness=WitnessView(),chase=ChaseView(),streaks=ReactionStreaks(),speech=showLine?track.Child("Label").Read("text"):null,
                speaker=showLine?(track.Read("Speaker") as Slot)?.Int("StudentID"):null};
        }finally{(fuel,delta,scale)=saved;}
    }
}
