sealed partial class Player
{
    // Two instances share a class name. Keep their actual level references
    // so either week can start when the era selector activates its parent.
    void BindTitleStories(System.Text.Json.JsonElement level){
        // NewSettingsScript changes the sixth material on the fan model.
        // This renderer has six draw groups instead of the default four.
        var settings=items["NewSettingsScript"];
        foreach(var item in settings.ArrayOf("OsanaRenderer")){
            if(item is Slot mesh)mesh["materials"]=Enumerable.Range(0,6).Select(_=>new Slot()).ToArray();
        }
        // This nested Start is skipped by the generic engine bindings.
        // Supply the shared projector materials before UpdateBloodyStatus
        // selects their maps, so opening settings retains the same image.
        Run("NewSettingsScript","Start",settings);
        Run("NewTitleScreenScript","UpdateBloodyStatus",root);
        foreach(var record in level.EnumerateObject()){
            if(record.Value.GetProperty("type").GetString()!="TitleScreenOsanaScript")continue;
            var instance=Node(0,long.Parse(record.Name));
            var owner=instance.Child("m_GameObject");
            owner["titleController"]=instance;
            instance["gameObject"]=owner;
            foreach(var reference in record.Value.GetProperty("fields").GetProperty("DeadOsanas").EnumerateArray()){
                int id=reference.GetProperty("m_PathID").GetInt32();
                if(id!=0)Node(0,id)["titleObject"]=id;
            }
        }
        StartTitleStories();
    }
    void StartTitleStories(){
        foreach(var item in root.ArrayOf("RivalEliminations")){
            if(item is not Slot owner||owner.Int("active")==0||owner.Read("titleController") is not Slot controller)continue;
            if(controller.TryAdd("titleStarted",true))Run("TitleScreenOsanaScript","Start",controller);
        }
    }
    int TitleRival(){
        foreach(var item in root.ArrayOf("RivalEliminations")){
            if(item is not Slot owner||owner.Int("active")==0||owner.Read("titleController") is not Slot controller)continue;
            foreach(var variant in controller.ArrayOf("DeadOsanas")){
                if(variant is Slot model&&model.Int("active")!=0)return model.Int("titleObject");
            }
        }
        return 0;
    }

    // NewSettingsScript edits the shared post-processing profile live. It
    // writes depth of field and motion blur back only when closing that page.
    Slot TitleDisplay(){
        var panel=items["NewSettingsScript"];
        var profile=panel.Child("Profile");
        // Read the controller's choices after UpdateBloodyStatus, including
        // shared texture IDs and the flower replacement on censored saves.
        var projector=root.Child("BloodProjector");
        object? image=projector.Child("material").Read("mainTexture");
        bool flowers=preferences.Int("Profile__CensorBlood")==1;
        var prefix="Profile_"+preferences.Int("Profile")+"_";
        bool conceal=preferences.Int(prefix+"CensorWeapons")==1;
        int texture=-1;
        if(projector.Child("gameObject").Int("active")!=0&&image!=null){
            var masks=root.ArrayOf("BloodTextures");
            texture=flowers||image==root.Read("CensorFlowers")?masks.Length:Array.IndexOf(masks,image);
        }
        var display=new Slot{
            ["rival"]=preferences.Int(prefix+"CensorCorpses")==1?0:TitleRival(),
            ["letter"]=conceal?1:root.Child("LoveLetter").Int("active"),
            ["knife"]=conceal?0:root.Child("Knife").Int("active"),
            ["projected"]=texture,
            ["flowers"]=flowers,
            ["darkPortraits"]=!flowers&&!conceal&&root.Child("AyanoGraphic").Read("mainTexture") is Slot sprite&&sprite==root.Read("BloodyAyano"),
            ["focus"]=root.Num("DepthFocus"),
            ["desaturation"]=root.Child("Grayscale").Num("desaturation")
        };
        foreach(string effect in new[]{"antialiasing","ambientOcclusion","depthOfField","motionBlur","bloom","chromaticAberration","vignette"})
            display[effect]=profile.Child(effect).Int("enabled");
        foreach(string key in new[]{
            "OpaqueWindows","RimLight","DisableOutlines","DrawDistance","ParticleCount","ColorGrading",
            "ToggleGrass","EnableShadows","Fog","DisableStatic","DisableDisplacement","DisableAbberation",
            "DisableVignette","DisableDistortion","DisableScanlines","DisableNoise","DisableTint"
        })display[key]=preferences.Int("Profile_0_"+key);
        return display;
    }
}
