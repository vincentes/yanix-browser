using Mono.Cecil;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        readonly List<Slot> animations=[],characters=[],capsules=[],cameras=[];
        readonly List<(Slot go,float when)> expires=[];
        Slot? mainCamera;
        float mouseX,mouseY,wheel;

        void ReadMotion(Slot go,JsonElement row,Func<int,Slot> node)
        {
            if(level==62)ReadAnimator(row,node);
            if(row.TryGetProperty("camera",out var lens)){
                var camera=node(lens[0].GetInt32());
                camera["fieldOfView"]=lens[1].GetSingle();camera["nearClipPlane"]=lens[2].GetSingle();
                camera["farClipPlane"]=lens[3].GetSingle();camera["orthographicSize"]=lens[4].GetSingle();
                camera["depth"]=lens[5].GetSingle();camera["aspect"]=16f/9f;
                cameras.Add(camera);
                if(mainCamera==null||go.Read("tag") as string=="MainCamera")mainCamera=camera;
            }
            if(row.TryGetProperty("renderer",out var r)){
                var renderer=node(r[0].GetInt32());
                if(go.Int("source")==0)stageRenderers.Add(renderer);
                var list=Enumerable.Range(0,Math.Max(1,r[1].GetInt32())).Select(_=>(object?)new Slot()).ToArray();
                foreach(var mat in list.OfType<Slot>())mat["color"]=new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",1f}};
                if(r.GetArrayLength()>2)for(int i=0;i<r[2].GetArrayLength();i++)
                    foreach(var color in r[2][i].EnumerateObject())
                        ((Slot)list[i]!)[color.Name=="_Color"?"color":color.Name]=Color(color.Value);
                renderer["materials"]=renderer["sharedMaterials"]=list;
                renderer["material"]=renderer["sharedMaterial"]=list[0];
            }
            if(row.TryGetProperty("capsule",out var shape)){
                var capsule=node(shape[0].GetInt32());
                capsule["center"]=Position(shape[1]);capsule["radius"]=shape[2].GetSingle();
                if(row.TryGetProperty("slope",out var slope))capsule["slopeLimit"]=slope.GetSingle();
                capsule["height"]=shape[3].GetSingle();capsule["isTrigger"]=shape[4].GetInt32();
                if(shape.GetArrayLength()>5)capsule["axis"]=shape[5].GetInt32();
                if(go.Read("CharacterController")==capsule){
                    characters.Add(capsule);go["Collider"]=capsule;capsule["isGrounded"]=1;
                }else capsules.Add(capsule);
            }
            if(row.TryGetProperty("body",out var body)){
                var rb=node(body[0].GetInt32());
                rb["mass"]=body[1].GetSingle();rb["useGravity"]=body[2].GetInt32();rb["isKinematic"]=body[3].GetInt32();
                rb["velocity"]=Vec(0,0,0);
                bodies.Add(rb);
            }
            if(row.TryGetProperty("animation",out var info)){
                var anim=node(info[0].GetInt32());
                anim["default"]=info[1].GetString();anim["auto"]=I(info[2].GetBoolean());
                foreach(var entry in info[3].EnumerateArray()){
                    string name=entry[0].GetString()!;
                    anim[name]=new Slot{{"name",name},{"length",entry[1].GetSingle()},{"wrapMode",entry[2].GetInt32()},
                        {"speed",1f},{"time",0f},{"enabled",1},{"weight",1f}};
                    if(entry.GetArrayLength()>3)anim.Child(name)["tracks"]=Tracks(entry[3],node);
                }
                animations.Add(anim);
            }
            if(row.TryGetProperty("particle",out var ps)){
                var part=node(ps[0].GetInt32());
                part["auto"]=ps[1].GetInt32();part["loop"]=ps[2].GetInt32();
                part["stopAction"]=ps[3].GetInt32();part["duration"]=ps[4].GetSingle();
                if(ps.GetArrayLength()>5)part["lifetime"]=ps[5].GetSingle();
                emitters.Add(part);
            }
            if(row.TryGetProperty("lifetime",out var life))expires.Add((go,time+life.GetSingle()));
        }
        static void PlayClip(Slot animation,string name,float blend)
        {
            if(string.IsNullOrEmpty(name))return;
            if(animation.Read("clip") is string old){
                if(old==name&&animation.Int("isPlaying")==1)return;
                animation.Child(old)["isPlaying"]=0;
            }
            var state=animation.Child(name);
            if(state.Int("queuedTime")==0)state["time"]=0f;
            state["queuedTime"]=0;state["isPlaying"]=1;
            animation["clip"]=name;animation["blend"]=blend;animation["isPlaying"]=1;
        }
        void AdvanceMotion()
        {
            for(int i=expires.Count-1;i>=0;i--){
                var (go,when)=expires[i];
                if(time<when&&go.Int("destroyed")==0)continue;
                go["destroyed"]=1;expires.RemoveAt(i);
            }
            if(level==62)return;
            float step=player.scale*player.delta;
            foreach(var anim in animations){
                if(!Enabled(anim))continue;
                if(!anim.ContainsKey("clip")&&anim.Int("auto")==1)PlayClip(anim,(string)anim["default"]!,0);
                if(anim.Int("isPlaying")==0||anim.Read("clip") is not string name)continue;
                var state=anim.Child(name);
                float length=state.Num("length");
                float t=state.Num("time")+step*state.Num("speed");
                if(length>0&&state.Int("wrapMode")==2)t=(t%length+length)%length;
                state["time"]=t;
                state["normalizedTime"]=length>0?t/length:0;
                state["queuedTime"]=0;
            }
        }
        internal static object? SmoothDamp(object?[] args,float seconds)
        {
            float x=Convert.ToSingle(args[0]);
            float target=Convert.ToSingle(args[1]);
            float velocity=args[2] switch{
                FieldAddress f=>f.Target.Num(f.Key),
                LocalAddress local=>Convert.ToSingle(local.Values[local.Index]),
                _=>Convert.ToSingle(args[2])
            };
            float smoothing=Math.Max(.0001f,Convert.ToSingle(args[3]));
            float max=args.Length>4?Convert.ToSingle(args[4]):float.PositiveInfinity;
            float dt=args.Length>5?Convert.ToSingle(args[5]):seconds;
            float w=2f/smoothing;
            float h=w*dt;
            float decay=1f/(1f+h+.48f*h*h+.235f*h*h*h);
            float delta=Math.Clamp(x-target,-max*smoothing,max*smoothing);
            float impulse=(velocity+w*delta)*dt;
            velocity=(velocity-w*impulse)*decay;
            float result=x-delta+(delta+impulse)*decay;
            if((target>x)==(result>target)){result=target;velocity=0f;}
            if(args[2] is FieldAddress field)field.Target[field.Key]=velocity;
            if(args[2] is LocalAddress addr)addr.Values[addr.Index]=velocity;
            return result;
        }
        object? MotionCall(string id,MethodReference fn,Slot? self,object?[] args)
        {
            var a=args.ElementAtOrDefault(0);
            var b=args.ElementAtOrDefault(1);
            var c=args.ElementAtOrDefault(2);
            string Clip()=>a as string??self!.Read("default") as string??"";
            switch(id){
                case "Camera.get_main":return mainCamera;
                case "Animation.Play":case "Animation.CrossFade":
                    PlayClip(self!,Clip(),id=="Animation.Play"?0:Convert.ToSingle(b??.3f));
                    return id=="Animation.Play"?1:null;
                case "Animation.Stop":self!["isPlaying"]=0;return null;
                case "Animation.IsPlaying":return I(self!.Int("isPlaying")!=0&&Equals(self.Read("clip"),a));
                case "Animation.Rewind":self!.Child(Clip())["time"]=0f;return null;
                case "AnimationState.set_time":case "AnimationState.set_normalizedTime":{
                    float length=self!.Num("length");
                    float t=Convert.ToSingle(a)*(id.EndsWith("_time")?1:length);
                    self["time"]=t;self["normalizedTime"]=length>0?t/length:0;
                    self["queuedTime"]=1;return null;
                }
                case "Rigidbody.AddForce":Force(self!,args);return null;
                case "Physics.IgnoreLayerCollision":return null;
                case "Physics.Linecast":return Linecast(V((Slot)a!),V((Slot)b!),c,args.ElementAtOrDefault(3));
                case "CharacterController.Move":return MoveCharacter(self!,V((Slot)a!));
                case "Mathf.SmoothDamp":return SmoothDamp(args,player.scale*player.delta);
                case "Mathf.Tan":return MathF.Tan(Convert.ToSingle(a));
                case "Mathf.Cos":return MathF.Cos(Convert.ToSingle(a));
                case "Mathf.Sin":return MathF.Sin(Convert.ToSingle(a));
                case "Mathf.Deg2Rad":return Deg;
                case "Random.RandomRange":
                    if(fn.ReturnType.MetadataType==MetadataType.Int32)return Random.Shared.Next(I(a),I(b));
                    return Convert.ToSingle(a)+(Convert.ToSingle(b)-Convert.ToSingle(a))*Random.Shared.NextSingle();
                case "Quaternion..ctor":
                    self!["x"]=a;self["y"]=b;self["z"]=c;self["w"]=args[3];return null;
                case "Quaternion.op_Multiply":
                    if(fn.ReturnType.Name=="Vector3")return Point(Vector3.Transform(V((Slot)b!),Q((Slot)a!)));
                    return Quat(Q((Slot)a!)*Q((Slot)b!));
                case "Quaternion.Slerp":case "Quaternion.Lerp":{
                    var from=Q((Slot)a!);var to=Q((Slot)b!);float t=Math.Clamp(Convert.ToSingle(c),0,1);
                    return Quat(id=="Quaternion.Lerp"?Quaternion.Lerp(from,to,t):Quaternion.Slerp(from,to,t));
                }
                case "Object.Destroy" when a is Slot go&&b!=null:expires.Add((go,time+Convert.ToSingle(b)));return null;
            }
            return unbound;
        }
    }
}
