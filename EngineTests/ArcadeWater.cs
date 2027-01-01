using System.Text.Json;
using System.Numerics;

sealed partial class Player
{
    JsonElement WaterStep(Vector3 pos,string buttons="",float dt=.05f)
    {
        return JsonSerializer.Deserialize<JsonElement>(SchoolBucket(buttons,dt,pos.X,pos.Y,pos.Z,0));
    }

    JsonElement WaterAction(Vector3 pos,string key,string label)
    {
        var state=WaterStep(pos);
        Console.WriteLine($"Water {pos} {state.GetProperty("id")} {state.GetProperty("label")} {state.GetProperty("key")}");
        if(!state.GetProperty("available").GetBoolean()||state.GetProperty("label").GetString()!=label)
            throw new Exception("Missing water action "+label);
        for(int frame=0;frame<15&&state.GetProperty("available").GetBoolean();frame++)state=WaterStep(pos,key);
        if(state.GetProperty("available").GetBoolean())throw new Exception("Held action ignored");
        return state;
    }

    void TestWaterDelivery(string[] args)
    {
        var owner=people[12];
        var gate=new Vector3(18f,0,0);
        var where=gate+Vector3.UnitX*(args.Contains("east")?.65f:-.65f);
        WaterAction(new(25.5f,0,-29.9f),"Y","Carry");
        WaterAction(new(24.9f,0,-30.8f),"A","Fill Bucket");
        WaterAction(where,"B","Set Trap");
        bool armed=true;
        for(int i=0;i<850&&owner.Script.Int("WaterAway")==0;i++){
            Clock(6);Advance(.2f);WaterStep(where);Panels(.07f);
            var gap=Vector3.Abs(owner.Position-gate);
            if(!armed||owner.Pose!=34||gap.X>1.2f||gap.Z>1.2f||gap.Y>1.25f)continue;
            Console.WriteLine($"Water delivery {i} {owner.Position}");
            Door(281197,owner.Id,0,0,0);
            for(int j=0;j<30&&owner.Script.Int("Wet")==0;j++){
                WaterStep(where);Advance(.05f);
            }
            if(owner.Script.Int("Wet")==0)throw new Exception("Dry delivery");
            armed=false;
        }
        if(foundPhone.Int("StudentID")!=owner.Id||foundPhone.Child("gameObject").Int("active")==0)
            throw new Exception("Rival phone missing");
        TestDeskCommand();
        for(int i=0;i<120&&owner.Script.Int("Phoneless")==0;i++){Advance(.2f);Clock(6);}
        if(owner.Script.Int("Phoneless")==0)throw new Exception("Phone loss not noticed");
    }

