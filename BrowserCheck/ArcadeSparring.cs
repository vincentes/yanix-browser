using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;
using Mono.Cecil;

sealed partial class Player
{
    ArcadeRuntime? sparring;
    string BeginSparring()
    {
        FinishDialogue();
        sparring=new ArcadeRuntime(this,data.GetProperty("sparring"));
        return JsonSerializer.Serialize(new{done=true,sparring=true});
    }

    public string SchoolSparring(string buttons,int frames)
    {
        if(scene!="SchoolScene"||arcade!=null||sparring==null)throw new InvalidOperationException(scene);
        var input=(key,horizontal,vertical,delta);
        try{
            arcade=sparring;
            return arcade.SparFrame(buttons,Math.Clamp(frames,1,180));
        }
        finally{
            arcade=null;(key,horizontal,vertical,delta)=input;
        }
    }

    sealed partial class ArcadeRuntime
    {
        Slot Combat=>Item("CombatMinigameScript");
        Slot SparWindow=>player.practice;
        Slot SparCamera=>Combat.Child("MainCamera");
        Slot Baton=>SparWindow.Child("Baton");
        readonly List<Slot> participants=[];
        readonly List<(Vector3 at,float born)> impacts=[];
        Slot? opponent;
        float fallSpeed;
        readonly Dictionary<Slot,(float start,float duration)> fading=[];

