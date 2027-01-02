using Microsoft.JSInterop;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // The large weapon carrier is a disabled ContainerScript plus a wearable
    // TrashCanScript on one object. The light music case uses ContainerScript
    // directly. The shoulder bag is its own independent BookbagScript.
    sealed record Carrier(int Id,string Name,Slot Body,Slot? Receptacle,bool Book,bool Case,bool Foil){
        public Slot Prompt=>Body.Child("Prompt");
        public Slot Go=>Body.Child("gameObject");
        public Slot Transform=>Body.Child("transform");
        public bool Worn=>(Receptacle??Body).Int("Worn")!=0;
        public bool Visible=>Go.Int("active")!=0&&Go.Int("destroyed")==0;
        public bool Open=>Case&&Body.Int("Open")!=0;
        public Slot? Tool=>Receptacle?.Read("ConcealedWeapon") as Slot??Body.Read("Weapon") as Slot;
        public Slot? Pickup=>Body.Read("ConcealedPickup") as Slot??(Receptacle?.Read("Item") as Slot)?.Read("PickUpScript") as Slot;
    }
    readonly Dictionary<int,Carrier> carriers=[];
    void PrepareStorage(){
        carriers.Clear();
        bool alphabet=Truth(Run("GameGlobals","get_AlphabetMode",null));
        bool limited=Truth(Run("ChallengeGlobals","get_NoBag",null))||Truth(Run("DifficultyGlobals","get_NoCase",null));
        var detector=root.Child("ObstacleDetector");
        detector["Yandere"]=root;
        detector.Child("gameObject")["active"]=0;
        var places=data.GetProperty("locations").GetProperty("SchoolScene");
        foreach(var entry in places.EnumerateObject()){
            var row=entry.Value;
            string type=row.GetProperty("type").GetString()!;
            if(type is not ("BookbagScript" or "ContainerScript" or "PickUpScript")||!row.GetProperty("active").GetBoolean())continue;
            int id=int.Parse(entry.Name);
            var body=Node(0,id);
            bool foil=type=="PickUpScript";
            if(foil&&body.Int("Tinfoil")==0)continue;
            bool book=type=="BookbagScript",cello=body.Int("CelloCase")!=0;
            var trash=body.Read("TrashCan") as Slot;
            if(!book&&!cello&&!foil&&trash?.Int("Wearable")!=1)continue;
            string name=row.GetProperty("name").GetString()!;
            var c=carriers[id]=new Carrier(id,name,body,trash,book,cello,foil);
            var t=Node(0,row.GetProperty("tid").GetInt64());
            var at=row.GetProperty("at");
            t["position"]=Vec(at[0].GetSingle(),at[1].GetSingle(),at[2].GetSingle());
            t["rotation"]=Rotation(at[3].GetSingle());
            body["transform"]=t;
            body["gameObject"]=body["m_GameObject"];
            var go=c.Go;
            t["gameObject"]=go;
            go["name"]=name;
            go["transform"]=t;
            go["PromptScript"]=c.Prompt;
            go["active"]=I(!name.Contains("(ABC)")||alphabet);
            var p=PreparePrompt(c.Prompt);
            p["Yandere"]=root;
            p["enabled"]=I(!cello||root.Int("Club")==DialogueConstant("ClubType","LightMusic"));
            for(int i=0;i<4;i++)((Slot)p.ArrayOf("Label")[i]!)["text"]=p.ArrayOf("Text")[i];
            body["enabled"]=I(cello?p.Int("enabled")!=0:trash==null);
            body["Yandere"]=root;
            body["name"]=name;
            go["Collider"]=body["BoxCollider"]=p.Child("MyCollider");
            go["Rigidbody"]=body["Rigidbody"]=(trash??body).Child("MyRigidbody");
            go.Child("Rigidbody")["isKinematic"]=1;
            if(trash!=null){
                trash["gameObject"]=go;
                trash["transform"]=t;
                trash["Yandere"]=root;
                if(limited&&c.Visible){
                    if(root.Int("Club")==DialogueConstant("ClubType","Delinquent")||
                       root.Int("Club")==DialogueConstant("ClubType","LightMusic")){
                        CarrierAudio(c);
                        Run("TrashCanScript","AttachToBack",trash);
                    }else go["active"]=0;
                }
            }
            if(foil){
                go["PickUpScript"]=body;
                body["MyCollider"]=go["Collider"];
                body["OriginalPosition"]=t.Read("position");
                body["OriginalRotation"]=Vec(0,180,0);
                body["OriginalScale"]=t["localScale"]=Vec(2.9f,2.9f,2.9f);
            }
        }
    }
    void CarrierAudio(Carrier c){
        var point=c.Worn?At(root.Child("transform"))+Vector3.UnitY:At(c.Transform);
        c.Body.Child("MyAudio")["effectPoint"]=Values(point);
    }
    void StorageMenuStart(){
        foreach(var c in carriers.Values)if(c.Worn)CarrierAudio(c);
    }
    void StorageMenuEnd(Slot? book,Slot? container){
        if(book!=null&&root.Read("Bookbag")==null)PlaceCarrier(carriers.Values.Single(c=>c.Body==book));
        var detector=root.Child("ObstacleDetector");
        var obj=detector.Child("gameObject");
        if(container==null||obj.Int("active")==0)return;
        var bag=carriers.Values.Single(c=>c.Body==container);
        var body=root.Child("transform");
        var at=At(body);
        float yaw=Angle(body);
        var behind=at-Pos(Facing(yaw))*.8f;
        var tr=detector.Child("transform");
        tr["position"]=Values(behind);
        tr["eulerAngles"]=Vec(0,yaw*180/MathF.PI,0);
        detector["Obstacles"]=I(bag.Case&&(release?.Back<.8f||nav!=null&&!nav.CanWalk(at,behind)));
        // ObstacleDetector waits for its trigger contacts before permitting the drop.
        for(int i=0;i<3&&obj.Int("active")!=0;i++)Run("ObstacleDetectorScript","Update",detector);
        if(root.Read("Container")==null)PlaceCarrier(bag);
    }
    void PlaceCarrier(Carrier c){
        var t=root.Child("transform");
        float yaw=Angle(t);
        var offset=c.Book
            ?new Vector3(-MathF.Cos(yaw),0,MathF.Sin(yaw))*Math.Min(.3f,release?.Left??1)
            :-Pos(Facing(yaw))*Math.Min(c.Case?.8f:.2f,release?.Back??1);
        var point=DropLanding(At(t),offset);
        if(c.Receptacle!=null){
            if(point.X is >-71 and <-61&&point.Z is >-37.5f and <-27.5f){
                notification="You can't drop that there!";
                point=new(-63,0,-26.5f);
            }else if(point.X is >-21 and <21&&point.Z is >100 and <135)point=new(0,0,99.5f);
            else if(point.X is >-46 and <-18&&point.Z is >66 and <78)point=new(-16,4,72);
        }
        c.Transform["position"]=Values(point);
        c.Transform["rotation"]=Rotation(yaw);
        c.Body["placed"]=1;
        c.Prompt["enabled"]=1;
        if(c.Receptacle!=null)c.Receptacle["Worn"]=0;
    }
    void CaseState(Carrier c){
        if(!c.Case||c.Worn)return;
        bool allowed=root.Int("Club")==DialogueConstant("ClubType","LightMusic");
        c.Body["enabled"]=c.Prompt["enabled"]=I(allowed);
        if(allowed)Run("ContainerScript","UpdatePrompts",c.Body);
    }
    string? BagChoice(Carrier c,int index){
        if(!c.Visible||c.Worn||c.Prompt.Int("enabled")==0)return null;
        var item=root.Read("PickUp") as Slot;
        if(c.Foil&&(item==c.Body||c.Body.Int("InsideBookbag")!=0))return null;
        if(c.Book&&index==0&&c.Pickup==null&&item==null)return null;
        if(c.Receptacle is Slot bin){
            if(index==0&&bin.Int("Occupied")==0&&Equipped==null){
                if(item==null||item.Read("Bucket")!=null||item.Read("Mop")!=null||item.Int("OpenFlame")!=0||
                   item.Int("TooBig")!=0||item.Int("Bleach")!=0||item.Read("BodyPart")!=null||
                   item.Int("Suspicious")==0&&item.Int("Evidence")==0)return null;
            }
            if(index==1&&(item?.Int("Tinfoil")!=1||bin.Int("Foil")!=0))return null;
            if(index==0)return bin.Int("Occupied")!=0?"Remove":"Insert";
        }
        if(c.Case&&Truth(c.Prompt.ArrayOf("HideButton")[index]))return null;
        string? label=((Slot)c.Prompt.ArrayOf("Label")[index]!).Read("text")?.ToString()?.Trim();
        return string.IsNullOrEmpty(label)?null:label;
    }
    object[] StorageViews(){
        var result=new List<object>();
        foreach(var c in carriers.Values){
            CaseState(c);
            var tool=c.Tool;
            if(c.Foil&&At(c.Transform)==Pos(c.Body.Child("OriginalPosition")))c.Body["placed"]=0;
            int id=tool==null?0:props.Values.FirstOrDefault(p=>p.Script==tool)?.Key??0;
            result.Add(new{
                id=c.Id,name=c.Name,at=PropXYZ(c.Body),yaw=Angle(c.Transform),placed=c.Body.Int("placed")!=0,
                active=c.Visible,worn=c.Worn,carrying=root.Read("PickUp")==c.Body,open=c.Open,
                classic=c.Book&&manager.Int("Eighties")!=0&&manager.Int("CustomMode")==0,
                distance=c.Prompt.Num("MinimumDistance"),
                kind=c.Foil?"foil":c.Book?"book":c.Case?"case":c.Receptacle?.Int("BagID")==1?"abc":"bag",
                tool=id,type=tool?.Int("Type"),weapon=tool?.Int("WeaponID"),
                hold=c.Foil?Coordinates(Pos(c.Body.Child("HoldPosition"))):null,
                turn=c.Foil?Coordinates(Pos(c.Body.Child("HoldRotation"))):null,
                buttons=new[]{BagChoice(c,0),BagChoice(c,1),null,BagChoice(c,3)}
            });
        }
        return result.ToArray();
    }
    static bool Bagged(Slot s)=>s.Int("InBag")!=0||s.Int("InsideBookbag")!=0;
    void DropSmallPickup(Slot item){
        var body=root.Child("transform");
        var start=At(body);
        var yaw=Angle(body);
        var move=Pos(Facing(yaw))*.6f;
        var dest=DropLanding(start,move);
        bool blocked=release?.Front<.66666f||Vector2.DistanceSquared(new(dest.X,dest.Z),new(start.X+move.X,start.Z+move.Z))>.0001f;
        root["WallInFront"]=I(blocked);
        // YandereScript.UpdateMovement checks this same ray while dipping.
        if(dippingController&&item.Read("Mop")!=null){
            root["TooCloseToWall"]=I(blocked);return;
        }
        var t=item.Child("transform");
        t["position"]=Values(blocked?start:dest);
        t["rotation"]=Rotation(yaw);
        item["placed"]=1;
        if(item.Read("Mop") is Slot mop){
            root["Mopping"]=0;
            root["Mop"]=null;
            mop.Child("HeadCollider")["enabled"]=0;
            item.Child("Prompt").ArrayOf("HideButton")[0]=1;
            item.Child("Prompt").ArrayOf("HideButton")[3]=0;
        }
    }
    void RecoverStored(Slot item,bool weapon){
        var prompt=item.Child("Prompt");
        prompt["enabled"]=1;
        item.Child("gameObject")["active"]=1;
        item["InsideBookbag"]=item["InBag"]=0;
        item.Child("transform")["parent"]=null;
        if(weapon)Run("WeaponScript","Equip",item);
        else{
            var runtime=item.Int("Radio")==1?portableRadio:item.Int("BangSnaps")==1||
                item.Int("StinkBombs")==1||item.Int("SmokeBomb")==1?bench:null;
            if(runtime==null)Run("PickUpScript","BePickedUp",item);
            else{
                var previous=(arcade,inHearing);
                try{arcade=runtime;inHearing=runtime==portableRadio;runtime.RecoverStored(item);}
                finally{(arcade,inHearing)=previous;}
            }
        }
    }
    sealed partial class ArcadeRuntime
    {
        public void RecoverStored(Slot item){
            Call("PickUpScript","BePickedUp",item);
            Call("PickUpScript","LateUpdate",item);
        }
    }

    public string SchoolStorage(int id,int index){
        if(scene!="SchoolScene"||index is <0 or >3)throw new ArgumentException("Unknown bag action");
        var previous=(key,delta,fuel);
        try{
            key="";delta=1f/30;fuel=1200000;notification=null;
            bool vision=id==0;
            if(vision){
                if(root.Int("YandereVision")==0||index is not (2 or 3)||root.Int("Chased")!=0||
                   root.Int("Carrying")!=0||root.Int("Dragging")!=0)return Pack();
                var target=root.Read(index==2?"Bookbag":"Container");
                id=carriers.Values.FirstOrDefault(c=>c.Body==target)?.Id??0;
            }
            if(!carriers.TryGetValue(id,out var c)||!c.Visible||root.Int("CanMove")==0)return Pack();
            CaseState(c);
            if(vision?(!c.Worn||c.Case):BagChoice(c,index)==null)return Pack();
            CarrierAudio(c);
            var old=Equipped;
            var before=c.Tool??c.Pickup;
            bool tool=c.Tool!=null;
            if(!vision&&index==3&&!c.Open){
                if(c.Book)Run("BookbagScript","Wear",c.Body);
                else if(c.Foil)RecoverStored(c.Body,false);
                else if(c.Case){
                    var worn=carriers.Values.FirstOrDefault(b=>b.Worn&&!b.Book);
                    if(worn!=null)CarrierAudio(worn);
                    Run("ContainerScript","Wear",c.Body);
                    if(worn!=null)PlaceCarrier(worn);
                }else if(root.Read("Container")!=null)return Pack("You're already wearing something on your back!");
                else Run("TrashCanScript","AttachToBack",c.Receptacle);
            }else if(c.Book){
                if(before!=null)Run("BookbagScript","RemoveContents",c.Body);
                else if(root.Read("PickUp") is Slot)Run("BookbagScript","TryToStashItem",c.Body);
            }else if(c.Receptacle is Slot bin){
                if(index==1){
                    if(root.Read("PickUp") is not Slot foil||foil.Int("Tinfoil")==0)return Pack();
                    Run("YandereScript","EmptyHands",root);
                    foil.Child("gameObject")["active"]=0;
                    bin["Foil"]=1;
                    return Pack();
                }
                if(before!=null)Run("TrashCanScript","RemoveContents",bin);
                else if(old!=null||!vision&&root.Read("PickUp")!=null){
                    if(old!=null&&(old.Int("Type") is 7 or 9||old.Int("WeaponID")==46)||
                       root.Read("PickUp") is Slot p&&p.Read("TrashCan")!=null)return Pack("That's too big to fit inside!");
                    if(old?.Int("Undroppable")==1)return Pack();
                    var held=old??root.Child("PickUp");
                    var go=held.Child("gameObject");
                    go["PromptScript"]=held.Child("Prompt");
                    go["Rigidbody"]=held.Child("MyRigidbody");
                    go["Collider"]=held.Child("MyCollider");
                    Run("TrashCanScript","StashItem",bin);
                    if(old==null&&root.Read("PickUp")!=null)Run("YandereScript","EmptyHands",root);
                }else return Pack();
                if(vision)root["ReachBagWeight"]=1f;
            }else if(c.Case){
                Press(c.Body,"ContainerScript",index);
                if(index==1&&old!=null&&InHand(old))Run("YandereScript","EmptyHands",root);
                if(index==0)before=null;
            }
            if(before!=null)RecoverStored(before,tool);
            if(c.Tool is Slot stored){
                stored["InBag"]=1;
                stored["BagID"]=c.Receptacle?.Int("BagID")??-1;
            }
            Run("YandereScript","UpdateConcealedWeaponStatus",root);
            Run("YandereScript","UpdateConcealedItemStatus",root);
            Run("WeaponMenuScript","UpdateSprites",root.Child("WeaponMenu"));
            return Pack(notification,!vision&&index==3&&c.Worn?CarrierHint(c):null);
        }finally{(key,delta,fuel)=previous;}
    }
}
public static partial class BrowserPlayer{
    [JSInvokable]public static string SchoolStorage(int id,int button)=>live!.SchoolStorage(id,button);
}
