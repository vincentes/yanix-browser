using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // Keep trigger membership in the scene graph alongside the source's
    // Students list. Restoring a save inside smoke must not re-enter it.
    object?[] Clouds=>root.Read("schoolClouds") as object?[]??[];

    Slot CreateCloud(int source,Slot point){
        var spec=data.GetProperty("bench").GetProperty("clouds").GetProperty(source.ToString());
        var game=SoundObject(SoundPoint(Pos(point)));
        var t=game.Child("transform");
        t["localScale"]=SoundPoint(SoundVector(spec.GetProperty("scale")));
        var cloud=game.Child("SmokeBombScript");
        cloud["gameObject"]=game;
        cloud["transform"]=t;
        cloud["enabled"]=1;
        PoolFields(spec.GetProperty("script"),cloud);
        var n=spec.GetProperty("capacity").GetInt32();
        cloud["Students"]=new object?[n];
        cloud["contacts"]=new object?[n];
        cloud["center"]=SoundPoint(SoundVector(spec.GetProperty("center")));
        cloud["halfSize"]=SoundPoint(SoundVector(spec.GetProperty("halfSize")));
        cloud["radius"]=spec.GetProperty("radius").GetSingle();
        cloud["particle"]=spec.GetProperty("particle").GetInt32();
        cloud["serial"]=root["cloudSerial"]=root.Int("cloudSerial")+1;
        root["schoolClouds"]=Clouds.Append(cloud).ToArray();
        return game;
    }

    static Quaternion CloudRotation(Slot transform)=>transform.Read("localRotation") is Slot q
        ?new(q.Num("x"),q.Num("y"),q.Num("z"),q.Num("w")):Quaternion.Identity;

    object? CloudView(){
        var effects=Clouds;
        if(effects.Length==0)return null;
        return effects.OfType<Slot>().Select(c=>{
            var t=c.Child("transform");
            var at=At(t);
            var size=Pos(t.Child("localScale"));
            var q=CloudRotation(t);
            return new{id=c.Int("particle"),serial=-c.Int("serial"),age=c.Num("Timer"),
                p=new[]{at.X,at.Y,at.Z,q.X,q.Y,q.Z,q.W,size.X,size.Y,size.Z}};
        });
    }

    void CloudEvent(Slot cloud,Resident p,string method){
        var actor=p.Script;
        var other=actor.Child("gameObject");
        other["layer"]=9;other["StudentScript"]=actor;
        var prior=(reacting,dialogueSubtitle.Read("Speaker"),dialogueSubtitle.Child("Label").Read("text"));
        try{
            fuel=1000000;
            reacting=p;
            dialogueSubtitle["Speaker"]=actor;
            EventParticipant(p,0);
            bool leaving=actor.Int("SmeltIt")!=0;
            // The original array stores every entrant, including a second
            // visit by the same pupil. Retain those duplicate visits.
            if(method=="OnTriggerEnter"&&cloud.Int("Stink")==0&&cloud.Int("ID")>=cloud.ArrayOf("Students").Length)
                cloud["Students"]=cloud.ArrayOf("Students").Concat(new object?[101]).ToArray();
            Run("SmokeBombScript",method,cloud,new Slot{{"gameObject",other}});
            if(!leaving&&actor.Int("SmeltIt")!=0){
                actor["SoundRoute"]=0;
                actor["SoundClip"]=null;
                actor.Remove("ReactionGoal");
                p.Next=0;p.Arrived=false;p.SteerTimer=0;
                p.Path.Clear();
            }else if(cloud.Int("Amnesia")!=0&&actor.Int("Chasing")==0&&actor.Int("Routine")!=0&&
                    method=="OnTriggerEnter")ResumeStudent(p);
            if(!Equals(prior.Item3,dialogueSubtitle.Child("Label").Read("text")))StudentFarewell();
            else dialogueSubtitle["Speaker"]=prior.Item2;
        }finally{reacting=prior.Item1;}
    }

    void AdvanceClouds(){
        var effects=Clouds;
        if(effects.Length==0)return;
        bool expired=false;
        foreach(var cloud in effects.OfType<Slot>()){
            var tr=cloud.Child("transform");
            var scale=Pos(tr.Child("localScale"));
            // The ventilation system rotates its box for the north and south wings.
            var rotation=CloudRotation(tr);
            var inverse=Quaternion.Conjugate(rotation);
            var origin=At(tr)+Vector3.Transform(Pos(cloud.Child("center"))*scale,rotation);
            var extent=Vector3.Abs(Pos(cloud.Child("halfSize"))*scale);
            float radius=cloud.Num("radius")*MathF.Max(scale.X,MathF.Max(scale.Y,scale.Z));
            var contacts=cloud.ArrayOf("contacts");
            foreach(var p in order){
                var actor=p.Script;
                if(p.Id>=contacts.Length)continue;
                bool was=contacts[p.Id]!=null;
                var body=SoundData.GetProperty("colliders")[actor.Int("Male")];
                var center=p.Position+SoundVector(body.GetProperty("center"));
                float r=body.GetProperty("radius").GetSingle();
                float reach=radius+r+body.GetProperty("skin").GetSingle();
                var segment=Vector3.UnitY*Math.Max(0,body.GetProperty("height").GetSingle()*.5f-r);
                var gap=Vector3.Max(Vector3.Zero,Vector3.Abs(Vector3.Transform(center-origin,inverse))-extent-segment);
                bool inside=!p.Finished&&actor.Int("WaterAway")==0&&actor.Int("Dying")==0&&
                    actor.Int("enabled")!=0&&gap.LengthSquared()<=reach*reach;
                if(inside!=was){
                    contacts[p.Id]=inside?actor:null;
                    CloudEvent(cloud,p,inside?"OnTriggerEnter":"OnTriggerExit");
                }else if(inside&&(cloud.Int("Stink")!=0||cloud.Int("Amnesia")!=0))
                    CloudEvent(cloud,p,"OnTriggerStay");
            }
            fuel=300000;
            Run("SmokeBombScript","Update",cloud);
            expired|=cloud.Child("gameObject").Int("destroyed")!=0;
        }
        if(expired)root["schoolClouds"]=effects.OfType<Slot>().Where(c=>c.Child("gameObject").Int("destroyed")==0).ToArray<object?>();
    }

    bool TickCloudReaction(Resident p,float dt){
        var actor=p.Script;
        if(actor.Int("StinkBombSpecialCase")==2){
            ReactionPose(p,"f02_stinkBombReact_00");
            return false;
        }
        if(actor.Int("SmeltIt")==0||actor.Int("GoAway")==0||p.Paused||p.Finished)return false;
        var saved=(fuel,delta);
        try{
            fuel=300000;delta=dt;
            // This is UpdateRoutine's non-routine GoAway branch. It starts the
            // countdown immediately and restores speed and schedule on expiry.
            ContactBlock("StudentScript","UpdateRoutine",actor,0x1d0e0,0x1d1db);
            if(actor.Int("GoAway")==0){
                ResumeStudent(p);
                return false;
            }
            if(actor.Read("CurrentDestination") is Slot dest)SteerFavor(p,At(dest),dt,.43f);
            string field=p.Arrived||p.Next>=p.Path.Count?"IdleAnim":"SprintAnim";
            if(actor.Read(field) is string clip)ReactionPose(p,clip);
            return true;
        }finally{(fuel,delta)=saved;}
    }
}
