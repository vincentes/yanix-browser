using System.Text.Json;

sealed partial class Player
{
    public void TestWardrobe(){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        bool classic=manager.Int("Eighties")!=0;
        var roster=JsonSerializer.Deserialize<JsonElement>(Students());
        int uniforms=0,overlays=0,extras=0;
        foreach(var p in roster.EnumerateArray()){
            int id=p.GetProperty("id").GetInt32();
            if(id>=90)continue;
            var u=p.GetProperty("dress");
            foreach(string key in new[]{"mesh","indoor","outside","socks"})
                EventRequire(u.GetProperty(key).ValueKind==JsonValueKind.String,$"No {key} on {id}.");
            var indices=new[]{"skinID","faceID","uniformID"}.Select(k=>u.GetProperty(k).GetInt32()).Order().ToArray();
            EventRequire(indices.SequenceEqual(new[]{0,1,2}),$"Material assignment mismatch on {id}.");
            if(u.GetProperty("overlay").ValueKind==JsonValueKind.String)overlays++;
            if(u.GetProperty("extra").GetInt32()>=0)extras++;
            uniforms++;
        }
        Slot Profile(int id)=>people[id].Script.Child("SchoolUniformProfile");
        void Check(int id,string key,object value)=>EventRequire(Equals(Profile(id).Read(key),value),$"ID {id} {key} {Profile(id).Read(key)} expected {value}.");
        Check(76,"mesh","DelinquentMesh");
        if(classic){
            EventRequire(Profile(1).Read("senpai")==null,"Modern look replaced classic Senpai.");
            Check(3,"overlay","YellowSocks");
            Check(11,"overlay","EightiesRivalStockings11");
            Check(76,"outside","EightiesDelinquentCasualTexture");
            Check(81,"mesh","SukebanMesh");
            Check(87,"faceID",0);
        }else{
            var original=Profile(1).Child("senpai");
            EventRequire(original.Int("style")==1&&original.Child("dye").Num("r")==.5f&&original.Child("eyes").Num("b")==.5f,
                "Default Senpai colors "+JsonSerializer.Serialize(original));
            Run("SenpaiGlobals","set_CustomSenpai",null,1);
            Run("SenpaiGlobals","set_SenpaiHairStyle",null,17);
            Run("SenpaiGlobals","set_SenpaiHairColor",null,"Brown");
            Run("SenpaiGlobals","set_SenpaiEyeColor",null,"Cyan");
            Run("SenpaiGlobals","set_SenpaiEyeWear",null,2);
            Run("SenpaiGlobals","set_SenpaiFacialHair",null,3);
            Run("SenpaiGlobals","set_SenpaiSkinColor",null,4);
            ApplyStudentUniform(people[1].Script);
            var chosen=Profile(1).Child("senpai");
            EventRequire(chosen.Int("style")==17&&chosen.Int("glasses")==2&&chosen.Int("beard")==3&&
                chosen.Child("dye").Num("g")==.25f&&chosen.Child("eyes").Num("g")==1&&chosen.Child("eyes").Num("r")==0,
                "Customized Senpai colors "+JsonSerializer.Serialize(chosen));
            Check(1,"skin",4);Check(1,"face","FaceTextures4");
            Check(10,"indoor","ObstacleUniformTextures1");
            Check(10,"extra",2);
            Check(11,"overlay","OsanaStockings");
            Check(76,"outside","EyeTextures1");
            Check(81,"socks","GanguroSocksTextures1");
            Check(87,"overlay","TigerStockings");
            for(int n=1;n<=6;n++){
                foreach(string gender in new[]{"Male","Female"})Run("StudentGlobals","set_"+gender+"Uniform",null,n);
                foreach(int id in new[]{1,3,10,11,58,81,87})ApplyStudentUniform(people[id].Script);
                Check(1,"faceID",n==1?2:n<4?1:0);
                Check(1,"uniformID",n==1?1:n<4?0:2);
                Check(10,"socks","ObstacleSocksTextures"+n);
                Check(11,"mesh","FemaleUniforms"+n);
                Check(87,"mesh","FemaleUniforms4");
            }
        }
        var save=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[3,0,-72,0,-0.3,3,0,1]"))!;
        var selected=JsonSerializer.Serialize(Profile(1));
        var expected=JsonSerializer.Serialize(Profile(11));
        SchoolResume(1,save);
        EventRequire(JsonSerializer.Serialize(Profile(1))==selected,"Senpai profile lost on restore.");
        EventRequire(JsonSerializer.Serialize(Profile(11))==expected,"Wardrobe lost on restore.");
        Console.WriteLine($"WARDROBE {uniforms} uniforms, {overlays} overlays, {extras} extras with restore. 1989={classic}.");
    }
}
