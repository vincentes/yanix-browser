using System.Numerics;
using Microsoft.JSInterop;

sealed partial class Player
{
    // StruggleBarScript explicitly selects a 60 Hz target. Its gain on a
    // button edge is deltaTime-dependent, so retain that step on slow frames.
    const float StruggleStep=1f/60;
    readonly Queue<string> struggleKeys=new();
    float struggleRest;
    bool inStruggle;
    Slot StruggleBar=>root.Child("StruggleBar");

    void ResetStruggles(bool restoring){
        struggleKeys.Clear();
        struggleRest=0;
        inStruggle=false;
        if(restoring)return;
        var config=data.GetProperty("struggle");
        int old=fuel;
        try{
            fuel=120000;
            var bar=StruggleBar;
            bar["Yandere"]=root;
            bar["enabled"]=1;
            bar["transform"]=Node(0,109593);
            bar["gameObject"]=Node(0,3051);
            bar.Child("gameObject")["active"]=0;
            bar.Child("Spikes").Child("localEulerAngles");
            var shoulder=root.Child("ShoulderCamera");
            shoulder["Yandere"]=root;
            shoulder["RPGCamera"]=root.Child("RPGCamera");
            var player=At(root.Child("transform"));
            shoulder.Child("transform")["position"]=Values(player+new Vector3(0,1.6f,-3));
            shoulder.Child("HeartbrokenCamera")["active"]=0;
            shoulder.Child("StruggleFocus")["localPosition"]=PointOf(config.GetProperty("focus"));
            shoulder.Child("StrugglePOV")["localPosition"]=PointOf(config.GetProperty("camera"));
            foreach(var motion in config.GetProperty("player").EnumerateObject())
                root.Child("CharacterAnimation").Child(motion.Name)["length"]=motion.Value.GetSingle();
            root.Child("RPGCamera")["enabled"]=1;
            foreach(var p in order){
                var a=p.Script;
                a["StruggleBar"]=bar;
                if(a.Int("Teacher")==0)continue;
                a["StruggleAnim"]="f02_teacherStruggleB_00";
                a["StruggleWonAnim"]="f02_teacherStruggleWinB_00";
                a["StruggleLostAnim"]="f02_teacherStruggleLoseB_00";
            }
            Run("StruggleBarScript","Start",bar);
            SetupCounters();
        }finally{fuel=old;}
    }
    public string SchoolStruggleInput(string button){
        if(scene=="SchoolScene"&&root.Int("Struggling")!=0&&StruggleBar.Int("Struggling")!=0&&
           button is "A" or "B" or "X" or "Y"&&struggleKeys.Count<12)struggleKeys.Enqueue(button);
        return "null";
    }
    bool ReturningFromStruggle=>root.Int("Won")!=0&&root.Int("Struggling")==0&&StruggleBar.Read("Student") is Slot;
    bool Intervening(Resident p)=>root.Int("Struggling")!=0&&StruggleBar.Read("Student")==p.Script;
    string? StruggleDefeat=>root.Int("Lost")!=0&&root.Child("ShoulderCamera").Num("Timer")>=3?"Apprehended":CounterDefeat;

