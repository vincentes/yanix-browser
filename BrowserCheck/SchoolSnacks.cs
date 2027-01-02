using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // Vending machines instantiate sharedasset prefabs, so a scene path ID
    // cannot identify a purchase. Keep each clone in the saved scene graph.
    object?[] Purchases=>manager.Read("Dispensed") as object?[]??[];
    int PurchaseCount()=>Purchases.OfType<Slot>().Count(item=>item.Int("Salty")!=0&&(root.Read("PickUp")==item||Bagged(item)));
    bool OfferingSnack=>root.Read("PickUp") is Slot item&&item.Int("Salty")!=0;

    void PrepareVending(){
        if(SchoolData.TryGetProperty("vending",out var dataSet))
            foreach(var entry in dataSet.GetProperty("stock").EnumerateObject()){
                var source=(Slot)Decode(entry.Value.GetProperty("ref"))!;
                source["stock"]=entry.Name;
            }
    }

    void BindFountain(Slot fountain,int id,JsonElement row){
        var t=Node(0,row.GetProperty("tid").GetInt64());
        var at=row.GetProperty("at");
        t["position"]=Vec(at[0].GetSingle(),at[1].GetSingle(),at[2].GetSingle());
        t["rotation"]=Rotation(at[3].GetSingle());
        fountain["transform"]=t;
        fountain["id"]=id;
    }

    object? Dispense(Slot source,Slot? where,Slot? rotation){
        var go=(Slot)SpawnDisplay(source,where,rotation)!;
        if(source.Read("stock") is not string key)return go;
        var record=SchoolData.GetProperty("vending").GetProperty("stock").GetProperty(key);
        string kind=record.GetProperty("type").GetString()!;
        var body=(Slot)Decode(record.GetProperty("fields"))!;
        var prompt=(Slot)Decode(record.GetProperty("prompt"))!;
        var transform=go.Child("transform");
        var items=Purchases;
        int index=Array.FindIndex(items,item=>item is Slot s&&s.Child("gameObject").Int("destroyed")!=0);
        if(index<0){index=items.Length;Array.Resize(ref items,index+1);}
        items[index]=body;
        manager["Dispensed"]=items;
        body["stock"]=key;
        body["kind"]=kind;
        body["id"]=-index-1;
        body["enabled"]=1;
        body["Yandere"]=root;
        body["name"]=go["name"]=record.GetProperty("name").GetString();
        body["gameObject"]=transform["gameObject"]=go;
        go[kind]=body;
        body["transform"]=transform;
        var start=At(transform);
        body["spout"]=Values(start);
        var ground=nav?.Ground(start)??start;
        transform["position"]=Values(new Vector3(start.X,ground.Y,start.Z));
        transform["rotation"]=Rotation(Angle(transform));
        body["OriginalScale"]=transform["localScale"]=Vec(1,1,1);
        body["OriginalPosition"]=body["OriginalRotation"]=Vec(0,0,0);
        body["MyRigidbody"]=go.Child("Rigidbody");
        body["MyCollider"]=prompt["MyCollider"]=go.Child("Collider");
        body["Outline"]=new object[]{new Slot()};
        var offsets=prompt["OffsetY"];
        body["Prompt"]=go["PromptScript"]=PreparePrompt(prompt);
        prompt["OffsetY"]=offsets;
        prompt["enabled"]=1;
        prompt["Yandere"]=root;
        for(int i=0;i<4;i++)((Slot)prompt.ArrayOf("Label")[i]!)["text"]=prompt.ArrayOf("Text")[i];
        return go;
    }

    object[] PurchaseViews(){
        var view=new List<object>();
        foreach(var item in Purchases.OfType<Slot>()){
            var go=item.Child("gameObject");
            if(go.Int("destroyed")!=0||go.Int("active")==0||Bagged(item))continue;
            var prompt=item.Child("Prompt");
            bool carried=root.Read("PickUp")==item;
            if(!carried&&(item.Int("enabled")==0||prompt.Int("enabled")==0))continue;
            int button=Array.FindIndex(prompt.ArrayOf("ButtonActive"),Truth);
            view.Add(new{id=item.Int("id"),stock=item.Read("stock"),button,
                name=prompt.ArrayOf("Text")[button],at=PropXYZ(item),yaw=Angle(item.Child("transform")),
                distance=prompt.Num("MinimumDistance"),offset=prompt.ArrayOf("OffsetY")[button],carried,
                spout=item.Int("placed")==0?Coords(item.Child("spout")):null,
                hold=carried?Coords(item.Child("HoldPosition")):null,
                turn=carried?Coords(item.Child("HoldRotation")):null});
        }
        return view.ToArray();
    }

    string? TakePurchase(int id){
        if(id>=0||id< -Purchases.Length||Purchases[-id-1] is not Slot item||
            item.Child("gameObject").Int("destroyed")!=0||item.Child("gameObject").Int("active")==0||
            item.Int("enabled")==0||Bagged(item)||root.Read("PickUp")==item)return null;
        if(item.Int("Salty")!=0){
            Run("PickUpScript","BePickedUp",item);
            return null;
        }
        Press(item,"SodaScript",0);
        return notification;
    }

    // The special week-one route is owned by OsanaVendingMachineEventScript.
    // That controller takes over as soon as the chip bag has been consumed.
    bool VendingDue=>FirstModernWeek&&items.TryGetValue("OsanaVendingMachineEventScript",out var script)&&
        script.Int("enabled")!=0&&(script.Int("Phase")!=0||
        manager.ArrayOf("Students")[11] is Slot rival&&rival.Int("SnackPhase")==1);

    // Phases 2 and 3 set the next animation time before CrossFade.
    bool VendingSeek=>calling?.Int("Phase") is 2 or 3&&calling.Read("OsanaVandalismCollider")!=null;

    object? SnackView(Slot actor){
        if(actor.Int("EatingSnack")==0)return null;
        int phase=actor.Int("SnackPhase");
        if(phase==0&&actor.Read("BagOfChips") is Slot bag&&bag.Int("destroyed")==0){
            var t=bag.Child("transform");
            return new{hold=Coords(t.Child("localPosition")),turn=Coords(t.Child("localEulerAngles"))};
        }
        if(phase==2&&actor.Read("DrinkingFountain") is Slot fountain&&fountain.Child("WaterStream").Int("isPlaying")!=0){
            float seconds=actor.Child("CharacterAnimation").Child(actor["DrinkFountainAnim"]!.ToString()!).Num("time");
            return new{water=fountain.Int("id"),at=PropXYZ(fountain),yaw=Angle(fountain.Child("transform")),age=seconds-.5f};
        }
        return null;
    }

    bool TickSnack(Resident p,float dt){
        var actor=p.Script;
        if(actor.Int("EatingSnack")==0)return false;
        if(p.Id==11&&actor.Int("SnackPhase")==1&&VendingDue)return true;
        var prior=(delta,scale,fuel,key,inSchoolEvent);
        try{
            delta=dt;scale=1;fuel=900000;key="";inSchoolEvent=true;
            var transform=p.Transform;
            transform["position"]=Values(p.Position);
            transform["rotation"]=Rotation(p.Yaw);
            actor.Child("MyController")["eventActor"]=transform;
            actor.Child("MyController")["enabled"]=1;
            var anim=actor.Child("CharacterAnimation");
            StepClip(anim,dt);
            var motions=SchoolData.GetProperty("templates")[actor.Int("Male")].GetProperty("eventMotions");
            string drink=actor["DrinkFountainAnim"]!.ToString()!;
            if(motions.TryGetProperty(drink,out var duration))anim.Child(drink)["length"]=duration.GetSingle();
            if(actor.Read("CurrentDestination") is Slot goal)
                actor["DistanceToDestination"]=Vector3.Distance(p.Position,At(goal));
            int phase=actor.Int("SnackPhase");
            // StudentScript.UpdateRoutine covers the ten second eating timer,
            // nearest unoccupied fountain, approach, drink and routine reset.
            ContactBlock("StudentScript","UpdateRoutine",actor,0x1b049,0x1b3ac);
            if(actor.Read("DrinkingFountain") is Slot wet&&wet.Child("WaterBlast").Int("isPlaying")!=0){
                wet.Child("WaterBlast")["isPlaying"]=0;
                SplashFromDevice(p);
                if(actor.Int("WaterRoute")!=0)return true;
            }
            if(actor.Int("EatingSnack")==0){
                if(actor.Read("DrinkingFountain") is Slot water)water.Child("WaterStream")["isPlaying"]=0;
                ResumeStudent(p);
                return true;
            }
            if(phase==0&&actor.Int("SnackPhase")==1){
                p.Arrived=false;p.Next=0;p.Path.Clear();p.SteerTimer=0;
            }
            if(phase==1&&actor.Int("SnackPhase")==1&&actor.Read("CurrentDestination") is Slot target)
                SteerFavor(p,At(target),dt,.85f);
            else{
                p.Position=At(transform);p.Yaw=Angle(transform);
                p.Pose=20;
            }
            return true;
        }finally{(delta,scale,fuel,key,inSchoolEvent)=prior;}
    }
}
