using System.Numerics;

sealed partial class Player
{
    bool CounterActive=>root.Child("ShoulderCamera").Int("ObstacleCounter")!=0||
        root.Child("ShoulderCamera").Int("Counter")!=0;
    bool CounterProbe=>inStruggle||reacting?.Script.Int("Strength")==9&&reacting.Script.Int("Attacked")!=0;

    void SetupCounters(){
        var gameover=root.Child("ShoulderCamera").Child("HeartbrokenCamera");
        gameover.Child("Camera")["cullingMask"]=data.GetProperty("schoolLoss").GetProperty("mask").GetInt32();
        root["PhysicalGrade"]=I(Run("ClassGlobals","get_PhysicalGrade",null));
        if(manager.Int("MissionMode")==0)
            manager.Child("ChallengeManager")["InvincibleRaibaru"]=I(Run("DifficultyGlobals","get_InvincibleRaibaru",null));
        foreach(var p in order){
            var a=p.Script;
            a.Child("MyController").TryAdd("enabled",1);
            a["CounterAnim"]="f02_teacherCounterB_00";
            var face=a.Child("CharacterAnimation").Child("f02_moLipSync_00");
            face["layer"]=1;
        }
    }

    // AttackReaction owns the decision between a counter and a struggle.
    // When neither is possible the ordinary attack host remains responsible.
    bool TryDefend(Slot a){
        if(!people.TryGetValue(a.Int("StudentID"),out var p)||p.Finished||a.Int("Blind")!=0)return false;
        if(a.Int("Teacher")==0){
            if(a.Int("Strength")!=9||a.Int("Emetic")!=0||a.Int("Lethal")!=0||a.Int("Sedated")!=0||
               a.Int("Headache")!=0||root.Int("CanTranq")!=0)return false;
        }else if(a.Int("Strength")==9&&manager.Child("ChallengeManager").Int("InvincibleRaibaru")!=0)return false;
        var old=(reacting,fuel,delta,scale);
        try{
            reacting=p;fuel=1200000;delta=StruggleStep;scale=1;
            if(HearingBusy(p))CancelHearing(p);
            CancelProximity(p);
            root["TargetStudent"]=a;
            dialogueSubtitle["Speaker"]=a;
            p.Transform["position"]=Values(p.Position);
            p.Transform["rotation"]=Rotation(p.Yaw);
            Run("StudentScript","AttackReaction",a);
            BindCounter(p);
            return true;
        }finally{(reacting,fuel,delta,scale)=old;}
    }
    bool BindCounter(Resident p){
        var a=p.Script;
        if(a.Int("Attacked")==0||!CounterActive)return false;
        var camera=root.Child("ShoulderCamera");
        if(camera.Read("counterStudent")==a)return true;
        camera["counterStudent"]=a;
        SaveCounterPlacement(camera);
        root["TargetStudent"]=a;
        dialogueSubtitle["Speaker"]=a;
        if(At(root.Child("transform")).Y>95)
            camera.Child("transform")["position"]=root.Child("MainCamera").Child("transform").Read("position");
        float timer=camera.Num("Timer");
        if(timer>0&&camera.Int("ObstacleCounter")!=0){
            // InvincibleTakedown enters the synchronized clip six seconds in.
            var primary=root.Child("CharacterAnimation");
            var second=a.Child("CharacterAnimation");
            string reply=a.Int("Male")==0?"f02_moCounterB_00":"moCounterB_00";
            primary["clip"]="f02_moCounterA_00";
            primary.Child("f02_moCounterA_00")["time"]=timer;
            second["clip"]=reply;
            second.Child(reply)["time"]=timer;
        }
        p.Position=At(p.Transform);
        p.Yaw=Angle(p.Transform);
        p.Path.Clear();
        p.Next=0;
        return true;
    }
    // AttackReaction can relocate both rigs before the browser receives a
    // frame. The last walking sample still describes the old floor there.
    void SaveCounterPlacement(Slot camera){
        var transform=root.Child("transform");
        camera["counterAt"]=Values(At(transform));
        camera["counterYaw"]=Angle(transform);
    }
    void RestoreCounterPlacement(ref float x,ref float y,ref float z,ref float yaw){
        if(!CounterActive)return;
        var camera=root.Child("ShoulderCamera");
        if(camera.Read("counterAt") is not Slot origin)return;
        x=origin.Num("x");y=origin.Num("y");z=origin.Num("z");yaw=camera.Num("counterYaw");
    }
    // Forward and rear probes use Hips.TransformDirection. This runtime
    // tracks the yaw of each capsule independently from its animation rig.
    Slot CounterDirection(Slot direction){
        var p=reacting!;
        return Values(Vector3.Transform(Pos(direction),Quaternion.CreateFromAxisAngle(Vector3.UnitY,p.Yaw)));
    }
    Slot CounterHips(){
        var p=reacting!;
        return Values(At(p.Transform)+Vector3.UnitY*.5f);
    }
    string? CounterDefeat=>CounterActive&&root.Child("ShoulderCamera").Child("HeartbrokenCamera").Int("active")!=0?"Apprehended":null;
    void AdvanceCounter(Resident p){
        var a=p.Script;
        var camera=root.Child("ShoulderCamera");
        delta=StruggleStep;key="";fuel=1200000;
        ContactAnimation(root,delta);
        ContactAnimation(a,delta);
        if(camera.Int("OnlyDoThisOnce")==0){
            Run("StudentScript","UpdateDying",a);
            Run("YandereScript","UpdateAttacking",root);
        }
        var pivot=At(root.Child("transform"));
        var rotation=Quaternion.CreateFromAxisAngle(Vector3.UnitY,Angle(root.Child("transform")));
        foreach(string key in new[]{"StruggleFocus","StrugglePOV"}){
            var part=camera.Child(key);
            part["position"]=Values(pivot+Vector3.Transform(Pos(part.Child("localPosition")),rotation));
        }
        ContactBlock("ShoulderCameraScript","LateUpdate",camera,0x14df,0x20f5);
        p.Position=At(p.Transform);
        p.Yaw=Angle(p.Transform);
    }
    object? TickCounter(float dt){
        var camera=root.Child("ShoulderCamera");
        if(!CounterActive||camera.Read("counterStudent") is not Slot a||
           !people.TryGetValue(a.Int("StudentID"),out var p))return null;
        var save=(inSchoolEvent,inStruggle,reacting,key,delta,scale,fuel);
        var controller=a.Child("MyController");
        var previous=controller.Read("eventActor");
        var player=root.Child("MyController");
        var held=player.Read("eventActor");
        try{
            inSchoolEvent=inStruggle=true;
            reacting=p;scale=1;
            controller["eventActor"]=p.Transform;
            player["eventActor"]=root.Child("transform");
            struggleRest+=dt;
            while(struggleRest>=StruggleStep&&CounterDefeat==null){
                struggleRest-=StruggleStep;
                AdvanceCounter(p);
            }
            SaveCounterPlacement(camera);
            var index=order.IndexOf(p)*6;
            crowdState[index]=p.Position.X;
            crowdState[index+1]=p.Position.Y;
            crowdState[index+2]=p.Position.Z;
            crowdState[index+3]=p.Yaw;
            var animation=a.Child("CharacterAnimation");
            if(animation.Read("clip") is string reply)
                ReactionPose(p,reply,Math.Min(animation.Child(reply).Num("time"),Math.Max(0,animation.Child(reply).Num("length")-.0001f)));
            var transform=root.Child("transform");
            var action=root.Child("CharacterAnimation");
            string clip=action.Read("clip") as string??"";
            object? room=null;
            if(At(transform).Y>95&&data.GetProperty("struggle").TryGetProperty("room",out var box)){
                var follower=manager.Child("BlackCube").Child("FollowPlayerScript");
                follower["Player"]=transform;
                fuel=10000;
                Run("FollowPlayerScript","Update",follower);
                room=new{box,at=ConflictPoint(follower.Child("transform"))};
            }
            return new{
                position=ConflictPoint(transform),yaw=Angle(transform),clip,time=action.Child(clip).Num("time"),
                freeze=true,stopAiming=playerAiming,struggle=p.Id,counter=true,room,
                lost=Equipped==null,turn=Equipped?.Child("transform").Child("localEulerAngles").Num("y")??0f,
                camera=ConflictPoint(camera.Child("transform")),focus=ConflictPoint(camera.Child("StruggleFocus"))
            };
        }finally{
            controller["eventActor"]=previous;
            player["eventActor"]=held;
            (inSchoolEvent,inStruggle,reacting,key,delta,scale,fuel)=save;
        }
    }
}
