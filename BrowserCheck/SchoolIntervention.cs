using System.Numerics;

sealed partial class Player
{
    bool OverheadShot=>root.Child("ShoulderCamera").Int("LookDown")!=0;
    bool pinCheck;
    Vector3? pinHips;
    readonly List<object?> pinColliders=[];

    // The world owns the static colliders. Send the closest points to the
    // managed PushAwayFromDefaultLayer so its radius, force and timing apply.
    void AddPinCollider(Vector3 hit){
        var collider=new Slot{{"pinClosest",Values(hit)},{"transform",new Slot()}};
        collider.Child("gameObject")["layer"]=0;
        pinColliders.Add(collider);
    }

    // PinDownSpots are children of the player in SchoolScene. Only the
    // character's root is otherwise moving in the browser transform table.
    void MovePinSpots(){
        var pins=data.GetProperty("struggle").GetProperty("pins");
        var marks=manager.ArrayOf("PinDownSpots");
        var position=At(root.Child("transform"));
        var rotation=Quaternion.CreateFromAxisAngle(Vector3.UnitY,playerYaw);
        int i=0;
        foreach(var pin in pins.EnumerateArray()){
            var mark=(Slot)marks[++i]!;
            var offset=new Vector3(pin[0].GetSingle(),pin[1].GetSingle(),pin[2].GetSingle());
            mark["position"]=Values(position+Vector3.Transform(offset,rotation));
            mark["rotation"]=Rotation(playerYaw+pin[3].GetSingle());
        }
    }

    object? TickIntervention(float dt,out string? cause){
        cause=null;
        if(manager.Int("Witnesses")==0&&manager.Int("PinningDown")==0&&!OverheadShot)return null;
        var shoulder=root.Child("ShoulderCamera");
        bool overhead=OverheadShot;
        var saved=(delta,scale,key,fuel,inSchoolEvent,inStruggle);
        try{
            delta=dt;scale=1;key="";fuel=2200000;
            inSchoolEvent=inStruggle=pinCheck=true;
            if(manager.Int("PinningDown")!=0){
                root.TryAdd("checkRadius",1f);
                root.TryAdd("pushSpeed",1f);
                MovePinSpots();
                if(liveAttack==null&&root.Int("Attacking")==0)ContactAnimation(root,dt);
            }
            // The manager owns eligibility, cancellation when a witness drops
            // out, the run to each mark, the synchronized action and both cues.
            ContactBlock("StudentManagerScript","Update",manager,0x1c75,0x2478);
            if(!OverheadShot&&(manager.Int("PinningDown")==0||liveAttack!=null||root.Int("Attacking")!=0||
                root.Int("Noticed")!=0||root.Int("Struggling")!=0||CounterActive))return null;
            var clip=root.Child("CharacterAnimation").Read("clip") as string;
            var camera=shoulder.Child("transform");
            var focus=shoulder.Child("Focus");
            if(OverheadShot){
                if(pinHips is Vector3 hips)root.Child("Hips")["position"]=Values(hips);
                if(!overhead){
                    // The manager changes all five clips after the individual
                    // student updates. Publish that first frame together.
                    for(int id=1;id<=4;id++){
                        var witness=(Slot)manager.ArrayOf("WitnessList")[id]!;
                        var p=people[witness.Int("StudentID")];
                        var motion=(string)witness["PinDownAnim"]!;
                        ReactionPose(p,motion,witness.Child("CharacterAnimation").Child(motion).Num("time"));
                    }
                    shoulder["Timer"]=0f;
                    camera["position"]=Values(observedCamera);
                    focus["transform"]=focus;
                    focus["position"]=root.Child("Hips").Read("position");
                }
                ContactBlock("ShoulderCameraScript","LateUpdate",shoulder,0x22b4,0x24a6);
                if(shoulder.Child("HeartbrokenCamera").Int("active")!=0)cause="Apprehended";
            }
            return new{
                group=true,phase=manager.Int("PinPhase"),yaw=playerYaw,
                camera=OverheadShot?Coordinates(At(camera)):null,
                focus=OverheadShot?Coordinates(At(focus)):null,
                clip,age=clip==null?0:root.Child("CharacterAnimation").Child(clip).Num("time")
            };
        }finally{
            pinCheck=false;
            (delta,scale,key,fuel,inSchoolEvent,inStruggle)=saved;
        }
    }
}
