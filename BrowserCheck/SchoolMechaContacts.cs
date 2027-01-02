using System.Numerics;

sealed partial class Player
{
    // Collision and projectile callbacks are Unity engine events. Keep the
    // original controllers in charge of their speed thresholds and effects.
    void MechaCollision(Resident p,Slot controller,bool projectile){
        var actor=p.Script;
        var body=actor.Child("Ragdoll");
        EnsureStudentEliminationFields(actor);
        var go=actor.Child("gameObject");
        var t=p.Transform;
        t["position"]=Values(p.Position);
        go["transform"]=t["transform"]=t;t["gameObject"]=go;
        var collider=new Slot{{"gameObject",go},{"transform",t}};
        fuel=1200000;
        void Hit()=>Run(projectile?"FalconPunchScript":"StudentCrusherScript","OnTriggerEnter",controller,collider);
        if(!projectile&&Vehicle.Num("Speed")>5){
            // This callback runs both native actions in a single Unity trigger,
            // before the usual next-frame binding pass for a fallen student.
            body["Student"]=actor;body["Yandere"]=root;body["Police"]=police;
            actor.Child("Hips")["position"]=Values(p.Position+Vector3.UnitY*.8f);
            StartBlood(p);
            var spawner=body.Child("BloodPoolSpawner");
            if(spawner.Read("Positions") is not object?[]{Length:>=5})Run("BloodPoolSpawnerScript","Start",spawner);
            PerformPartAction(p,Hit);
        }else Hit();
        // A slow tap is harmless. Only the native callback may start a fall.
        if(body.Int("StudentID")!=p.Id||body.Int("enabled")==0&&body.Int("Dismembered")==0)return;
        if(body.Int("Dismembered")!=0){
            actor["DeathType"]=4;actor["Alive"]=0;
            p.Finished=true;p.Pose=-1;
            CompactEvidenceList();
            campusRevision++;
        }else FinishCampusIncident(p.Id,4);
    }

    void TickMechaContacts(){
        var t=Vehicle.Child("transform");float angle=Angle(t);
        var center=VehicleWorld(At(t),angle,SoundVector(mechData.GetProperty("center")));
        var half=SoundVector(mechData.GetProperty("half"));
        var crusher=Node(0,mechData.GetProperty("crusher").GetInt32());
        crusher.Child("transform")["position"]=Values(center);
        var previous=Vehicle.Read("contactCenter") is Slot last?Pos(last):center;
        Vehicle["contactCenter"]=Values(center);
        var inverse=Quaternion.CreateFromAxisAngle(Vector3.UnitY,-angle);
        var step=Vector3.Transform(center-previous,inverse);
        foreach(var p in order){
            if(p.Id<=1||!ContextTarget(p))continue;
            var local=Vector3.Transform(p.Position+new Vector3(0,.85f,0)-center,inverse);
            var extents=half+new Vector3(.25f,.85f,.25f);
            var distances=Vector3.Abs(local);
            bool inside=distances.X<=extents.X&&distances.Y<=extents.Y&&distances.Z<=extents.Z;
            bool entered=p.Script.Int("MechaContact")==0&&(inside||CrossesBox(local+step,-step,extents,out _));
            if(p.Script.Int("MechaContact")!=I(inside))p.Script["MechaContact"]=I(inside);
            if(entered)MechaCollision(p,crusher,false);
        }
    }

    // The browser supplies the same projected static boxes used by slide().
    // School scene data stays small and mobile devices pay this cost only in this mode.
    readonly record struct MechaBox(Vector3 At,Vector3 Extents,float A,float B){
        public Vector3 Local(Vector3 v)=>new(A*v.X+B*v.Z,v.Y,A*v.Z-B*v.X);
    }
    MechaBox[] mechaWalls=[];
    public string MechaWalls(float[] boxes){
        if(scene!="SchoolScene"||mechConsole==null||boxes.Length%8!=0||boxes.Any(n=>!float.IsFinite(n)))return "false";
        mechaWalls=new MechaBox[boxes.Length/8];
        for(int i=0,j=0;i<boxes.Length;i+=8,j++)
            mechaWalls[j]=new(new(boxes[i],boxes[i+1],boxes[i+2]),new(boxes[i+5],boxes[i+7],boxes[i+6]),boxes[i+3],boxes[i+4]);
        return "true";
    }
    static bool CrossesBox(Vector3 origin,Vector3 step,Vector3 half,out float enter){
        enter=0;
        float leave=1;
        for(int i=0;i<3;i++){
            if(Math.Abs(step[i])<.000001f){
                if(Math.Abs(origin[i])>half[i])return false;
                continue;
            }
            float a=(-half[i]-origin[i])/step[i],b=(half[i]-origin[i])/step[i];
            enter=Math.Max(enter,Math.Min(a,b));leave=Math.Min(leave,Math.Max(a,b));
            if(enter>leave)return false;
        }
        return true;
    }
    bool ShellObstruction(Vector3 at,Vector3 segment,float radius,out float first){
        first=1;
        bool hit=false;
        foreach(var box in mechaWalls){
            var extent=box.Extents;
            if(Math.Abs(at.Y-box.At.Y)>extent.Y+radius)continue;
            if(CrossesBox(box.Local(at-box.At),box.Local(segment),extent+new Vector3(radius),out var fraction)&&fraction<=first){
                first=fraction;hit=true;
            }
        }
        return hit;
    }

