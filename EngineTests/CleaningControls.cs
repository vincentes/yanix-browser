using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void TestCleanupStations(string[] args){
        Vector3 at(int id)=>At(Node(0,id).Child("transform"));
        var sink=new Vector3(24.9f,0,-30.8f);
        var bucketPos=new Vector3(25.5f,0,-29.9f);
        var floor=new Vector3(0,0,5);
        WaterAction(new(6.91f,8,23.75f),"Y","Carry");
        var bot=Node(0,275440);
        EventRequire(root.Child("PickUp").Read("BloodCleaner")==bot,"Picked wrong robot");
        bot["Blood"]=.5f;bot.Child("Lens")["active"]=1;
        WaterAction(sink,"A","Empty Robot");
        EventRequire(bot.Num("Blood")==0&&bot.Child("Lens").Int("active")==0,"Sink did not empty robot");
        Carry("Menu",1);
        WaterAction(bucketPos,"Y","Carry");
        var bucket=root.Child("PickUp").Child("Bucket");
        WaterStep(floor,"Drop");
        WaterAction(new(-68.49f,0,-23.7f),"Y","Jerry Can");
        for(int i=0;i<15&&bucket.Int("Gasoline")==0;i++)WaterStep(floor,"A");
        EventRequire(bucket.Int("Gasoline")==1,"Cannot pour gas");
        Carry("Menu",1);
        WaterAction(new(-9.3f,4,26),"Y","Brown Paint");
        EventRequire(root.Child("PickUp").Int("BrownPaint")==1,"Missing brown paint");
        Carry("Menu",1);
        var uniform=Node(0,280807);
        // This school only leaves out the spare when it was purchased.
        if(uniform.Int("Spare")!=0){
            uniform.Child("gameObject")["destroyed"]=0;
            uniform.Child("gameObject")["active"]=1;
        }
        WaterAction(new(13.7f,0,47.2f),"Y","Carry");
        EventRequire(root.Read("PickUp")==uniform.Read("PickUp"),"Missing uniform");
        var garment=root.Child("PickUp");
        var washer=Node(0,277201);
        var nearby=at(277201)-Vector3.UnitZ;
        EventRequire(!WaterStep(nearby).GetProperty("available").GetBoolean(),"Can wash clean uniform");
        uniform["Type"]=2;
        garment["Clothing"]=1;
        garment["RedPaint"]=1;
        police["RedPaintClothing"]=1;
        WaterAction(nearby,"Y","Insert");
        EventRequire(root.Read("PickUp")==null&&washer.Int("ClothingInMachine")==1,"No garment in washer");
        for(int i=0;i<50;i++)TickCleanup(.05f);
        if(args.Contains("save")){
            ResumeWitnessFrame([nearby.X,nearby.Y,nearby.Z,0]);
            washer=Node(0,277201);garment=Node(0,280807).Child("PickUp");
        }
        WaterAction(nearby,"A","Activate");
        EventRequire(washer.Int("Washing")==1,"Wash failed to start");
        for(int i=0;i<660&&washer.Int("Washing")==1;i++)TickCleanup(.1f);
        EventRequire(washer.Int("Washing")==0&&garment.Int("RedPaint")==0,"Wash failed to finish");
        Console.WriteLine("CLEANING stations passed");
    }
    public void TestCleaningControls(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if(args.Contains("utility")){TestCleanupStations(args);return;}
        var shelf=new Vector3(25.5f,0,-31.35f);
        var here=new Vector3(0,0,5);
        var floor=new Vector3(0,0,9);
        const float dt=.05f;
        string? Extra(JsonElement state){
            var other=state.GetProperty("extra");
            return other.ValueKind==JsonValueKind.Null?null:other.GetProperty("label").GetString();
        }
        void Show(string label,JsonElement state){
            Console.WriteLine($"{label} {state.GetProperty("id")} {state.GetProperty("key")} {state.GetProperty("label")} {Extra(state)} sweeping={state.GetProperty("sweeping")} dip={state.GetProperty("dip")} grip={Grip()}");
        }
        if(args.Contains("resume"))ResumeWitnessFrame([0,0,5,0]);
        if(args.Contains("armed"))Carry("Take",277223);
        WaterAction(new(25.5f,0,-29.9f),"Y","Carry");
        var bucket=root.Child("PickUp").Child("Bucket");
        WaterAction(new(24.9f,0,-30.8f),"A","Fill Bucket");
        WaterStep(here,"Drop");
        EventRequire(bucket.Int("Full")==1&&root.Read("PickUp")==null,"No full bucket");
        WaterAction(shelf,"Y","Carry");
        var blocked=WaterStep(here);
        Show("No bleach",blocked);
        EventRequire(Extra(blocked)=="Add Bleach First!","Incorrect dip restriction");
        var cleaner=new Vector3(24.39f,0,-31.56f);
        WaterAction(cleaner,"Y","Bleach");
        var dropped=WaterStep(shelf).GetProperty("cleaners").EnumerateArray().Single(a=>a.GetProperty("id").GetInt32()==280682);
        Console.WriteLine($"Dropped {dropped}");
        var pt=dropped.GetProperty("at");
        shelf=new Vector3(pt[0].GetSingle(),0,pt[2].GetSingle()-.3f);
        Show("Return shelf",WaterStep(shelf));
        EventRequire(root.Child("PickUp").Int("Bleach")==1&&root.Read("Mop")==null,"Failed to swap to bleach");
        var state=WaterStep(here);
        Show("Bleach",state);
        EventRequire(Extra(state)=="Pour Bleach","Bleach unavailable");
        for(int i=0;i<4;i++)WaterStep(here,"A");
        EventRequire(bucket.Int("Bleached")==0,"Bleach poured too early");
        WaterStep(here);
        for(int i=0;i<15&&bucket.Int("Bleached")==0;i++)state=WaterStep(here,"A");
        EventRequire(bucket.Int("Bleached")==1,"Failed to pour bleach");
        if(data.TryGetProperty("soundControls",out _)){
            var pickup=effectsToPlay.Single(s=>s.name=="PickingUpBleach");
            var pour=effectsToPlay.Single(s=>s.name=="PourBleach");
            EventRequire(pickup.point!=null&&pour.point!=null&&Vector3.Distance(new Vector3(pour.point),At(bucket.Child("transform")))<.3f,"Wrong sound source");
        }
        WaterStep(here);
        WaterAction(shelf,"Y","Carry");
        var mop=Node(0,280681).Child("Mop");
        void Dip(bool alternate){
            var ready=WaterStep(here);
            Show("Ready",ready);
            EventRequire(Extra(ready)=="Dip"&&ready.GetProperty("label").GetString()=="Dip","Dip command absent");
            int splash=0;
            for(int i=0;i<15&&root.Int("Dipping")==0;i++)state=WaterStep(here,alternate?"Y":"A");
            Show("Dipping",state);
            EventRequire(root.Int("Dipping")==1&&root.Int("CanMove")==0&&Grip()==null,"Dip did not start");
            for(int frame=0;frame<85&&root.Int("Dipping")!=0;frame++){
                state=WaterStep(here);
                if(state.GetProperty("dip").GetProperty("splash").ValueKind==JsonValueKind.Array)splash++;
            }
            EventRequire(splash==1&&mop.Int("Bleached")==1&&root.Int("Dipping")==0&&root.Int("CanMove")==1,"Dip did not complete");
        }
        Dip(args.Contains("alternate"));
        if(args.Contains("save")){
            ResumeWitnessFrame([0,0,5,0]);
            mop=Node(0,280681).Child("Mop");
            bucket=Node(0,274975);
            EventRequire(root.Read("Mop")==mop&&root.Read("PickUp")==mop.Read("PickUp")&&mop.Int("Bleached")==1,"Lost held mop");
            EventRequire(bucket.Int("Full")==1&&bucket.Int("Bleached")==1&&Extra(WaterStep(here))=="Dip","Lost bleached bucket");
        }
        var sweep=WaterStep(floor);
        Show("Sweep",sweep);
        EventRequire(Extra(sweep)=="Sweep","Sweep missing");
        state=WaterStep(floor,"A");
        Show("Sweep start",state);
        EventRequire(root.Int("Mopping")==1&&mop.Child("HeadCollider").Int("enabled")==1&&Grip()=="f02_mopping_00","Did not start mopping");
        root.Child("LeftFootprintSpawner")["Bloodiness"]=5;
        playerPosition=floor;
        observing=true;
        SchoolFootfall(true,-.05f,0,9.77f,MathF.PI/4);
        // This corner intersects the rotated footprint's enclosing box but
        // misses the narrow side of its actual trigger by more than 7 cm.
        var footprint=(Slot)Pools.Single()!;
        SchoolCleaning("A",dt,floor.X,floor.Y,floor.Z,0,[-.32f,.07f,10.07f,.19f,.22f,.22f,0,0,0,1]);
        EventRequire(footprint.Int("destroyed")==0,"Mop cleaned a footprint beyond the corner of the head");
        var stain=SpawnPool(Vec(.12f,.012f,9.77f));
        var script=stain.Child("BloodPoolScript");
        Run("BloodPoolScript","Start",script);
        script["started"]=1;
        script["TargetSize"]=1f;
        script["Grow"]=0;
        script["Blood"]=1;
        script["StudentBloodID"]=22;
        stain.Child("transform")["localScale"]=Vec(1f,1f,1f);
        float[] head=[0,.07f,9.77f,.19f,.22f,.22f,0,0,0,1];
        var before=(Pools.Length,mop.Num("Bloodiness"));
        var mopped=MoppedBloodCount();
        SchoolCleaning("A",dt,floor.X,floor.Y,floor.Z,0,[0,.07f,7.5f,.19f,.22f,.22f,0,0,0,1]);
        EventRequire(before.Item1>=2&&before==(Pools.Length,mop.Num("Bloodiness")),$"Swept without contact {Pools.Length} {mop.Num("Bloodiness")}");
        for(int i=0;i<45&&Pools.Length>0;i++){
            SchoolCleaning("A",dt,floor.X,floor.Y,floor.Z,0,head);
            AdvanceBlood(dt);
        }
        EventRequire(Pools.Length==0&&mop.Num("Bloodiness")>0&&mop.Int("StudentBloodID")==22,"Mop did not clean the spill and footprint");
        EventRequire(MoppedBloodCount()>mopped,"Missing mopped blood credit");
        var amount=mop.Num("Bloodiness");
        WaterStep(floor);
        EventRequire(root.Int("Mopping")==0&&mop.Child("HeadCollider").Int("enabled")==0,"Mop active after release");
        Dip(!args.Contains("alternate"));
        EventRequire(mop.Num("Bloodiness")==0&&bucket.Num("Bloodiness")==amount/2&&bucket.Int("StudentBloodID")==22,"Dirty surface transfer failed");
        Carry("Menu",1);
        EventRequire(root.Read("PickUp")==null&&root.Read("Mop")==null&&Grip()==null,"Dropped mop still equipped");
        Console.WriteLine($"CLEANING passed {amount} {bucket.Num("Bloodiness")}");
    }
}
