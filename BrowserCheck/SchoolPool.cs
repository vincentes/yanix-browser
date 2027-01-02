using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    const string PoolScript="OsanaPoolEventScript";
    Slot poolTrip=>manager.Child("OsanaPoolEvent");
    bool PoolDue=>FirstModernWeek&&poolTrip.Int("enabled")!=0&&
        (schoolClock.Int("Period")==3||poolTrip.Int("Phase")>0);

    void PreparePool(){
        var item=poolTrip;
        item["Yandere"]=root;
        item["StudentManager"]=manager;
        Run(PoolScript,"Start",item);
        if(!FirstModernWeek||manager.ArrayOf("Students")[item.Int("RivalID")] is not Slot rival||rival.Int("Slave")!=0){
            item["enabled"]=0;
            return;
        }
        if(item.Int("enabled")==0)return;
        var prompt=item.Child("Prompt");
        prompt["enabled"]=0;
        prompt.Child("gameObject")["active"]=1;
        PreparePrompt(communal.Child("Prompt"))["Yandere"]=root;
        rival.Child("OsanaHair")["Animation"]=rival.Child("OsanaHairAnim");
        rival.Child("Ragdoll").Child("Zs")["active"]=0;
    }

    // Earlier school saves included the StudentManager link, but no
    // controller or prompt fields. Restore only the missing scene bindings.
    void RestorePool(){
        var item=poolTrip;
        if(item.ContainsKey("EventDay")){
            if(item.Int("Murdering")!=0)root["CanMove"]=0;
            return;
        }
        var assets=SchoolData.GetProperty("events");
        var records=data.GetProperty("data").GetProperty("SchoolScene");
        var row=assets.GetProperty("transforms").EnumerateObject()
            .Single(pair=>records.GetProperty(pair.Name).GetProperty("type").GetString()==PoolScript);
        var fields=records.GetProperty(row.Name).GetProperty("fields");
        foreach(var field in fields.EnumerateObject())item[field.Name]=Decode(field.Value);
        var go=item.Child("m_GameObject");
        item["enabled"]=item.Int("m_Enabled");
        item["gameObject"]=go;
        item["transform"]=go["transform"]=Node(0,row.Value.GetInt64());
        go[PoolScript]=item;
        string promptId=fields.GetProperty("Prompt").GetProperty("m_PathID").GetInt64().ToString();
        var prompt=item.Child("Prompt");
        foreach(var field in records.GetProperty(promptId).GetProperty("fields").EnumerateObject())prompt[field.Name]=Decode(field.Value);
        prompt["Yandere"]=root;
        prompt["transform"]=Node(0,assets.GetProperty("prompts").GetProperty(promptId).GetInt64());
        prompt["gameObject"]=prompt.Child("m_GameObject");
        prompt.Child("gameObject")["PromptScript"]=PreparePrompt(prompt);
        foreach(var pair in assets.GetProperty("player").EnumerateObject())
            root.Child("CharacterAnimation").Child(pair.Name).TryAdd("length",pair.Value.GetSingle());
        // Students are private prefab clones, so their attachments must not
        // share scene IDs with each other or with the original prefab.
        foreach(var id in new[]{item.Int("RivalID"),item.Int("FriendID")}){
            if(!people.TryGetValue(id,out var p))continue;
            var actor=p.Script;
            var female=SchoolData.GetProperty("templates")[0];
            foreach(var motion in female.GetProperty("eventMotions").EnumerateObject())
                actor.Child("CharacterAnimation").Child(motion.Name).TryAdd("length",motion.Value.GetSingle());
            actor.Child("Cosmetic").TryAdd("Rings",Array.Empty<object?>());
            actor.TryAdd("OsanaHairPhysics",new[]{actor.Child("OsanaHairL"),actor.Child("OsanaHairR"),new Slot(),new Slot()});
        }
        PreparePool();
        if(schoolClock.Num("HourTime")>=13.375f)item["enabled"]=0;
    }

    object? PoolPose(Resident person){
        if(PoolRegular(person.Script))
            return new{swim=person.Script.Int("Schoolwear")==2,pattern=person.Script.Int("Club")==13?person.Script.Int("BullyID"):0,
                gym=person.Script.Int("Schoolwear")==3,sleep=person.Script.Child("Ragdoll").Child("Zs").Int("active")!=0?
                person.Script.Child("CharacterAnimation").Child("f02_sunbatheSleep_00").Num("time"):0};
        if(person.Id is not (10 or 11)||!FirstModernWeek)return null;
        var item=poolTrip;
        if(item.Int("Phase")==0||item.Int("enabled")==0&&item.Int("OsanaDrowned")==0)return null;
        var actor=person.Script;
        bool rival=item.Read("Rival")==actor;
        if(!rival&&item.Read("Friend")!=actor)return null;
        bool swim=actor.Int("Schoolwear")==2;
        if(rival&&communal.Read("Student")==actor&&communal.Int("Phase")==1)swim=!swim;
        var hair=actor.Child("OsanaHairAnim");
        bool attached=rival&&actor.Child("OsanaHair").Child("transform").Read("parent")==person.Transform;
        string? clip=attached?hair.Read("clip") as string:null;
        bool sleeping=rival&&actor.Child("Ragdoll").Child("Zs").Int("active")!=0;
        return new{swim,hair=clip,time=clip==null?0:hair.Child(clip).Num("time"),sleep=sleeping?item.Num("Timer"):0};
    }

    bool CanStartPool=>PoolDue&&poolTrip.Int("Phase")==6&&poolTrip.Int("Murdering")==0&&
        poolTrip.Child("Prompt").Int("enabled")!=0&&poolTrip.Child("Prompt").Child("gameObject").Int("active")!=0&&
        root.Int("CanMove")!=0&&root.Read("PickUp") is Slot weight&&weight.Int("Weight")!=0;
    Slot PoolMark(int n)=>(Slot)poolTrip.ArrayOf("Location")[n]!;
    string PoolAnimation(int index)=>"f02_"+poolTrip.ArrayOf("EventAnim")[index];

    public string StartPool(){
        if(scene!="SchoolScene"||!CanStartPool)return "null";
        var prompt=poolTrip.Child("Prompt");
        float range=prompt.Num("MinimumDistance");
        if(Vector3.DistanceSquared(At(root.Child("transform")),At(PoolMark(2)))>range*range)return "null";
        var circle=(Slot)prompt.ArrayOf("Circle")[0]!;
        circle["fillAmount"]=0f;
        try{TickSchoolEvents(.001f);}
        finally{circle["fillAmount"]=1f;}
        return JsonSerializer.Serialize(PoolTripView());
    }

    object? PoolTripView(){
        var item=poolTrip;
        var effects=new List<object>();
        if(item.Read("Effects") is Slot sparks){
            foreach(Slot spark in sparks.Values.Cast<Slot>()){
                effects.Add(new{steam=spark.Int("Steam")!=0,age=spark.Num("Age"),at=Coords(spark.Child("position")),serial=spark.Int("Serial")});
            }
        }
        if(!FirstModernWeek||item.Int("Phase")==0)return effects.Count!=0?new{effects}:null;
        var prompt=item.Child("Prompt");
        var hero=root.Child("transform");
        var weight=item.Child("Weight");
        var anim=weight.Child("Animation");
        var clip=anim.Read("clip") as string??"";
        var mark=PoolMark(3);
        var spot=At(mark);
        var yaw=Angle(mark)*.5f;
        var attached=weight.Child("transform").Read("parent")==mark;
        if(item.Int("enabled")==0&&!attached&&effects.Count==0&&item.Int("OsanaDrowned")==0)return null;
        return new{
            effects,
            weight=attached?new{at=new[]{spot.X,spot.Y,spot.Z,0,MathF.Sin(yaw),0,MathF.Cos(yaw)},clip,time=anim.Child(clip).Num("time")}:null,
            prompt=CanStartPool?new{at=PropXYZ(prompt),spot=Coords(PoolMark(2).Child("position")),
                caption=prompt.ArrayOf("Text")[0],distance=prompt.Num("MinimumDistance")}:null,
            action=item.Int("Murdering")!=0?new{busy=true,position=Coords(hero.Child("position")),yaw=Angle(hero),
                clip=PoolAnimation(5),time=root.Child("CharacterAnimation").Child(PoolAnimation(5)).Num("time")}:null,
            fallen=item.Int("OsanaDrowned")==0?0:item.Int("RivalID")
        };
    }

    void AgePoolEffects(float dt){
        if(poolTrip.Read("Effects") is not Slot sparks||sparks.Count==0)return;
        foreach(var (key,value) in sparks){
            var spark=(Slot)value!;
            spark["Age"]=spark.Num("Age")+dt;
            if(spark.Num("Age")>=(spark.Int("Steam")!=0?3.1f:1.25f))sparks.Remove(key);
        }
    }

    Slot PoolEffect(bool steam,Slot point,Slot? rotation){
        var item=poolTrip;
        var prefab=new Slot{{"active",1}};
        var t=prefab.Child("transform");
        t["gameObject"]=prefab;
        item["EffectCount"]=item.Int("EffectCount")+1;
        t["Serial"]=item.Int("EffectCount");
        t["position"]=point;t["rotation"]=rotation;
        t["Steam"]=I(steam);
        item.Child("Effects")[t.Int("Serial").ToString()]=t;
        return prefab;
    }

    void TickPool(float dt){
        var item=poolTrip;
        var weight=item.Child("Weight").Child("Animation");
        int phase=item.Int("Phase");
        if(phase>0){
            var actor=item.Child("Rival");
            StepClip(actor.Child("OsanaHairAnim"),dt);
            if(communal.Int("SteamCountdown")!=0&&communal.Read("Student")==actor){
                // Only the independent countdown after the locker controls.
                ContactBlock("TallLockerScript","Update",communal,0x0615,0x0dae);
            }
        }
        var control=root.Child("MyController");
        bool moving=item.Int("Murdering")!=0;
        if(moving){
            StepClip(root.Child("CharacterAnimation"),dt);
            StepClip(weight,dt);
        }
        control["eventActor"]=root.Child("transform");
        try{TickVoice(PoolScript,item,dt);}
        finally{control.Remove("eventActor");}
        if(item.Int("OsanaDrowned")!=0&&people.TryGetValue(item.Int("RivalID"),out var resident)){
            resident.Finished=true;
            var actor=resident.Script;
            var clip=PoolAnimation(6);
            actor["FallMotion"]=clip;
            actor["FallTime"]=actor.Child("CharacterAnimation").Child(clip).Num("length");
            item["enabled"]=0;
            // The controller leaves this body underwater until DrainPool.
            actor.Child("Ragdoll")["Hidden"]=1;
            RegisterEvidence(resident);
            campusRevision++;
        }
        if(moving&&item.Int("OsanaDrowned")==0&&(item.Int("enabled")==0||item.Int("Murdering")==0)){
            // Chase and arrest take control away from the paired animation.
            item["Murdering"]=0;
            root["MurderousActionTimer"]=0f;
            if(root.Int("Noticed")==0)root["CanMove"]=1;
            if(item.Int("enabled")!=0)Run(PoolScript,"EndEvent",item);
        }
        if(phase!=item.Int("Phase")&&item.Int("Phase") is 3 or 9&&item.Read("Friend") is Slot friend&&
            people.TryGetValue(friend.Int("StudentID"),out var companion)){
            companion.Plan=Schedule(friend);
            companion.SteerTimer=0;
            companion.Next=0;companion.Arrived=false;companion.Path.Clear();
            friend["PoolMotion"]=1;
        }
    }

    // Raibaru's side of the outing is a StudentActionType.Sunbathe schedule
    // block, separate from Osana's own event and the normal follow behaviour.
    bool TickPoolFriend(Resident p,float dt){
        var actor=p.Script;
        if(actor.Int("PoolMotion")==0)return false;
        var item=poolTrip;
        int phase=item.Int("Phase");
        if(item.Int("enabled")==0||actor.Int("GoAway")!=0||item.Read("Friend")!=actor){
            actor["PoolMotion"]=0;
            actor["Stripping"]=0;actor["Routine"]=1;
            actor["Schoolwear"]=1;
            p.Plan=Schedule(actor);
            ResumeStudent(p);
            return false;
        }
        var animation=actor.Child("CharacterAnimation");
        StepClip(animation,dt);
        if(phase>=10){
            if(communal.Num("Timer")>1.5f)actor["Schoolwear"]=1;
            p.Pose=20;
            return true;
        }
        return MovePoolStudent(p,dt,phase==9,false);
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string StartPool()=>live!.StartPool();
}