        static void CampusTransform(Slot t,Slot? parent,Slot position,Slot rotation)
        {
            t["transform"]=t;t["parent"]=parent;t["localPosition"]=position;
            t["localRotation"]=rotation;t["localScale"]=Vec(1,1,1);
        }
        static void CampusTransform(Slot t,Slot? parent,JsonElement record)
        {
            var q=record[2];
            CampusTransform(t,parent,Position(record[1]),Quat(new(q[0].GetSingle(),q[1].GetSingle(),q[2].GetSingle(),q[3].GetSingle())));
            t["localScale"]=Position(record[3]);
        }
        static void FromCampus(Slot t)
        {
            float yaw=t.Child("rotation").Num("yaw");
            CampusTransform(t,null,t.Child("position"),Quat(Quaternion.CreateFromAxisAngle(Vector3.UnitY,yaw)));
        }
        static float[] ToCampus(Slot t)
        {
            var pos=Matrix(t).Translation;
            var dir=Vector3.Transform(Vector3.UnitZ,Orientation(t));
            float yaw=MathF.Atan2(dir.X,dir.Z);
            t["position"]=Point(pos);t["rotation"]=Rotation(yaw);
            return [pos.X,pos.Y,pos.Z,yaw];
        }
        void SparActor(Slot actor,bool fighter)
        {
            var t=actor.Child("transform");
            FromCampus(t);
            var controller=actor.Child("MyController");
            controller["enabled"]=1;controller["transform"]=t;
            BindCampusMotion(actor,metadata.GetProperty("actors")[actor==root?0:actor.Int("Male")+1],fighter);
        }
        void BindCampusMotion(Slot actor,JsonElement record,bool sample)
        {
            var t=actor.Child("transform");
            var anim=actor.Child("CharacterAnimation");
            anim["enabled"]=1;anim.Child("gameObject")["active"]=1;
            var joints=new Dictionary<int,Slot>{{0,t}};
            Slot Joint(int id){
                if(!joints.TryGetValue(id,out var value))joints[id]=value=new Slot();
                return value;
            }
            foreach(var entry in record.GetProperty("anchors").EnumerateObject())
                joints[entry.Value.GetInt32()]=actor.Child(entry.Name);
            foreach(var node in record.GetProperty("joints").EnumerateObject())
                CampusTransform(Joint(int.Parse(node.Name)),Joint(node.Value[0].GetInt32()),node.Value);
            foreach(var clip in record.GetProperty("clips").EnumerateArray()){
                var state=anim.Child(clip[0].GetString()!);
                state["length"]=clip[1].GetSingle();state["wrapMode"]=clip[2].GetInt32();
                state["speed"]=1f;state["time"]=0f;
                if(sample)campusTracks[state]=Tracks(clip[3],Joint);
            }
            animations.Add(anim);
        }
        void PrepareSparring()
        {
            player.scale=1;
            foreach(var t in SparWindow.ArrayOf("SparSpot").Concat(SparWindow.ArrayOf("KneelSpot")).OfType<Slot>())FromCampus(t);
            int selected=SparWindow.Int("ClubID")-SparWindow.Int("Selected");
            var students=player.manager.ArrayOf("Students");
            opponent=(Slot)students[selected]!;
            SparActor(root,true);
            for(int id=46;id<=50;id++)if(students[id] is Slot actor){
                if(id!=46&&actor!=opponent&&actor.Int("ClubAttire")==0)continue;
                SparActor(actor,actor==opponent);
                participants.Add(actor);
            }
            var pivot=root.Child("RPGCamera").Child("cameraPivot");
            CampusTransform(pivot,root.Child("transform"),metadata.GetProperty("pivot"));
            CampusTransform(Combat.Child("CombatTarget"),root.Child("Hips"),metadata.GetProperty("target"));
            FromCampus(SparCamera);FromCampus(Combat.Child("Midpoint"));
            var body=Baton.Child("gameObject").Child("Rigidbody");
            Baton["MyRigidbody"]=body;
            var prop=Baton.Child("transform");FromCampus(prop);
            body["transform"]=prop;
            Call("CombatMinigameScript","Start",Combat);
        }
        void CameraAtDojo()
        {
            var pivot=root.Child("RPGCamera").Child("cameraPivot");
            var focus=Matrix(pivot).Translation;
            var offset=Vector3.Transform(new Vector3(0,.5f,-2f),Orientation(pivot));
            CampusTransform(SparCamera,null,Point(focus+offset),Quat(Look(-offset)));
            participants.RemoveAll(student=>student!=opponent&&student.Int("Routine")!=0);
            opponent!["DistanceToPlayer"]=Vector3.Distance(Matrix(root.Child("transform")).Translation,
                Matrix(opponent.Child("transform")).Translation);
        }
        void DropBaton()
        {
            var t=Baton.Child("transform");
            if(t.Read("parent")!=null||Baton.Child("MyRigidbody").Int("useGravity")==0)return;
            float dt=player.scale*player.delta;
            float floor=root.Child("transform").Child("localPosition").Num("y");
            var collider=metadata.GetProperty("collider");
            var center=V(Position(collider[0]));
            var half=V(Position(collider[1]))*.5f;
            var q=Orientation(t);
            var pos=Matrix(t).Translation+Vector3.Transform(center,q);
            fallSpeed-=9.81f*dt;
            pos.Y+=fallSpeed*dt;
            float Height(Quaternion rotation){
                var up=Vector3.Transform(Vector3.UnitY,Quaternion.Inverse(rotation));
                return Vector3.Dot(Vector3.Abs(up),half);
            }
            if(pos.Y<floor+Height(q)){
                var axis=Vector3.Transform(Vector3.UnitZ,q);
                axis.Y=0;
                q=Quaternion.Slerp(q,Look(axis),Math.Min(1,dt*10));
                pos.Y=floor+Height(q);
                fallSpeed=0;
            }
            t["localPosition"]=Point(pos-Vector3.Transform(center,q));
            SetRotation(t,q);
        }

