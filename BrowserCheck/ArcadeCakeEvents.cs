using System.Numerics;
using System.Text.Json;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    ArcadeRuntime? cake;
    Slot icing=>items["VandalizeCakeMinigameScript"];
    Slot sculpture=>icing.Child("Sabotage");
    Slot cakeEvent=>manager.Child("CakeEvent");
    Slot cakeMorning=>Node(0,data.GetProperty("cake").GetProperty("morning").GetInt64());
    Slot cakeNormal=>sculpture.Child("NormalEvent");
    Slot cakeChanged=>sculpture.Child("SabotagedEvent");

    bool FridayCakeDay(){
        if(manager.Int("Eighties")!=0||manager.Int("CustomMode")!=0||manager.Int("MissionMode")!=0)return false;
        if(manager.Int("Week")!=cakeEvent.Int("Week"))return false;
        return I(Run("DateGlobals","get_Weekday",null))==cakeEvent.Int("Day");
    }

    void PrepareFridayCake()
    {
        cake=null;
        fuel=1500000;
        if(!FridayCakeDay())return;
        var actors=manager.ArrayOf("Students");
        if(actors[manager.Int("RivalID")] is not Slot rival||actors[1] is not Slot senpai)return;

        var info=data.GetProperty("cake");
        var bag=manager.Child("RivalBookBag");
        PreparePrompt(bag.Child("Prompt"))["Yandere"]=root;
        Run("GenericRivalBagScript","Start",bag);
        Run("StudentScript","CheckIfWeNeedToPlaceBag",rival);
        foreach(var entry in info.GetProperty("transforms").EnumerateObject()){
            var t=Node(0,long.Parse(entry.Name));
            var row=entry.Value;
            var p=row[1];var q=row[2];
            t["position"]=Vec(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle());
            var facing=Vector3.Transform(Vector3.UnitZ,new Quaternion(q[0].GetSingle(),q[1].GetSingle(),q[2].GetSingle(),q[3].GetSingle()));
            float yaw=MathF.Atan2(facing.X,facing.Z);
            t["rotation"]=Rotation(yaw);
            t["eulerAngles"]=Vec(0,yaw*180/MathF.PI,0);
            t["transform"]=t;
        }
        foreach(var row in info.GetProperty("audio").EnumerateArray())
            ((Slot)Decode(row[0])!)["length"]=row[1].GetSingle();
        foreach(var actor in new[]{rival,senpai}){
            var animation=actor.Child("CharacterAnimation");
            foreach(var motion in info.GetProperty("actors")[actor.Int("Male")+1].GetProperty("clips").EnumerateArray()){
                var state=animation.Child(motion[0].GetString()!);
                state["length"]=motion[1].GetSingle();state["speed"]=1f;
            }
            actor.Child("SmartPhone")["active"]=0;
            actor.Child("CameraFlash")["active"]=0;
        }
        foreach(var episode in new[]{cakeEvent,cakeNormal,cakeChanged}){
            var spy=episode.Child("SpyPrompt");
            spy.Child("SpyCamera")["active"]=0;
        }
        cakeMorning.Child("ObjectToActivate")["active"]=0;
        sculpture.Child("m_GameObject")["active"]=0;
        icing.Child("m_GameObject")["active"]=0;
        Run("RivalMorningEventManagerScript","Start",cakeMorning);
        cake=new ArcadeRuntime(this,info);
        cake.SetUpCake(false);
    }

    bool FridayConversation(Resident p){
        if(cake==null||cakeMorning.Int("enabled")==0||cakeMorning.Int("Phase")==0||
           p.Script!=cakeMorning.Read("Rival")&&p.Script!=cakeMorning.Read("Senpai"))return false;
        p.Pose=20;
        return true;
    }

    void TickFridayCake(float dt)
    {
        if(cake==null||dt<=0||schoolClock.Int("Period")==0||!cake.SameCampus())return;
        if(!people.TryGetValue(manager.Int("RivalID"),out var rival)||!people.TryGetValue(1,out var senpai))return;
        var input=(delta,scale,key,fuel,inSchoolEvent);
        delta=dt;scale=1;key="";fuel=1800000;inSchoolEvent=true;
        try{
            EventParticipant(rival,dt);
            EventParticipant(senpai,dt);
            if(cakeMorning.Int("enabled")!=0){
                int phase=cakeMorning.Int("Phase");
                Run("RivalMorningEventManagerScript","Update",cakeMorning);
                if(phase==0&&cakeMorning.Int("Phase")>0){
                    var cast=new[]{senpai,rival};
                    for(int i=0;i<cast.Length;i++){
                        var p=cast[i];
                        p.Position=At(p.Transform);p.Path.Clear();p.Arrived=true;
                        p.Yaw=Angle((Slot)cakeMorning.ArrayOf("Location")[i+1]!);
                        p.Transform["rotation"]=Rotation(p.Yaw);
                        p.Script["EventRouting"]=1;
                    }
                }
            }
            void Update(Slot episode){
                if(episode.Int("enabled")!=0&&episode.Child("gameObject").Int("active")!=0)
                    TickRivalEpisode(episode,dt);
            }
            Update(cakeEvent);Update(cakeNormal);Update(cakeChanged);
        }finally{(delta,scale,key,fuel,inSchoolEvent)=input;}
    }

    // While at a bake-sale prep point StudentScript.UpdateRoutine times food
    // preparation, moves the destination to the courtyard and picks up a plate.
    // At the second stop the same branch puts it down and resumes conversations.
    FavorRange? catering;
    void ServeCake(Resident p,float dt){
        var actor=p.Script;
        if(manager.Int("Eighties")!=0||manager.Int("Week")!=2||
           p.Id!=12&&p.Id is <21 or >25)return;
        if(actor.Read("MyPlate")==null){
            actor["ClubMemberID"]=p.Id==12?0:p.Id-20;
            actor["MyPlate"]=manager.ArrayOf("BakeSalePlates")[actor.Int("ClubMemberID")];
            actor["OriginalLeanAnim"]=actor.Read("LeanAnim");
        }
        if(catering==null){
            PrepareFavorRanges();
            var check=favorRoutine!.Body.Instructions.First(i=>i.OpCode.Code==Code.Ldfld&&
                i.Operand is FieldReference{Name:"ShutDown",DeclaringType.Name:"BakeSaleScript"});
            var first=check.Previous.Previous.Previous;
            var after=(Instruction)((Instruction)check.Next.Operand).Previous.Operand;
            catering=new(first,after);
        }
        int phase=actor.Int("BakeSalePhase");
        // Adjacent stations can quantize to the same navmesh cell.
        if(p.Destination is Slot spot&&Vector3.DistanceSquared(p.Position,At(spot))<1.21f)
            p.Position=Vector3.Lerp(p.Position,At(spot),Math.Min(1,6*dt));
        SaleFrame(p,catering,dt);
        if(actor.Int("StopRotating")!=0)p.Yaw=Angle(p.Transform);
        if(bakeSale.Int("ShutDown")!=0)p.Pose=20;
        else if(phase==0){
            p.Pose=actor.Int("StopRotating")==0?33:20;
            if(actor.Int("BakeSalePhase")==1)Destination(p);
        }else if(phase==2&&p.Id!=21)p.Pose=20;
    }

    bool SkipFridayCake(float elapsed,float hour)
    {
        if(cake==null||!cake.SameCampus())return false;
        if(cakeMorning.Int("enabled")==0&&cakeEvent.Int("enabled")==0&&
           (hour<cakeNormal.Num("StartTime")||hour>cakeNormal.Num("EndTime")+1))return false;
        var pair=AmbientAt(hour);
        int count=Math.Max(1,(int)MathF.Ceiling(elapsed/.2f));
        float step=elapsed/count;
        int id=manager.Int("RivalID");
        for(int j=0;j<count;j++){
            if(pair!=null){StepDialogue(step);TickAmbient(step);TickAmbientPair(pair,step,hour);}
            TickFridayCake(step);
            if(people.TryGetValue(id,out var rival))TickResident(rival,step,hour);
            if(people.TryGetValue(1,out var senpai))TickResident(senpai,step,hour);
        }
        foreach(var p in order)if(p.Id!=1&&p.Id!=id&&pair?.Includes(p.Id)!=true)TickResident(p,elapsed,hour);
        return true;
    }
}
