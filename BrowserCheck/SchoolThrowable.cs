using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Numerics;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        sealed class Projectile(Slot go,int id){
            public readonly Slot Game=go;
            public readonly int Id=id;
            public Vector3 Velocity;
            public float Accumulator,Age;
        }
        Slot ArcController=>root.Child("NewArc");
        bool AimingBundle=>root.Int("PreparingThrow")!=0||root.Int("Throwing")!=0;
        MethodDefinition lateThrow=null!,stopThrow=null!;
        FavorRange throwAim=null!,throwCommand=null!,throwEnd=null!,throwPose=null!,throwReset=null!;
        readonly List<Projectile> flying=[];
        readonly List<float[]> flashes=[];
        Slot? impactWave;
        int lastProjectile;

        void PrepareArc(){
            // Preserve native launch, release and recovery timing. The shoulder
            // camera, hand socket and collision hits come from the campus view.
            var code=movement.Body.Instructions;
            bool Load(Instruction i,string name)=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference f&&f.Name==name;
            var gate=code.First(i=>Load(i,"BangSnaps"));
            var start=code.First(i=>i.Offset>gate.Offset&&Load(i,"PreparingThrow"));
            var buttons=code.Last(i=>i.Offset<gate.Offset&&i.OpCode.Code==Code.Ldsfld&&
                i.Operand is FieldReference{Name:"Xbox_A"}&&i.Next.Operand is MethodReference{Name:"GetButton"});
            throwAim=new(buttons,(Instruction)start.Next.Operand);
            var launch=code.First(i=>i.OpCode.Code==Code.Stfld&&i.Operand is FieldReference{Name:"Throwing"});
            var command=code.Last(i=>i.Offset<launch.Offset&&Load(i,"PreparingThrow"));
            throwCommand=new(command.Previous,(Instruction)command.Next.Operand);
            var end=code.Last(i=>Load(i,"Throwing"));
            throwEnd=new(end.Previous,(Instruction)end.Next.Operand);

            lateThrow=Method("YandereScript","LateUpdate")!;
            code=lateThrow.Body.Instructions;
            throwPose=new(code.First(i=>Load(i,"PreparingThrow")).Previous,code.First(i=>Load(i,"Egg")).Previous);
            stopThrow=Method("YandereScript","StopAiming")!;
            code=stopThrow.Body.Instructions;
            throwReset=new(code.First(i=>Load(i,"PreparingThrow")).Previous,
                           code.First(i=>i.Operand is MethodReference{Name:"get_Bloodiness"}).Previous);
            foreach(var prop in metadata.GetProperty("lengths").EnumerateObject())
                root.Child("CharacterAnimation").Child(prop.Name)["length"]=prop.Value.GetSingle();
            var arc=ArcController;
            var go=arc.Child("m_GameObject");
            var t=arc.Child("transform");
            go["transform"]=t;t["gameObject"]=arc["gameObject"]=go;
            go["active"]=root.Int("PreparingThrow");
            arc["PositionTarget"]=root.Child("ItemParent");
            arc["RotationTarget"]=root.Child("transform");
            arc.Child("InputDevice")["Type"]=2;
            FromCampus(t);
            Call("NewArcScript","Start",arc);
        }

        void ResetAim(){
            Segment(stopThrow,root,throwReset.First,throwReset.After);
            root.Child("RPGCamera")["enabled"]=1;
        }

        string ThrowClip()=>root.Int("Throwing")!=0
            ?root.Int("Obvious")!=0?"f02_throw_00":"f02_subtleThrow_00"
            :root.Int("Obvious")!=0?"f02_prepareThrow_00":"f02_subtleThrowIdle_00";

        float[]? ThrowView(float[] pose){
            var shoulder=root.Child("ShoulderCamera");
            if(!AimingBundle){shoulder.Child("ShoulderFocus")["aiming"]=0;return null;}
            var camera=shoulder.Child("transform");
            var target=shoulder.Child("ShoulderFocus");
            var body=root.Child("transform");
            var at=At(body);
            var from=pose.Length>=10?Vec(pose[7],pose[8],pose[9]):Point(at+Vector3.UnitY*1.5f);
            shoulder["Yandere"]=root;
            CampusTransform(camera,null,from,Quat(Quaternion.Identity));
            CampusTransform(shoulder.Child("ShoulderPOV"),body,Position(metadata.GetProperty("shoulder")),Quat(Quaternion.Identity));
            if(target.Int("aiming")==0){
                CampusTransform(target,null,Point(at+Vector3.UnitY*shoulder.Num("Height")),Quat(Quaternion.Identity));
                target["aiming"]=1;
            }
            // With no TargetStudent, the supplied camera follows the player's
            // forward axis and switches its height for the two throwing poses.
            player.ContactBlock("ShoulderCameraScript","LateUpdate",shoulder,0x033f,0x0435);
            return CabinetPose(camera);
        }

        float ThrowRadius(){
            if(!HasBundle||PortableSmoke)return 0;
            var shot=Supply(ProductIndex).GetProperty("shot")[0];
            var sphere=shot.GetProperty("components").EnumerateArray().First(c=>c[1].GetString()=="SphereCollider");
            return shot.GetProperty("records").GetProperty(sphere[0].GetInt32().ToString()).GetProperty("m_Radius").GetSingle();
        }

        object? StepBundle(float[] pose,float[] hits){
            if(!HasBundle&&!AimingBundle&&flying.Count==0)return null;
            flashes.Clear();
            // Complete a projectile's previous fixed step before accepting
            // another launch input. A newly created projectile has not yet
            // been tested against the scene by the browser.
            foreach(var p in flying.ToArray())AdvanceProjectile(p,hits);
            var animation=root.Child("CharacterAnimation");
            if(root.Int("Throwing")!=0){
                var state=animation.Child(ThrowClip());
                state["time"]=state.Num("time")+player.delta*state.Num("speed");
                Segment(movement,root,throwEnd.First,throwEnd.After);
            }
            if(HasBundle&&!PortableSmoke){
                var yaw=pose[3];
                var hand=root.Child("ItemParent");
                var pos=pose.Length>=7?new Vector3(pose[4],pose[5],pose[6]):
                    new Vector3(pose[0],pose[1]+1,pose[2]);
                hand["position"]=Point(pos);hand["rotation"]=Rotation(yaw);FromCampus(hand);
                if(!AimingBundle&&held.Contains("Aim")&&root.Int("CanMove")!=0&&root.Int("NearSenpai")==0&&root.Int("Chased")==0){
                    GameCamera["rotation"]=Rotation(yaw);FromCampus(GameCamera);
                    Segment(movement,root,throwAim.First,throwAim.After);
                }
                if(root.Int("PreparingThrow")!=0){
                    Call("NewArcScript","LateUpdate",ArcController);
                    Call("NewArcScript","Update",ArcController);
                    Segment(movement,root,throwCommand.First,throwCommand.After);
                    if(root.Int("PreparingThrow")!=0)Segment(lateThrow,root,throwPose.First,throwPose.After);
                }
                Call("MatchboxScript","Update",Bundle!.Child("MatchboxScript"));
            }
            if(!AimingBundle&&flying.Count==0&&flashes.Count==0&&!HasBundle)return null;
            string clip=ThrowClip();
            return new{
                active=AimingBundle,aim=root.Int("PreparingThrow")!=0,obvious=root.Int("Obvious")!=0,camera=ThrowView(pose),
                speed=ArcController.Num("ForwardMomentum"),gravity=ArcController.Num("GravityFactor"),radius=ThrowRadius(),
                clip,age=root.Int("Throwing")!=0?animation.Child(clip).Num("time"):root.Num("PrepareThrowTimer"),
                label=HasBundle?ActionLabel(Bundle!.Child("PromptScript")):"",
                held=PortableSmoke?ActionMeter(Bundle!.Child("PromptScript")).Num("fillAmount"):1f,
                flashes,shots=flying.Select(p=>new{id=p.Id,product=p.Game.Int("product"),pose=CabinetPose(p.Game.Child("transform")),
                    radius=p.Game.Child("SphereCollider").Num("m_Radius"),gravity=p.Game.Child("MatchScript").Num("GravityFactor"),
                    v=new[]{p.Velocity.X,p.Velocity.Y,p.Velocity.Z}})
            };
        }

        void AdvanceProjectile(Projectile p,float[] hits){
            var go=p.Game;
            var t=go.Child("transform");
            var m=go.Child("MatchScript");
            // Browser sweeps use this projectile's collider and gravity.
            // A negative time means the full interval was clear. Only the
            // headless path has no scene sweep and needs a nav floor test.
            float? impact=null;
            for(int j=0;j+1<hits.Length;j+=2)if(hits[j]==p.Id){impact=hits[j+1];break;}
            Call("MatchScript","Update",m);
            const float step=.02f;
            float radius=go.Child("SphereCollider").Num("m_Radius");
            p.Accumulator+=player.delta;
            while(p.Accumulator>=step){
                p.Accumulator-=step;p.Age+=step;
                var body=go.Child("Rigidbody");
                body["force"]=Vec(0,0,0);
                Call("MatchScript","FixedUpdate",m);
                p.Velocity+=V(body.Child("force"))*(step/body.Num("m_Mass"));
                if(body.Int("m_UseGravity")!=0)p.Velocity.Y-=9.81f*step;
                var offset=p.Velocity*step;
                bool collision=impact is >=0 and <=1;
                if(collision)offset*=impact!.Value;
                impact-=1;
                var start=V(t.Child("localPosition"));
                var at=start+offset;
                if(!impact.HasValue){
                    var nav=player.nav!;
                    float travel=new Vector2(offset.X,offset.Z).Length();
                    var sample=new Vector3(at.X,start.Y+travel,at.Z);
                    if(nav.FloorBelow(sample) is float floor&&at.Y-radius<=floor){
                        float above=Math.Max(0,start.Y-radius-(nav.FloorBelow(start)??floor));
                        float below=floor-(at.Y-radius);
                        at=start+offset*(above>0?above/(above+below):0);
                        collision=true;
                    }
                }
                t["localPosition"]=Point(at);
                if(collision){
                    var hit=new Slot{{"gameObject",new Slot{{"layer",0},{"name","School"}}}};
                    Call("MatchScript","OnCollisionEnter",m,hit);
                    if(impactWave is Slot listener){
                        var size=listener.Child("BoxCollider").Child("size");
                        player.QueueSound("GiggleScript",listener.Child("GiggleScript"),player.SoundData.GetProperty("giggle"),size);
                        impactWave=null;
                    }
                }
                if(collision||p.Age>3){flying.Remove(p);break;}
            }
        }

        object? ArcCall(string id,MethodReference fn,Slot? self,object?[] args){
            var a=args.ElementAtOrDefault(0);
            switch(id){
                case "YandereScript.StopAiming":ResetAim();return null;
                case "Input.GetMouseButton":return I(held.Contains("Aim"));
                case "Input.GetMouseButtonDown":return I(held.Contains("Fire")&&!previous.Contains("Fire"));
                case "LayerMask.op_Implicit":return a is Slot mask?mask.Int("m_Bits"):new Slot{{"m_Bits",a}};
                case "ParticleSystem.Play":case "ParticleSystem.Stop":case "AudioSource.PlayClipAtPoint":return null;
                case "Object.Instantiate" when args.Length==3&&Bundle is Slot pack:{
                    var pos=(Slot)args[1]!;
                    if(a==pack.Child("MatchboxScript").Read("Match")){
                        var go=LoadNodes(Supply(ProductIndex).GetProperty("shot"),true);
                        go["product"]=ProductIndex;
                        var t=go.Child("transform");
                        t["localPosition"]=pos;t["localRotation"]=args[2];
                        flying.Add(new(go,++lastProjectile));
                        return go;
                    }
                    if(a==root.Read("GiggleDisc")){
                        impactWave=player.SpawnSoundObject(a,pos,true);
                        impactWave.Child("BoxCollider");
                        return impactWave;
                    }
                    if(flying.Any(p=>p.Game.Child("MatchScript").Read("Flash")==a)){
                        flashes.Add([pos.Num("x"),pos.Num("y"),pos.Num("z")]);return SoundObject(pos);
                    }
                    break;
                }
                case "Rigidbody.AddRelativeForce" when flying.FirstOrDefault(p=>p.Game.Read("Rigidbody")==self) is Projectile shot:
                    shot.Velocity+=Vector3.Transform(V((Slot)a!),Orientation(shot.Game.Child("transform")));return null;
                case "Rigidbody.AddForce" when a is Slot force:self!["force"]=force;return null;
                case "Transform.Rotate" when args.Length==3&&a is float:
                    self!["localRotation"]=Quat(Q(self.Child("localRotation"))*
                                             Angles((float)a,(float)args[1]!, (float)args[2]!));
                    return null;
            }
            return unbound;
        }
    }
}
