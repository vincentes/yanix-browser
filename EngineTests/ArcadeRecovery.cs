using System.Text.Json;

sealed partial class Player
{
    public void TestActivitySave(string[] args)
    {
        if(data.TryGetProperty("scan",out var grid))PrepareRoutes(grid.GetBytesFromBase64());
        if(args.Contains("spar"))SparTest(args);
        if(args.Contains("augmented"))TestAugmented(args);
        if(args.Contains("pickpocket"))TestPocket(args);
        if(args.Contains("alarm"))TestAlarm(args);
        if(args.Contains("retro")||args.Contains("dance"))TestCabinet([..args,"complete"]);
        int stolen=inventory.Int("ShedKey");
        var enemy=manager.Child("MiyukiEnemy");
        int station=enemy.Int("ID");
        string encoded=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[-5,0,-62,0,0,3,0,1]"))!;
        Console.WriteLine($"Activity save {encoded.Length} chars, station {station}, key {stolen}");
        if(args.Contains("reload")){
            Load("SchoolScene");
            if(grid.ValueKind==JsonValueKind.String)PrepareRoutes(grid.GetBytesFromBase64());
        }
        if(Array.IndexOf(args,"from") is var index&&index>=0){
            // Exercise old files against current metadata, with a matching test owner.
            encoded=File.ReadAllText(args[index+1]);
            var stored=(Slot)SchoolState.Unpack(encoded)[0];
            preferences["Profile_"+SchoolProfile+"_PlaythroughID"]=stored.Int("owner");
        }
        SchoolResume(1,encoded);
        if(index>=0){
            if(args.Contains("appointment")){
                var pending=PendingHelp();
                EventRequire(pending!=null&&pending.Int("HelpReady")!=0,"Stored appointment lost its help prompt");
                EventRequire(pending!.Read("BystanderSpot")==null||pending.Read("BystanderOffset") is Slot,
                    "Stored appointment lost its supporting actor position");
            }
            SchoolTrail("Open");SchoolTrail("Down");SchoolTrail("B");
            SchoolVision(true,false);
            if(Headmaster?.Int("officeStarted")!=1)throw new Exception("Office was not prepared");
            if(Heavy.Read("Yandere")!=root||!FreeWeight||PoolNotice.Read("Yandere")!=root||!FreeSign||
               !poolTrip.ContainsKey("EventDay"))throw new Exception($"Restore weight {Heavy.Read("Yandere")==root} free {FreeWeight} sign {PoolNotice.Read("Yandere")==root} free {FreeSign} trip {poolTrip.ContainsKey("EventDay")}");
            var next=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[-5,0,-62,0,0,3,0,1]"))!;
            SchoolResume(1,next);
        }
        if(nav!=null){
            Advance(.05f);
            if(keyHolder==null||!ReferenceEquals(keyHolder,people[71]))throw new Exception("Stale key holder");
            if(inventory.Int("ShedKey")!=stolen||keyHolder.Script.Int("KeyStolen")!=stolen)
                throw new Exception("Lost key");
            if(manager.Int("Eighties")==0){
                if(manager.Child("MiyukiEnemy").Int("ID")!=station)throw new Exception("Changed AR position");
                SchoolCamera("Open",0);
                SchoolCamera("AR",0);
                if(SchoolAugmented("[0,1,0,0,0,0,1]",false)=="null")throw new Exception("Unable to resume AR");
                SchoolCamera("Close",0);
                AdvanceAugmented(.2f);
            }
        }
        SchoolPhone("Open");SchoolPhone("B");
        Console.WriteLine("Activity restore passed");
    }
}
