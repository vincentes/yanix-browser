using Mono.Cecil;
using System.Numerics;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        public bool IsHNS=>level==62;
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<Slot,TypeDefinition> gameTypes=new();
        readonly Dictionary<string,int> namesByHash=[];
        readonly Dictionary<int,string> hashesByName=[];
        int Hash(string name)
        {
            if(namesByHash.TryGetValue(name,out var id))return id;
            id=namesByHash.Count+1;
            namesByHash.Add(name,id);hashesByName.Add(id,name);return id;
        }
        public bool Matches(object? item,TypeReference target)
        {
            if(item==null)return false;
            if(target.FullName=="System.Object")return true;
            if(item is not Slot value)return target.Name switch{
                "String"=>item is string,"Single"=>item is float,"Int32"=>item is int,_=>false
            };
            if(value.ContainsKey(target.Name))return true;
            if(!gameTypes.TryGetValue(value,out var type))return false;
            for(TypeReference? p=type;p!=null;p=(p as TypeDefinition)?.BaseType)
                if(p.FullName==target.FullName)return true;
            return false;
        }
        void AddHns(string name,Slot component)
        {
            var type=player.module.GetType("HNS."+name);
            if(type==null||type.IsValueType||type.BaseType==null)return;
            gameTypes.AddOrUpdate(component,type);
            behaviours.Add(new(type.FullName,component));
        }
        void Construct(Behaviour component)
        {
            // Serialized fields override the constructor. Retain the initial
            // private class state and native engine references on the same slot.
            if(Method(component.Type,".ctor") is not {} ctor)return;
            var target=component.Value;
            var saved=target.ToArray();
            player.Execute(ctor,target,[]);
            foreach(var (key,value) in saved)target[key]=value;
            foreach(var field in ctor.DeclaringType.Fields)
                if(field.FieldType.Name=="List`1"&&target.Read(field.Name) is object?[] a)
                    target[field.Name]=new Slot{{"values",a.ToList()}};
        }
        void BeginHns()
        {
            foreach(var type in player.module.GetTypes().Where(t=>t.FullName.StartsWith("HNS."))){
                player.statics.Remove(type.FullName);player.initialized.Remove(type.FullName);
            }
            foreach(var entry in metadata.GetProperty("profiles").EnumerateObject()){
                var target=player.Node(library,long.Parse(entry.Name));
                foreach(var field in entry.Value.GetProperty("fields").EnumerateObject())
                    target[field.Name]=player.Decode(field.Value);
                var type=player.module.GetType("HNS."+entry.Value.GetProperty("type").GetString());
                gameTypes.AddOrUpdate(target,type);
            }
            foreach(var (prefab,records) in prefabs){
                var row=records[0];
                var t=player.Node(library,row.GetProperty("t").GetInt32());
                t["localPosition"]=Position(row.GetProperty("p"));t["localScale"]=Position(row.GetProperty("s"));
                var q=row.GetProperty("r");
                t["localRotation"]=Quat(new Quaternion(V(Position(q)),q[3].GetSingle()));
                prefab["transform"]=t["transform"]=t;prefab["gameObject"]=t["gameObject"]=prefab;
                prefab["name"]=row.GetProperty("name").GetString();
                foreach(var info in row.GetProperty("components").EnumerateArray()){
                    var component=player.Node(library,info[0].GetInt32());
                    string name=info[1].GetString()!;
                    component["gameObject"]=prefab;component["transform"]=t;component["type"]=name;
                    prefab[name]=component;
                }
            }
            foreach(var obj in behaviours.ToArray())Construct(obj);
            foreach(var timeline in metadata.GetProperty("timelines").EnumerateObject()){
                var director=Local(long.Parse(timeline.Name));
                director["duration"]=timeline.Value.GetProperty("duration").GetSingle();
                director["tracks"]=timeline.Value.GetProperty("tracks");
            }
            mainCamera=root.Child("MyCamera");baseFieldOfView=mainCamera.Num("fieldOfView");
        }
        void SpawnHns(Slot go,int firstBehaviour,int firstAnimation)
        {
            var batch=behaviours.Skip(firstBehaviour).ToArray();
            foreach(var obj in batch)Construct(obj);
            foreach(var obj in batch)if(Live(obj.Value.Child("gameObject")))Lifecycle(obj,"Awake");
            foreach(var obj in batch)if(Enabled(obj.Value))Lifecycle(obj,"OnEnable");
            LinkClones(firstAnimation);
        }
        int hnsFrames;
        Vector3 shake;
        float shakeTime,shakeDuration;
        void BeforeHns()
        {
            hnsFrames++;
            AdvanceDirectors();
        }
        void AfterHns()
        {
            FollowRig();
        }
        object? HnsBind(string id,MethodReference fn,object? target,object?[] args)
        {
            var self=target as Slot;
            var a=args.ElementAtOrDefault(0);var b=args.ElementAtOrDefault(1);
            if(fn.DeclaringType is TypeDefinition type&&type.FullName.StartsWith("HNS.")){
                if(id is "InputManager.get_IsUsingKeyboardMouse")return 1;
                if(id is "InputManager.get_CurrentDevice" or "InputManager.get_IsUsingGamepad" or "InputManager.get_IsXboxController" or "InputManager.get_IsPlayStationController")return 0;
                if(id.StartsWith("Rumble.")&&fn.Name!="OnEnable"&&fn.Name!=".ctor")return null;
                if(self!=null&&fn.Name==".ctor")gameTypes.TryAdd(self,type);
                if(self!=null&&gameTypes.TryGetValue(self,out var concrete)&&concrete!=type&&
                    fn is MethodDefinition {IsVirtual:true}&&Method(concrete.FullName,fn.Name,args.Length) is {} method&&method.DeclaringType!=type)
                    return player.Execute(method,self,args);
            }
            var number=NumericCall(id,self,args);
            if(number!=unbound)return number;
            var collection=CollectionCall(id,fn,target,args);
            if(collection!=unbound)return collection;
            if(id.StartsWith("Animator.")&&self!=null)return AnimatorCall(id,self,args);
            if(id.StartsWith("PlayableDirector."))return DirectorCall(id,self!,args);
            switch(id){
                case "Object..ctor":case "MonoBehaviour..ctor":case "ScriptableObject..ctor":return null;
                case "Object.Instantiate" when a is Slot source&&source.Read("gameObject") is Slot prefab&&prefabs.TryGetValue(prefab,out var rows):{
                    int firstAnim=animations.Count,firstBehaviour=behaviours.Count;
                    var go=LoadNodes(rows,true);var t=go.Child("transform");
                    if(b is Slot parent&&parent.ContainsKey("localPosition"))
                        Reparent(t,parent,args.Length>2&&Truth(args[2]));
                    else if(b is Slot pos&&args.ElementAtOrDefault(2) is Slot rotation){
                        t["localPosition"]=pos;t["localRotation"]=rotation;
                        if(args.ElementAtOrDefault(3) is Slot root)Reparent(t,root,true);
                    }
                    SpawnHns(go,firstBehaviour,firstAnim);
                    return source==prefab?go:source==prefab.Read("transform")?t:go.Read((string)source["type"]!);
                }
                case "Object.GetType" when self!=null&&gameTypes.TryGetValue(self,out var cls):return cls;
                case "Component.GetComponents":case "GameObject.GetComponents":{
                    if(fn is not GenericInstanceMethod gen)return unbound;
                    var go=self!.Child("gameObject");
                    return behaviours.Where(b=>b.Value.Read("gameObject")==go&&Matches(b.Value,gen.GenericArguments[0]))
                        .Select(b=>(object?)b.Value).ToArray();
                }
                case "Object.op_Implicit":return I(!Missing(a));
                case "Object.op_Equality":case "Object.op_Inequality":
                    return I((a==b||Missing(a)&&Missing(b))==(id=="Object.op_Equality"));
                case "Input.GetMouseButton":case "Input.GetMouseButtonDown":case "Input.GetMouseButtonUp":
                    return Pressed(id,I(a)==0?"Attack":"Lock");
                case "Input.GetKey":case "Input.GetKeyUp":case "Input.GetKeyDown" when a is int:
                    return Pressed(id,a is 113?"q":a is int value&&value>=48&&value<=57?((char)value).ToString():a);
                case "AnimationCurve.EaseInOut":
                    return new Slot{{"m_Curve",new object?[]{
                        new Slot{{"time",a},{"value",b}},new Slot{{"time",args[2]},{"value",args[3]}}
                    }}};
                case "AnimationCurve.Evaluate":return Evaluate(self!,Convert.ToSingle(a));
                case "GameObject.CreatePrimitive":return Sphere();
                case "Delegate.Combine":return b??a;
                case "Delegate.Remove":return a==b?null:a;
                case "CameraStateMachine.GetState" when fn is GenericInstanceMethod state:
                    return Table(self!.Child("stateCache")).GetValueOrDefault(state.GenericArguments[0]);
                case "CameraStateMachine.IsInState" when fn is GenericInstanceMethod state:
                    return I(Matches(self!.Read("<CurrentState>k__BackingField"),state.GenericArguments[0]));
                case "Color.Lerp":{
                    var start=(Slot)a!;var end=(Slot)b!;var t=Math.Clamp(Convert.ToSingle(args[2]),0,1);
                    var color=new Slot();
                    foreach(string k in new[]{"r","g","b","a"})color[k]=start.Num(k)+(end.Num(k)-start.Num(k))*t;
                    return color;
                }
                case "Time.get_frameCount":return hnsFrames;
                case "Vector2.get_zero":return Vec(0,0,0);
                case "Vector2.get_one":return Vec(1,1,0);
                case "Transform.SetPositionAndRotation":
                    self!["localPosition"]=Point(LocalPosition(self,V((Slot)a!)));SetRotation(self,Q((Slot)b!));return null;
                case "Transform.SetLocalPositionAndRotation":
                    self!["localPosition"]=a;self["localRotation"]=b;return null;
                case "LayerMask.op_Implicit":return a is Slot mask?mask.Int("m_Bits"):new Slot{{"m_Bits",a}};
                case "Color.op_Multiply":{
                    var c=(Slot)a!;float scale=Convert.ToSingle(b);
                    return new Slot{{"r",c.Num("r")*scale},{"g",c.Num("g")*scale},{"b",c.Num("b")*scale},{"a",c.Num("a")*scale}};
                }
                case "Component.GetComponentsInChildren":case "GameObject.GetComponentsInChildren":{
                    if(fn is not GenericInstanceMethod g)return unbound;
                    string typeName=g.GenericArguments[0].Name;
                    return Descendants(self!.Child("transform")).Where(t=>Truth(a)||Live(t.Child("gameObject")))
                        .Select(t=>t.Read(typeName)).Where(v=>v!=null).ToArray();
                }
                case "Component.GetComponentInParent":case "GameObject.GetComponentInParent":{
                    if(fn is not GenericInstanceMethod g)return unbound;
                    for(var t=self!.Child("transform");t!=null;t=t.Read("parent") as Slot)
                        if(t.Read(g.GenericArguments[0].Name) is Slot part)return part;
                    return null;
                }
                case "ParticleSystem.get_main":{
                    var main=self!.Child("main");
                    main["duration"]=self.Num("duration")-self.Num("lifetime");
                    main.Child("startLifetime")["constantMax"]=self.Num("lifetime");
                    if(!main.ContainsKey("startColor"))
                        main.Child("startColor")["color"]=new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",1f}};
                    return main;
                }
                case "MinMaxGradient..ctor":self!["color"]=a;return null;
                case "Renderer.SetMaterials":self!["materials"]=Sequence(a).ToArray();return null;
                case "Material.SetFloat":self![(string)a!]=b;return null;
                case "Material.GetFloat":return self!.Num((string)a!);
                case "Random.get_value":return Random.Shared.NextSingle();
                case "Random.get_insideUnitCircle":{
                    float r=MathF.Sqrt(Random.Shared.NextSingle());
                    float theta=2*MathF.PI*Random.Shared.NextSingle();
                    return Vec(MathF.Cos(theta)*r,MathF.Sin(theta)*r,0);
                }
                case "Physics.SphereCast":
                    return SphereCast(V((Slot)a!),Convert.ToSingle(b),V((Slot)args[2]!),
                        (Slot)args[3]!,Convert.ToSingle(args[4]),I(args[5]));
                case "LineRenderer.SetPosition":self![I(a)==0?"from":"to"]=b;return null;
                case "Physics.IgnoreCollision":
                    ((Slot)b!)["ignoredPlayer"]=args.Length<3||Truth(args[2])?a:null;return null;
                case "Physics.OverlapSphere":return OverlapSphere(V((Slot)a!),Convert.ToSingle(b),args.Length>2?I(args[2]):-1);
                case "Collider.ClosestPoint":return Point(Nearest(self!,V((Slot)a!)));
                case "Transform.InverseTransformDirection":
                    return Point(Vector3.Transform(V((Slot)a!),Quaternion.Inverse(Orientation(self!))));
                case "Transform.TransformPoint":return Point(Vector3.Transform(V((Slot)a!),Matrix(self!)));
                case "Transform.InverseTransformPoint":
                    Matrix4x4.Invert(Matrix(self!),out var inv);return Point(Vector3.Transform(V((Slot)a!),inv));
                case "MaterialPropertyBlock..ctor":return null;
                case "Shader.PropertyToID":return Hash((string)a!);
                case "Material.HasProperty":return I(StateName(a)=="_Color");
                case "Material.GetColor":return StateName(a)=="_Color"?self!.Child("color"):self!.Child(StateName(a));
                case "MaterialPropertyBlock.SetColor":case "MaterialPropertyBlock.SetFloat":self![StateName(a)]=b;return null;
                case "Renderer.SetPropertyBlock":self!["block"]=a;return null;
                case "MinMaxGradient.op_Implicit":return new Slot{{"color",a}};
                case "Object.FindObjectsByType" when fn is GenericInstanceMethod find:
                    return behaviours.Where(b=>Matches(b.Value,find.GenericArguments[0])&&(Truth(a)||Live(b.Value.Child("gameObject"))))
                        .Select(b=>(object?)b.Value).ToArray();
                case "Mathf.Asin":return MathF.Asin(Convert.ToSingle(a));
                case "Mathf.Acos":return MathF.Acos(Convert.ToSingle(a));
                case "Camera.WorldToScreenPoint":case "Camera.WorldToViewportPoint":{
                    var t=self!.Child("transform");
                    var v=Vector3.Transform(V((Slot)a!)-Matrix(t).Translation,Quaternion.Inverse(Orientation(t)));
                    float width=id.EndsWith("ViewportPoint")?1:1280,height=id.EndsWith("ViewportPoint")?1:720;
                    float half=self.Num("orthographicSize");
                    if(half<=0)half=(Math.Abs(v.Z)<.00001f?.00001f:v.Z)*MathF.Tan(self.Num("fieldOfView")*Deg*.5f);
                    return Vec(width*(.5f+v.X*.5f/half/self.Num("aspect")),height*(.5f+v.Y*.5f/half),v.Z);
                }
                case "Camera.get_pixelRect":return new Slot{{"width",1280f},{"height",720f},{"x",0f},{"y",0f}};
                case "Camera.get_pixelWidth":return 1280;
                case "Camera.get_pixelHeight":return 720;
                case "Mathf.Atan2":return MathF.Atan2(Convert.ToSingle(a),Convert.ToSingle(b));
                case "Physics.Raycast" when args.ElementAtOrDefault(2) is Slot hit:{
                    var point=V((Slot)a!);
                    return Linecast(point,point+Vector3.Normalize(V((Slot)b!))*Convert.ToSingle(args[3]),
                        hit,args.ElementAtOrDefault(4));
                }
                case "Nullable`1..ctor":self!["Value"]=a;return null;
                case "Nullable`1.get_HasValue":return I(self!.ContainsKey("Value"));
                case "Nullable`1.get_Value":case "Nullable`1.GetValueOrDefault":return self!.Read("Value")??a??0f;
                case "CinemachineImpulseSource.GenerateImpulse":
                    shake=V(self!.Child("DefaultVelocity"))*Convert.ToSingle(a??1f);
                    shakeDuration=self.Child("ImpulseDefinition").Num("ImpulseDuration");shakeTime=time;
                    return null;
                case "GameObject..ctor":{
                    var t=new Slot{{"gameObject",self},{"children",Array.Empty<object?>()},
                        {"localPosition",Vec(0,0,0)},{"localScale",Vec(1,1,1)},{"localRotation",Quat(Quaternion.Identity)}};
                    self!["name"]=a;self["active"]=1;self["gameObject"]=self;self["transform"]=t;t["transform"]=t;
                    return null;
                }
                case "GameObject.AddComponent" when fn is GenericInstanceMethod add:{
                    string name=add.GenericArguments[0].Name;
                    var component=self!.Child(name);
                    component["gameObject"]=self;component["transform"]=self["transform"];component["enabled"]=1;
                    int before=behaviours.Count;
                    AddHns(name,component);
                    if(behaviours.Count>before){
                        var obj=behaviours[before];Construct(obj);
                        if(Live(self)){Lifecycle(obj,"Awake");Lifecycle(obj,"OnEnable");}
                    }
                    return component;
                }
                case "Animator.StringToHash":return Hash((string)a!);

                case "Mathf.Min" when a is int&&b is int:return Math.Min(I(a),I(b));
                case "Mathf.Max" when a is int&&b is int:return Math.Max(I(a),I(b));
                case "Mathf.Max":return MathF.Max(Convert.ToSingle(a),Convert.ToSingle(b));
                case "Mathf.Min":return MathF.Min(Convert.ToSingle(a),Convert.ToSingle(b));
                case "Time.get_unscaledDeltaTime":return player.delta;
                case "Time.get_unscaledTime":return hnsFrames*player.delta;
                case "Time.get_timeSinceLevelLoad":return time;
                case "Debug.LogWarning":case "Debug.LogError":return null;
            }
            return unbound;
        }
        readonly record struct HitShape(Slot Part,Matrix4x4 World,Matrix4x4 Inverse);
        readonly List<HitShape> hnsColliders=[];
        int collisionFrame=-1;
        static Vector3 Nearest(Slot part,Vector3 point){
            var m=Matrix(part.Child("transform"));
            if(!Matrix4x4.Invert(m,out var inv))return m.Translation;
            return Nearest(part,point,m,inv);
        }
        static Vector3 Nearest(Slot part,Vector3 point,Matrix4x4 m,Matrix4x4 inv)
        {
            var center=V(part.Child("center"));
            var p=Vector3.Transform(point,inv)-center;
            if(part.Read("size") is Slot size){
                var half=V(size)*.5f;
                return Vector3.Transform(center+Vector3.Clamp(p,-half,half),m);
            }
            float radius=part.Num("radius"),extent=Math.Max(0,part.Num("height")*.5f-radius);
            int axis=part.Read("axis") is int n?n:1;
            var near=Vector3.Zero;
            near[axis]=Math.Clamp(p[axis],-extent,extent);
            var offset=p-near;
            if(offset.LengthSquared()<=radius*radius)return point;
            return Vector3.Transform(center+near+Vector3.Normalize(offset)*radius,m);
        }
        object?[] OverlapSphere(Vector3 center,float radius,int mask){
            // The whip asks about each link in the same pose. Factor out
            // the hierarchy traversal and matrix inversion for the whole sweep.
            if(collisionFrame!=hnsFrames){
                hnsColliders.Clear();collisionFrame=hnsFrames;
                foreach(var part in boxes.Concat(capsules).Concat(characters)){
                    if(!Enabled(part))continue;
                    var m=Matrix(part.Child("transform"));
                    if(Matrix4x4.Invert(m,out var inv))hnsColliders.Add(new(part,m,inv));
                }
            }
            List<object?> hits=[];
            foreach(var (part,m,inv) in hnsColliders){
                if((mask&(1<<part.Child("gameObject").Int("layer")))==0)continue;
                if(Vector3.DistanceSquared(center,Nearest(part,center,m,inv))<=radius*radius)hits.Add(part);
            }
            return hits.ToArray();
        }
        static Slot Sphere()
        {
            var go=new Slot{{"active",1},{"name","Sphere"}};
            var t=new Slot{{"transform",null},{"gameObject",go},{"children",Array.Empty<object?>()},
                {"localPosition",Vec(0,0,0)},{"localScale",Vec(1,1,1)},{"localRotation",Quat(Quaternion.Identity)}};
            go["transform"]=t;t["transform"]=t;go["gameObject"]=go;
            go["MeshRenderer"]=new Slot{{"transform",t},{"gameObject",go},{"enabled",1}};
            go["SphereCollider"]=new Slot{{"transform",t},{"gameObject",go},{"enabled",1}};
            return go;
        }
        static float Evaluate(Slot curve,float time)
        {
            Slot? prev=null;
            foreach(var next in curve.ArrayOf("m_Curve").OfType<Slot>()){
                if(time<=next.Num("time")){
                    if(prev==null)return next.Num("value");
                    float length=next.Num("time")-prev.Num("time");
                    float t=(time-prev.Num("time"))/Math.Max(.000001f,length);
                    float u=1-t;
                    return (1+2*t)*u*u*prev.Num("value")+t*u*u*length*prev.Num("outSlope")
                        +(1+2*u)*t*t*next.Num("value")-u*t*t*length*next.Num("inSlope");
                }
                prev=next;
            }
            return prev?.Num("value")??0;
        }
        static bool Missing(object? value)=>value==null||value is Slot slot&&
            (slot.Int("destroyed")!=0||slot.Read("gameObject") is Slot go&&go.Int("destroyed")!=0);
        void HnsView(Slot result)
        {
            var p=Matrix(root.Child("transform")).Translation;
            foreach(var behaviour in behaviours){
                if(behaviour.Type!="HNS.SuccubusBeam"||behaviour.Value.Read("line") is not Slot beam||!Enabled(beam))continue;
                if(beam.Read("from") is not Slot from||beam.Read("to") is not Slot to)continue;
                if(!result.ContainsKey("beams"))result["beams"]=new List<object>();
                ((List<object>)result["beams"]!).Add(new object[]{beam.Int("componentId"),from.Num("x"),from.Num("y"),from.Num("z"),
                    to.Num("x"),to.Num("y"),to.Num("z")});
            }
            result["ortho"]=1;
            var bars=Item("PlayerUltimate").Child("bars");
            if(Enabled(bars))result["bars"]=bars.Num("Size");
            var effect=Item("PlayerHealth").Child("effect");
            if(Enabled(effect)&&effect.Num("Vignetting")>0.001f){
                var color=RGBA(effect.Child("VignettingColor"));
                color[3]*=effect.Num("Vignetting");
                result["vignette"]=color;
            }
            result["x"]=p.X;result["z"]=p.Z;
            result["health"]=root.Num("m_health");result["stamina"]=root.Num("m_stamina");
            result["charge"]=root.Num("m_ultimate");result["combo"]=root.Int("m_combo");result["step"]=root.Int("m_step");
            result["stance"]=root.Int("m_stance");result["cutscene"]=root.Int("State");
            var wave=Item("WaveManager");
            result["wave"]=wave.Int("currentWaveIndex");result["enemies"]=wave.Int("enemiesAlive");
        }
    }
}
