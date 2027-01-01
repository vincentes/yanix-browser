using System.Text.Json;

sealed partial class Player
{
    Slot? storyProfile;
    bool storyFog,hideBloom,hideVignette;
    void BindStoryOptics(JsonElement info){
        if(!info.TryGetProperty("optics",out var lens))return;
        storyProfile=Node(lens[0].GetInt32(),lens[1].GetInt64());
        foreach(var item in lens[2].EnumerateObject())
            storyProfile[item.Name]=Decode(item.Value);
        hideBloom=Truth(Run("OptionGlobals","get_DisableBloom",null));
        hideVignette=Truth(Run("OptionGlobals","get_DisableVignette",null));
        storyFog=false;
    }

    void StoryOpticsState(Slot state){
        if(storyProfile==null)return;
        var effects=new Dictionary<string,float[]>();
        Slot? Active(string name){
            var field=storyProfile.Child(name);
            return field.Int("enabled")!=0?field.Child("settings"):null;
        }
        if(Active("depthOfField") is Slot lens)
            effects["lens"]=[lens.Num("focusDistance"),lens.Num("aperture"),lens.Int("useCameraFov")!=0?0:lens.Num("focalLength"),lens.Num("kernelSize")];
        if(Active("colorGrading") is Slot grading){
            var basic=grading.Child("basic");
            var mixer=grading.Child("channelMixer");
            effects["basic"]=[basic.Num("saturation"),basic.Num("contrast"),basic.Num("postExposure")];
            effects["mixer"]=[..Coords(mixer.Child("red")),..Coords(mixer.Child("green")),..Coords(mixer.Child("blue"))];
        }
        if(!hideBloom&&Active("bloom") is Slot halo){
            var glow=halo.Child("bloom");
            effects["bloom"]=[glow.Num("intensity"),glow.Num("threshold"),glow.Num("softKnee"),glow.Num("radius")];
        }
        if(!hideVignette&&Active("vignette") is Slot vignette){
            var color=vignette.Child("color");
            var center=vignette.Child("center");
            effects["vignette"]=[vignette.Num("intensity"),vignette.Num("smoothness"),vignette.Num("roundness"),vignette.Int("rounded")];
            effects["edge"]=[color.Num("r"),color.Num("g"),color.Num("b")];
            effects["center"]=[center.Num("x"),center.Num("y")];
        }
        if(Active("grain") is Slot grain)
            effects["grain"]=[grain.Num("intensity"),grain.Num("size"),grain.Num("luminanceContribution")];
        if(Active("ambientOcclusion") is Slot ambient)
            effects["ao"]=[ambient.Num("intensity"),ambient.Num("radius")];
        state["optics"]=effects;
        if(storyFog)state["fog"]=true;
    }
}