    Slot SpawnMechaRound(Slot shell,Slot point,Slot rotation){
        var desc=mechData.GetProperty("shells")[shell==Vehicle.Read("DestructiveShell")?1:0];
        var round=(Slot)Decode(desc.GetProperty("controller"))!;
        var tr=round.Child("transform");var go=round.Child("gameObject");
        go["transform"]=tr;tr["gameObject"]=go;tr["position"]=point;tr["rotation"]=rotation;
        round["radius"]=desc.GetProperty("radius").GetSingle();
        round["mass"]=desc.GetProperty("mass").GetSingle();
        round["life"]=desc.GetProperty("life").GetSingle();
        round.Child("MyRigidbody");round.Child("MyCollider")["enabled"]=1;round.Child("FalconExplosion");
        Run("FalconPunchScript","Start",round);
        var body=round.Child("MyRigidbody");
        round["velocity"]=ScaleVec(body.Child("force"),.02f/round.Num("mass"));
        Vehicle["rounds"]=Vehicle.ArrayOf("rounds").Append(round).ToArray();
        return go;
    }

    void TickMechaRounds(float dt){
        var rounds=Vehicle.ArrayOf("rounds");
        if(rounds.Length==0)return;
        bool expired=false;
        foreach(var item in rounds){
            var shot=(Slot)item!;
            shot["life"]=shot.Num("life")-dt;
            if(shot.Num("life")<=0){expired=true;continue;}
            var tr=shot.Child("transform");var begin=At(tr);
            var body=shot.Child("MyRigidbody");
            body["force"]=Vec(0,0,0);
            Run("FalconPunchScript","Update",shot);
            var velocity=Pos(shot.Child("velocity"))+Pos(body.Child("force"))*(dt/shot.Num("mass"));
            var segment=velocity*dt;
            float travel=1;
            bool wall=shot.Int("Destructive")!=0&&ShellObstruction(begin,segment,shot.Num("radius"),out travel);
            segment*=travel;
            shot["velocity"]=Values(velocity);tr["position"]=Values(begin+segment);
            // Sweep the whole frame. At full speed a single sample can skip a student.
            float radius=shot.Num("radius")+.25f;
            foreach(var person in order){
                if(person.Id<=1||!ContextTarget(person))continue;
                var target=person.Position+new Vector3(0,Math.Clamp(begin.Y-person.Position.Y,.25f,1.5f),0);
                float f=Math.Clamp(Vector3.Dot(target-begin,segment)/MathF.Max(.000001f,segment.LengthSquared()),0,1);
                if(Vector3.DistanceSquared(target,begin+segment*f)<=radius*radius)
                    MechaCollision(person,shot,true);
            }
            if(wall){
                // The scene owns static geometry. Send a collision proxy so
                // FalconPunchScript decides when to consume the projectile.
                var surface=new Slot{{"layer",0}};
                var node=surface.Child("transform");node["gameObject"]=surface;node["poolId"]=1;
                Run("FalconPunchScript","OnTriggerEnter",shot,new Slot{{"gameObject",surface},{"transform",node}});
                if(shot.Child("gameObject").Int("destroyed")!=0){shot["life"]=0f;expired=true;}
            }
        }
        if(expired){
            Vehicle["rounds"]=rounds.OfType<Slot>().Where(s=>s.Num("life")>0).ToArray();
            changedProp=true;
        }
    }
}
