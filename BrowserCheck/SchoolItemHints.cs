sealed partial class Player
{
    // A held object can belong to a station, the weapon wheel or the regular
    // pickup controller. Read the live slots rather than the last pickup message.
    sealed record ItemHint(string title,string use,string? more=null,int slot=0,string? control=null);

    ItemHint? HeldItemHint(){
        if(root.Read("PickUp") is Slot item){
            if(bench!=null&&bench.SameCampus()&&bench.CraftedHint() is {} product)return product;
            if(item.Read("Mop") is Slot mop){
                if(root.Read("Bucket") is Slot nearby){
                    if(nearby.Int("Full")==0)return new("Mop","Fill the bucket at a sink");
                    if(nearby.Int("Gasoline")!=0||nearby.Int("DyedBrown")!=0||nearby.Num("Bloodiness")>=100)
                        return new("Mop","Use a bucket of clean water");
                    if(nearby.Int("Bleached")==0)return new("Mop","Add bleach to the water");
                    return new("Mop","Dip in the bucket",control:"dip");
                }
                if(mop.Int("Bleached")==0)return new("Mop","Dip in a bucket with bleach");
                return new("Mop","Sweep the floor",control:"sweep");
            }
            if(item.Read("Bucket") is Slot bucket){
                if(bucket.Int("Full")==0)return new("Empty bucket","Fill at a sink");
                if(bucket.Int("Gasoline")!=0)return new("Fuel bucket","Refill an empty water cooler");
                if(bucket.Int("DyedBrown")!=0)return new("Paint bucket","Refill an empty water cooler");
                if(bucket.Num("Bloodiness")>=100)return new("Dirty bucket","Empty at a sink");
                if(bucket.Int("Bleached")!=0)return new("Cleaning bucket","Set down to rinse a mop");
                return new("Water bucket","Set down to add bleach","Refill an empty cooler");
            }
            if(item.Int("Bleach")!=0)return new("Bleach","Add to a full bucket of water");
            if(item.Int("BrownPaint")!=0)return new("Brown paint","Add to a bucket of water","Refill an empty cooler");
            if(item.Int("JerryCan")!=0)return new("Gas can","Fill an empty bucket","Refill an empty cooler");
            if(item.Int("Clothing")!=0)return new("Uniform",
                item.Int("Evidence")!=0||item.Int("RedPaint")!=0?"Wash in the laundry room":"Change in the locker room");
            if(item.Int("Salty")!=0)return new("Salty snack","Offer to a student");
            if(item==Heavy)return new("Heavy weight","Take to the rooftop edge");
            if(item==PoolNotice)return new("Pool closure sign","Place at the top of the pool stairs");
            if(item.Read("gameObject") is Slot go&&go.Read("RadioScript") is Slot radio)
                return new("Radio",radio.Int("On")==0?"Set down and switch on":"Set down to draw attention");
            if(item.Read("BloodCleaner") is Slot cleaner)
                return cleaner.Num("Blood")>0?new("Cleaning robot","Empty at a sink"):new("Cleaning robot","Set down near a stain","Switch on to clean the floor");
            if(devicePickups.TryGetValue(item.Int("DeviceId"),out var device)){
                if(item.Int("BunsenBurner")!=0)return new("Bunsen burner",Lit(item)?"Turn off the flame":"Turn on the burner");
                if(item.Int("CarBattery")!=0)return new("Car battery",item.Int("Broken")!=0?"Broken":"Toss the battery");
                if(item.Int("Electronic")!=0)return new("Power strip","Plug into a wall outlet");
                if(item.Int("Blowtorch")!=0)return new("Blowtorch","Cauterize to stop a blood trail");
                if(item.Int("OpenFlame")!=0)return new("Candle","Keep away from gas leaks");
                if(device.Key==CarryBox)return new("Cardboard box","Set down and seal with tape");
                foreach(var prop in waterCoolers.Values){
                    var cooler=prop.Script;
                    if(cooler.Read("PickUp")!=item)continue;
                    if(cooler.Int("Empty")!=0)return new(device.Name,"Refill with a full bucket");
                    if(cooler.Int("TrapSet")!=0)return new(device.Name,"Set down to remove the tripwire");
                    return new(device.Name,"Set down to add a tripwire",HasCoolerTools()?null:
                        inventory.Int("MaskingTape")==0?"Find masking tape":inventory.Int("String")==0?"Find thread":"Find a cutting tool");
                }
            }
            foreach(var w in wearables.Values)
                if(Holding(w))return new(WearTitle(w),"Set down to wear");
            foreach(var c in carriers.Values)
                if(c.Body==item)return CarrierHint(c);
            if(HeldPart)return new("Evidence","Take to a disposal point");
            return null;
        }
        if(root.Int("Equipped")<=0||Equipped is not Slot wpn)return null;
        var name=wpn.Read("Name") as string;
        if(string.IsNullOrWhiteSpace(name))return null;
        int slot=root.Int("Equipped");
        if(wpn.Int("Broken")!=0)return new(name,"Broken",slot:slot);
        if(wpn.Int("Bloody")!=0)return new(name,"Wash at a sink",slot:slot);
        int id=wpn.Int("WeaponID");
        string use=id switch{
            3=>root.Int("CanTranq")!=0?"Tranquilizer ready":"Used for kidnapping",
            5=>"Place in an open cardboard box",
            6=>"Sabotage a vending machine",
            10=>"Dig in the gardening club",
            19 or 29=>"Open a manhole",
            24=>"Make a drinking fountain leak",
            _ when wpn.Int("Type")==1=>"Cut the rope above the stage",
            _=>"",
        };
        // Prefer a second use over repeating the same inventory shortcut.
        string? more=id switch{
            6=>"Repair or sabotage a power strip",
            24 when ContextScene.Int("airReleased")==0=>"Check the rooftop AC unit",
            5 when inventory.Int("MaskingTape")==0=>"Find masking tape",
            _=>null,
        };
        return new(name,use,more,slot);
    }

    static string WearTitle(Wearable item)=>item.Kind switch{
        "MaskScript"=>"Mask","CardboardBoxScript"=>"Cardboard box",
        _=>item.Name switch{"SilkGloves"=>"Silk gloves","OccultRobe"=>"Occult robe",_=>item.Name}
    };
    static ItemHint WornHint(Wearable w)=>w.Kind switch{
        "MaskScript"=>new(WearTitle(w),"Hides your face from witnesses"),
        "CardboardBoxScript"=>new(WearTitle(w),"Hide inside the box"),
        _=>new(WearTitle(w),w.Name=="Raincoat"?"Keeps your uniform clean":
            w.Name=="OccultRobe"?"Part of the Occult Club outfit":"Keeps fingerprints off weapons"),
    };
    static ItemHint CarrierHint(Carrier c)=>c.Foil?new("Tinfoil box","Line a weapon bag"):
        c.Book?new("Book bag","Store a small item"):c.Case?new("Cello case","Store a large weapon"):
        new("Weapon bag","Store a weapon");

    sealed partial class ArcadeRuntime
    {
        public ItemHint? CraftedHint(){
            if(desks.Count==0||!HasBundle)return null;
            return ProductIndex switch{
                0 or 13=>new("Stink bombs","Clear the area",control:"throw"),
                14=>new("Smoke bomb","Create a smoke screen",control:"smoke"),
                16=>new("Bang snaps","Draw attention with noise",control:"throw"),
                _=>null,
            };
        }
    }

    // Reusable shelves remain visible. Each supply has one inventory flag,
    // so a second pickup does nothing until the workbench consumes it.
    bool Stocked(Prop p){
        if(p.Type!="CraftableItemScript"||p.Script.Int("DoNotDisappear")==0)return false;
        return HasMaterial(p.Script.Int("ID"));
    }

    bool HasMaterial(int id){
        string? field=id switch{
            1=>"Ammonium",2=>"Balloons",5=>"Hairpins",7=>"Paper",8=>"PaperClips",9=>"SilverFulminate",
            11=>"Mustard",12=>"Salt",13=>"Tyramine",14=>"Phenylethylamine",15=>"Acetone",
            16=>"Chloroform",17=>"AceticAcid",18=>"BariumCarbonate",19=>"PotassiumNitrate",20=>"Sugar",
            _=>null
        };
        return field!=null&&inventory.Int(field)!=0;
    }

    ItemHint MaterialHint(Prop p){
        int id=p.Script.Int("ID");
        // Use the names on the school map. The pickup itself is already in
        // inventory, so only the other half of the recipe needs a direction.
        if(id is 1 or 2 or 5 or 7 or 8 or 9){
            var (other,use,where)=id switch{
                1=>(2,"Craft stink bombs in the Workshop","Find balloons backstage at the gym"),
                2=>(1,"Craft stink bombs in the Workshop","Check the Science Lab counter"),
                5=>(8,"Craft a lockpick in the Workshop","Find paper clips in the Faculty Room"),
                8=>(5,"Craft a lockpick in the Workshop","Find hairpins in the Drama Club"),
                7=>(9,"Craft bang snaps in the Workshop","Check the Science Lab counter"),
                _=>(7,"Craft bang snaps in the Workshop","Find paper in the Faculty Room"),
            };
            return new(p.Name,use,HasMaterial(other)?null:where);
        }
        // WorkbenchScript numbers the chemistry pairs consecutively. The
        // outcome index is also the skill level checked at confirmation.
        int level=(id-11)/2+1;
        bool missingGrade=lesson.Int("ChemistryGrade")+lesson.Int("ChemistryBonus")<level;
        int partner=id%2==1?id+1:id-1;
        string next=partner switch{
            11 or 12=>"Check the Cooking Club",
            20=>"Check Home Ec",
            _=>"Check the lab tables",
        };
        return new(p.Name,"Use at the Science Lab bench",missingGrade?"Requires Chemistry "+level:
            HasMaterial(partner)?"Ready to craft":next);
    }

    // Inventory pickups have no hand slot. Show their use once, only after
    // the original controller has actually collected the object.
    ItemHint? CollectedHint(Prop p)=>p.Type switch{
        "TaskPickupScript" when people.TryGetValue(p.Script.Int("TaskObjectID"),out var student)=>
            new(p.Name,"Return to "+student.Script.Read("Name")),
        "CraftableItemScript"=>MaterialHint(p),
        "PoisonBottleScript"=>new(p.Name.Replace("Bottle of ",""),"Use at a lunch bag"),
        "CollectibleScript" when p.Name.StartsWith("Manga")=>new(p.Name,"Read at home"),
        "CollectibleScript" when p.Name.StartsWith("Cassette")||p.Name.StartsWith("Headmaster's tape")=>
            new(p.Name,"Added to your tape collection"),
        _=>null,
    };

    ItemHint? CampusPickupHint(string command)=>command switch{
        "TakeTape"=>new("Masking tape","Seal a cardboard box","Use at a water cooler"),
        "TakeThread"=>new("Spool of thread","Use at a water cooler",
            inventory.Int("MaskingTape")==0?"Find masking tape":null),
        "MealLab"=>new("Lethal poison","Use at a lunch bag"),
        _=>null,
    };
}
