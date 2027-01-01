using System.Text.Json;

sealed partial class Player
{
    // Temporary texture handles are labels for the atlas references read by
    // student_assets.py. The original uniform methods choose among them.
    readonly Slot?[] uniformSources=new Slot?[2];
    Slot UniformSource(int male){
        if(uniformSources[male] is Slot cached)return cached;
        var source=SchoolData.GetProperty("templates")[male].GetProperty("CosmeticScript");
        var fields=uniformSources[male]=new Slot();
        static Slot? Ref(string label,JsonElement pointer)=>pointer.GetProperty("m_PathID").GetInt64()!=0?new Slot{{"asset",label}}:null;
        foreach(var field in source.EnumerateObject()){
            string key=field.Name;
            if(field.Value.ValueKind==JsonValueKind.Array){
                if(key is "MaleUniforms" or "FemaleUniforms" or "SkinTextures" or "FaceTextures" or "EyeTextures" or "CheekTextures" or "MouthTextures" or "NoseTextures" or "ForeheadTextures" or "MusicStockings" or "EightiesRivalStockings"||
                    key.EndsWith("UniformTextures")||key.EndsWith("CasualTextures")||key.EndsWith("SocksTextures"))
                    fields[key]=field.Value.EnumerateArray().Select((v,i)=>(object?)Ref(key+i,v)).ToArray();
            }else if(field.Value.ValueKind==JsonValueKind.Object&&field.Value.TryGetProperty("m_PathID",out _)
                &&(key.EndsWith("Stockings")||key.EndsWith("Socks")||key.EndsWith("UniformTexture")||key.EndsWith("CasualTexture")||key.EndsWith("SocksTexture")||key is "TanCouncilUniform" or "SukebanMesh" or "DelinquentMesh"))
                fields[key]=Ref(key,field.Value);
        }
        return fields;
    }

    void ApplyStudentUniform(Slot student){
        int id=student.Int("StudentID"),male=student.Int("Male");
        if(id>=90||manager.Int("CustomMode")!=0)return;
        var row=(Slot)manager.Child("JSON").ArrayOf("students")[id]!;
        bool old=manager.Int("Eighties")!=0;
        string stockings=row.Read("stockings") as string??"";
        string gender=male!=0?"Male":"Female";
        int index=Math.Clamp(I(Run("StudentGlobals","get_"+gender+"Uniform",null)),1,6);
        if(old)index=male!=0?1:6;
        var body=new Slot();
        var masks=new object?[id+1];
        masks[id]=new Slot();
        object?[] Parts(int n)=>Enumerable.Range(0,n).Select(_=>(object?)new Slot()).ToArray();
        var look=new Slot{
            {"StudentID",id},{"Male",male},{"Eighties",I(old)},{"Club",student.Read("Club")},
            {"StudentManager",manager},{"Student",new Slot{{"Indoors",1},{"StudentManager",null}}},{"MyRenderer",body},
            {"Bookbag",null},{"HairRenderer",null},{"MyStockings",null},{"FaceTexture",null},
            {"RightStockings",Parts(3)},{"LeftStockings",Parts(3)},{"Stockings",stockings},
            {"Masks",masks},{"RightIrisLight",new Slot()},{"LeftIrisLight",new Slot()},
            {gender+"UniformID",index}
        };
        foreach(var field in UniformSource(male))look[field.Key]=field.Value;
        if(old&&male!=0){
            // The prefab substitutes these three arrays in Start.
            foreach(string role in new[]{"Uniform","Casual","Socks"}){
                var list=look.ArrayOf("Male"+role+"Textures").ToArray();
                list[1]=look.Read("EightiesMale"+role+"Texture");
                look["Male"+role+"Textures"]=list;
            }
        }
        Run("CosmeticScript","Determine"+gender+"FaceID",look);
        Run("CosmeticScript","Set"+gender+"Uniform",look);
        if(male==0&&stockings.Length>0&&stockings!="None"&&!stockings.Contains("Custom"))
            Run("CosmeticScript","PutOnStockings",look);
        string? Label(string key)=> (look.Read(key) as Slot)?.Read("asset") as string;
        var strips=look.ArrayOf("RightStockings");
        student["SchoolUniformProfile"]=new Slot{
            {"mesh",(body.Read("sharedMesh") as Slot)?.Read("asset")},
            {"indoor",Label("UniformTexture")},{"outside",Label("CasualTexture")},{"socks",Label("SocksTexture")},
            {"overlay",Label("MyStockings")},{"extra",Array.FindIndex(strips,x=>x is Slot go&&go.Int("active")!=0)},
            {"skin",look.Int("SkinColor")},{"faceID",look.Int("FaceID")},{"uniformID",look.Int("UniformID")},{"skinID",look.Int("SkinID")},
            {"face",Label("FaceTexture")},{"senpai",SchoolSenpai(student)}
        };
    }
}
