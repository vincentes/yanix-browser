using System.Text.Json;

sealed partial class Player
{
    readonly Dictionary<int,int> storyUniforms=new();
    object? storySenpai;
    void ReadStorySenpai(){
        if(scene is not ("NewIntroScene" or "KokonaTutorialScene" or "WalkToSchoolScene"
            or "OsanaWarningScene" or "VisualNovelScene" or "BusStopScene" or "ThanksForPlayingScene"
            or "GenocideScene" or "ConfessionScene" or "HomeScene" or "PostAmaiScene"))return;
        bool custom=Truth(Run("SenpaiGlobals","get_CustomSenpai",null));
        int uniform=I(Run("StudentGlobals","get_MaleUniform",null));
        if(!custom&&uniform<=1)return;
        object? Read(string field)=>custom?Run("SenpaiGlobals","get_Senpai"+field,null):null;
        int skin=I(Read("SkinColor"));
        storySenpai=new{
            skin=skin is >0 and <=5?skin:3,
            hair=Math.Max(1,I(Read("HairStyle"))),
            color=Read("HairColor") as string,
            eyes=Read("EyeColor") as string,
            glasses=I(Read("EyeWear")),
            beard=I(Read("FacialHair")),
            uniform=uniform is >0 and <=6?uniform:1
        };
    }

    void SetStoryUniforms(JsonElement info){
        if(info.TryGetProperty("costumes",out var costumes)){
            int choice=I(Run("StudentGlobals","get_FemaleUniform",null));
            if(choice==0&&Truth(Run("GameGlobals","get_Eighties",null)))choice=6;
            foreach(var id in costumes.EnumerateArray()){
                var look=Node(0,id.GetInt32());
                var meshes=look.ArrayOf("FemaleUniforms");
                look["FemaleUniformID"]=choice>0&&choice<meshes.Length?choice:1;
                Run("CosmeticScript","SetFemaleUniform",look);
                storyUniforms[id.GetInt32()]=look.Int("FemaleUniformID");
            }
        }
        if(!info.TryGetProperty("wardrobe",out var controllers))return;
        int female=I(Run("StudentGlobals","get_FemaleUniform",null));
        int male=I(Run("StudentGlobals","get_MaleUniform",null));
        foreach(var id in controllers.EnumerateArray()){
            var controller=Node(0,id.GetInt32());
            bool man=controller.Int("Male")!=0;
            string side=man?"Male":"Female";
            var meshes=controller.ArrayOf(side+"Uniforms");
            var textures=controller.ArrayOf(side+"UniformTextures");
            int choice=man?male:female;
            if(controller.Int("ForceUniform")>0)choice=controller.Int("ForceUniform");
            // A freshly opened scene has no preferences until the title
            // menu initializes them. Select the first fitted uniform then.
            if(choice<1||choice>=meshes.Length)controller["ForceUniform"]=1;
            Run("UniformSetterScript","Set"+side+"Uniform",controller);
            var renderer=controller.Child("MyRenderer");
            var mesh=renderer.Read("sharedMesh");
            int slot=controller.Int("UniformID");
            var texture=((Slot)renderer.ArrayOf("materials")[slot]!).Read("mainTexture");
            // Several colors use the same mesh. Match both references.
            for(int n=1;n<meshes.Length&&n<textures.Length;n++){
                if(meshes[n]!=mesh||textures[n]!=texture)continue;
                storyUniforms[id.GetInt32()]=n;
                break;
            }
        }
    }
}