        public string SparFrame(string buttons,int frames)
        {
            player.delta=1f/60;player.fuel=2500000;
            if(opponent==null)PrepareSparring();
            bool active=true;
            for(int i=0;i<frames&&active;i++){
                player.fuel=2500000;
                if(held.Count!=0)Input("");
                Input(i==0?buttons:"");
                time+=player.delta*player.scale;
                AdvanceMotion();SampleJoints();
                if(SparWindow.Int("FadeOut")!=0||SparWindow.Int("FadeIn")!=0){
                    bool before=SparWindow.Int("FadeOut")!=0;
                    Call("PracticeWindowScript","Update",SparWindow);
                    if(before&&SparWindow.Int("FadeIn")!=0)CameraAtDojo();
                    continue;
                }
                if(opponent!.Int("Threatened")!=0&&opponent.Int("enabled")!=0)
                    Call("StudentScript","UpdateAlarmed",opponent);
                if(Combat.Read("Delinquent")!=null)Call("CombatMinigameScript","Update",Combat);
                DropBaton();
                active=Combat.Int("Practice")!=0;
            }
            if(!active){
                player.sparring=null;player.scale=1;
                foreach(var member in participants){
                    var t=member.Child("transform");
                    var pose=ToCampus(t);
                    if(player.nav==null||!player.people.TryGetValue(member.Int("StudentID"),out var resident))continue;
                    resident.Position=Matrix(t).Translation;resident.Yaw=pose[3];
                    player.Destination(resident);
                }
            }
            impacts.RemoveAll(effect=>time-effect.born>1.5f);
            object Pose(Slot actor){
                var anim=actor.Child("CharacterAnimation");
                string clip=anim.Read("clip") as string??"";
                return new{id=actor.Int("StudentID"),attire=actor.Int("ClubAttire")!=0,position=ToCampus(actor.Child("transform")),
                    clip,age=anim.Child(clip).Num("time"),blend=anim.Num("blend")};
            }
            return JsonSerializer.Serialize(new{
                active,student=opponent!.Int("StudentID"),position=ToCampus(root.Child("transform")),hero=Pose(root),
                students=participants.Where(a=>a==opponent||a.Int("Distracted")!=0).Select(Pose),
                before=SparWindow.Int("FadeOut")!=0,fade=SparWindow.Child("Darkness").Child("color").Num("a"),
                camera=CabinetPose(SparCamera),baton=CabinetPose(Baton.Child("transform")),fov=metadata.GetProperty("fov"),
                effects=impacts.Select(e=>new[]{e.at.X,e.at.Y,e.at.Z,time-e.born})
            });
        }

        object? SparCall(string id,MethodReference fn,Slot? self,object?[] args)
        {
            var a=args.ElementAtOrDefault(0);
            switch(id){
                case "Animation.CrossFade" when a is string name&&self!.Read("clip") is string old&&name!=old:{
                    // The draw motion overlaps the first exchange for several
                    // frames. A fading AnimationState still advances in Unity.
                    var next=self.Child(name);
                    if(fading.Remove(next,out var oldFade)&&time-oldFade.start<oldFade.duration){
                        next["time"]=next.Num("time")+(time-oldFade.start)*next.Num("speed");
                        next["queuedTime"]=1;
                    }
                    fading[self.Child(old)]=(time,Convert.ToSingle(args.ElementAtOrDefault(1)??.3f));
                    break;
                }
                case "CharacterController.Move":{
                    var t=self!.Child("transform");
                    t["localPosition"]=Sum(t.Child("localPosition"),(Slot)a!);return 0;
                }
                case "Vector3.get_sqrMagnitude":return V(self!).LengthSquared();
                case "Vector4..ctor":
                    self!["x"]=a;self["y"]=args[1];self["z"]=args[2];self["w"]=args[3];return null;
                case "Color.op_Implicit":{
                    var v=(Slot)a!;
                    if(fn.ReturnType.Name=="Color")return new Slot{{"r",v.Num("x")},{"g",v.Num("y")},{"b",v.Num("z")},{"a",v.Num("w")}};
                    return new Slot{{"x",v.Num("r")},{"y",v.Num("g")},{"z",v.Num("b")},{"w",v.Num("a")}};
                }
                case "Vector4.Lerp":{
                    var start=(Slot)a!;var end=(Slot)args[1]!;var v=new Slot();
                    foreach(string axis in new[]{"x","y","z","w"})
                        v[axis]=start.Num(axis)+(end.Num(axis)-start.Num(axis))*Math.Clamp(Convert.ToSingle(args[2]),0f,1f);
                    return v;
                }
                case "Object.Instantiate" when a==Combat.Read("HitEffect"):
                    impacts.Add((V((Slot)args[1]!),time));return new Slot();
                case "Debug.DrawRay":return null;
                case "Physics.Raycast":
                    // The two sparring marks face one another on open dojo flooring.
                    return 0;
                case "Object.Instantiate" when a==opponent?.Read("AlarmDisc"):
                    return new Slot{{"AlarmDiscScript",new Slot()}};
            }
            return MotionCall(id,fn,self,args);
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolSparring(string buttons,int frames)=>live!.SchoolSparring(buttons,frames);
}
