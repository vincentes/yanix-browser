using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    MethodDefinition? sportsRoutine;
    Instruction? sportsStart,sportsEnd;
    object? sportEffect;
    static string SportsMotion(Slot actor,string clip)=>(actor.Int("Male")==0?"f02_":"")+clip;

    void StartSport(Resident p){
        var actor=p.Script;
        actor["ClubActivityPhase"]=p.Current.Pool?15:0;
        actor["ClubAnim"]=SportsMotion(actor,p.Current.Pool?"poolDive_00":"stretch_00");
        actor.ArrayOf("Destinations")[p.Phase]=p.Destination;
        actor["GenderPrefix"]=actor.Int("Male")==0?"f02_":"";
        actor["Hurry"]=0;
    }

    // Dispatch the sports branch of StudentScript.UpdateRoutine only when
    // its animation event or arrival condition is reached. Rendering between
    // events stays in the browser and uses the same clip timeline.
    void SportStep(Resident p){
        var actor=p.Script;
        int before=actor.Int("ClubActivityPhase");
        p.Pose=before switch {0 or 1 or 2=>before+5,15 or 16 or 17=>8,18=>9,19=>10,_=>4};
        string name=(string)actor["ClubAnim"]!;
        var motion=SchoolData.GetProperty("templates")[actor.Int("Male")].GetProperty("athletics").GetProperty(name);
        float length=motion[0].GetSingle();
        float wait=before switch {15=>5,16=>6.1f,18=>0,_=>length};
        if(p.Wait<wait)return;
        if(sportsRoutine==null){
            sportsRoutine=module.GetType("StudentScript").Methods.Single(m=>m.Name=="UpdateRoutine");
            var code=sportsRoutine.Body.Instructions;
            var stretch=code.First(i=>i.OpCode.Code==Code.Ldstr&&i.Operand is "stretch_01");
            var prefix=code.TakeWhile(i=>i!=stretch).ToArray();
            sportsStart=prefix.Last(i=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference{Name:"OriginalClub"}).Previous;
            sportsEnd=(Instruction)prefix.Last(i=>i.OpCode.Code==Code.Blt_Un).Operand;
        }
        var state=actor.Child("CharacterAnimation").Child(name);
        state["length"]=length;
        state["time"]=p.Wait;
        if(before is 17 or 19){
            float x=motion[1].GetSingle(),z=motion[3].GetSingle();
            float yaw=Angle(p.Destination!);
            var point=At(p.Destination!);
            var hips=actor.Child("Hips");
            hips["transform"]=hips;
            hips["position"]=Vec(point.X+x*MathF.Cos(yaw)+z*MathF.Sin(yaw),point.Y+motion[2].GetSingle(),
                point.Z+z*MathF.Cos(yaw)-x*MathF.Sin(yaw));
        }
        var previous=stopAt;
        stopAt=sportsEnd;
        sportEffect=actor.Read("BigWaterSplash");
        fuel=250000;
        try{Execute(sportsRoutine,actor,[],sportsStart);}
        finally{stopAt=previous;sportEffect=null;}
        int after=actor.Int("ClubActivityPhase");
        if(before==after||after is 16 or 17)return;
        if(before is 17 or 19){
            var jump=At(p.Transform);
            p.Pose=before==17?9:1;
            p.Position=before==17?new Vector3(jump.X,p.Current.Patrol[1].Child("position").Num("y"),jump.Z):nav!.Ground(jump);
            p.Transform["position"]=Vec(p.Position.X,p.Position.Y,p.Position.Z);
        }
        int index=Array.IndexOf(p.Current.Patrol,actor.ArrayOf("Destinations")[p.Phase]);
        if(index<0)throw new InvalidOperationException("Student club destination is outside the assigned lane.");
        p.Waypoint=index;
        Destination(p);
    }

    public string ClubSportFrame(float seconds){
        if(scene!="SchoolScene"||clubs.Int("Club")!=9||membership.Int("PerformingActivity")==0)return "[]";
        float dt=Math.Clamp(seconds,0,.2f);
        var results=new List<float[]>();
        foreach(var p in order){
            if(!p.Current.Sport||p.Script.Int("ClubActivity")==0||p.Finished)continue;
            TickResident(p,dt,schoolClock.Num("HourTime"));
            results.Add([p.Id,p.Position.X,p.Position.Y,p.Position.Z,p.Yaw,p.Pose,p.Wait]);
        }
        return JsonSerializer.Serialize(results);
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string ClubSportFrame(float seconds)=>live!.ClubSportFrame(seconds);
}
