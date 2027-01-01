using System.Text.Json;
using Microsoft.JSInterop;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    Slot schoolbag=>manager.Child("RivalBookBag");
    bool BagAvailable=>schoolbag.Int("Initialized")!=0&&schoolbag.Child("gameObject").Int("active")!=0&&
        schoolbag.Child("Prompt").Int("enabled")!=0&&schoolbag.Read("Rival") is Slot rival&&rival.Int("BagPlaced")!=0;

    FavorRange? returnBag;
    void TickRivalBag(Resident p,float dt){
        if(p.Id!=manager.Int("RivalID")||p.Current.Action is not ("Clean" or "Read")||!BagAvailable)return;
        if(p.Current.Action=="Read"&&(schoolClock.Int("Period")!=4||schoolbag.Int("BorrowedBook")!=0))return;
        // Re-enter the guarded block which retrieves a bag at cleaning time
        // or sends its owner after a missing book between classes.
        if(returnBag==null){
            PrepareFavorRanges();
            var code=favorRoutine!.Body.Instructions;
            bool Reads(Instruction i,string name)=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference f&&f.Name==name;
            var first=code.First(i=>Reads(i,"RivalBookBag"));
            var test=code.TakeWhile(i=>i!=first).Last(i=>Reads(i,"Rival"));
            returnBag=new(test.Previous,(Instruction)test.Next.Operand);
        }
        FavorFrame(p,returnBag,dt);
        if(p.Current.Action=="Read")RefreshBagPlan(p);
    }
    void RefreshBagPlan(Resident p){
        var previous=p.Current;
        p.Plan=Schedule(p.Script);
        if(previous.Action!=p.Current.Action||previous.Place!=p.Current.Place)SetPhase(p,p.Phase);
    }

    object? RivalBagView(){
        if(!BagAvailable)return null;
        int bagId=schoolbag.Child("Rival").Int("StudentID");
        var t=schoolbag.Child("transform");
        var prompt=schoolbag.Child("Prompt");
        return new{id=bagId,at=Coords(t.Child("position")),yaw=t.Child("eulerAngles").Num("y")*MathF.PI/180,
                   caption=prompt.ArrayOf("Text")[0],distance=prompt.Num("MinimumDistance")};
    }

    public string InspectRivalBag(string button,int[] witnesses){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var bag=schoolbag;
        bool open=bag.Child("Window").Int("active")!=0;
        if(button=="Open"?open||!BagAvailable:!open)return "{\"open\":false}";
        var prompt=bag.Child("Prompt");
        fuel=1000000;horizontal=vertical=0;notification=null;delta=1f/30;
        if(!open){
            checkingSight=true;
            manager["YandereVisible"]=I(witnesses.Length!=0);
            ((Slot)prompt.ArrayOf("Circle")[0]!)["fillAmount"]=0f;
        }
        try{
            Control(bag,button);
            Run("GenericRivalBagScript","Update",bag);
            SettlePromptBar();
        }finally{
            checkingSight=false;key="";
        }
        if(button=="A"&&bag.Read("Rival") is Slot rival&&people.TryGetValue(rival.Int("StudentID"),out var p))RefreshBagPlan(p);
        return JsonSerializer.Serialize(new{open=bag.Child("Window").Int("active")!=0,
            menu=bag.Int("Menu"),row=bag.Int("Selected"),limit=bag.Int("Limit"),message=notification,
            reading=bag.Int("ShowMagazine")!=0||bag.Int("ShowDiary")!=0,
            magazine=bag.Child("Magazine").Child("localEulerAngles").Num("z"),
            diary=bag.Child("Diary").Child("localEulerAngles").Num("z"),
            pivot=bag.Child("Pivot").Child("localEulerAngles").Num("y")});
    }
}
public static partial class BrowserPlayer{
    [JSInvokable] public static string InspectRivalBag(string button,int[] witnesses)=>live!.InspectRivalBag(button,witnesses);
}
