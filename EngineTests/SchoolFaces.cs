using System.Text.Json;

sealed partial class Player
{
    public void TestFaces(){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        var dataSet=JsonSerializer.Deserialize<JsonElement>(Students());
        var shaped=dataSet.EnumerateArray().Count(p=>p.GetProperty("face").GetProperty("shapes").ValueKind==JsonValueKind.Object);
        bool classic=manager.Int("Eighties")!=0;
        EventRequire(shaped>10,"No student facial profiles.");
        JsonElement Shapes(int id)=>dataSet.EnumerateArray().Single(s=>s.GetProperty("id").GetInt32()==id).GetProperty("face").GetProperty("shapes");
        void Weight(int id,string key,float value){
            EventRequire(Shapes(id).GetProperty(key).GetSingle()==value,$"ID {id} channel {key} did not match {value}.");
        }
        if(!classic){
            Weight(3,"5",10);Weight(3,"12",60);
            Weight(10,"8",50);Weight(10,"12",100);
            Weight(11,"10",50);Weight(11,"11",50);
        }else{
            Weight(3,"5",15);Weight(3,"9",100);
            Weight(11,"6",15);Weight(11,"12",100);
        }
        if(!classic){
            foreach(var (id,suffix) in new[]{(86,"Strict"),(87,"Casual"),(88,"Grace"),(89,"Edgy")})
                EventRequire(Equals(people[id].Script.Read("UpperFace"),"f02_faceCouncil"+suffix+"_00"),"Missing council face "+suffix);
            foreach(var id in new[]{36,66})
                EventRequire(Equals(people[id].Script.Read("UpperFace"),"toughFace_00"),"Missing tough face "+id);
            EventRequire(Equals(people[37].Script.Read("UpperFace"),"lockEyebrows_00"),"Missing eyebrow layer.");
            EventRequire(people[5].Script.Int("Shy")==1,"Original shy branch not reached.");
        }
        var person=people[1].Script;
        var row=(Slot)manager.Child("JSON").ArrayOf("students")[1]!;
        var previous=row["eyeType"];
        object? before=person.Child("CharacterAnimation").Read("clip");
        foreach(var (type,clip) in new[]{("Angry","angryFace_00"),("Calm","moodyEyes_00"),("Worried","scaredFace_01")}){
            row["eyeType"]=type;
            ApplyStudentFace(person);
            EventRequire(Equals(person.Read("FaceLayer"),clip),"Wrong male expression "+type);
            EventRequire(Equals(person.Child("CharacterAnimation").Read("clip"),before),"Expression replaced motion.");
        }
        row["eyeType"]=previous;
        ApplyStudentFace(person);
        person["EyeShrink"]=1.2f;
        root["EyeShrink"]=.4f;
        var scared=person.Child("CharacterAnimation").Child("scaredFace_00");
        scared["weight"]=.7f;
        var expression=JsonSerializer.SerializeToElement(ReactionFaces(.1f));
        var pupil=expression.EnumerateArray().Single(p=>p.GetProperty("id").GetInt32()==1);
        EventRequire(pupil.GetProperty("layers")[0].GetProperty("clip").GetString()=="scaredFace_00","Missing reaction layer.");
        var values=pupil.GetProperty("eyes");
        EventRequire(person.Num("EyeShrink")==1&&values[0].GetSingle()==.5f&&values[1].GetSingle()==-.01f&&values[2].GetSingle()==.01f,
                     "Unexpected pupil offsets "+values);
        var actor=expression.EnumerateArray().Single(p=>p.GetProperty("id").GetInt32()==0).GetProperty("eyes");
        EventRequire(actor[0].GetSingle()==.6f&&Math.Abs(actor[1].GetSingle()+.008f)<.000001f,"Unexpected player pupil offsets "+actor);
        person["EyeShrink"]=0f;
        root["EyeShrink"]=0f;
        scared["weight"]=0f;
        var cleared=JsonSerializer.SerializeToElement(ReactionFaces(.1f));
        EventRequire(!cleared.EnumerateArray().Any(p=>p.GetProperty("id").GetInt32()<=1),"Eyes stuck in reaction.");
        var file=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[3,0,-72,0,-0.3,3,0,1]"))!;
        SchoolResume(1,file);
        var restored=JsonSerializer.Deserialize<JsonElement>(Students());
        foreach(var p in dataSet.EnumerateArray()){
            var original=p.GetProperty("face");
            var loaded=restored.EnumerateArray().Single(r=>r.GetProperty("id").GetInt32()==p.GetProperty("id").GetInt32());
            EventRequire(original.GetRawText()==loaded.GetProperty("face").GetRawText(),"Face data changed after restore.");
        }
        Console.WriteLine($"FACES passed {shaped} eye profiles in {dataSet.GetArrayLength()} students. 1989={classic}.");
    }
}
