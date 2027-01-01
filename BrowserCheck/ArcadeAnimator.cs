using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        readonly Dictionary<int,MotionClip> motionClips=[];
        void ReadAnimator(JsonElement row,Func<int,Slot> node)
        {
            if(!row.TryGetProperty("animator",out var keys))return;
            var actor=node(keys[0].GetInt32());
            var controller=metadata.GetProperty("controllers").GetProperty(keys[1].ToString());
            actor["controller"]=controller;
            actor["applyRootMotion"]=keys[3].GetInt32();
            actor["speed"]=1f;
            actor["deltaPosition"]=Vec(0,0,0);
            actor["deltaRotation"]=Quat(Quaternion.Identity);
            foreach(var value in controller.GetProperty("values").EnumerateObject())
                actor[value.Name]=value.Value.GetSingle();
            var layers=controller.GetProperty("layers");
            actor["layers"]=layers.EnumerateArray().Select(_=>new Slot()).ToArray();
            for(int i=0;i<layers.GetArrayLength();i++){
                actor["layer"+i]=i==0?1f:layers[i].GetProperty("weight").GetSingle();
                StartState(actor,layers[i].GetProperty("start").GetString()!,i,0,0,true);
            }
            animations.Add(actor);
        }
        static Slot State(Slot actor,int layer)=>((Slot[])actor["layers"]!)[layer];
        MotionClip? SelectClip(Slot actor,JsonElement state)
        {
            var axes=state.GetProperty("axes");
            float x=actor.Num(axes[0].GetString()!),y=actor.Num(axes[1].GetString()!);
            float best=float.MaxValue;
            int key=0;
            foreach(var row in state.GetProperty("clips").EnumerateArray()){
                float dx=x-row[1].GetSingle(),dy=y-row[2].GetSingle();
                float sqr=dx*dx+dy*dy;
                if(sqr>=best)continue;
                key=row[0].GetInt32();best=sqr;
            }
            if(key==0)return null;
            return Clip(key);
        }
        MotionClip Clip(int key)
        {
            if(motionClips.TryGetValue(key,out var clip))return clip;
            var data=metadata.GetProperty("clips").GetProperty(key.ToString());
            return motionClips[key]=new(data);
        }
        void StartState(Slot actor,string name,int layer,float blend,float offset,bool normalized)
        {
            var controller=(JsonElement)actor["controller"]!;
            layer=Math.Max(0,layer);
            var data=controller.GetProperty("layers")[layer];
            if(!data.GetProperty("states").TryGetProperty(name,out var desc))return;
            var active=State(actor,layer);
            var clip=SelectClip(actor,desc);
            active["state"]=desc;active["shortNameHash"]=Hash(name);
            active["length"]=clip?.Duration??0f;
            active["normalizedTime"]=!normalized&&clip!=null?offset/clip.Duration:offset;
            active["transition"]=blend;
            List<Slot> triggers=[];
            foreach(var key in desc.GetProperty("events").EnumerateArray()){
                var source=player.Node(library,key.GetInt32());
                if(!source.ContainsKey("triggerTime"))continue;
                var evt=new Slot();foreach(var pair in source)evt[pair.Key]=pair.Value;
                triggers.Add(evt);
                Call("HNS.AnimationEventStateBehaviour","OnStateEnter",evt,actor,active,layer);
            }
            active["events"]=triggers;
            if(layer==0&&clip!=null)PoseClip(actor,clip,active.Num("normalizedTime"),blend);
        }
        static void PoseClip(Slot actor,MotionClip clip,float position,float blend){
            actor["clip"]=clip.Name;actor["blend"]=blend;
            var motion=actor.Child(clip.Name);
            motion["time"]=(clip.Loop?position%1:Math.Min(1,position))*clip.Duration;
            motion["wrapMode"]=clip.Loop?2:1;
        }
        string StateName(object? value)=>value is string name?name:hashesByName.GetValueOrDefault(I(value),"");
        object? AnimatorCall(string id,Slot actor,object?[] args)
        {
            var a=args.ElementAtOrDefault(0);var b=args.ElementAtOrDefault(1);
            switch(id){
                case "Animator.Play":case "Animator.CrossFade":case "Animator.CrossFadeInFixedTime":{
                    bool direct=id=="Animator.Play";
                    int layer=I(args.ElementAtOrDefault(direct?1:2));
                    float offset=Convert.ToSingle(args.ElementAtOrDefault(direct?2:3));
                    StartState(actor,StateName(a),layer,direct?0:Convert.ToSingle(b),
                        float.IsFinite(offset)?offset:0,id!="Animator.CrossFadeInFixedTime");
                    return null;
                }
                case "Animator.IsInTransition":return I(State(actor,I(a)).Num("transition")>0);
                case "Animator.GetCurrentAnimatorStateInfo":case "Animator.GetNextAnimatorStateInfo":return State(actor,I(a));
                case "Animator.SetFloat":{
                    string key=StateName(a);
                    float target=Convert.ToSingle(b);
                    if(args.Length==4){
                        float dt=Convert.ToSingle(args[3]),damping=Convert.ToSingle(args[2]);
                        if(damping>0)target+=(actor.Num(key)-target)*MathF.Exp(-dt/damping);
                    }
                    actor[key]=target;return null;
                }
                case "Animator.GetFloat":return actor.Num(StateName(a));
                case "Animator.SetBool":actor[StateName(a)]=b;return null;
                case "Animator.GetBool":return actor.Int(StateName(a));
                case "Animator.GetLayerWeight":return actor.Num("layer"+a);
                case "Animator.SetLayerWeight":actor["layer"+a]=b;return null;
            }
            return unbound;
        }
        void UpdateAnimator(Slot actor,float delta)
        {
            if(!Enabled(actor))return;
            actor["overlay"]=null;
            if(actor.Read("timeline") is MotionClip movie){
                float phase=actor.Num("movieTime")/movie.Duration;
                PoseClip(actor,movie,phase,0);
                movie.Pose(actor,phase,1);
                return;
            }
            int index=0;
            var speed=actor.Num("speed");
            foreach(var state in (Slot[])actor["layers"]!){
                int layer=index++;
                if(state.Read("state") is not JsonElement data)continue;
                var clip=SelectClip(actor,data);
                if(clip==null)continue;
                float step=delta*speed*data.GetProperty("speed").GetSingle();
                string parameter=data.GetProperty("parameter").GetString()!;
                if(parameter!="")step*=actor.Num(parameter);
                float t=state.Num("normalizedTime"),previous=t;
                float weight=state.Num("transition")>0?Math.Min(1,delta/state.Num("transition")):1;
                state["length"]=clip.Duration;
                state["normalizedTime"]=t+=step/Math.Max(.00001f,clip.Duration);
                state["transition"]=Math.Max(0,state.Num("transition")-delta);
                if(layer==0){
                    if(actor.Read("clip") as string!=clip.Name)actor["blend"]=.12f;
                    PoseClip(actor,clip,t,actor.Num("blend"));
                    var go=actor.Child("gameObject");
                    clip.Pose(actor,t,weight);
                    var translation=Vector3.Transform(clip.Root(t)-clip.Root(previous),Orientation(actor.Child("transform")));
                    actor["deltaPosition"]=Point(translation);
                    if(go.Read("Enemy") is Slot enemy)Call("HNS.Enemy","OnAnimatorMove",enemy);
                    else if(go.Read("Player") is Slot avatar&&actor.Int("applyRootMotion")!=0)
                        MoveCharacter(avatar.Child("MyController"),translation);
                }
                if(layer==1&&actor.Num("layer1")>0)
                    actor["overlay"]=new object[]{clip.Name,Math.Min(1,t)*clip.Duration,actor.Num("layer1")};
                foreach(var trigger in (List<Slot>)state["events"]!)
                    Call("HNS.AnimationEventStateBehaviour","OnStateUpdate",trigger,actor,state,layer);
            }
        }
    }
}