    public void TestWater(string[] args)
    {
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        // Let the gate manager finish staging Senpai before moving him to the door.
        if(args.Contains("dodge")){
            for(int i=0;i<900&&MorningDue;i++){Clock(6);Advance(.2f);}
            if(MorningDue)throw new Exception("Gate not released");
        }
        var origin=new Vector3(25.5f,0,-29.9f);
        var sink=new Vector3(24.9f,0,-30.8f);
        var gate=new Vector3(0,0,-18.65f);
        WaterAction(origin,"Y","Carry");
        if(root.Read("PickUp")==null)throw new Exception("No bucket");
        if(args.Contains("bookbag")){
            SchoolStorage(277854,3);
            SchoolVision(true,false);
            SchoolStorage(0,2);
            SchoolVision(false,false);
            EventRequire(root.Read("PickUp")!=null&&carriers[277854].Pickup==null,"Oversized bucket stashed");
        }
        if(args.Contains("keys")){
            EventRequire(Grip()=="f02_bucketCarry_00","Missing bucket hand animation");
            Carry("Menu",1);
            EventRequire(root.Read("PickUp")==null&&Grip()==null,"1 did not drop the bucket");
            WaterAction(origin,"Y","Carry");
        }
        if(args.Contains("switch")){
            Carry("Take",277223);
            int slot=root.Int("Equipped");
            if(root.Read("PickUp")!=null||slot==0)throw new Exception("Taking item with bucket");
            WaterAction(origin,"Y","Carry");
            if(root.Int("Equipped")!=0)throw new Exception("Switching back to bucket");
            Carry("Slot",slot);
            if(root.Read("PickUp")!=null||root.Int("Equipped")==0)throw new Exception("Switching to held item");
            WaterAction(origin,"Y","Carry");
        }
        effectsToPlay.Clear();
        WaterAction(sink,"A","Fill Bucket");
        if(args.Contains("audio")){
            var fx=JsonSerializer.Deserialize<JsonElement>(BrowserAudio());
            EventRequire(fx.ValueKind==JsonValueKind.Object&&fx.TryGetProperty("shots",out var sounds)&&
                sounds.GetArrayLength()==1&&sounds[0].GetProperty("name").GetString()=="BucketFill"&&
                sounds[0].GetProperty("point").ValueKind==JsonValueKind.Array&&
                Vector3.Distance(sink,SoundVector(sounds[0].GetProperty("point")))<2.5f,"Missing bucket fill "+fx);
            EventRequire(effectsToPlay.Count==0,"Retained sound after drain");
            Console.WriteLine("Bucket sound "+fx.GetProperty("shots"));
        }
        for(int i=0;i<48;i++)WaterStep(origin);
        Console.WriteLine("Water model "+WaterStep(origin).GetProperty("models")[0]);
        WaterAction(sink,"A","Empty Bucket");
        if(args.Contains("audio"))EventRequire(effectsToPlay.Count(x=>x.name=="BucketEmpty")==1,"Missing bucket empty");
        WaterAction(sink,"A","Fill Bucket");
        WaterAction(gate,"B","Set Trap");
        if(root.Read("PickUp")!=null)throw new Exception("Pickup still carried");
        for(int i=0;i<48;i++){WaterStep(origin);Panels(.05f);}
        WaterAction(gate,"B","Remove Bucket");
        WaterStep(origin,"Drop");
        WaterAction(origin,"Y","Carry");
        WaterAction(gate,"B","Set Trap");
        if(args.Contains("save")){
            string snapshot=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[0,0,-62,0,0,3,0,1]"))!;
            SchoolResume(1,snapshot);
        }
        var student=people[args.Contains("boy")?46:args.Contains("dodge")?1:2];
        bool taken=false;
        SetPhase(student,2);
        student.Position=gate;
        student.Transform["position"]=Vec(gate.X,gate.Y,gate.Z);
        Console.WriteLine("Water opening "+Door(278994,student.Id,0,0,0));
        Console.WriteLine($"Water wet {student.Script.Int("Wet")} dodging {student.Script.Int("Dodging")}");
        if(student.Script.Int("WaterRoute")==0)throw new Exception("Missed water");
        if(args.Contains("hear"))VerifySoundAlarm(student,true);
        for(int i=0;i<480&&student.Script.Int("WaterRoute")!=0;i++){
            if(i%30==0)Console.WriteLine($"Water route {i} position {student.Position} phase {student.Script.Int("SplashPhase")} stage {student.Script.Int("WaterAway")} phone {foundPhone.Int("StudentID")}");
            Advance(.2f);WaterStep(origin);Panels(.05f);Clock(6);
            if(args.Contains("stolen")&&!taken&&student.Script.Int("WaterAway")!=0){
                TestDeskCommand();taken=true;
            }
        }
        if(student.Script.Int("WaterRoute")!=0||student.Script.Int("Wet")!=0)throw new Exception("Wet route not resolved");
        if(args.Contains("stolen")){
            if(!taken||student.Script.Int("Phoneless")==0)throw new Exception("Phone not noticed");
            TestPhoneReturn(student);
        }
        Console.WriteLine("Water passed");
    }
}
