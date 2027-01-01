using System.Numerics;

// The scripts choose inputs, trajectory strength, shutter targets and witness
// reactions. Supply only the engine objects and physics queries used by them.
sealed partial class Player
{
    sealed class Pebble(Slot game,Slot transform)
    {
        public readonly Slot Game=game;
        public readonly Slot Transform=transform;
        public Vector3 Velocity;
        public float Age;
    }
    readonly List<Pebble> thrown=[];
    float pebbleRadius,noiseRadius;

    void PrepareAim()
    {
        thrown.Clear();
        if(items.TryGetValue("NewArcScript",out var arc)){
            arc.Child("InputDevice")["Type"]=2;
            Run("NewArcScript","Start",arc);
        }
    }
    void StepAim()
    {
        if(scale<=0)return;
        if(items.TryGetValue("NewArcScript",out var arc)&&SideEnabled(arc)){
            Run("NewArcScript","Update",arc);
            Run("NewArcScript","LateUpdate",arc);
        }
        float dt=delta*scale;
        for(int i=thrown.Count-1;i>=0;i--){
            var stone=thrown[i];
            var p=PointOf(stone.Transform.Child("position"));
            stone.Age+=dt;
            Vector3 next=Flight(p,stone.Velocity,dt);
            float distance=BlockDistance(p,next,out var box,pebbleRadius,257);
            if(distance>0&&box!=null){
                var hit=p+Vector3.Normalize(next-p)*distance;
                stone.Transform["position"]=Values(hit);
                var collision=new Slot{{"gameObject",box.Collider.Read("gameObject")},{"collider",box.Collider}};
                Run("MatchScript","OnCollisionEnter",stone.Game.Child("MatchScript"),collision);
                thrown.RemoveAt(i);
            }else if(stone.Age>6)thrown.RemoveAt(i);
            else{
                stone.Velocity.Y-=9.81f*dt;
                stone.Transform["position"]=Values(next);
            }
        }
    }
    static Vector3 Flight(Vector3 from,Vector3 speed,float elapsed)
        =>from+speed*elapsed-Vector3.UnitY*(4.905f*elapsed*elapsed);
    Slot PebbleAt(Slot position)
    {
        var stone=new Slot();
        var tr=stone.Child("transform");
        tr["position"]=position;
        tr["gameObject"]=stone;
        var body=stone.Child("Rigidbody");
        body["gameObject"]=stone;
        var trigger=stone.Child("MatchScript");
        trigger["gameObject"]=stone;
        trigger["transform"]=tr;
        trigger["Pebble"]=1;
        trigger["Distraction"]=new Slot{{"soundArea",1}};
        trigger["Flash"]=new Slot();
        thrown.Add(new Pebble(stone,tr));
        return stone;
    }
    Slot DistractAt(Slot position)
    {
        var pulse=new Slot();
        var tr=pulse.Child("transform");
        tr["position"]=position;
        var sound=pulse.Child("DistractionScript");
        sound["transform"]=tr;
        sound["gameObject"]=pulse;
        foreach(var enemy in SideGroup("EvilPhotographerScript")){
            if(!SideEnabled(enemy))continue;
            Vector3 basePoint=WorldPart(enemy.Child("transform")).Position;
            var difference=PointOf(position)-basePoint;
            difference.Y-=Math.Clamp(difference.Y,0,1.65f);
            if(difference.Length()>noiseRadius)continue;
            var go=enemy.Child("gameObject");
            Run("DistractionScript","OnTriggerEnter",sound,new Slot{{"gameObject",go}});
        }
        return pulse;
    }
    object? AimBinding(string id,Slot? self,object?[] args)
    {
        var a=args.ElementAtOrDefault(0);
        var b=args.ElementAtOrDefault(1);
        // The held phone follows an animated hand in WebGL. Use the active
        // camera ray in the interpreter so the centre of the photo is the hit.
        if(scene=="RivalBakeryScene"&&id is "Transform.get_position" or "Transform.get_forward"&&
            StealthActor.Int("Aiming")!=0&&self==StealthActor.Child("Smartphone").Read("transform")){
            var eye=WorldPart(StealthActor.Child("FirstPersonCamera").Child("transform"));
            return Values(id=="Transform.get_position"?eye.Position:Vector3.Transform(Vector3.UnitZ,eye.Rotation));
        }
        switch(id){
            case "LayerMask.op_Implicit":
                return a is Slot mask?mask.Int("m_Bits"):new Slot{{"m_Bits",a}};
            case "ParticleSystem.get_main":case "ParticleSystem.get_collision":
                return self;
            case "Object.Instantiate" when scene=="AsylumScene"&&b is Slot p:
                if(a==StealthActor.Read("Pebble"))return PebbleAt(p);
                if(a is Slot prefab&&prefab.Int("soundArea")==1)return DistractAt(p);
                return new Slot();
            case "Rigidbody.AddRelativeForce" when a is Slot force:{
                var stone=thrown.Find(t=>t.Game==self?.Read("gameObject"));
                if(stone==null)return unbound;
                stone.Velocity=Vector3.Transform(PointOf(force),WorldPart(StealthActor.Child("transform")).Rotation);
                return null;
            }
            case "Ray..ctor" when self!=null:
                self["origin"]=a;self["direction"]=b;return null;
            case "Physics.Raycast" when scene=="RivalBakeryScene"&&a is Slot ray&&args.Length==3:{
                var from=PointOf(ray.Child("origin"));
                var direction=PointOf(ray.Child("direction"));
                var distance=BlockDistance(from,from+direction*Convert.ToSingle(args[2]),out var box,0,-1,true);
                if(distance<0||box==null)return 0;
                var hit=b as Slot??new Slot();
                hit["collider"]=box.Collider;
                hit["distance"]=distance;
                hit["point"]=Values(from+direction*distance);
                if(b is LocalAddress addr)addr.Values[addr.Index]=hit;
                return 1;
            }
            case "Component.CompareTag":case "Collider.CompareTag":return I(Equals(self?.Read("tag"),a));
        }
        return unbound;
    }
    void AimState(Slot state)
    {
        var hero=StealthActor;
        var rpg=hero.Child("RPGCamera");
        var view=hero.Read(hero.Int("Asylum")==1?"ShoulderCamera":"FirstPersonCamera") as Slot;
        bool sight=view!=null&&view.Int("active")!=0&&view.Read("Camera") is Slot;
        state["sight"]=sight;
        if(sight){
            var lens=view!.Child("Camera");
            state["view"]=Basis(lens.Child("transform"));
            state["fov"]=lens.Num("fieldOfView");
        }
        float near=rpg.Num("firstPersonThreshold"),far=rpg.Num("characterFadeThreshold");
        float fade=SideEnabled(rpg)&&far>near?Math.Clamp((rpg.Num("distance")-near)/(far-near),0,1):1;
        state["bodyAlpha"]=hero.Int("Aiming")!=0||IsMap?0:fade;
        if(thrown.Count>0)state["stones"]=thrown.Select(p=>Coords(p.Transform.Child("position"))).ToArray();
        if(hero.Int("PreparingThrow")==0||!items.TryGetValue("NewArcScript",out var arc))return;
        var muzzle=WorldPart(hero.Child("Arc").Child("transform")).Position;
        var speed=Vector3.Transform(Vector3.UnitZ,WorldPart(hero.Child("transform")).Rotation)*arc.Num("ForwardMomentum");
        var points=new List<float[]>();
        Vector3 pos=muzzle;
        for(int n=1;n<=65;n++){
            var next=Flight(muzzle,speed,n*.04f);
            if(BlockDistance(pos,next,out _,pebbleRadius,257)>=0)break;
            points.Add([next.X,next.Y,next.Z]);
            pos=next;
        }
        state["trajectory"]=points;
    }
}
