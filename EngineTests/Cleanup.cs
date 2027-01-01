using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void TestCleanup(string[] args)
    {
        if(nav==null)
            PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        static void Require(bool ok,string msg){if(!ok)throw new Exception("Cleanup check failed: "+msg);}
        JsonElement Call(string cmd,int id=0,float x=0,float y=0,float z=0,float dt=1f/30)=>
            JsonSerializer.Deserialize<JsonElement>(SchoolCleanup(cmd,id,x,y,z,dt));

        // 1. Verify discovery of all cleanup actors in SchoolScene.
        var init=Call("List");
        var mopList=init.GetProperty("mops").EnumerateArray().ToArray();
        var addList=init.GetProperty("additives").EnumerateArray().ToArray();
        var bucketList=init.GetProperty("buckets").EnumerateArray().ToArray();
        var cleanerList=init.GetProperty("cleaners").EnumerateArray().ToArray();
        var washerList=init.GetProperty("washers").EnumerateArray().ToArray();

        Require(mopList.Length>=6,$"expected >=6 active mops, got {mopList.Length}");
        Require(addList.Count(a=>a.GetProperty("bleach").GetBoolean())>=7,"expected bleach pickups");
        Require(addList.Any(a=>a.GetProperty("gasoline").GetBoolean()),"expected jerry can pickup");
        Require(addList.Any(a=>a.GetProperty("brownPaint").GetBoolean()),"expected brown paint pickup");
        Require(bucketList.Length>=3,$"expected >=3 buckets, got {bucketList.Length}");
        Require(cleanerList.Length==2,$"expected 2 blood cleaners, got {cleanerList.Length}");
        Require(washerList.Length>=1,$"expected >=1 active washing machine, got {washerList.Length}");

        // 2. Bucket additives: Bleach, JerryCan (Gasoline), BrownPaint.
        int bBleach=bucketList[0].GetProperty("id").GetInt32();
        int bGas=bucketList[1].GetProperty("id").GetInt32();
        int bBrown=bucketList[2].GetProperty("id").GetInt32();
        int bleachId=addList.First(a=>a.GetProperty("bleach").GetBoolean()).GetProperty("id").GetInt32();
        int gasId=addList.First(a=>a.GetProperty("gasoline").GetBoolean()).GetProperty("id").GetInt32();
        int brownId=addList.First(a=>a.GetProperty("brownPaint").GetBoolean()).GetProperty("id").GetInt32();

        // Fill bucket 0 and bucket 2 with water first.
        cleanupBuckets[bBleach]["Full"]=1;
        cleanupBuckets[bBrown]["Full"]=1;
        cleanupBuckets[bGas]["Full"]=0;

        Call("Take",bleachId);
        var afterBleach=Call("Pour",bBleach);
        var b0=afterBleach.GetProperty("buckets").EnumerateArray().First(b=>b.GetProperty("id").GetInt32()==bBleach);
        Require(b0.GetProperty("bleached").GetBoolean(),"bleach did not bleach filled bucket");
        Call("Drop");

        Call("Take",gasId);
        var afterGas=Call("Pour",bGas);
        var b1=afterGas.GetProperty("buckets").EnumerateArray().First(b=>b.GetProperty("id").GetInt32()==bGas);
        Require(b1.GetProperty("gasoline").GetBoolean()&&b1.GetProperty("full").GetBoolean(),"jerry can did not fill bucket with gasoline");
        Call("Drop");

        Call("Take",brownId);
        var afterBrown=Call("Pour",bBrown);
        var b2=afterBrown.GetProperty("buckets").EnumerateArray().First(b=>b.GetProperty("id").GetInt32()==bBrown);
        Require(b2.GetProperty("brown").GetBoolean(),"brown paint did not dye water bucket");
        Call("Drop");

        // 3. Mop dipping + sweeping blood pool & bloody footprint + rinsing blood into bucket.
        int mopId=mopList[0].GetProperty("id").GetInt32();
        Call("Take",mopId);
        var dipped=Call("Dip",bBleach);
        var mopState=dipped.GetProperty("mops").EnumerateArray().First(m=>m.GetProperty("id").GetInt32()==mopId);
        Require(mopState.GetProperty("held").GetBoolean(),"mop not held");
        Require(mopState.GetProperty("bleached").GetBoolean(),"dipping mop in bleached bucket did not bleach mop");

        // Spawn a grown blood pool and a bloody footprint at (0, 0, -50).
        var spot=new Vector3(0,0,-50);
        var poolGo=SpawnPool(Values(spot));
        var poolScript=poolGo.Child("BloodPoolScript");
        Run("BloodPoolScript","Start",poolScript);
        poolScript["started"]=1;
        poolScript["TargetSize"]=1f;
        poolScript["Grow"]=0;
        poolScript["Blood"]=1;
        poolScript["StudentBloodID"]=11;
        poolGo.Child("transform")["localScale"]=Vec(1f,1f,1f);

        // Stamp a bloody footprint right next to it.
        var leftShoe=root.Child("LeftFootprintSpawner");
        leftShoe["Bloodiness"]=5;
        root.Child("transform")["position"]=Values(spot);
        playerPosition=spot;
        observing=true;
        SchoolFootfall(true,spot.X+0.9f,spot.Y,spot.Z,0f);

        var beforeSweep=Call("List");
        int poolsBefore=beforeSweep.GetProperty("pools").GetInt32();
        Require(poolsBefore>=2,$"expected blood pool + footprint (>=2), got {poolsBefore}");

        // Sweep across the blood pool and footprint until both are cleaned.
        var swept=Call("Sweep",0,spot.X,spot.Y,spot.Z,1.2f);
        var mopAfterSweep=swept.GetProperty("mops").EnumerateArray().First(m=>m.GetProperty("id").GetInt32()==mopId);
        Require(swept.GetProperty("pools").GetInt32()==0,$"expected all pools/footprints cleaned, left={swept.GetProperty("pools").GetInt32()}");
        Require(mopAfterSweep.GetProperty("bloodiness").GetSingle()>0f,"mop bloodiness should increase after mopping blood");
        Require(mopAfterSweep.GetProperty("studentBloodId").GetInt32()==11,"mop should record StudentBloodID");
        Require(swept.GetProperty("moppedBlood").GetInt32()>=1,"QuestTracker.MoppedBloodCount should increment");

        var stopped=Call("StopMop");
        Require(!stopped.GetProperty("mopping").GetBoolean(),"StopMop should stop mopping");

        // Re-dip bloody mop into bleached bucket -> mop cleans to 0, bucket gains bloodiness.
        var rinsed=Call("Dip",bBleach);
        var mopRinsed=rinsed.GetProperty("mops").EnumerateArray().First(m=>m.GetProperty("id").GetInt32()==mopId);
        var bucketRinsed=rinsed.GetProperty("buckets").EnumerateArray().First(b=>b.GetProperty("id").GetInt32()==bBleach);
        Require(mopRinsed.GetProperty("bloodiness").GetSingle()==0f,"rinsing mop should clear mop bloodiness");
        Require(bucketRinsed.GetProperty("bloodiness").GetSingle()>0f,"rinsing bloody mop should transfer blood to bucket");
        Call("Drop");

        // 4. Blood Cleaner Robot: drop activates robot, robot paths to blood pool and cleans it, sink empties it.
        var normalCleaner=cleanerList.First(c=>!c.GetProperty("super").GetBoolean());
        int cleanerId=normalCleaner.GetProperty("id").GetInt32();
        var cleanerSlot=cleaners[cleanerId].Script;

        Call("Take",cleanerId);
        var droppedCleaner=Call("Drop");
        var cState=droppedCleaner.GetProperty("cleaners").EnumerateArray().First(c=>c.GetProperty("id").GetInt32()==cleanerId);
        Require(cState.GetProperty("enabled").GetBoolean(),"dropping BloodCleaner robot should enable BloodCleanerScript");

        // Spawn a blood pool 1.5m from the robot so it must pathfind and clean it.
        var robotPos=At(cleanerSlot.Child("transform"));
        var robotPoolPos=robotPos+new Vector3(1.5f,0,0);
        var rPool=SpawnPool(Values(robotPoolPos));
        var rPoolScript=rPool.Child("BloodPoolScript");
        Run("BloodPoolScript","Start",rPoolScript);
        rPoolScript["started"]=1;
        rPoolScript["Grow"]=0;
        rPoolScript["Blood"]=1;
        rPool.Child("transform")["localScale"]=Vec(0.8f,0.8f,0.8f);

        var afterRobot=Call("Tick",0,0,0,0,6f);
        var cAfter=afterRobot.GetProperty("cleaners").EnumerateArray().First(c=>c.GetProperty("id").GetInt32()==cleanerId);
        Require(afterRobot.GetProperty("pools").GetInt32()==0,$"BloodCleaner should clean blood pool, left={afterRobot.GetProperty("pools").GetInt32()}");
        Require(cAfter.GetProperty("blood").GetSingle()>0f,"BloodCleaner should accumulate blood");

        // Test emptying full BloodCleaner at a SinkScript.
        cleanerSlot["Blood"]=100f;
        cleanerSlot.Child("Lens")["active"]=1;
        int sinkId=facilities.Values.First(f=>f.Type=="SinkScript").Key;
        Call("Take",cleanerId);
        var emptied=Call("EmptyCleaner",sinkId);
        var cEmptied=emptied.GetProperty("cleaners").EnumerateArray().First(c=>c.GetProperty("id").GetInt32()==cleanerId);
        Require(cEmptied.GetProperty("blood").GetSingle()==0f,"SinkScript should empty BloodCleaner blood tank");
        Require(!cEmptied.GetProperty("lens").GetBoolean(),"SinkScript should deactivate BloodCleaner lens");
        Call("Drop");

        // 5. WashingMachineScript: wash bloody Raincoat + bloody Mask + red-painted FoldedUniformScript.
        int fastWasherId=washerList.OrderByDescending(w=>w.GetProperty("speed").GetSingle()).First().GetProperty("id").GetInt32();
        var raincoat=wearables.Values.First(w=>w.Name=="Raincoat");
        var rcPickup=raincoat.Pickup!;
        rcPickup["Evidence"]=1;
        raincoat.Body.Child("Blood")["enabled"]=1;
        int gloveId=raincoat.Body.Int("GloveID");
        root.ArrayOf("CoatBloodiness")[gloveId]=100f;
        police["BloodyClothing"]=1;

        var mask=wearables.Values.First(w=>w.Kind=="MaskScript");
        var maskPickup=mask.Pickup!;
        maskPickup["Evidence"]=1;
        mask.Body.Child("Blood")["enabled"]=1;
        mask.Go["name"]="Mask";

        var uniform=foldedUniforms.Values.First();
        var uniPickup=uniform.Script.Child("PickUp");
        uniform.Script["Type"]=2; // gym/club attire cleans in-place via CleanUp()
        uniPickup["Clothing"]=1;
        uniPickup["RedPaint"]=1;
        police["RedPaintClothing"]=1;

        Call("Take",raincoat.Id);
        var loaded1=Call("LoadWash",fastWasherId);
        var w1=loaded1.GetProperty("washers").EnumerateArray().First(w=>w.GetProperty("id").GetInt32()==fastWasherId);
        Require(w1.GetProperty("count").GetInt32()==1,"washing machine should hold 1 garment after loading Raincoat");
        Require(loaded1.GetProperty("held").ValueKind==JsonValueKind.Null,"loading washer should empty Yandere's hands");

        Call("Take",mask.Id);
        Call("LoadWash",fastWasherId);

        Call("Take",uniform.Key);
        var loaded3=Call("LoadWash",fastWasherId);
        var w3=loaded3.GetProperty("washers").EnumerateArray().First(w=>w.GetProperty("id").GetInt32()==fastWasherId);
        Require(w3.GetProperty("count").GetInt32()==3,"washing machine should hold 3 garments");

        var doorClosed=Call("Tick",0,0,0,0,2.2f);
        var wd=doorClosed.GetProperty("washers").EnumerateArray().First(w=>w.GetProperty("id").GetInt32()==fastWasherId);
        Require(!wd.GetProperty("open").GetBoolean(),"washing machine door should close after AnimationTimer");

        var startedWash=Call("StartWash",fastWasherId);
        var ws=startedWash.GetProperty("washers").EnumerateArray().First(w=>w.GetProperty("id").GetInt32()==fastWasherId);
        Require(ws.GetProperty("washing").GetBoolean(),"washing machine should be running");

        float washSpeed=ws.GetProperty("speed").GetSingle();
        var finishedWash=Call("Tick",0,0,0,0,60f/Math.Max(washSpeed,0.1f)+2f);
        var wf=finishedWash.GetProperty("washers").EnumerateArray().First(w=>w.GetProperty("id").GetInt32()==fastWasherId);
        Require(!wf.GetProperty("washing").GetBoolean(),"washing machine should finish after cycle completes");
        Require(wf.GetProperty("count").GetInt32()==0,"washing machine should eject cleaned clothing");
        Require(rcPickup.Int("Evidence")==0&&raincoat.Body.Child("Blood").Int("enabled")==0,"Raincoat should be clean after washing");
        Require(Convert.ToSingle(root.ArrayOf("CoatBloodiness")[gloveId])==0f,"Raincoat CoatBloodiness should reset to 0");
        Require(maskPickup.Int("Evidence")==0&&mask.Body.Child("Blood").Int("enabled")==0,"Mask should be clean after washing");
        Require(uniPickup.Int("RedPaint")==0&&police.Int("RedPaintClothing")==0,"Red-painted uniform should be clean and RedPaintClothing decremented");

        Console.WriteLine($"Cleanup OK mops={mopList.Length} additives={addList.Length} cleaners={cleanerList.Length} washers={washerList.Length} mopped={finishedWash.GetProperty("moppedBlood").GetInt32()}");
    }
}
