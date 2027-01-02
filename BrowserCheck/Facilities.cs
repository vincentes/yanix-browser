using System.Text.Json;
using Microsoft.JSInterop;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player{
    readonly Dictionary<int,Prop> facilities=[];
    readonly HashSet<Slot> cans=[];
    int snacks,drinks;
    bool checkingSight;
    void PrepareFacilities(){
        facilities.Clear();cans.Clear();snacks=drinks=0;
        PrepareVending();
        fuel=500000;
        foreach(var record in data.GetProperty("locations").GetProperty("SchoolScene").EnumerateObject()){
            var meta=record.Value;
            string kind=meta.GetProperty("type").GetString()!;
            if(!meta.GetProperty("active").GetBoolean())continue;
            int id=int.Parse(record.Name);
            var s=Node(0,id);
            if(kind=="DrinkingFountainScript"){BindFountain(s,id,meta);continue;}
            var label=kind switch{
                "SinkScript"=>"Sink",
                "YandereShowerScript"=>"Changing room",
                "VendingMachineScript"=>s.Int("SnackMachine")!=0?"Snack machine":"Drink machine",
                "IncineratorScript"=>"Incinerator",
                "BentoScript" when s.Int("ID") is 11 or 1 && manager.Int("Eighties")==0&&manager.Int("Week")==1&&manager.Int("MissionMode")==0&&items["ClockScript"].Int("Weekday")==1=>s.Int("ID")==1?"Senpai’s lunch":"Osana’s lunch",
                _=>null
            };
            if(label==null)continue;
            long tid=meta.GetProperty("tid").GetInt64();
            var a=meta.GetProperty("at");
            var t=Node(0,tid);s["transform"]=t;s["Yandere"]=root;s["StudentManager"]=manager;
            t["position"]=Vec(a[0].GetSingle(),a[1].GetSingle(),a[2].GetSingle());
            t["rotation"]=Rotation(a[3].GetSingle());
            s["gameObject"]=s.Read("m_GameObject")??new Slot();
            if(kind!="BentoScript")s.Child("gameObject")["active"]=1;
            var prompt=PreparePrompt(s.Child("Prompt"));prompt["Yandere"]=root;prompt["enabled"]=1;
            if(kind=="VendingMachineScript")foreach(var item in s.ArrayOf("Cans").OfType<Slot>())cans.Add(item);
            if(kind=="BentoScript"){
                s.Child("gameObject")["BentoScript"]=s;
                manager.Child("Portal")["PortalScript"]=portal;
            }
            Run(kind,"Start",s);
            facilities[id]=new Prop(id,kind,label,tid,s);
        }
    }
    static bool FacilityAvailable(Prop p)=>p.Type!="BentoScript"||
        p.Script.Int("enabled")!=0&&p.Script.Child("gameObject").Int("active")!=0;
    object FacilityViews()=>facilities.Values.Where(FacilityAvailable).Select(p=>new{
        id=p.Key,name=p.Name,type=p.Type,at=PropXYZ(p.Script),price=p.Script.Int("Price"),
        caption=p.Type=="VendingMachineScript"?p.Script.Child("Prompt").ArrayOf("Text")[0]:null,
        distance=p.Type=="VendingMachineScript"?p.Script.Child("Prompt").Num("MinimumDistance"):2.15f,
        ready=p.Script.Int("Ready")!=0&&p.Script.Num("Timer")<=0,
        busy=p.Script.Num("Timer")>0,used=p.Script.Int("Poison")!=0,
    });
    // Dispatch one self-contained action in the installed player's movement controller.
    // The conditional branch identifies both boundaries in this specific build.
    void PlayerAction(string field){
        var method=module.GetType("YandereScript").Methods.Single(m=>m.Name=="UpdateMovement");
        var guard=method.Body.Instructions.Last(i=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference f&&f.Name==field&&i.Previous.OpCode.Code==Code.Ldarg_0&&i.Next.OpCode.Code is Code.Brfalse or Code.Brfalse_S);
        var saved=stopAt;
        stopAt=(Instruction)guard.Next.Operand;
        try{Execute(method,root,[],guard.Previous);}
        finally{stopAt=saved;}
    }
    void UseShower(Slot s){
        if(root.Num("bloodiness")<=0||root.Int("Chased")!=0||root.Int("Chasers")>0)return;
        if(Equipped!=null)Run("YandereScript","Unequip",root);
        // A single off-screen change. The renderer keeps the regular school outfit.
        var outfit=root["Schoolwear"];
        bool cleanUniform=root.Int("Schoolwear")>0&&root.Int("WearingRaincoat")==0&&police.Int("BloodyClothing")>0;
        root["Schoolwear"]=0;
        try{
            s.Child("BatheSpot")["position"]=root.Child("transform").Child("position");
            s.Child("BatheSpot")["rotation"]=root.Child("transform").Child("rotation");
            Press(s,"YandereShowerScript",0);
            ((Slot)s.Child("Prompt").ArrayOf("Circle")[0]!)["fillAmount"]=1f;
            for(int i=0;i<205&&s.Int("UpdateCurtain")!=0;i++){
                Run("YandereShowerScript","Update",s);
                if(root.Int("Bathing")!=0)PlayerAction("Bathing");
            }
        }finally{root["Schoolwear"]=outfit;}
        // This changing room replaces the whole outfit off screen. No dropped
        // clothing object exists to account for the worn uniform afterwards.
        if(cleanUniform&&root.Num("bloodiness")==0){
            police["BloodyClothing"]=police.Int("BloodyClothing")-1;
            if(root.Int("ClubAttire")==0&&root.Int("Schoolwear")!=2){
                string stock=root.Int("CurrentUniformOrigin")==1?"OriginalUniforms":"NewUniforms";
                manager[stock]=manager.Int(stock)+1;
            }
        }
    }
    void Press(Slot s,string kind,int index){
        var prompt=s.Child("Prompt");
        prompt["InView"]=1;prompt["Hidden"]=0;prompt["DistanceSqr"]=.45f;
        ((Slot)prompt.ArrayOf("Circle")[index]!)["fillAmount"]=0f;
        Run(kind,"Update",s);
    }
    public string Facility(int id,int choice,int[] witnesses){
        if(scene!="SchoolScene"||!facilities.TryGetValue(id,out var p))throw new InvalidOperationException("Unknown facility");
        fuel=2000000;key="";delta=1f/30;notification=null;
        var s=p.Script;
        string? note=null;
        switch(p.Type){
            case "SinkScript":
                if(Equipped is not Slot weapon || weapon.Int("Bloody")==0||s.Int("WashingDisabled")!=0){note="Nothing to wash";break;}
                var spot=s.Child("WashPosition");
                spot["position"]=root.Child("transform").Child("position");
                spot["rotation"]=root.Child("transform").Child("rotation");
                Press(s,p.Type,1);PlayerAction("CleaningWeapon");
                if(weapon.Int("Bloody")==0)note="Washed "+weapon["Name"];
                break;
            case "YandereShowerScript":
                UseShower(s);
                note=root.Num("bloodiness")==0?"Changed into a clean uniform":"Changing unavailable";
                break;
            case "VendingMachineScript":
                float before=inventory.Num("Money");
                Press(s,p.Type,0);
                if(inventory.Num("Money")<before){
                    if(s.Int("Sabotaged")!=0)note="The machine is jammed.";
                    else if(s.Int("SnackMachine")!=0)snacks++;
                    else drinks++;
                }
                break;
            case "IncineratorScript":
                if(s.Num("Timer")>0){note="Already running";break;}
                if(choice==3&&Equipped is Slot w&&(w.Int("MurderWeapon")!=0||w.Int("Bloody")!=0)){
                    Press(s,p.Type,3);
                    for(int i=0;i<65;i++){
                        Run("IncineratorScript","Update",s);
                        if(w.Child("gameObject").Int("active")!=0)Run("WeaponScript","LateUpdate",w);
                    }
                    note="Deposited "+w["Name"];
                }else if(choice==0&&s.Int("Ready")!=0&&s.Int("CannotIncinerate")==0){
                    Press(s,p.Type,0);note="Incinerator started";
                }else note="Nothing to deposit";
                break;
            case "BentoScript":
                if(!FacilityAvailable(p))break;
                string[] kinds=["Emetic","Lethal","Sedative","Headache"];
                if(choice<0||choice>=kinds.Length||inventory.Int(kinds[choice]+"Poisons")<1||s.Int("Poison")>0||items["ClockScript"].Num("HourTime")>=13f){note="Unavailable";break;}
                manager["YandereVisible"]=I(witnesses.Length!=0);
                checkingSight=true;
                try{Press(s,p.Type,choice);}finally{checkingSight=false;}
                if(s.Int("Poison")!=0){
                    var spotB=s.Child("PoisonSpot");spotB["position"]=root.Child("transform").Child("position");
                    spotB["rotation"]=root.Child("transform").Child("rotation");
                    Run("YandereScript","UpdatePoisoning",root);s["BeingPoisoned"]=0;
                    note=p.Name+" altered";
                }
                break;
        }
        _=Clock(1);
        return Pack(note??notification);
    }
}
public static partial class BrowserPlayer{
    [JSInvokable] public static string Facility(int id,int choice,int[] witnesses)=>live!.Facility(id,choice,witnesses);
}
