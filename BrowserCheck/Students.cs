using System.Text.Json;
using Microsoft.JSInterop;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    readonly List<Slot> pupils = new();
    Slot manager => items["StudentManagerScript"];
    JsonElement SchoolData => data.GetProperty("school");
    object?[] ReadRoster(string path)
    {
        var era = path switch
        {
            "/JSON/Students.json" => "modern",
            "/JSON/Topics.json"=>"topics",
            "/JSON/EightiesTopics.json"=>"old_topics",
            "/JSON/Credits.json"=>"credits",
            "/JSON/Eighties.json" => "classic",
            _ => throw new InvalidDataException("Unexpected roster path " + path),
        };
        return (object?[])Decode(SchoolData.GetProperty(era))!;
    }

    void SetPoints()
    {
        foreach(var pair in SchoolData.GetProperty("points").EnumerateObject())
        {
            var point = Node(0,long.Parse(pair.Name));
            var values = pair.Value;
            point["position"]=Vec(values[0].GetSingle(),values[1].GetSingle(),values[2].GetSingle());
            point["rotation"]=Rotation(values[3].GetSingle());
            point["transform"]=point;
            if(values.GetArrayLength()>4)
                point["children"]=values[4].EnumerateArray().Select(c=>Node(0,c.GetInt64())).ToArray();
        }
        // The faculty box is half a metre ahead of its approach marker.
        // Both teachers and returning students place items at its parent.
        var approach=manager.Child("WeaponBoxSpot");
        var forward=Facing(approach.Child("rotation").Num("yaw"));
        approach.Child("parent")["position"]=Sum(approach.Child("position"),ScaleVec(forward,.5f));
        var lockers=manager.Child("Lockers").ArrayOf("List");
        var targets=manager.ArrayOf("LockerPositions");
        for(int n=1;n<lockers.Length;n++)
        {
            if(lockers[n] is not Slot locker || targets[n] is not Slot spot)continue;
            float heading=locker.Child("rotation").Num("yaw");
            spot["position"]=Sum(locker.Child("position"),ScaleVec(Facing(heading),.5f));
            spot["rotation"]=Rotation(heading+MathF.PI);
        }
    }

    // Each instantiated prefab gets a distinct object graph, even when its local
    // file IDs are identical to another student's or to a scene component's.
    Slot Instantiate(Slot source,Slot? position,Slot? rotation)
    {
        var game = new Slot();
        var transform = game.Child("transform");
        transform["gameObject"]=game;
        transform["position"]=position??Vec(0,0,0);
        transform["rotation"]=rotation??Rotation(0);
        int gender=source==manager.Read("StudentChan")?0:source==manager.Read("StudentKun")?1:-1;
        if (gender<0) throw new NotSupportedException("Unbound prefab");
        var prefab=SchoolData.GetProperty("templates")[gender];
        var person=game.Child("StudentScript");
        var cosmetic=game.Child("CosmeticScript");
        var ids=new Dictionary<(int,long),Slot>();
        var prefabBank=prefab.GetProperty("source").GetString()!;
        Slot Clone(JsonElement refValue)
        {
            var key=(refValue.GetProperty("m_FileID").GetInt32(),refValue.GetProperty("m_PathID").GetInt64());
            if(key.Item1==0&&studentRecordings.TryGetValue((prefabBank,key.Item2),out var audio))return audio;
            if(!ids.TryGetValue(key,out var slot)) ids[key]=slot=new Slot();
            return slot;
        }
        object? FieldValue(JsonElement v)
        {
            if(v.ValueKind==JsonValueKind.Array)return v.EnumerateArray().Select(FieldValue).ToArray();
            if(v.ValueKind==JsonValueKind.Object&&v.TryGetProperty("m_PathID",out var id))
                return id.GetInt64()==0?null:Clone(v);
            return Decode(v);
        }
        foreach(var (key,component) in new[]{("StudentScript",person),("CosmeticScript",cosmetic)})
        {
            var fields=prefab.GetProperty(key);
            foreach(var f in fields.EnumerateObject())
            {
                // Renderer arrays and accessory links are consumed by the graphics worker.
                if(f.Value.ValueKind==JsonValueKind.Array&&f.Name is not ("Actions" or "Destinations" or "IdleAnims" or "WalkAnims" or "CameraAnims" or "CowardAnims" or "HeroAnims" or "SocialAnims" or "EvilAnims" or "Fingerfood" or "Goggles" or "EightiesGoggles" or "FemaleHair" or "MaleHair" or "AdmireAnims" or "AnimatedEyes" or "NewTears" or "Outlines" or "LiquidEmitters" or "SplashEmitters" or "TaskAnims" or "PhoneAnims" or "PhoneCharms" or "RightStockings" or "LeftStockings" or "MaleAccessories" or "Instruments" or "TalkAnims" or "ClubAnims" or "InstrumentBag" or "ScienceProps" or "FemaleAttacks" or "MaleAttacks" or "BullyGiggles" or "BullyLaughs" or "Rings" or "OsanaHairPhysics" or "SleuthAnims" or "AnimationNames" or "DelinquentAnims" or "GossipAnims" or "Drumsticks" or "FaceTextures" or "BookbagTextures" or "Chopsticks" or "PicnicProps"))continue;
                component[f.Name]=FieldValue(f.Value);
            }
            component["gameObject"]=game;
            component["transform"]=transform;
        }
        if(prefab.TryGetProperty("ShoeRemovalScript",out var locker)){
            var shoes=person.Child("ShoeRemoval");
            foreach(var field in locker.EnumerateObject())shoes[field.Name]=FieldValue(field.Value);
            BindLocker(person,shoes);
        }
        if(prefab.TryGetProperty("GenericBentoScript",out var lunch)){
            var bento=person.Child("MyBento");
            foreach(var f in lunch.EnumerateObject())bento[f.Name]=FieldValue(f.Value);
            bento["gameObject"]=person.Child("Bento");
            bento["transform"]=person.Child("Bento").Child("transform");
            person.Child("Bento")["GenericBentoScript"]=bento;
        }
        var talking=person.Child("Talk");
        if(prefab.TryGetProperty("TalkingScript",out var speech))
            foreach(var f in speech.EnumerateObject())talking[f.Name]=FieldValue(f.Value);
        talking["gameObject"]=game;talking["transform"]=transform;
        var body=person.Child("Ragdoll");
        foreach(var f in prefab.GetProperty("RagdollScript").EnumerateObject())body[f.Name]=FieldValue(f.Value);
        body["gameObject"]=game;body["transform"]=transform;body["enabled"]=0;
        person["Cosmetic"]=cosmetic;
        person.Child("Character")["Animation"]=person["CharacterAnimation"];
        cosmetic["Student"]=person;
        return game;
    }

    void SpawnStudents()
    {
        pupils.Clear();
        fuel=2000000;
        var m=manager;
        m["Week"]=Run("DateGlobals","get_Week",null);
        m["Eighties"]=Run("GameGlobals","get_Eighties",null);
        m["WeekLimit"]=m.Int("Eighties")!=0?10:3;
        m["RivalID"]=m.Int("Week")+10;
        m["MissionMode"]=Run("MissionModeGlobals","get_MissionMode",null);
        // StudentManager.Start restores the weekly result and the clues
        // used by the locker picker before the new day's routines start.
        m["InitialSabotageProgress"]=m["SabotageProgress"]=Run("DatingGlobals","get_RivalSabotaged",null);
        m["EmbarassingSecret"]=Run("SchemeGlobals","get_EmbarassingSecret",null);
        endOfDay["LearnedAboutPhotographer"]=Run("EventGlobals","get_LearnedAboutPhotographer",null);
        var learned=endOfDay.ArrayOf("LearnedRival2Info");
        for(int i=1;i<learned.Length;i++)learned[i]=Run("EventGlobals","get_LearnedAmaiSecret"+i,null);
        // Set the day’s atmosphere before Student.Start computes each
        // student’s paranoia and sight range from the profile.
        ContactBlock("StudentManagerScript","SetAtmosphere",m,0,0x0053);
        m["RivalEliminated"]=I(I(Run("GameGlobals","get_RivalEliminationID",null))>0);
        m["Yandere"]=root;
        m["CustomMode"]=Run("GameGlobals","get_CustomMode",null);
        if(m.Int("CustomMode")!=0){
            Run("JsonScript","Start",m.Child("JSON"));
            root["CustomMode"]=1;
        }
        SetPoints();
        if(m.Int("Eighties")!=0)
            foreach(var field in new[]{"LunchSpots","Hangouts","Patrols","Clubs"})m[field]=m.Read("Eighties"+field);
        Run("ReputationScript","Start",items["ReputationScript"]);
        Run("StudentManagerScript","LoadReps",m);
        Run("StudentManagerScript","LoadFriends",m);
        Run("StudentManagerScript","LoadPhotographs",m);
        Run("StudentManagerScript","LoadCollectibles",m);
        if(!Truth(Run("GameGlobals","get_ReputationsInitialized",null))){
            Run("GameGlobals","set_ReputationsInitialized",null,1);
            Run("StudentManagerScript","InitializeReputations",m);
        }
        // Apply a successful evening post to the loaded reputation once.
        // The end-of-day controller saves that score and clears the flag.
        ContactBlock("StudentManagerScript","Start",m,0x138f,0x140a);
        Run("StudentManagerScript","LoadTopicsLearned",m);
        Run("StudentManagerScript","LoadTopicsDiscussed",m);
        var cleaning=m.Child("CleaningManager");
        Run("CleaningManagerScript","Start",cleaning);
        if(m.Int("CustomMode")==0){
            string path=(string)Run("StudentJson","get_FilePath",null)!;
            m.Child("JSON")["students"]=Run("StudentJson","LoadFromJson",null,path);
        }
        int total=m.Int("StudentsTotal")+m.Int("TeachersTotal");
        m["NPCsTotal"]=total;
        var existing=m.ArrayOf("Students");
        for (int id=1;id<=total;id++)
        {
            m["SpawnID"]=id;
            fuel=100000;
            Run("StudentManagerScript","SpawnStudent",m,id);
            if (existing[id] is Slot instance)pupils.Add(instance);
        }
        var start=module.GetType("StudentScript").Methods.Single(x=>x.Name=="Start");
        // Stop at the end of base identity/seat setup. Later startup also runs
        // scene-specific event logic and manipulates renderers and physics.
        stopAt=start.Body.Instructions.First(i=>i.OpCode.Code==Code.Stfld && i.Operand is FieldReference f && f.Name=="OriginalPersona").Next;
        skipped.Add("StudentScript.Start / after initial seat assignment");
        try
        {
            foreach(var student in pupils)
            {
                int id=student.Int("StudentID");
                fuel=100000;
                try {
                    Execute(start,student,[]);
                    student["Teacher"]=I(id>=90);
                    student["Started"]=1;
                    student["enabled"]=1;
                    student["Routine"]=1;
                    student["Clock"]=schoolClock;
                    student["Yandere"]=root;
                    student["CanTalk"]=1;
                    student["Patience"]=5;
                    // Cache each student's unmodified sprint and walk before
                    // persona-specific fear, phone and patrol setup.
                    ContactBlock("StudentScript","Start",student,0x0643,0x0716);
                    PrepareGroupStudent(student);
                    // Staff and council are already indoors before the rest
                    // switch shoes. Otherwise PersonaReaction can turn an
                    // early authority witness into a fleeing loner.
                    if(id>=90)ContactBlock("StudentScript","Start",student,0x42c6,0x42cd);
                    if(student.Int("Club")==12&&student.Int("Slave")==0)
                        ContactBlock("StudentScript","Start",student,0x448d,0x449b);
                    ApplyStudentFace(student);
                    ApplyStudentUniform(student);
                    ApplyStudentAccessories(student);
                    student.Child("gameObject")["active"]=1;
                    if(id>=81&&id<=85)student["BullyID"]=id-80;
                    if(id>=51&&id<=55)student["ClubMemberID"]=id-50;
                    if(id==10&&m.Int("Eighties")==0&&m.Int("MissionMode")==0&&existing[11] is Slot osana&&
                        !Truth(Run("GameGlobals","get_AlphabetMode",null))&&I(Run("StudentGlobals","get_StudentSlave",null))!=11){
                        if(I(Run("StudentGlobals","GetStudentReputation",null,10))<=-34){
                            // Raibaru's withdrawal is in Start and deliberately
                            // independent of the class victim chosen on frame 3.
                            PrepareLockerModel(student,student.Child("ShoeRemoval"));
                            ContactBlock("StudentScript","Start",student,0x10e6,0x115a);
                        }else if(I(Run("GameGlobals","GetRivalEliminations",null,1))!=6&&!Truth(Run("PlayerGlobals","get_RaibaruLoner",null))){
                            ContactBlock("StudentScript","Start",student,0x0efa,0x0f0f);
                            student["FollowTarget"]=osana;
                            osana["Follower"]=student;
                            student["TargetDistance"]=1f;
                        }
                    }
                    if(id<90) {
                        Run("CleaningManagerScript","GetRole",cleaning,id);
                        student["CleaningSpot"]=cleaning.Read("Spot");
                        student["CleaningRole"]=cleaning.Int("Role");
                    }
                    if(id==1)root["Senpai"]=student.Child("transform");
                    Run("StudentScript","GetDestinations",student);
                } catch(Exception e){throw new Exception("Student "+id+" / "+e.Message,e);}
            }
        } finally {stopAt=null;}
    }
    static float[]? Location(object? target)
    {
        if(target is not Slot slot || slot.Read("position") is not Slot pos)return null;
        return [pos.Num("x"),pos.Num("y"),pos.Num("z"),slot.Child("rotation").Num("yaw")];
    }
    public string Students()
    {
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var entries=new List<Slot>();
        foreach(var student in pupils)
        {
            int id=student.Int("StudentID");
            var schedule=student.ArrayOf("ScheduleBlocks");
            var actions=student.ArrayOf("Actions");
            var destinations=student.ArrayOf("Destinations");
            var tasks=new List<object?[]>();
            for(int i=0;i<schedule.Length;i++)
            {
                var block=(Slot)schedule[i]!;
                var target=i==0?student.Child("transform"):destinations[i];
                var key=(string)block["destination"]!;
                var act=(string)block["action"]!;
                if(key=="Follow" && student.Read("FollowTarget") is Slot leader)target=leader.Child("transform");
                object? path=null;
                if(key=="Patrol"&&manager.Child("Patrols").ArrayOf("List")[id] is Slot route&&route.Read("children") is object?[] children)
                    path=children.Select(Location).Where(p=>p!=null).ToArray();
                tasks.Add([block.Num("time"),key,act,Location(target),I(actions[i]),path]);
            }
            entries.Add(new Slot{
                {"extras",student.Read("SchoolAccessories")},{"dress",student.Read("SchoolUniformProfile")},{"face",StudentFace(student)},{"look",CustomStudent(id)},{"id",id},{"name",student["Name"]},{"male",student["Male"]},{"club",student["Club"]},
                {"persona",student["Persona"]},{"class",student["Class"]},{"rival",student.Int("Rival")},
                {"idle",student.Read("IdleAnim")},{"walk",student.Read("WalkAnim")},
                {"clubAnim",student.Read("OriginalClubAnim")??student.Read("ClubAnim")},{"water",manager.Int("Eighties")==0||student.Int("WaterLow")!=0},
                {"clean",student.Int("CleaningRole")},{"speed",student["WalkSpeed"]},{"plan",tasks},
                {"follow",(student.Read("FollowTarget") as Slot)?.Int("StudentID")??0}
            });
        }
        return JsonSerializer.Serialize(entries);
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string Students()=>live!.Students();
}
