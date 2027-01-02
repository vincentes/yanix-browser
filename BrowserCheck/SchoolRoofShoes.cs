sealed partial class Player
{
    // Instanced by the original player animation. Keep the script, prompt
    // and note in the scene graph so a resumed gesture cannot duplicate them.
    const int RoofNoteSite=27811;
    IEnumerable<Slot> RoofShoePairs=>ContextScene.Read("shoePairs") is Slot pairs?pairs.Values.OfType<Slot>():[];

    Slot SpawnRoofShoes(Slot source,Slot position){
        int id=ContextScene.Int("target");
        var pair=(Slot)SpawnDisplay(source,position,Rotation(Angle(root.Child("transform"))))!;
        var s=pair.Child("ShoePairScript");
        s["id"]=id;s["enabled"]=1;
        s["gameObject"]=pair;s["transform"]=pair["transform"];
        var prompt=PreparePrompt(s.Child("Prompt"));
        prompt["Yandere"]=root;prompt["enabled"]=1;prompt["MinimumDistance"]=1f;
        s.Child("Note");
        Run("ShoePairScript","Start",s);
        ContextScene.Child("shoePairs")[id.ToString()]=s;
        changedProp=true;
        return pair;
    }

    object RoofShoeView()=>RoofShoePairs.Select(s=>new{
        id=s.Int("id"),position=Coordinates(At(s.Child("transform"))),
        yaw=Angle(s.Child("transform")),note=s.Child("Note").Int("active")!=0
    });

    void CollectRoofNotes(List<CampusAction> options){
        if(lesson.Int("LanguageGrade")+lesson.Int("LanguageBonus")<1)return;
        foreach(var s in RoofShoePairs)
            if(s.Int("enabled")!=0)
                options.Add(new("RoofNote",RoofNoteSite,s.Int("id"),At(s.Child("transform")),
                    "Leave suicide note",s.Child("Prompt").Num("MinimumDistance")));
    }

    bool UseRoofNote(CampusAction action){
        var s=RoofShoePairs.FirstOrDefault(pair=>pair.Int("id")==action.Target);
        if(s==null||s.Int("enabled")==0)return false;
        Press(s,"ShoePairScript",0);
        return s.Int("enabled")==0&&s.Child("Note").Int("active")!=0&&police.Int("SuicideNote")!=0;
    }
}
