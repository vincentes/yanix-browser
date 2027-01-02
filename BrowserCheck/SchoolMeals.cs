using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    int sitAndEat;
    FavorRange? takeMeal,putAwayMeal;

    void PrepareLunchProps(){
        fuel=200000;
        foreach(var actor in pupils){
            if(string.IsNullOrEmpty(actor.Read("OriginalWalkAnim") as string))actor["OriginalWalkAnim"]=actor.Read("WalkAnim");
            var fields=SchoolData.GetProperty("templates")[actor.Int("Male")].GetProperty("lunchItems");
            foreach(string name in new[]{"Bento","Lid"}){
                var at=fields.GetProperty(name);
                var item=actor.Child(name);
                var t=item.Child("transform");
                t["localPosition"]=Vec(at[0].GetSingle(),at[1].GetSingle(),at[2].GetSingle());
                t["localEulerAngles"]=Vec(at[3].GetSingle(),at[4].GetSingle(),at[5].GetSingle());
                t["parent"]=name=="Bento"?actor.Read("LeftItemParent"):actor.Child("Bento").Child("transform");
                item["active"]=I(name=="Lid");
            }
            var lunch=actor.Child("MyBento");
            int id=actor.Int("StudentID");
            lunch["StudentID"]=id;
            // In the fourth week the rival and five classmates cook at
            // neighboring stations. Her own timetable already has this slot.
            if(id is >=6 and <=10&&manager.Int("Eighties")!=0&&manager.Int("Week")==4&&
               manager.Int("CustomMode")==0&&manager.Int("MissionMode")==0&&manager.ArrayOf("Students")[14]!=null){
                var meal=(Slot)actor.ArrayOf("ScheduleBlocks")[4]!;
                meal["destination"]="EightiesSpot";
                meal["action"]="PrepareFood";
                fuel=350000;
                Run("StudentScript","GetDestinations",actor);
            }
            PreparePrompt(lunch.Child("Prompt"))["Yandere"]=root;
            Run("GenericBentoScript","Start",lunch);
            lunch["dish"]=Array.FindIndex(lunch.ArrayOf("FoodVariant"),item=>item is Slot food&&food.Int("active")!=0);
        }
    }

    // Re-enter the installed routine at either edge of a lunch break. The
    // character controller owns handedness, placement and hiding its props.
    void PrepareMeals(){
        PrepareLunchProps();
        if(takeMeal!=null)return;
        sitAndEat=I(module.GetType("StudentActionType").Fields.Single(f=>f.Name=="SitAndEatBento").Constant);
        PrepareFavorRanges();
        var code=favorRoutine!.Body.Instructions;
        bool Read(Instruction i,string name)=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference field&&field.Name==name;
        var eat=code.First(i=>Read(i,"EatAnim"));
        var before=code.TakeWhile(i=>i!=eat).ToArray();
        var test=before.Last(i=>Read(i,"Poisoned")).Next;
        takeMeal=new(test.Next,(Instruction)test.Operand);
        var empty=before.First(i=>Read(i,"Bento"));
        putAwayMeal=new(empty.Previous,(Instruction)empty.Next.Next.Next.Operand);
    }

    bool TickMeal(Resident p,float dt){
        var actor=p.Script;
        if(actor.Int("InEvent")!=0)return false;
        if(actor.Int("MealReaction")!=0||actor.Int("RetrievingMedicine")!=0)
            return TickMealReaction(p,dt);
        if(p.Arrived&&p.Current.Action=="PrepareFood"&&actor.Int("Talking")==0)
            return PrepareLunchTray(p,dt);
        if(p.Arrived&&p.Current.Code==sitAndEat&&actor.Int("Talking")==0){
            if(actor.Int("MealStarted")==0||actor.Child("Bento").Child("transform").Read("parent")==null){
                FavorFrame(p,takeMeal!,dt);
                actor["MealStarted"]=1;
                actor["MealSeat"]=Values(p.Position);
                actor["MealFacing"]=p.Yaw;
            }
            // Reloading an older school save can resume halfway through a
            // lunch where the prop was already picked up.
            if(p.Id>1&&actor.Child("MyBento").Int("Tampered")!=0)return StartMealReaction(p);
        }else if(actor.Int("MealStarted")!=0||actor.Child("Bento").Int("active")!=0){
            if(p.Current.Code==sitAndEat&&actor.Child("Bento").Child("transform").Read("parent")==null)
                return false;
            FavorFrame(p,putAwayMeal!,dt);
            actor["MealStarted"]=0;
        }
        return false;
    }
    void RecoverFromLunch(Resident p,float dt){
        EventParticipant(p,dt);
        var prior=(delta,scale,inSchoolEvent,fuel);
        inSchoolEvent=true;
        // MoveTowardsTarget uses a 10x interpolation factor. Keep it
        // bounded while the animation cursor advances by the full step.
        delta=Math.Min(dt,.1f);scale=1;
        fuel=450000;
        try{Run("StudentScript","UpdateVomiting",p.Script);}
        finally{(delta,scale,inSchoolEvent,fuel)=prior;}
    }
    static object TrayView(Resident p){
        var actor=p.Script;
        object Item(string field){
            var t=actor.Child(field).Child("transform");
            string parent=t.Read("parent") is not Slot source?"bench":
                source==actor.Read("RightHand")?"right":field=="Lid"?"box":"left";
            return new{parent,position=Coords(t.Child(parent=="bench"?"position":"localPosition")),
                angles=Coords(t.Child(parent=="bench"?"eulerAngles":"localEulerAngles"))};
        }
        return new{
            id=p.Id,dish=actor.Child("MyBento").Int("dish"),box=Item("Bento"),
            lid=actor.Child("Lid").Int("active")!=0?Item("Lid"):null,
            sticks=actor.ArrayOf("Chopsticks").OfType<Slot>().Any(a=>a.Int("active")!=0)
        };
    }
}
