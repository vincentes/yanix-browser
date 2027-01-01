using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    ArcadeRuntime? augmented;

    void SwitchAugmented()
    {
        if(root.Int("Aiming")==0||root.Child("Inventory").Int("RivalPhone")!=0)return;
        if(augmented==null||!augmented.SameCampus())PrepareAugmented();
        if(augmented==null)return;
        // Execute the camera control branch inside the installed UpdateMovement.
        var method=module.GetType("YandereScript").Methods.Single(m=>m.Name=="UpdateMovement");
        var code=method.Body.Instructions;
        var toggle=code.First(i=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference{Name:"AR"});
        var begin=code.Last(i=>i.Offset<toggle.Offset&&i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference{Name:"Selfie"}).Previous;
        var old=stopAt;
        stopAt=(Instruction)begin.Next.Next.Operand;
        key="LB";
        try{Execute(method,root,[],begin);}
        finally{stopAt=old;key="";}
    }

    void PrepareAugmented()
    {
        augmented=null;
        if(manager.Int("Eighties")!=0)return;
        augmented=new ArcadeRuntime(this,data.GetProperty("augmented"));
        try{
            arcade=augmented;fuel=1500000;
            augmented.PlaceEnemy();
        }finally{arcade=null;}
    }
    void AdvanceAugmented(float seconds)
    {
        if(augmented==null||arcade!=null||seconds<=0||!augmented.SameCampus())return;
        var prior=(delta,scale,key);
        try{
            arcade=augmented;
            key="";scale=1;
            augmented.StepAugmented(seconds);
        }
        finally{arcade=null;(delta,scale,key)=prior;}
    }
    public string SchoolAugmented(string view,bool fire)
    {
        if(scene!="SchoolScene"||arcade!=null||augmented==null||!augmented.SameCampus()||
           root.Int("AR")==0||root.Int("Aiming")==0||root.Int("Selfie")!=0)return "null";
        var eye=JsonSerializer.Deserialize<float[]>(view);
        if(eye is not {Length:7}||!eye.All(float.IsFinite))throw new ArgumentException("Invalid camera");
        var prior=(key,horizontal,vertical,delta);
        try{
            arcade=augmented;fuel=1500000;delta=1f/60;
            return augmented.AugmentedView(eye,fire);
        }
        finally{
            arcade=null;(key,horizontal,vertical,delta)=prior;
        }
    }

    sealed partial class ArcadeRuntime
    {
        Slot Target=>Item("MiyukiEnemyScript");
        Slot TargetBody=>Target.Child("Enemy");
        Slot Launcher=>Local(metadata.GetProperty("launcher").GetInt32());
        Slot PhoneCamera=>root.Child("Smartphone").Child("transform");
        // The pause menu calls StopAiming even if the phone is closed.
        // Its camera is always a child of the phone object in the school scene.
        readonly Slot phoneMount=new();
        readonly Slot pupil=new();
        readonly List<Slot> stations=[];
        readonly Dictionary<int,Slot> shooters=[];
        readonly List<Resident> players=[];
        readonly List<AugmentedEffect> shots=[];
        sealed record AugmentedEffect(string Type,Slot Game,float Born,float Until,int Serial);
        Vector3 speed,center;
        float radius,capsuleHalf,elapsed;
        bool relative;
        int serial,spot;
        MethodDefinition? studentRoutine;
        Instruction? studentStart,studentStop;

        public void PlaceEnemy()
        {
            campusPlayer=root;
            var origin=Target.Child("transform");
            FromCampus(origin);FromCampus(PhoneCamera);
            CampusTransform(phoneMount,null,Vec(0,0,0),Quat(Quaternion.Identity));
            phoneMount["gameObject"]=root.Child("HandCamera").Child("gameObject");
            PhoneCamera["parent"]=phoneMount;
            origin["gameObject"]=Target.Child("gameObject");
            Target.Child("gameObject")["active"]=1;
            var t=Launcher.Child("transform");
            CampusTransform(t,PhoneCamera,metadata.GetProperty("player"));
            CampusTransform(Launcher.Child("BulletSpawnPoint"),t,metadata.GetProperty("tip"));
            var body=Launcher.Child("Enemy");
            TargetBody["transform"]=body;TargetBody["active"]=1;
            CampusTransform(body,origin,metadata.GetProperty("body"));
            pupil["cameraToLookAt"]=root.Child("Smartphone");
            CampusTransform(pupil.Child("transform"),body,metadata.GetProperty("eye"));
            var anchor=new Slot();
            CampusTransform(anchor,null,Vec(0,0,0),Quat(Quaternion.Identity));
            int i=0;
            foreach(var spawn in Target.ArrayOf("SpawnPoints").OfType<Slot>())
                CampusTransform(spawn,anchor,metadata.GetProperty("spawn")[i++]);
            i=0;
            foreach(var station in player.manager.ArrayOf("MiyukiSpots").OfType<Slot>()){
                CampusTransform(station,origin,metadata.GetProperty("spots")[i++]);
                stations.Add(station);
            }
            var shape=metadata.GetProperty("capsule");
            var bullet=metadata.GetProperty("art").GetProperty("bullet");
            center=V(Position(shape[0]));
            capsuleHalf=Math.Max(0,shape[2].GetSingle()/2-shape[1].GetSingle());
            radius=shape[1].GetSingle()+bullet.GetProperty("size").GetSingle();
            speed=V(Position(bullet.GetProperty("speed")));relative=bullet.GetProperty("local").GetBoolean();
            Call("MiyukiEnemyScript","Start",Target);
            Call("ARMiyukiScript","Start",Launcher);
            PlaceStations();
        }

        static bool PlayingOnPhone(Resident person)
        {
            var actor=person.Script;
            return !person.Finished&&!person.Paused&&person.Current.Action=="Miyuki"&&
                actor.Int("Routine")!=0&&actor.Int("Following")==0&&actor.Int("Talking")==0&&
                actor.Int("Distracted")==0&&actor.Int("TargetedForDistraction")==0;
        }
        void PlaceStations()
        {
            spot=Target.Int("ID");
            foreach(var station in stations)ToCampus(station);
            foreach(var person in player.order){
                if(PlayingOnPhone(person)&&person.Destination!=null&&stations.Contains(person.Destination))
                    player.Destination(person);
            }
        }
        void StudentTurn(Resident person)
        {
            var actor=person.Script;
            FromCampus(actor.Child("transform"));
            if(!shooters.ContainsKey(person.Id)){
                var record=metadata.GetProperty("actors")[actor.Int("Male")];
                var game=actor.Child("Miyuki");
                actor["Clock"]=player.schoolClock;
                game["MyStudent"]=actor;game["Student"]=1;game["Bullet"]=Launcher.Read("Bullet");
                game["Enemy"]=Launcher.Read("Enemy");
                actor["launcher"]=game.Child("transform");
                BindCampusMotion(actor,record,true);
                CampusTransform(game.Child("BulletSpawnPoint"),game.Child("transform"),record.GetProperty("tip"));
                Call("ARMiyukiScript","Start",game);
                shooters[person.Id]=game;
            }
            if(studentRoutine==null){
                studentRoutine=Method("StudentScript","UpdateRoutine")!;
                var code=studentRoutine.Body.Instructions;
                var enemy=code.Single(i=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference{Name:"MiyukiEnemy"});
                studentStart=enemy.Previous.Previous;
                var shot=code.Single(i=>i.Operand is MethodReference{Name:"Shoot",DeclaringType.Name:"ARMiyukiScript"});
                studentStop=(Instruction)shot.Next.Operand;
            }
            var old=player.stopAt;
            player.stopAt=studentStop;
            try{player.Execute(studentRoutine,actor,[],studentStart);}
            finally{player.stopAt=old;}
        }

        public void StepAugmented(float seconds)
        {
            players.Clear();
            foreach(var person in player.order)
                if(person.Arrived&&PlayingOnPhone(person))players.Add(person);
            if(players.Count==0&&shots.Count==0&&TargetBody.Int("active")!=0&&
               (root.Int("Aiming")==0||root.Int("AR")==0))return;
            elapsed+=seconds;
            const float step=1f/30;
            player.delta=step;
            while(elapsed>=step){
                player.fuel=1500000;
                time+=step;elapsed-=step;
                AdvanceMotion();SampleJoints();
                foreach(var actor in players)StudentTurn(actor);
                Call("MiyukiEnemyScript","Update",Target);
                if(spot!=Target.Int("ID")&&TargetBody.Int("active")!=0)PlaceStations();
                int count=shots.Count;
                for(int i=0;i<count;i++){
                    var shot=shots[i];
                    if(shot.Type!="bullet"||time>=shot.Until)continue;
                    var t=shot.Game.Child("transform");
                    var movement=relative?Vector3.Transform(speed,Orientation(t)):speed;
                    var pos=V(t.Child("localPosition"))+movement*step;
                    t["localPosition"]=Point(pos);
                    var diff=pos-(Matrix(Target.Child("transform")).Translation+center);
                    diff.Y-=Math.Clamp(diff.Y,-capsuleHalf,capsuleHalf);
                    if(diff.LengthSquared()<=radius*radius)
                        Call("MiyukiEnemyScript","OnTriggerEnter",Target,shot.Game.Child("SphereCollider"));
                }
                shots.RemoveAll(s=>s.Game.Int("destroyed")!=0||time>=s.Until);
            }
        }

        static float[] AugmentedPose(Slot t)
        {
            Matrix4x4.Decompose(Matrix(t),out var size,out var q,out var p);
            return [p.X,p.Y,p.Z,q.X,q.Y,q.Z,q.W,size.X,size.Y,size.Z];
        }
        public string AugmentedView(float[] camera,bool fire)
        {
            CampusTransform(PhoneCamera,phoneMount,Vec(camera[0],camera[1],camera[2]),
                Quat(new(camera[3],camera[4],camera[5],camera[6])));
            if(held.Count!=0)Input("");
            Input(fire?"X":"");
            Call("ARMiyukiScript","Update",Launcher);
            Call("LookAtCamera","Update",pupil);
            return JsonSerializer.Serialize(new{
                hero=AugmentedPose(Launcher.Child("transform")),
                others=players.Where(a=>shooters.ContainsKey(a.Id)).Select(a=>AugmentedPose(shooters[a.Id].Child("transform"))),
                active=TargetBody.Int("active")!=0,body=AugmentedPose(TargetBody.Child("transform")),
                eye=AugmentedPose(pupil.Child("transform")),
                effects=shots.Select(s=>new{type=s.Type,serial=s.Serial,p=AugmentedPose(s.Game.Child("transform")),age=time-s.Born})
            });
        }
        object? AugmentedCall(string id,MethodReference fn,Slot? self,object?[] args)
        {
            var a=args.ElementAtOrDefault(0);
            switch(id){
                case "Object.Instantiate" when a!=null:{
                    string type=a==Launcher.Read("Bullet")?"bullet":a==Target.Read("DeathEffect")?"burst":
                        a==Target.Read("HitEffect")?"hit":"";
                    if(type=="")return unbound;
                    var row=metadata.GetProperty("art").GetProperty(type);
                    var game=new Slot{{"active",1}};
                    var t=game.Child("transform");
                    CampusTransform(t,null,(Slot)args[1]!,(Slot)args[2]!);
                    if(type=="bullet"){
                        game["tag"]=row.GetProperty("tag").GetString();
                        var trigger=game.Child("SphereCollider");
                        trigger["transform"]=t;trigger["gameObject"]=game;
                    }
                    shots.Add(new(type,game,time,time+row.GetProperty("duration").GetSingle(),++serial));
                    return game;
                }
                case "Object.Destroy" when a is Slot item:item["destroyed"]=1;return null;
            }
            return MotionCall(id,fn,self,args);
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolAugmented(string view,bool fire)=>live!.SchoolAugmented(view,fire);
}
