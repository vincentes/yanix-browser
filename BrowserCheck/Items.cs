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
        root.Child("WeaponMenu")["Yandere"]=root;
        root.Child("WeaponManager")["Yandere"]=root;
        foreach(var entry in data.GetProperty("locations").GetProperty("SchoolScene").EnumerateObject()){
            var meta=entry.Value;
            if(!meta.GetProperty("active").GetBoolean())continue;
            var type=meta.GetProperty("type").GetString()!;
            var label=meta.GetProperty("name").GetString()!;
            var id=int.Parse(entry.Name);
            var s=Node(0,id);
            switch(type){
                case "WeaponScript":
                    if(label.Contains("From Home")||label.Contains("Delinquent")||label is "Fragile Knife" or "KitchenKnifeInBlock")continue;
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
                    if(s.Int("ID") is not (1 or 2 or 7 or 9 or 19 or 20))continue;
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
            t["gameObject"]=go;
            t["position"]=Vec(a[0].GetSingle(),a[1].GetSingle(),a[2].GetSingle());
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
    }
    bool InHand(Slot item)=>root.ArrayOf("Weapon").Contains(item);
    bool OnFloor(Prop p){
        var s=p.Script;
        return s.Child("gameObject").Int("active")!=0&&s.Child("gameObject").Int("destroyed")==0&&s.Int("Disposed")==0&&!InHand(s)&&!Bagged(s)&&ToolHolder(s)==0;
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
    string Pack(string? message=null){
        bool reach=root.Num("ReachWeight")>0;
        root["ReachWeight"]=0f;
        var slots=root.ArrayOf("Weapon");
        bool reachBag=root.Num("ReachBagWeight")>0;
        root["ReachBagWeight"]=0f;
        return JsonSerializer.Serialize(new{
            sign=PoolSignView(),weight=WeightView(),wear=WearViews(),degloving=root.Int("Degloving")!=0,sleeves=root.Child("GloveAttacher").Child("newRenderer").Child("shapes").Num("0")>0,
            storage=StorageViews(),reachBag,purchases=PurchaseViews(),snack=OfferingSnack,
            message,notified=message!=null&&message==notification,panels=WeaponPanels(),grip=Grip(),reach,equipped=root.Int("Equipped"),money=inventory.Num("Money"),
            sanity=root.Num("sanity"),reputation=rep.Num("Reputation")+rep.Num("PendingRep"),stained=root.Num("bloodiness")>0,
            facilities=FacilityViews(),work=WorkViews(),snacks=PurchaseCount(),drinks=I(inventory.ArrayOf("ItemsCollected").ElementAtOrDefault(5)),dirty=Equipped?.Int("Bloody")==1,evidence=Equipped?.Int("MurderWeapon")==1,
            slots=slots.Select(slot=>(slot as Slot)?.Read("Name")),
            supplies=Consumables.ToDictionary(k=>k,k=>inventory.Int(k+"Poisons")),
            props=props.Values.Select(p=>new{id=p.Key,tid=p.Tid,name=p.Name,prompt=WeaponPrompt(p),button=GrabButton(p),at=PropXYZ(p.Script),active=OnFloor(p),ground=p.Type=="WeaponScript"&&Detectable(p),holder=ToolHolder(p.Script),slot=Array.IndexOf(slots,p.Script),type=p.Type,turn=p.Script.Int("Type")==3})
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
            PlaceDroppedItem(weapon);
            Run("YandereScript","DropWeapon",root,slot);
            if(InHand(weapon))return "null";
            PlaceDroppedItem(weapon);
            weapon.Child("gameObject")["active"]=1;
            return Pack();
        }finally{(key,delta,fuel)=previous;}
    }
    void PlaceDroppedItem(Slot weapon){
        var pose=root.Child("transform");
        var point=Sum(pose.Child("position"),ScaleVec(Facing(Angle(pose)),.75f));
        weapon.Child("transform")["position"]=Sum(point,Vec(0,.08f,0));
    }
    public string Carry(string cmd,int id){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        fuel=1200000;key="";delta=1f/30;notification=null;
        var before=root.ArrayOf("Weapon").OfType<Slot>().ToArray();
        string? message=null;
        if(cmd is "Drop" or "Take" or "Slot" or "Menu")
            foreach(var held in before)PlaceDroppedItem(held);
        switch(cmd){
            case "List":break;
            case "Menu" when id is >=1 and <=14:
                var book=root.Read("Bookbag") as Slot;
                var container=root.Read("Container") as Slot;
                var mask=root.Read("Mask") as Slot;
                StorageMenuStart();
                DriveWeaponMenu(id,delta);
                StorageMenuEnd(book,container);
                if(mask!=null&&root.Read("Mask")==null)DropWearable(mask);
                break;
            case "Take" when id<0:message=TakePurchase(id);break;
            case "Take" when id==PoolSignId:
                if(!FreeSign||root.Int("CanMove")==0)return Pack();
                Run("PickUpScript","BePickedUp",PoolNotice);
                Run("PickUpScript","LateUpdate",PoolNotice);
                break;
            case "Take":
                if(!props.TryGetValue(id,out var p)||!OnFloor(p)||p.Script.Read("Returner")!=null)return Pack("Item unavailable");
                var s=p.Script;
                switch(p.Type){
                    case "WeaponScript":Run(p.Type,"Equip",s);break;
                    default:PressPrompt(s,GrabButton(p));break;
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
                    Run("WeaponScript","Drop",w);
                    Run("YandereScript","Unequip",root);
                }
                break;
            default:throw new ArgumentException("Unknown inventory action");
        }
        foreach(var previous in before.Where(w=>!InHand(w)&&w.Int("Disposed")==0)){
            PlaceDroppedItem(previous);
            previous.Child("gameObject")["active"]=1;
        }
        return Pack(message??notification);
    }
}
public static partial class BrowserPlayer{
    [JSInvokable]public static string WeaponHold(int slot,float elapsed)=>live!.WeaponHold(slot,elapsed);
    [JSInvokable]public static string Carry(string command,int id)=>live!.Carry(command,id);
}