    // Resolve the native 2 m and 2.5 m wall probes against the same layered
    // school scan used for movement. A floor above or below is not clearance.
    int StruggleWall(Slot origin,Slot direction,float distance){
        if(nav==null)return 0;
        var start=Pos(origin)-Vector3.UnitY*.5f;
        var ray=Pos(direction);
        for(float d=.25f;d<=distance;d+=.25f){
            Vector3 hit=start+ray*d;
            int cell=nav.Nearest(hit,1,false);
            if(cell<0||Vector3.DistanceSquared(nav.Point(cell),hit)>.45f*.45f)return 1;
        }
        return 0;
    }
    void StruggleCamera(Slot camera){
        var rotation=Quaternion.CreateFromAxisAngle(Vector3.UnitY,Angle(root.Child("transform")));
        var pivot=At(root.Child("transform"));
        var focus=camera.Child("StruggleFocus");
        var pov=camera.Child("StrugglePOV");
        focus["position"]=Values(pivot+Vector3.Transform(Pos(focus.Child("localPosition")),rotation));
        pov["position"]=Values(pivot+Vector3.Transform(Pos(pov.Child("localPosition")),rotation));
        var transform=camera.Child("transform");
        if(camera.Read("LastPosition")==null)camera["LastPosition"]=transform.Read("position");
        var old=endOfLocomotion;
        try{
            // Pass control to the existing loss transition when the supplied
            // camera activates its end screen. This path is silent.
            if(root.Int("Lost")!=0&&camera.Num("Timer")>2.9f){
                var method=module.GetType("ShoulderCameraScript").Methods.Single(m=>m.Name=="LateUpdate");
                endOfLocomotion=method.Body.Instructions.Single(i=>i.Offset==0x2232);
            }
            ContactBlock("ShoulderCameraScript","LateUpdate",camera,0x20f5,0x2a2b);
        }finally{endOfLocomotion=old;}
    }
    void AdvanceStruggle(Resident p){
        var bar=StruggleBar;
        var camera=root.Child("ShoulderCamera");
        var a=p.Script;
        delta=StruggleStep;
        key=struggleKeys.TryDequeue(out var button)?button:"";
        fuel=700000;
        ContactAnimation(root,delta);
        if(ReturningFromStruggle){
            root.Child("RPGCamera").Child("cameraPivot")["position"]=Values(playerPosition+Vector3.UnitY*1.09f);
            ContactBlock("ShoulderCameraScript","LateUpdate",camera,0x282b,0x2a2b);
            return;
        }
        ContactAnimation(a,delta);
        if(bar.Int("enabled")!=0&&bar.Child("gameObject").Int("active")!=0)
            Run("StruggleBarScript","Update",bar);
        PlayerAction("Struggling");
        p.Position=At(p.Transform);
        p.Yaw=Angle(p.Transform);
        if(root.Int("Struggling")==0){
            p.Finished=a.Int("DeathType")!=0;
            if(p.Finished)RegisterEvidence(p);
            return;
        }
        if(root.Int("Lost")==0&&root.Int("Won")==0){
            var name=a.Int("Teacher")==0?"f02_struggleA_00":"f02_teacherStruggleA_00";
            var time=root.Child("CharacterAnimation").Child(name).Num("time");
            a.Child("CharacterAnimation").Child((string)a["StruggleAnim"]!)["time"]=time;
        }
        StruggleCamera(camera);
    }
    static float[] ConflictPoint(Slot transform){
        var p=At(transform);return [p.X,p.Y,p.Z];
    }
    object? TickStruggle(float dt){
        if(root.Int("Struggling")==0&&!ReturningFromStruggle||StruggleBar.Read("Student") is not Slot a||
           !people.TryGetValue(a.Int("StudentID"),out var p))return null;
        var save=(inSchoolEvent,inStruggle,reacting,key,delta,scale,fuel);
        var controller=a.Child("MyController");
        var previous=controller.Read("eventActor");
        try{
            inSchoolEvent=inStruggle=true;
            reacting=p;scale=1;
            controller["eventActor"]=p.Transform;
            struggleRest+=dt;
            while(struggleRest>=StruggleStep&&(root.Int("Struggling")!=0||ReturningFromStruggle)&&StruggleDefeat==null){
                struggleRest-=StruggleStep;
                AdvanceStruggle(p);
            }
            var index=order.IndexOf(p)*6;
            crowdState[index]=p.Position.X;
            crowdState[index+1]=p.Position.Y;
            crowdState[index+2]=p.Position.Z;
            crowdState[index+3]=p.Yaw;
            if(p.Finished)crowdState[index+4]=-1;
            var animation=a.Child("CharacterAnimation");
            if(animation.Read("clip") is string reply)
                ReactionPose(p,reply,animation.Child(reply).Num("time"));
            var transform=root.Child("transform");
            var shoulder=root.Child("ShoulderCamera");
            var action=root.Child("CharacterAnimation");
            string clip=action.Read("clip") as string??"";
            bool active=root.Int("Struggling")!=0||ReturningFromStruggle;
            if(!active){struggleKeys.Clear();struggleRest=0;}
            return new{
                position=ConflictPoint(transform),yaw=Angle(transform),clip,time=action.Child(clip).Num("time"),
                freeze=active,stopAiming=playerAiming,struggle=p.Id,finished=p.Finished,loop=StruggleBar.Int("Struggling")!=0,
                spikes=StruggleBar.Child("Spikes").Child("localEulerAngles").Num("z"),lost=root.Int("Lost")!=0,
                turn=Equipped?.Child("transform").Child("localEulerAngles").Num("y")??0f,
                camera=ConflictPoint(shoulder.Child("transform")),focus=ConflictPoint(shoulder.Child("StruggleFocus"))
            };
        }finally{
            controller["eventActor"]=previous;
            (inSchoolEvent,inStruggle,reacting,key,delta,scale,fuel)=save;
        }
    }
}
public static partial class BrowserPlayer{
    [JSInvokable]public static string SchoolStruggleInput(string button)=>live!.SchoolStruggleInput(button);
}
