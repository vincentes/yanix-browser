using System.Numerics;

sealed partial class Player
{
    bool shoulderShot,noticeEndDay;
    static float[] Coordinates(Vector3 p)=>[p.X,p.Y,p.Z];

    // StudentScript owns the initial reaction and decides who confronts the
    // player. Only after it enables the shoulder camera does this shot run.
    object? TickNoticed(float dt,out string? cause){
        cause=null;
        var shoulder=root.Child("ShoulderCamera");
        if(liveAttack!=null||shoulder.Int("Noticed")==0||root.Read("Senpai") is not Slot target)return null;
        var person=order.FirstOrDefault(p=>p.Transform==target);
        if(person==null)return null;
        var saved=(delta,scale,key,fuel,reacting);
        try{
            delta=dt;scale=1;key=confirmNotice?"A":"";fuel=1000000;
            actingNotice=true;reacting=person;
            noticeEndDay=false;
            target["StudentScript"]=person.Script;
            var camera=shoulder.Child("transform");
            var pov=shoulder.Child("NoticedPOV");
            var focus=shoulder.Child("NoticedFocus");
            var darkness=police.Child("Darkness").Child("color");
            var anim=root.Child("CharacterAnimation");
            if(!shoulderShot){
                shoulderShot=true;
                shoulder["Yandere"]=root;
                camera["position"]=Vec(observedCamera.X,observedCamera.Y,observedCamera.Z);
                camera["rotation"]=Rotation(playerYaw);
                pov["transform"]=pov;
                darkness["a"]=0f;
                var cabinet=shoulder.Child("Counselor").Child("InfirmaryCabinetDoor").Child("Prompt");
                if(cabinet.Read("Label") is not object?[] {Length:>=4})cabinet["Label"]=new object[]{new Slot(),new Slot(),new Slot(),new Slot()};
                if(cabinet.Read("HideButton") is not object?[] {Length:>=4})cabinet["HideButton"]=new object[]{0,0,0,0};
                foreach(string name in new[]{"f02_whimper_00","f02_disappointed_00","f02_heartBrokenFall_00"})
                    anim.Child(name)["speed"]=1f;
            }
            ContactAnimation(root,dt);
            ContactBlock("ShoulderCameraScript","LateUpdate",shoulder,0x0611,0x136f);
            if(root.Int("Collapse")!=0)cause="SenpaiNoticed";
            bool send=shoulder.Child("Counselor").Int("Interrogating")!=0;
            var clip=anim.Read("clip") as string;
            if(send||noticeEndDay||cause!=null)shoulderShot=false;
            return new{
                target=person.Id,
                phase=shoulder.Int("Phase"),time=shoulder.Num("NoticedTimer"),
                camera=Coordinates(At(camera)),focus=Coordinates(At(focus)),yaw=Angle(root.Child("transform")),
                clip,age=clip==null?0:anim.Child(clip).Num("time"),darkness=darkness.Num("a"),
                counselor=send,end=noticeEndDay
            };
        }finally{
            actingNotice=false;(delta,scale,key,fuel,reacting)=saved;
        }
    }

    bool YieldToIncident(Resident p,float dt){
        var s=p.Script;
        if(s.Int("Stop")==0||root.Int("Noticed")==0&&root.Int("Sprayed")==0&&manager.Int("GameOverIminent")==0&&!OverheadShot)return false;
        p.Pose=0;
        if(Vector3.DistanceSquared(p.Position,playerPosition)>18*18)return true;
        var controller=s.Child("MyController");
        var prior=controller.Read("eventActor");
        var saved=(delta,fuel,reacting,inSchoolEvent);
        try{
            inSchoolEvent=true;
            reacting=p;fuel=80000;delta=dt;
            p.Transform["position"]=Values(p.Position);
            p.Transform["rotation"]=Rotation(p.Yaw);
            controller["eventActor"]=p.Transform;
            Run("StudentScript","UpdateStop",s);
            p.Position=At(p.Transform);
            p.Yaw=Angle(p.Transform);
            if(ContactAnimation(s,dt) is string clip)
                ReactionPose(p,clip,s.Child("CharacterAnimation").Child(clip).Num("time"));
            return true;
        }finally{
            controller["eventActor"]=prior;
            (delta,fuel,reacting,inSchoolEvent)=saved;
        }
    }

    bool actingNotice;
    object? NoticeBinding(string id,Slot? self,object? a){
        switch(id){
            case "Camera.get_cullingMask":return self!.ContainsKey("cullingMask")&&self.Read("cullingMask") is int mask?mask:-1;
            case "PortalScript.EndDay":noticeEndDay=true;return null;
            case "Transform.LookAt" when a is Slot point:{
                var direction=(point.ContainsKey("position")?At(point):Pos(point))-At(self!);
                self!["rotation"]=Rotation(MathF.Atan2(direction.X,direction.Z));
                return null;
            }
            case "Transform.Translate" when a is Slot change:{
                var offset=Vector3.Transform(Pos(change),Quaternion.CreateFromAxisAngle(Vector3.UnitY,Angle(self!)));
                var pt=At(self!)+offset;
                self!["position"]=Vec(pt.X,pt.Y,pt.Z);return null;
            }
        }
        return unbound;
    }
}
