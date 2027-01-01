using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    void PrepareFavors(){
        var away=manager.Child("GoAwaySpots");
        away["transform"]=Node(0,SchoolData.GetProperty("goAway").GetInt64());
        Run("ListScript","Start",away);
        foreach(var field in SchoolData.GetProperty("areas").EnumerateObject()){
            var area=manager.Child(field.Name).Child("bounds");
            var box=field.Value;
            area["lower"]=Vec(box[0].GetSingle(),box[1].GetSingle(),box[2].GetSingle());
            area["upper"]=Vec(box[3].GetSingle(),box[4].GetSingle(),box[5].GetSingle());
        }
        foreach(var actor in pupils){
            actor["OriginalActions"]=new object?[actor.ArrayOf("Actions").Length];
            Run("StudentScript","SetOriginalActions",actor);
        }
    }
    sealed record FavorRange(Instruction First,Instruction After);
    MethodDefinition? favorRoutine;
    FavorRange? following,distracting,leaving,fleeingRange;

    // UpdateRoutine also drives unrelated physics and renderer work. Dispatch
    // only the installed controller's current favor branch, retaining its own
    // target choices, countdown, refusals, dialogue and completion effects.
    void PrepareFavorRanges(){
        if(favorRoutine!=null)return;
        favorRoutine=module.GetType("StudentScript").Methods.Single(m=>m.Name=="UpdateRoutine");
        var code=favorRoutine.Body.Instructions;
        Instruction Load(string name)=>code.First(i=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference field&&field.Name==name);
        FavorRange Guarded(string field){
            var check=Load(field);
            return new(check.Previous,(Instruction)check.Next.Operand);
        }
        fleeingRange=Guarded("Fleeing");
        following=Guarded("Following");
        distracting=Guarded("Distracting");
        var away=Load("GoAwaySpots").Previous.Previous.Previous;
        leaving=new(away,(Instruction)away.Previous.Operand);
    }
    void FavorFrame(Resident p,FavorRange range,float dt){
        var previous=stopAt;
        float elapsed=delta;
        delta=dt;
        stopAt=range.After;
        fuel=350000;
        try{Execute(favorRoutine!,p.Script,[],range.First);}
        finally{stopAt=previous;delta=elapsed;}
    }
    void ResumeStudent(Resident p){
        p.SteerTimer=0;
        if(p.Script.Int("Phase")!=p.Phase)SetPhase(p,p.Script.Int("Phase"));
        else Destination(p);
    }
    // Some event marks lie inside furniture. A route ends at the
    // nearest walkable cell, which can be farther from a stationary
    // mark than the threshold used to replan for a moving target.
    bool RouteGoalMoved(Resident p,Vector3 goal,float thresholdSquared){
        var end=p.Path[^1];
        if(Vector3.DistanceSquared(goal,end)<=thresholdSquared)return false;
        int node=nav!.Nearest(goal);
        return node<0||nav.Point(node)!=end;
    }
    void SteerFavor(Resident p,Vector3 at,float dt,float gap,float finalSpeed=0){
        var actor=p.Script;
        var direction=at-p.Position;
        var speed=actor.Child("Pathfinding").Num("speed");
        if(speed<=0)speed=p.Speed;
        if(direction.LengthSquared()<=gap*gap){
            p.Pose=0;
            p.Arrived=true;
            p.Yaw=Turn(p.Yaw,MathF.Atan2(direction.X,direction.Z),dt);
            return;
        }
        // Scripted marks can be between grid nodes. Once on the final
        // approach, avoid plotting a path back to the same grid centre.
        bool finishing=finalSpeed>0&&p.Next>=p.Path.Count&&p.Path.Count>0&&
            direction.LengthSquared()<1.21f&&Vector3.DistanceSquared(at,p.Path[^1])<1.21f;
        if(p.Arrived||!finishing&&(p.SteerTimer-=dt)<=0&&(p.Next>=p.Path.Count||RouteGoalMoved(p,at,.32f))){
            p.Next=0;
            p.Arrived=false;
            p.Path=nav!.Route(p.Position,at);
            p.SteerTimer=.34f;
        }
        p.Pose=p.Next>=p.Path.Count?0:speed>p.Speed+.1f?2:1;
        float remaining=WalkPath(p,dt,speed);
        if(finalSpeed<=0||p.Next<p.Path.Count)return;
        var rest=at-p.Position;
        float length=rest.Length();
        if(length>gap&&length<1.1f){
            p.Position+=rest*(Math.Min(length,finalSpeed*remaining)/length);
            p.Pose=1;
        }
    }
    void StudentFarewell(){
        dialogueSubtitle["Timed"]=1;
    }
    void TickStudentSpeech(){
        if(dialogueSubtitle.Int("Timed")==0)return;
        Run("SubtitleScript","Update",dialogueSubtitle);
        if(dialogueSubtitle.Num("Timer")<=0)dialogueSubtitle["Timed"]=0;
    }
    public string SchoolFavor(int id){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        Slot? follower=root.Read("Follower") as Slot;
        if(follower?.Int("Following")==0)follower=null;
        if(id!=0&&follower?.Int("StudentID")==id&&people.TryGetValue(id,out var actor)){
            fuel=400000;
            if(follower.Int("Waiting")!=0)WaitForRelease(actor,follower.Num("WaitTimer")+.05f);
            dialogueSubtitle["Speaker"]=follower;
            Run("StudentScript","StopFollowing",follower);
            StudentFarewell();
            ResumeStudent(actor);
            follower=null;
        }
        var prompt=follower?.Child("Prompt");
        string? caption=prompt==null?null:((Slot)prompt.ArrayOf("Label")[0]!).Read("text")?.ToString()?.Trim();
        return JsonSerializer.Serialize(new{
            id=follower?.Int("StudentID")??0,caption,
            fill=follower?.Child("FollowCountdown").Child("Sprite").Num("fillAmount")??0,
            speech=dialogueSubtitle.Int("Timed")!=0?dialogueSubtitle.Child("Label").Read("text"):null,
            report=StaffReportPrompt(order.FirstOrDefault(p=>p.Id>89&&p.Script.Int("Teacher")!=0&&!p.Finished)),
            busy=order.Where(TalkHidden).Select(p=>p.Id)
        });
    }
    void WaitForRelease(Resident p,float dt){
        float elapsed=delta;
        var button=key;
        delta=dt;key="";
        p.Script["Talking"]=1;
        fuel=500000;
        p.Pose=0;
        try{Run("TalkingScript","Update",p.Script.Child("Talk"));}
        finally{delta=elapsed;key=button;}
    }
    bool TickFavor(Resident p,float dt){
        var actor=p.Script;
        // DialogueWheel.End leaves every partner waiting. TalkingScript
        // releases the obstacle and resumes the routine after one second.
        if(actor.Int("Waiting")!=0&&actor!=partner){
            WaitForRelease(p,dt);
            return true;
        }
        bool follow=actor.Int("Following")!=0;
        bool distract=actor.Int("Distracting")!=0;
        bool leave=actor.Int("GoAway")!=0;
        if(!follow&&!distract&&!leave){
            if(actor.Int("Distracted")==0||actor.Read("Distractor") is not Slot other||other.Int("Distracting")==0)return false;
            var direction=At(other.Child("transform"))-p.Position;
            p.Pose=13;
            p.Yaw=Turn(p.Yaw,MathF.Atan2(direction.X,direction.Z),dt);
            return true;
        }
        PrepareFavorRanges();
        if(dt>.2f)p.Transform["position"]=Vec(p.Position.X,p.Position.Y,p.Position.Z);
        if(follow){
            FavorFrame(p,following!,dt);
            if(actor.Int("Following")==0){StudentFarewell();ResumeStudent(p);}
            else SteerFavor(p,At(root.Child("transform")),dt,1);
            return true;
        }
        if(distract){
            var target=actor.Read("DistractionTarget") as Slot;
            Vector3 at=target==null?p.Position:people.TryGetValue(target.Int("StudentID"),out var partner)?partner.Position:At(target.Child("transform"));
            actor["DistanceToDestination"]=Vector3.Distance(at,p.Position);
            FavorFrame(p,distracting!,dt);
            if(actor.Int("Distracting")==0){
                ResumeStudent(p);
                if(target!=null&&people.TryGetValue(target.Int("StudentID"),out var t)&&target.Int("Routine")!=0)ResumeStudent(t);
            }else if(actor.Int("Distracted")!=0){
                p.Arrived=true;
                p.Pose=12;
                p.Yaw=Angle(p.Transform);
            }else SteerFavor(p,at,dt,.89f);
            return true;
        }
        var spot=manager.Child("GoAwaySpots").ArrayOf("List")[p.Id] as Slot;
        if(actor.Read("CurrentDestination")!=spot)FavorFrame(p,leaving!,0);
        if(spot!=null)SteerFavor(p,At(spot),dt,.43f);
        if(spot==null||p.Arrived||p.Next>=p.Path.Count)FavorFrame(p,leaving!,dt);
        if(actor.Int("GoAway")==0)ResumeStudent(p);
        return true;
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolFavor(int id)=>live!.SchoolFavor(id);
}
