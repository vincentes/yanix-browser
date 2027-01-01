using Microsoft.JSInterop;
using System.Text.Json;
using System.Numerics;

sealed partial class Player{
    Slot attacks=>items["AttackManagerScript"];
    void PrepareEncounters(){
        fuel=500000;
        liveAttack=null;
        attacks["Yandere"]=root;
        Run("AttackManagerScript","Start",attacks);
        Run("YandereScript","UpdateNumbness",root);
        root.Child("MyRenderer")["materials"]=new Slot[]{new(),new(),new()};
        foreach(var p in pupils){
            p["Police"]=police;
            p.Child("Ragdoll")["Student"]=p;
            p.Child("DetectionMarker").Child("Tex");
        }
    }
    int effectCount;
    // Live encounters stay on the same simulation timeline as student vision.
    // The command-line player can also run a full timeline without a renderer.
    sealed class AttackSequence(int id,Slot subject,Slot action,Slot reaction,string clip,string reply,float spacing,Slot tool)
    {
        public readonly int Id=id;
        public readonly Slot Subject=subject,Action=action,Reaction=reaction;
        public readonly string Clip=clip,Reply=reply;
        public readonly float Spacing=spacing;
        public Vector3 Start,End;
        public float Age,Rate=1f;
        public int Updates;
        // WeaponScript.Update reads the flags set by AttackManager, so advance
        // them on the same scaled simulation steps, including slow motion.
        public float Turn,Blade,Open,Extension;
        public void AnimateTool(float dt){
            if(tool.Int("Type")==1)
                Turn+=((tool.Int("Flip")!=0?MathF.PI:0)-Turn)*Math.Clamp(dt*10,0,1);
            if(tool.Int("Spin")!=0)Blade+=dt*MathF.Tau;
            if(tool.Int("Unravel")!=0){
                Open=Math.Min(1,Open+dt*2);
                Extension+=(1-Extension)*Math.Clamp(dt*2,0,1);
            }
        }
    }
    AttackSequence? liveAttack;
    bool AvailableVictim(int id,out Slot person,out Slot weapon){
        person=null!;weapon=null!;
        if(scene!="SchoolScene"||liveAttack!=null||root.Int("Struggling")!=0)return false;
        var students=manager.ArrayOf("Students");
        if(id<2||id>=students.Length||students[id] is not Slot target||
            target.Int("DeathType")!=0||Equipped is not Slot held)return false;
        if(nav!=null&&(!people.TryGetValue(id,out var actor)||actor.Finished||
            Vector3.DistanceSquared(At(root.Child("transform")),actor.Position)>5.1f))return false;
        person=target;weapon=held;return true;
    }
    AttackSequence BeginAttack(Slot person,Slot held,Dictionary<string,float>? lengths){
        fuel=1000000;delta=1f/30;scale=1;key="";notification=null;
        root["TargetStudent"]=person;
        root["CanMove"]=0;
        root["Attacking"]=1;
        person["Attacked"]=1;
        Run("AttackManagerScript","Attack",attacks,person.Child("gameObject"),held);
        var clip=(string)attacks["AnimName"]!;
        var reply=(string)attacks["VictimAnimName"]!;
        var action=attacks.Child("YandereAnim").Child(clip);
        var reaction=attacks.Child("VictimAnim").Child(reply);
        action["time"]=reaction["time"]=0f;
        action["length"]=reaction["length"]=lengths!=null&&lengths.TryGetValue(clip,out var duration)&&duration>0?duration:5f;
        effectCount=0;
        var state=new AttackSequence(person.Int("StudentID"),person,action,reaction,clip,reply,attacks.Num("Distance"),held);
        var start=At(person.Child("transform"));
        var origin=At(root.Child("transform"));
        float yaw=MathF.Atan2(start.X-origin.X,start.Z-origin.Z);
        state.Start=start;
        state.End=origin+state.Spacing*new Vector3(MathF.Sin(yaw),0,MathF.Cos(yaw));
        return state;
    }
    void StepAttack(AttackSequence state,float dt){
        if(++state.Updates>5000)throw new Exception("Attack controller did not finish");
        fuel=700000;key="";delta=dt;scale=state.Rate;
        state.Age+=dt;
        if(people.TryGetValue(state.Id,out var resident)){
            float fraction=Math.Clamp(state.Age/.2f,0,1);
            resident.Position=Vector3.Lerp(state.Start,state.End,fraction*fraction*(3-2*fraction));
            var to=At(root.Child("transform"))-resident.Position;
            resident.Yaw=MathF.Atan2(to.X,to.Z);
            resident.Transform["position"]=Values(resident.Position);
            resident.Transform["rotation"]=Rotation(resident.Yaw);
        }
        var rate=state.Action.Num("speed");
        float time=state.Action.Num("time")+dt*scale*(rate>0?rate:1f);
        state.Reaction["time"]=state.Action["time"]=time;
        Run("AttackManagerScript","Update",attacks);
        state.AnimateTool(dt*scale);
        state.Rate=scale;
        if(attacks.Read("Victim")!=null||resident==null)return;
        resident.Finished=true;
        state.Subject["FallMotion"]=state.Reply;
        state.Subject["FallTime"]=state.Reaction.Num("time");
        RegisterEvidence(resident);
    }
    object IncidentResult(AttackSequence state,object? motion=null){
        _=Clock(1);
        return new{
            id=state.Id,motion,death=state.Subject.Int("DeathType"),cause=state.Subject.Int("DeathCause"),kills=root.Int("Kills"),
            sanity=root.Num("sanity"),witnesses=police.Int("Witnesses"),corpses=police.Int("Corpses"),
            message=notification,mission=manager.Int("MissionMode")==0?null:MissionReport()
        };
    }
    public string Encounter(int id,int[] witnesses,Dictionary<string,float>? lengths=null,bool interactive=false){
        if(!AvailableVictim(id,out var p,out var held))return JsonSerializer.Serialize(new{blocked=true});
        if(observing&&TryDefend(p))return JsonSerializer.Serialize(new{defended=true});
        var state=BeginAttack(p,held,lengths);
        if(interactive){
            liveAttack=state;
            return JsonSerializer.Serialize(new{motion=new{clip=state.Clip,reply=state.Reply,spacing=state.Spacing}});
        }
        if(observing)WitnessAction(p,witnesses);
        var frames=new List<float>{0};
        var effects=new List<int>();
        while(attacks.Read("Victim")!=null){
            StepAttack(state,1f/30f);
            frames.Add(state.Action.Num("time"));
            while(effects.Count<effectCount)effects.Add(frames.Count-1);
        }
        return JsonSerializer.Serialize(IncidentResult(state,new{clip=state.Clip,reply=state.Reply,spacing=state.Spacing,frames,effects}));
    }
    public string EncounterStep(float elapsed){
        if(liveAttack is not { } state)throw new InvalidOperationException("No encounter in progress");
        if(!float.IsFinite(elapsed))throw new ArgumentException("Invalid frame duration");
        float remaining=Math.Clamp(elapsed,0,.2f);
        var saved=(fuel,delta,key,scale);
        try{
            while(remaining>.000001f&&attacks.Read("Victim")!=null){
                float dt=MathF.Min(remaining,1f/30);
                StepAttack(state,dt);
                remaining-=dt;
            }
            object? complete=null;
            if(attacks.Read("Victim")==null){
                liveAttack=null;
                complete=IncidentResult(state);
            }
            return JsonSerializer.Serialize(new{age=state.Age,time=state.Action.Num("time"),impacts=effectCount,complete,
                tool=new{turn=state.Turn,blade=state.Blade,open=state.Open,extension=state.Extension}});
        }finally{(fuel,delta,key,scale)=saved;}
    }
}
public static partial class BrowserPlayer{
    [JSInvokable] public static string EncounterMotion(int id,int[] witnesses,Dictionary<string,float> lengths)=>live!.Encounter(id,witnesses,lengths,true);
    [JSInvokable] public static string EncounterStep(float elapsed)=>live!.EncounterStep(elapsed);
    [JSInvokable] public static string Encounter(int id,int[] witnesses)=>live!.Encounter(id,witnesses);
}
