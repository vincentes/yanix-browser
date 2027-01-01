using System.Numerics;
using System.Text.Json;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    Slot bakeSale=>manager.Child("BakeSale");

    void PrepareBakeSale(JsonElement info){
        fuel=2400000;
        foreach(int id in new[]{12,21,22,23,24,25}){
            if(manager.ArrayOf("Students")[id] is not Slot actor)continue;
            actor["ClubMemberID"]=id==12?0:id-20;
            if(id>21){
                var motions=SchoolData.GetProperty("templates")[actor.Int("Male")].GetProperty("eventMotions");
                foreach(string name in actor.ArrayOf("AnimationNames").OfType<string>())
                    if(motions.TryGetProperty(name,out var clip))actor.Child("CharacterAnimation").Child(name)["length"]=clip.GetSingle();
                Run("StudentScript","PickRandomAnim",actor);
            }
            foreach(var move in new[]{"LeanAnim","IdleAnim","WalkAnim"})
                if(string.IsNullOrEmpty(actor.Read("Original"+move) as string))actor["Original"+move]=actor.Read(move);
        }
        if(manager.ArrayOf("Students")[1] is Slot senpai){
            // StudentScript.Start moves both reading periods away from the stall.
            ContactBlock("StudentScript","Start",senpai,0x093d,0x0977);
            Run("StudentScript","GetDestinations",senpai);
        }
        Run("StudentManagerScript","Week2RoutineAdjustments",manager);
        if(SchoolData.TryGetProperty("sale",out var source)){
            bakeSale.Child("MoneyRenderer").Child("shapes")["0"]=source.GetProperty("empty").GetSingle();
            foreach(var label in source.GetProperty("labels").EnumerateArray())
                if(label.GetProperty("amount").GetBoolean())bakeSale.Child("ProfitLabel")["text"]=label.GetProperty("text").GetString();
        }
        if(bakeSale.Read("Flowers")!=null)Run("BakeSaleScript","Start",bakeSale);
        if(info.TryGetProperty("service",out var service)){
            foreach(var actor in pupils){
                int sex=actor.Int("Male");
                var lengths=info.GetProperty("actors")[sex].GetProperty("lengths");
                var anim=actor.Child("CharacterAnimation");
                foreach(var key in service[sex].EnumerateArray()){
                    var name=key.GetString()!;
                    var state=anim.Child(name);
                    state["length"]=lengths.GetProperty(name).GetSingle();
                    state["speed"]=1f;
                }
            }
        }
    }

    // Read the live script's material, blend-shape and transform choices. A
    // held tray uses the right hand as parent. On the table it is in world space.
    object? SaleView(){
        if(manager.Int("Week")!=2||manager.Int("Eighties")!=0||bakeSale.Child("gameObject").Int("active")==0)return null;
        int Poster(Slot renderer){
            if(renderer.Read("materials") is not object?[] parts||parts[1] is not Slot face)return 0;
            return face.Read("mainTexture") is not Slot image?0:image==bakeSale.Read("Apology")?2:image==bakeSale.Read("AmaiPoster")?1:0;
        }
        var trays=new List<object>();
        foreach(int id in new[]{12,21,22,23,24,25}){
            if(!people.TryGetValue(id,out var p)||p.Script.Read("MyPlate") is not Slot tray)continue;
            if(p.Script.Int("BakeSalePhase")==1&&tray.Read("parent")==p.Script.Read("RightHand")){
                if(!p.Finished&&tray.Child("gameObject").Int("active")!=0)
                    trays.Add(new{id,at=Coords(tray.Child("localPosition")),angles=Coords(tray.Child("localEulerAngles"))});
            }else if(p.Script.Int("BakeSalePhase")==2)
                trays.Add(new{id,at=Coords(tray.Child("position")),yaw=Angle(tray)});
        }
        return new{trays,profit=bakeSale.Child("ProfitLabel").Read("text"),
            weight=bakeSale.Child("MoneyRenderer").Child("shapes").Num("0"),
            posters=bakeSale.ArrayOf("Poster").OfType<Slot>().Select(Poster)};
    }

    void ChangeSalePeriod(Slot clock){
        int prior=fuel;
        try{
            fuel=1500000;
            Run("ClockScript","ChangePeriod",clock);
            foreach(int id in new[]{12,21,22,23,24,25}){
                if(!people.TryGetValue(id,out var p))continue;
                p.Plan=Schedule(p.Script);
                if(p.Current.Action=="BakeSale"&&p.Script.Int("InEvent")==0)Destination(p);
            }
        }finally{fuel=prior;}
    }

    bool SaleOpen=>manager.Int("Week")==2&&manager.Int("Eighties")==0&&
        bakeSale.Child("gameObject").Int("active")!=0&&bakeSale.Int("enabled")!=0&&bakeSale.Int("ShutDown")==0;

    void TickBakeSale(float dt){
        if(!SaleOpen)return;
        if(bakeSale.Read("CurrentCustomer") is Slot buyer&&
           (buyer.Int("BakeSale")==0||!people.TryGetValue(buyer.Int("StudentID"),out var p)||p.Finished))
            bakeSale["CurrentCustomer"]=null;
        // Avoid the controller's wraparound search if this profile has no shoppers left.
        if(bakeSale.Num("Timer")+dt>30f&&!order.Any(p=>p.Id is >=2 and <=9 or >=26 and <=86&&!p.Finished))return;
        var input=(delta,scale,fuel);
        delta=dt;scale=1;fuel=250000;
        try{Run("BakeSaleScript","Update",bakeSale);}
        finally{(delta,scale,fuel)=input;}
    }

    void SaleFrame(Resident p,FavorRange range,float dt){
        var prior=(inSchoolEvent,scale,fuel);
        try{
            inSchoolEvent=true;scale=1;
            EventParticipant(p,0);
            StepClip(p.Script.Child("CharacterAnimation"),dt);
            FavorFrame(p,range,dt);
        } finally{(inSchoolEvent,scale,fuel)=prior;}
    }

    // Advance only the moving cast and shoppers at gesture granularity during
    // a time skip. The rest of the school still steps at minute boundaries.
    bool SkipSale(float elapsed,float hour){
        if(manager.Int("Week")!=2||manager.Int("Eighties")!=0||bakeSale.Child("gameObject").Int("active")==0)return false;
        if(!order.Any(p=>p.Current.Action=="BakeSale"||p.Script.Int("BakeSale")!=0||p.Script.Int("Vomiting")!=0))return false;
        var active=new HashSet<int>(rivalActors){1,12,21,22,23,24,25};
        int count=Math.Max(1,(int)MathF.Ceiling(elapsed/.2f));
        float step=elapsed/count;
        for(int j=0;j<count;j++){
            TickSchoolEvents(step);
            TickFridayCake(step);
            TickRivalDay(step);
            TickBakeSale(step);
            foreach(var p in order){
                if(!active.Contains(p.Id)){
                    if(p.Script.Int("BakeSale")==0&&p.Script.Int("Vomiting")==0&&!rivalActors.Contains(p.Id))continue;
                    active.Add(p.Id);
                }
                TickResident(p,step,hour);
            }
        }
        foreach(var p in order)if(!active.Contains(p.Id))TickResident(p,elapsed,hour);
        return true;
    }

    // The same meeting branch handles the queue, interleaved gestures, payment,
    // eating, and departure. Only navigation between its two stops lives here.
    FavorRange? buying;
    bool TickCustomer(Resident p,float dt){
        var actor=p.Script;
        if(actor.Int("BakeSale")==0||actor.Read("MeetSpot") is not Slot spot)return false;
        if(actor.Read("CurrentDestination")!=spot){
            actor["CurrentDestination"]=spot;
            actor.Child("Pathfinding")["target"]=spot;
        }
        if(actor.Read("SaleTarget")!=spot){
            actor["SaleTarget"]=spot;
            actor.Child("Pathfinding")["speed"]=p.Speed;
            p.Arrived=false;p.SteerTimer=0;
            p.Next=0;p.Path.Clear();
        }
        var target=At(spot);
        if(Vector3.DistanceSquared(target,p.Position)>.04f){
            SteerFavor(p,target,dt,.2f);
            if(p.Next>=p.Path.Count&&Vector3.DistanceSquared(target,p.Position)<1.21f){
                var d=target-p.Position;
                if(d.LengthSquared()>.0001f)p.Position+=Vector3.Normalize(d)*Math.Min(d.Length(),p.Speed*dt);
                p.Pose=1;
            }
            return true;
        }
        p.Arrived=true;
        p.Position=target;
        p.Yaw=Turn(p.Yaw,Angle(spot),dt);
        p.Pose=20;
        if(buying==null){
            PrepareFavorRanges();
            var code=favorRoutine!.Body.Instructions;
            var tick=code.Single(i=>i.OpCode.Code==Code.Stfld&&i.Operand is FieldReference{Name:"MeetTimer"}&&i.Previous.OpCode.Code==Code.Add);
            var exit=code.Single(i=>i.Operand is MethodReference{Name:"StopMeeting"});
            buying=new(tick.Previous.Previous.Previous.Previous.Previous,(Instruction)exit.Next.Operand);
        }
        SaleFrame(p,buying,dt);
        if(actor.Int("BakeSale")==0){
            actor["SaleTarget"]=null;
            p.Pose=0;
            if(actor.Int("Vomiting")==0)ResumeStudent(p);
        }
        return true;
    }
}
