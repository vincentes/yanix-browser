using System.Text.Json;
using System.Numerics;

sealed partial class Player
{
    void TestBench(string[] args){
        foreach(var prop in props.Values.Where(p=>p.Type=="CraftableItemScript")){
            Console.WriteLine($"Bench take {prop.Name} {prop.Key}");
            var pickupHint=JsonSerializer.Deserialize<JsonElement>(Carry("Take",prop.Key)).GetProperty("pickup");
            int id=prop.Script.Int("ID");
            string destination=id>=11?"Science Lab":"Workshop";
            EventRequire(pickupHint.ValueKind==JsonValueKind.Object&&pickupHint.GetProperty("use").GetString()!.Contains(destination),"Missing destination "+prop.Name);
            if(id>=11&&lesson.Int("ChemistryGrade")+lesson.Int("ChemistryBonus")<(id-11)/2+1)
                EventRequire(pickupHint.GetProperty("more").GetString()=="Requires Chemistry "+((id-11)/2+1),"Incorrect level "+prop.Name);
            EventRequire(OnFloor(prop)==(prop.Script.Int("DoNotDisappear")!=0),"Craft material visibility");
            EventRequire(!OnFloor(prop)||Stocked(prop),"Shelf still offers "+prop.Name);
        }
        EventRequire(inventory.Int("Paper")!=0&&inventory.Int("SilverFulminate")!=0,"Workbench stock");
        bool stink=args.Contains("stink"),smoke=args.Contains("smoke"),pick=args.Contains("lockpick");
        int lab=Enumerable.Range(1,4).FirstOrDefault(i=>args.Contains("lab"+i));
        string? supply=lab switch{1=>"Emetic",2=>"Headache",3=>"Sedative",4=>"Lethal",_=>null};
        int rounds=stink?5:20;
        float[] pose=[26,4,smoke||lab>0?-9.42f:4.82f,0];
        if((smoke||lab>0)&&!args.Contains("refuse"))lesson["ChemistryGrade"]=lab>0?lab:5;
        JsonElement frame=default;
        int pickupCount=0;
        void Step(string button="",int frames=1){
            for(int i=0;i<frames;i++){
                frame=JsonDocument.Parse(SchoolWorkbench(button,.05f,pose,[])).RootElement;
                if(frame.TryGetProperty("pickup",out var pickup)&&pickup.ValueKind==JsonValueKind.Object){
                    string? expected=pick?"Lockpick":supply!=null?supply+" poison":null;
                    EventRequire(!frame.GetProperty("show").GetBoolean()&&expected!=null&&pickup.GetProperty("title").GetString()==expected,"Unexpected workbench hint "+pickup);
                    pickupCount++;
                }
            }
        }
        void Tap(string button){
            Step(button);
            if(button!="Down"||!args.Contains("rapid"))Step();
        }
        Step();
        if(args.Contains("tutorial")){
            EventRequire(!frame.GetProperty("available").GetBoolean(),"Workbench still shown in tutorial");
            return;
        }
        EventRequire(frame.GetProperty("available").GetBoolean(),"Workbench prompt");
        for(int i=0;i<30&&!frame.GetProperty("show").GetBoolean();i++)Step("A");
        Step();
        EventRequire(frame.GetProperty("show").GetBoolean(),"Workbench opening "+frame);
        for(int i=0;i<(lab>0?(lab-1)*2:stink?0:smoke?8:pick?4:6);i++)Tap("Down");
        Tap("A");
        for(int i=0;i<(pick?3:lab>0||smoke||stink?1:2);i++)Tap("Down");
        Tap("A");
        Console.WriteLine("Bench selection "+frame);
        Tap("X");
        EventRequire(frame.GetProperty("confirm").GetBoolean(),"Workbench confirm");
        Tap("A");Step("",20);Tap("A");Step("",20);
        Console.WriteLine("Bench outcome "+frame);
        if(supply!=null){
            Tap("B");
            EventRequire(!frame.GetProperty("show").GetBoolean()&&inventory.Int(supply+"Poisons")>0&&pickupCount==1,"Missed lab pickup "+supply);
            Step();
            EventRequire(pickupCount==1,"Lab pickup repeated");
            return;
        }
        if(pick){
            EventRequire(inventory.Int("Hairpins")==0&&inventory.Int("PaperClips")==0&&inventory.Int("LockPicks")==1,"Lockpick recipe");
            EventRequire(!Stocked(props[275142])&&!Stocked(props[275559]),"Workbench did not release shelf prompts");
            pose=frame.GetProperty("position").EnumerateArray().Select(v=>v.GetSingle()).ToArray();
            Tap("B");
            EventRequire(!frame.GetProperty("show").GetBoolean()&&root.Int("CanMove")!=0,"Workbench still active");
            EventRequire(pickupCount==1,"Missed lockpick hint");
            var state=JsonSerializer.Deserialize<JsonElement>(Carry("Case",2));
            EventRequire(state.GetProperty("weaponCase").GetProperty("open").GetBoolean()&&inventory.Int("LockPicks")==0,"Crafted lockpick failed at case");
            return;
        }
        if(smoke&&args.Contains("refuse")){
            EventRequire(lesson.Int("ChemistryGrade")<5&&inventory.Int("Sugar")!=0,"Missing grade gate");
            return;
        }
        EventRequire(inventory.Int(stink?"Balloons":smoke?"Sugar":"Paper")==0,"Workbench stock consumed");
        if(args.Contains("sounds")){
            Console.WriteLine("Bench heard "+JsonSerializer.Serialize(effectsToPlay));
            EventRequire(effectsToPlay.Any(e=>e.point!=null&&(smoke?e.name=="Water Bubbling":e.name.StartsWith("Equip"))),
                "No positional workbench effect");
        }
        pose=frame.GetProperty("position").EnumerateArray().Select(v=>v.GetSingle()).ToArray();
        Tap("B");
        Console.WriteLine("Bench pack "+frame);
        EventRequire(!frame.GetProperty("show").GetBoolean()&&frame.GetProperty("product").GetInt32()==(stink?0:smoke?14:16)&&
            (smoke||frame.GetProperty("ammo").GetInt32()==rounds),"Workbench product");
        Step("Y",22);
        Step();
        EventRequire(frame.GetProperty("carrying").GetBoolean(),"Pickup of bundle");
        var hint=HeldItemHint();
        EventRequire(hint?.control==(smoke?"smoke":"throw"),"No crafted item controls");
        EventRequire(hint?.title==(smoke?"Smoke bomb":stink?"Stink bombs":"Bang snaps"),"Wrong product name");
        if(args.Contains("bookbag")){
            SchoolStorage(277854,3);
            SchoolVision(true,false);
            SchoolStorage(0,2);
            Step();
            EventRequire(!frame.GetProperty("carrying").GetBoolean()&&frame.GetProperty("pose").ValueKind==JsonValueKind.Null,
                "Bundle still visible after stowing it");
            SchoolStorage(0,2);
            SchoolVision(false,false);
            Step();
            EventRequire(frame.GetProperty("carrying").GetBoolean(),"Failed to recover bundle from bookbag");
        }
        if(args.Contains("keys")){
            EventRequire(!string.IsNullOrEmpty(Grip()),"Missing product hand animation");
            Carry("Menu",1);
            Step();
            EventRequire(Grip()==null,"1 did not release the product");
        }else Step("Drop");
        Console.WriteLine("Bench dropped "+frame);
        EventRequire(root.Read("PickUp")==null,"Drop bundle");
        Step("Y",22);Step();
        EventRequire(frame.GetProperty("carrying").GetBoolean(),"Pickup dropped bundle");
        if(args.Contains("save")){
            var snapshot=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[26,4,4.82,0,-0.2,3,0,1]"))!;
            SchoolResume(1,snapshot);
            Step();
            EventRequire(frame.GetProperty("carrying").GetBoolean(),"Held bundle restored");
            EventRequire(HeldItemHint()==hint,"Lost crafted hint on resume");
        }
        pose=[-10,0,-50,0,-10,1,-50];
        // The title-to-campus bloom prevents aiming until the clock resumes.
        for(int i=0;i<140&&schoolClock.Int("UpdateBloom")!=0;i++){
            delta=.1f;fuel=600000;
            Run("ClockScript","Update",schoolClock);
        }
        if(args.Contains("vent")){TestVent(args,true);return;}
        if(smoke){
            Step("A",20);
            Console.WriteLine("Bench smoke "+frame);
            EventRequire(root.Read("PickUp")==null&&Clouds.Length==1,"Smoke effect release");
            TestCloud(args,(Slot)Clouds[0]!);
            return;
        }
        Step("Aim");
        Console.WriteLine("Bench aiming "+frame);
        EventRequire(root.Int("PreparingThrow")!=0,"Throw preview");
        Step("Aim",10);
        var camera=frame.GetProperty("impact").GetProperty("camera");
        EventRequire(camera.GetArrayLength()==7&&camera[0].GetSingle()>-10&&camera[1].GetSingle()<=1.5f,"Throw shoulder camera");
        Step();
        EventRequire(root.Int("PreparingThrow")==0,"Cancel throw");
        Step("Aim",5);
        if(args.Contains("obvious")){Step("Aim,B");Step("Aim");Step("Aim@0|0|.5");Step("Aim");}
        Step(args.Contains("fire")?"Aim,Fire":"Aim,A");
        Console.WriteLine("Bench launch "+frame);
        EventRequire(root.Int("Throwing")!=0&&root.Num("SuspiciousActionTimer")>0&&frame.GetProperty("ammo").GetInt32()==rounds-1,"Launch");
        EventRequire((root.Int("Obvious")!=0)==args.Contains("obvious"),"Throw style");
        var launch=frame.GetProperty("impact");
        var shot=launch.GetProperty("shots")[0];
        float radius=shot.GetProperty("radius").GetSingle();
        EventRequire(MathF.Abs(radius-(stink?.045f:.01f))<.00001f&&radius==launch.GetProperty("radius").GetSingle(),
            "Preview radius must match the launched object");
        EventRequire(shot.GetProperty("gravity").GetSingle()==launch.GetProperty("gravity").GetSingle(),"Arc gravity");
        if(args.Contains("wall")){
            // A vertical plane at z=-49.74. Test a fractional contact in
            // one slow frame, or across two high-rate frames and a remainder.
            var id=shot.GetProperty("id").GetInt32();
            var t=(.26f-radius)/.1f;
            if(args.Contains("split")){
                SchoolWorkbench("",.015f,pose,[id,-1]);
                SchoolWorkbench("",.031f,pose,[id,t]);
                t-=2f;
            }
            frame=JsonDocument.Parse(SchoolWorkbench("",args.Contains("split")?.015f:.1f,pose,[id,t])).RootElement;
            var impact=frame.GetProperty("impact");
            EventRequire(impact.GetProperty("shots").GetArrayLength()==0,"Impact did not remove projectile");
            var flash=impact.GetProperty("flashes")[0];
            float z=-49.74f-radius;
            float y=1f-.02f*.02f*9.81f*(3+3*((.26f-radius)/.1f-2));
            EventRequire(MathF.Abs(flash[2].GetSingle()-z)<.0001f&&MathF.Abs(flash[1].GetSingle()-y)<.0001f,
                "The flash must use the swept contact point");
            if(stink)EventRequire(Clouds.Length==1&&hearingDiscs.Count==0,"Gas on wall contact");
            else EventRequire(Vector3.Distance(hearingDiscs.Single().Center,new(-10,y,z))<.0001f,"Sound at contact");
            Step();
            EventRequire(frame.GetProperty("impact").GetProperty("flashes").GetArrayLength()==0,"Duplicate collision flash");
            Console.WriteLine($"Swept impact {flash}");
            return;
        }
        for(int i=0;i<40&&hearingDiscs.Count==0&&Clouds.Length==0;i++)Step();
        Console.WriteLine("Bench impact "+frame);
        if(stink){
            EventRequire(hearingDiscs.Count==0&&Clouds.Length==1,"Stink cloud collision");
            TestCloud(args,(Slot)Clouds[0]!);
            return;
        }
        EventRequire(hearingDiscs.Count==1&&hearingDiscs[0].Script.Int("BangSnap")!=0,"Bang Snap collision");
        var noise=hearingDiscs.Single();
        EventRequire(noise.Extent==new Vector3(5,.5f,5),"Modified trigger volume");
        EventRequire(noise.Center.Z>(args.Contains("obvious")?-44:-48)&&noise.Center.Y<.1f,"Throw range");
        var listener=people[2];
        SetPhase(listener,2);
        listener.Position=playerPosition=noise.Center+Vector3.UnitZ;
        listener.Transform["position"]=SoundPoint(listener.Position);
        listener.Transform["rotation"]=Rotation(0);
        Destination(listener);
        ReactionFrame(.05f,[-10,0,-50,0,0,0,0,0,0],[]);
        Console.WriteLine($"Hearing snap {noise.Center} investigate {listener.Script.Int("Investigating")} clip {listener.Script.Child("CharacterAnimation").Read("clip")}");
        EventRequire(listener.Script.Int("Investigating")==1,"Sound investigation");
        Step("",20);
        EventRequire(!frame.GetProperty("impact").GetProperty("active").GetBoolean(),"Restore controls");
        if(args.Contains("empty")){
            for(int i=0;i<19;i++){
                Step("Aim",4);Step("Aim,A");Step("",16);
                EventRequire(frame.GetProperty("ammo").GetInt32()==18-i,"Ammunition");
            }
            EventRequire(root.Read("PickUp")==null&&root.Int("CanMove")!=0,"Empty bundle released");
        }
    }
}
