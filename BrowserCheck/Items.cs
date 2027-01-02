using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player {
    sealed record Prop(int Key,string Type,string Name,long Tid,Slot Script);
    readonly Dictionary<int,Prop> props=new();
    Slot? Equipped => root.ArrayOf("Weapon")[root.Int("Equipped")] as Slot;
    static readonly string[] Consumables=["Emetic","Sedative","Headache","Lethal"];
    void PrepareItems(){
        props.Clear();
        fuel=1000000;
        // HardwareMenuScript and MissionModeMenuScript store one selected
        // hardware slot. All other From Home objects stay inactive.
        int selected=I(Run("PlayerGlobals","get_BringingHardware",null));
        if(manager.Int("MissionMode")!=0){
            int required=I(Run("MissionModeGlobals","get_MissionRequiredWeapon",null));
            selected=required switch{31=>9,44=>2,45=>6,46=>8,47=>10,_=>selected};
        }
        var hardware=items.TryGetValue("HardwareManagerScript",out var source)?source.ArrayOf("Hardware"):[];
        var chosen=selected>0&&selected<hardware.Length?hardware[selected] as Slot:null;
        root.Child("WeaponMenu")["Yandere"]=root;
        root.Child("WeaponManager")["Yandere"]=root;
        foreach(var entry in data.GetProperty("locations").GetProperty("SchoolScene").EnumerateObject()){
            var meta=entry.Value;
            var type=meta.GetProperty("type").GetString()!;
            var label=meta.GetProperty("name").GetString()!;
            var id=int.Parse(entry.Name);
            bool fromHome=type=="WeaponScript"&&label.Contains("From Home");
            bool delivery=type=="PoisonBottleScript"&&MealDeliveries.Contains(id);
            if(!fromHome&&!delivery&&!meta.GetProperty("active").GetBoolean())continue;
            var s=Node(0,id);
            if(fromHome&&s!=chosen)continue;
            switch(type){
                case "WeaponScript":
                    if(label.Contains("Delinquent")||label is "Fragile Knife" or "KitchenKnifeInBlock")continue;
                    if(s.Read("Name") is string name&&name.Length>0)label=name;
                    // Restore the original Innocent flag and approach distance
                    // before pickup calls SuspicionCheck or a resident finds it.
                    ContactBlock("WeaponScript","Start",s,0x0234,0x026b);
                    var outlines=s.ArrayOf("Outline");
                    for(int i=0;i<outlines.Length;i++)outlines[i]??=new Slot();
                    s.Child("MyAudio");
                    s.Child("MyRigidbody")["isKinematic"]=1;
                    break;
                case "TaskPickupScript":
                    if(manager.Int("Eighties")!=0||s.Int("TaskObjectID") is not (4 or 11 or 37 or 41))continue;
                    label=s.Child("Prompt").ArrayOf("Text")[s.Int("ButtonID")]?.ToString()?.Trim()??label;
                    break;
                case "CraftableItemScript":
                    if(s.Int("ID") is not (1 or 2 or 5 or 7 or 8 or 9 or >=11 and <=20))continue;
                    label=s.Child("Prompt").ArrayOf("Text")[0]?.ToString()?.Trim()??label;
                    break;
                case "PoisonBottleScript": break;
                case "CollectibleScript":
                    if(s.Int("Type")==6)continue;
                    label=(s.Read("Name")?.ToString() switch{"HeadmasterTape"=>"Headmaster's tape","Tape"=>"Cassette","Manga"=>"Manga",_=>label})+" "+s.Int("ID");
                    break;
                default:continue;
            }
            long tid=meta.GetProperty("tid").GetInt64();
            var t=Node(0,tid);
            var a=meta.GetProperty("at");
            s["Yandere"]=root;
            s["transform"]=t;
            s["gameObject"]=s.Read("m_GameObject")??new Slot();
            var go=s.Child("gameObject");go["transform"]=t;go["name"]=label;
            if(type!="TaskPickupScript")go["active"]=1;
            // Bind the pooled models now. Their authored staging locations
            // must never expose a pickup before the phone order arrives.
            if(delivery||id==GarroteDelivery)go["active"]=0;
            if(delivery){go["poolId"]=go["mealDelivery"]=id;go["PoisonBottleScript"]=s;}
            t["gameObject"]=go;
            t["position"]=Vec(a[0].GetSingle(),a[1].GetSingle(),a[2].GetSingle());
            if(id==280017&&a[0].GetSingle()<8.25f)
                t["position"]=Vec(8.294f,a[1].GetSingle(),a[2].GetSingle());
            t["rotation"]=Rotation(a[3].GetSingle());
            s["StartingPosition"]=t["position"];s["StartingRotation"]=Vec(0,a[3].GetSingle()*180/MathF.PI,0);
            var p=PreparePrompt(s.Child("Prompt"));
            p["Yandere"]=root;p["enabled"]=1;
            if(type=="CollectibleScript")Run(type,"Start",s);
            props[id]=new Prop(id,type,label,tid,s);
        }
        PrepareGroundItems();
        PrepareSchoolWork();
        PrepareWeaponMenus();
        PrepareStorage();
        PrepareWearables();
        PrepareCleanup();
        PrepareDisposal();
        PrepareEliminations();
        PrepareKidnapping();
        PrepareSocialFrame();
        PrepareStealthThreats();
        BindRoomTriggers();
        PrepareWeight();
        PreparePoolSign();
        if(selected==1&&chosen!=null){
            // Clock.GivePlayerBroughtWeapon starts the pocket-sized item
            // unequipped. Larger hardware stays at the entrance rack.
            fuel=500000;
            chosen["UnequipImmediately"]=1;
            Run("WeaponScript","Equip",chosen);
        }
    }
    bool InHand(Slot item)=>root.ArrayOf("Weapon").Contains(item);
    bool OnFloor(Prop p){
        var s=p.Script;
        return s.Child("gameObject").Int("active")!=0&&s.Child("gameObject").Int("destroyed")==0&&s.Int("Disposed")==0&&!InHand(s)&&!Bagged(s)&&ToolHolder(s)==0&&s.Read("AssignmentOwner")==null;
    }
    static float[] PropXYZ(Slot s){
        var v=s.Child("transform").Child("position");
        return [v.Num("x"),v.Num("y"),v.Num("z")];
    }
    void PressPrompt(Slot s,int button){
        Press(s,props.Values.First(a=>a.Script==s).Type,button);
    }
    // YandereScript.Update selects the weapon and pickup layers by two
    // different animation arrays. Preserve the authored names in each era.
    string? Grip(){
        if(root.Int("Dipping")!=0)return null;
        if(root.Int("Mopping")!=0)return "f02_mopping_00";
        if(Equipped is Slot weapon)return root.ArrayOf("ArmedAnims").ElementAtOrDefault(weapon.Int("AnimID")) as string;
        if(root.Read("PickUp") is Slot item)return root.ArrayOf("CarryAnims").ElementAtOrDefault(item.Int("CarryAnimID")) as string;
        return null;
    }
    static int GrabButton(Prop p)=>p.Type switch{
        "WeaponScript"=>3,
        "TaskPickupScript"=>p.Script.Int("ButtonID"),
        _=>0
    };
    string Pack(string? message=null,ItemHint? pickup=null){
        bool reach=root.Num("ReachWeight")>0;
        root["ReachWeight"]=0f;
        var slots=root.ArrayOf("Weapon");
        bool reachBag=root.Num("ReachBagWeight")>0;
        root["ReachBagWeight"]=0f;
        return JsonSerializer.Serialize(new{
            hint=HeldItemHint(),pickup,
            weaponCase=WeaponCaseView(),sign=PoolSignView(),weight=WeightView(),wear=WearViews(),degloving=root.Int("Degloving")!=0,sleeves=root.Child("GloveAttacher").Child("newRenderer").Child("shapes").Num("0")>0,
            storage=StorageViews(),reachBag,purchases=PurchaseViews(),snack=OfferingSnack,
            message,notified=message!=null&&message==notification,panels=WeaponPanels(),grip=Grip(),reach,equipped=root.Int("Equipped"),money=inventory.Num("Money"),
            sanity=root.Num("sanity"),reputation=rep.Num("Reputation")+rep.Num("PendingRep"),stained=root.Num("bloodiness")>0,
            facilities=FacilityViews(),work=WorkViews(),snacks=PurchaseCount(),drinks=I(inventory.ArrayOf("ItemsCollected").ElementAtOrDefault(5)),dirty=Equipped?.Int("Bloody")==1,evidence=Equipped?.Int("MurderWeapon")==1,
            slots=slots.Select(slot=>(slot as Slot)?.Read("Name")),
            supplies=Consumables.ToDictionary(k=>k,k=>inventory.Int(k+"Poisons")),
            props=props.Values.Select(p=>new{id=p.Key,tid=p.Tid,name=p.Name,prompt=WeaponPrompt(p),button=GrabButton(p),distance=p.Script.Child("Prompt").Num("MinimumDistance"),at=PropXYZ(p.Script),active=OnFloor(p),stocked=Stocked(p),locked=LockedExhibit(p.Key),ground=p.Type=="WeaponScript"&&Detectable(p),holder=ToolHolder(p.Script),slot=Array.IndexOf(slots,p.Script),type=p.Type,turn=p.Script.Int("Type")==3})
        });
    }
    public string WeaponHold(int slot,float elapsed){
        if(scene!="SchoolScene"||slot is <0 or >2||!float.IsFinite(elapsed))
            throw new ArgumentException("Invalid equipment input");
        var timers=root.ArrayOf("DropTimer");
        for(int i=1;i<=2;i++)if(i!=slot)timers[i]=0f;
        if(slot==0||root.ArrayOf("Weapon")[slot] is not Slot weapon)return "null";
        // Run the installed DropWeapon routine so the per-slot timer,
        // undroppable flag, removal and unequip follow the original order.
        var previous=(key,delta,fuel);
        try{
            key="";delta=Math.Clamp(elapsed,0,.1f);fuel=1200000;
            Run("YandereScript","DropWeapon",root,slot);
            if(InHand(weapon))return "null";
            return Pack();
        }finally{(key,delta,fuel)=previous;}
    }
    // Live panel clearance belongs to a single input. Scripted NPC drops
    // and later actions must not inherit a previous closed-door measurement.
    (float Front,float Back,float Left)? release;
    public string CarryInput(string command,int id,float value,float[] ranges){
        if(ranges.Length!=3||ranges.Any(d=>!float.IsFinite(d)||d<0||d>1)||!float.IsFinite(value))
            throw new ArgumentException("Invalid release geometry");
        var previous=release;
        try{
            release=(ranges[0],ranges[1],ranges[2]);
            return command switch{
                "Hold"=>WeaponHold(id,value),
                "Store"=>SchoolStorage(id,(int)value),
                _=>Carry(command,id)
            };
        }finally{release=previous;}
    }
    // The nav scan has multiple stacked surfaces. Test each part of the
    // release path on the same walkable layer instead of jumping through a
    // wall or falling through a landing to whichever cell is closest.
    Vector3 DropLanding(Vector3 start,Vector3 move){
        if(nav==null)return start+move;
        var ground=start;
        int count=(int)MathF.Ceiling(move.Length()/.1f);
        for(int i=1;i<=count;i++){
            var sample=start+move*((float)i/count);
            sample.Y=ground.Y+.35f;
            if(nav.FloorBelow(sample) is not float floor||ground.Y-floor>.35f)break;
            sample.Y=floor;
            if(!nav.CanWalk(ground,sample))break;
            ground=sample;
        }
        return ground;
    }
    void ReleaseTool(Slot weapon){
        var body=root.Child("transform");
        var origin=At(body);
        var tr=weapon.Child("transform");
        bool moving=weapon.Int("DoNotRelocate")==0&&
            (root.Int("PersonaID")==4||root.Num("h")!=0||root.Num("v")!=0);
        float reach=Math.Min(.75f,release?.Front??1);
        var floor=moving?origin:DropLanding(origin,Pos(Facing(Angle(body)))*reach);
        var point=Values(floor+Vector3.UnitY*.08f);
        // Supply a real world position for the original distance checks.
        // Drop can deliberately return to a rack, reparent or use a dump
        // point. Only settle an object left under gravity.
        if(weapon.Int("Undroppable")==0)tr["position"]=point;
        Run("WeaponScript","Drop",weapon);
        if(weapon.Int("Dumped")!=0||weapon.Int("Disposed")!=0||weapon.Int("Undroppable")!=0||
           tr.Read("parent")!=null||weapon.Child("MyRigidbody").Int("isKinematic")!=0)return;
        tr["position"]=point;
        // Run WeaponScript.Update's original out-of-bounds correction and
        // notification for the workshop, hillside and pool. Its destinations
        // are airborne. Resolve the new local support before exposing them.
        ContactBlock("WeaponScript","Update",weapon,0x05a8,0x08a7);
        if(tr.Read("position")!=point&&nav!=null){
            var moved=At(tr);
            if(nav.FloorBelow(moved) is float support){
                moved.Y=support+.08f;
                tr["position"]=Values(moved);
            }
        }
    }
    public string Carry(string cmd,int id){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        if(root.Int("Dismembering")!=0)return Pack();
        fuel=1200000;key="";delta=1f/30;notification=null;
        string? message=null;
        ItemHint? pickup=null;
        switch(cmd){
            case "List":break;
            case "Case":
                bool missing=inventory.Int("CaseKey")==0;
                UseWeaponCase(id);
                if(missing&&inventory.Int("CaseKey")!=0)pickup=new("Case key","Unlock the katana display");
                break;
            case "Menu" when id is >=1 and <=14:
                var book=root.Read("Bookbag") as Slot;
                var container=root.Read("Container") as Slot;
                var mask=root.Read("Mask") as Slot;
                StorageMenuStart();
                DriveWeaponMenu(id,delta);
                StorageMenuEnd(book,container);
                if(mask!=null&&root.Read("Mask")==null)DropWearable(mask);
                break;
            case "Take" when id<0:{
                int drinks=I(inventory.ArrayOf("ItemsCollected").ElementAtOrDefault(5));
                message=TakePurchase(id);
                if(I(inventory.ArrayOf("ItemsCollected").ElementAtOrDefault(5))>drinks)
                    pickup=new("Soda",manager.Int("Eighties")==0&&people.TryGetValue(8,out var student)
                        ?"For "+student.Script.Read("Name")+"'s task":"Added to your inventory");
                break;
            }
            case "Take" when id==PoolSignId:
                if(!FreeSign||root.Int("CanMove")==0)return Pack();
                Run("PickUpScript","BePickedUp",PoolNotice);
                Run("PickUpScript","LateUpdate",PoolNotice);
                break;
            case "Take":
                if(!props.TryGetValue(id,out var p)||!OnFloor(p)||LockedExhibit(id)||p.Script.Read("Returner")!=null)return Pack("Item unavailable");
                if(Stocked(p))return Pack();
                var s=p.Script;
                switch(p.Type){
                    case "WeaponScript":Run(p.Type,"Equip",s);break;
                    default:
                        int before=notifications.Count;
                        PressPrompt(s,GrabButton(p));
                        // Reusable workbench supplies stay on their shelves.
                        if(!OnFloor(p)||Stocked(p)){
                            pickup=CollectedHint(p);
                            if(pickup!=null&&p.Type=="CraftableItemScript"&&notifications.Count>before)
                                notifications[^1]["pickupHint"]=1;
                        }
                        break;
                }
                message=p.Name;
                break;
            case "Slot" when id>=0&&id<=3:
                if(id==0||root.Int("Equipped")==id)Run("YandereScript","Unequip",root);
                else if(root.ArrayOf("Weapon")[id]!=null){
                    var menu=root.Child("WeaponMenu");menu["Selected"]=id;
                    Run("WeaponMenuScript","Equip",menu);
                }
                break;
            case "Drop":
                if(Equipped is Slot w&&w.Int("Undroppable")==0){
                    ReleaseTool(w);
                    Run("YandereScript","Unequip",root);
                }
                break;
            default:throw new ArgumentException("Unknown inventory action");
        }
        return Pack(message??notification,pickup);
    }
}
public static partial class BrowserPlayer{
    [JSInvokable]public static string CarryInput(string command,int id,float value,float[] ranges)=>live!.CarryInput(command,id,value,ranges);
    [JSInvokable]public static string WeaponHold(int slot,float elapsed)=>live!.WeaponHold(slot,elapsed);
    [JSInvokable]public static string Carry(string command,int id)=>live!.Carry(command,id);
}
