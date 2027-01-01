sealed partial class Player
{
    int capturedPortrait;
    void BeginPortraits(){
        capturedPortrait=0;
        // The editor uses the same PortraitPoses tables as both prefabs.
        var editor=data.GetProperty("data").GetProperty("CustomModeScene");
        var config=editor.EnumerateObject().First(e=>e.Value.GetProperty("type").GetString()=="CustomModeScript").Value.GetProperty("fields");
        studentPoses=new[]{"StudentChanCosmetic","StudentKunCosmetic"}.Select(k=>
            editor.GetProperty(config.GetProperty(k).GetProperty("m_PathID").GetRawText()).GetProperty("fields")
                .GetProperty("PortraitPoses").EnumerateArray().Select(v=>v.GetString()??"").ToArray()).ToArray();
        var studio=items["StudentManagerScript"];
        studio.Child("Yandere").Child("PauseScreen").Child("SocialMedia")["BlogKnown"]=new object?[5];
        Run("JsonScript","Start",studio.Child("JSON"));
        Run("StudentManagerScript","Awake",studio);
        Run("StudentManagerScript","Start",studio);
    }

    // Preserve the native two-frame setup / capture sequence. The final
    // shutter also changes scenes, so offer the prepared actor on frame one.
    void PortraitState(Slot state){
        var studio=items["StudentManagerScript"];
        int id=studio.Int("NPCsSpawned");
        state["portrait"]=capturedPortrait;
        state["portraitIndex"]=id;
        state["customStudio"]=studio.Int("CustomMode")!=0;
        if(id<1||id>97||studio.Child("JSON").ArrayOf("students")[id] is not Slot person)return;
        var misc=studio.Child("JSON").Child("misc");
        var poses=studentPoses[person.Int("gender")==1?1:0];
        int number=AppearanceOption(misc,"PortraitPoses",id);
        state["student"]=CustomAppearance(person,id,misc,misc,number>=0&&number<poses.Length?poses[number]:"");
        state["turntable"]=new float[][]{[0,0,0],[0,0,0,1],[1,1,1]};
    }
    string[][] studentPoses=[[],[]];
    object? PortraitBinding(string id,Slot? self,object? first){
        switch(id){
            case "MonoBehaviour.StartCoroutine" when self==root:
                // The studio background is part of the local scene packet.
                return new Slot();
            case "Object.Instantiate":{
                var actor=new Slot();
                actor["gameObject"]=actor;
                var student=actor.Child("StudentScript");
                student["gameObject"]=actor;
                var cosmetic=actor.Child("CosmeticScript");
                cosmetic["gameObject"]=actor;
                cosmetic["Student"]=student;
                return actor;
            }
            case "StudentScript.DisableProps":
            case "StudentScript.DisableMaleProps":
            case "StudentScript.DisableFemaleProps":
            case "StudentScript.SetSplashes":
            case "CosmeticScript.Start":return null;
            case "Component.GetComponentsInChildren":case "GameObject.GetComponentsInChildren":
                return Array.Empty<object?>();
            case "ScreenCapture.CaptureScreenshot":
                capturedPortrait=items["StudentManagerScript"].Int("NPCsSpawned");
                return null;
        }
        return unbound;
    }
}
