using System.Text.Json;

sealed partial class Player
{
    public void TestAccessories(){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        int count=0;
        bool old=manager.Int("Eighties")!=0;
        foreach(var p in pupils){
            var items=p.ArrayOf("SchoolAccessories").OfType<Slot>().ToArray();
            string[] keys=items.Select(part=>(string)part["key"]!).ToArray();
            EventRequire(keys.Distinct().Count()==keys.Length,"Duplicate accessory.");
            count+=keys.Length;
        }
        Slot Item(int id,string key)=>people[id].Script.ArrayOf("SchoolAccessories").OfType<Slot>().Single(part=>Equals(part.Read("key"),key));
        EventRequire(MathF.Abs(Convert.ToSingle(Item(86,"Armband").ArrayOf("offset")[0])-.285f)<.0001f,"Wrong council arm band.");
        if(old){
            EventRequire(people[51].Script.Read("FaceTemples")==null,"Modern brows appeared in 1989.");
            Item(46,"WristWrappings");
            Item(41,"EightiesClubAccessories41");
            Item(91,"TeacherAccessories9");
        }else{
            Item(21,"Kerchiefs21");
            Item(66,"ThickBrows");
            Item(51,"ThickBrows");
            var temples=JsonSerializer.SerializeToElement(people[51].Script.Read("FaceTemples"));
            EventRequire(temples.GetArrayLength()==2&&temples[0].GetProperty("scale")[0].GetSingle()==0
                &&temples[1].GetProperty("angles")[2].GetSingle()==135,"Missing original eyebrow correction.");
            Run("ClubGlobals","SetClubClosed",null,5,1);
            ApplyStudentAccessories(people[51].Script);
            Item(51,"SadBrows");
            Run("ClubGlobals","SetClubClosed",null,5,0);
            ApplyStudentAccessories(people[51].Script);
            Item(51,"ThickBrows");
            Item(87,"FemaleAccessories9");
            Item(91,"TeacherAccessories1");
            EventRequire(Equals(people[87].Script.Read("FaceLayer"),"f02_faceCouncilCasual_00"),"Missing council expression.");
            EventRequire(Equals(Item(43,"ClubAccessories4").Read("variant"),"Berets43"),"Wrong art accessory.");
            EventRequire(Convert.ToSingle(Item(44,"ClubAccessories4").ArrayOf("localScale")[0])==100,"Lost asset-local scale.");
        }
        EventRequire(count>=75,"Missing wardrobe entries.");
        var before=pupils.ToDictionary(p=>p.Int("StudentID"),p=>JsonSerializer.Serialize(p.Read("SchoolAccessories")));
        var state=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[3,0,-72,0,-0.3,3,0,1]"))!;
        SchoolResume(1,state);
        foreach(var p in pupils)
            EventRequire(before[p.Int("StudentID")]==JsonSerializer.Serialize(p.Read("SchoolAccessories")),"Lost accessory on restore.");
        Console.WriteLine($"ACCESSORIES {count} attachments with individual positions, atlas offsets and restore. 1989={old}.");
    }
}
