sealed partial class Player
{
    string? FunSelector()=>data.TryGetProperty("funSelector",out var value)?value.GetString():null;

    void BindLegacyStory(){
        if(scene!="SchoolScene")loadingPanel=null;
        loadingSprite=null;
        if(script is "FunScript" or "FunCutsceneScript"){
            root.Child("Typewriter")["mLabel"]=root.Child("Label");
            if(script=="FunCutsceneScript"){
                root.Child("JapanTypewriter")["mLabel"]=root.Child("JapanLabel");
                var figure=items["Figure8Movement"];
                figure["m_2PI"]=MathF.Tau;
                figure["transform"]=figure.Child("m_GameObject").Child("transform");
                Run("Figure8Movement","Start",figure);
            }
        }
        if(script=="SuicideCutsceneScript"){
            var end=items["SuicideCutsceneEndScript"];
            end.Child("Light")["color"]=new Slot{{"r",0f},{"g",0f},{"b",0f},{"a",1f}};
        }
    }
    void SelectReaction(){
        // The later branch disables the first camera in Start and enables the
        // second controller. Its entrance animations start on a delayed object.
        if(root.ArrayOf("Scenes")[2] is not Slot other||other.Int("active")==0)return;
        script="SuicideCutsceneEndScript";
        root=items[script];
        storyCamera=Node(0,2568);
        items["DelaySpawningObjectsAmaiCutscene"].Child("DelayObjects")["active"]=0;
    }
    void LegacyTime(){
        if(loadingSprite!=null)Run("AnimatedGifScript","Update",loadingSprite);
        if(script=="SuicideCutsceneEndScript"){
            var wait=items["DelaySpawningObjectsAmaiCutscene"];
            if(root.Num("Timer")+delta>=wait.Num("delay"))wait.Child("DelayObjects")["active"]=1;
        }
        if(script=="FunCutsceneScript"&&root.Child("Panel").Child("gameObject").Int("active")!=0)
            Run("Figure8Movement","Update",items["Figure8Movement"]);
    }
    void LegacyLetters(){
        if(root.Child("Label").Child("gameObject").Int("active")==0)return;
        void Write(Slot writer){
            var label=writer.Child("mLabel");
            if(writer.Read("mFullText") is not string full||full.Length==0){
                full=label.Read("text") as string??"";
                writer["mFullText"]=full;
            }
            int count=writer.Int("mCurrentOffset");
            var elapsed=writer.Num("elapsed")+delta*writer.Num("charsPerSecond");
            int steps=(int)elapsed;
            writer["elapsed"]=elapsed-steps;
            count=Math.Min(count+steps,full.Length);
            writer["mCurrentOffset"]=count;
            writer["mActive"]=I(count<full.Length);
            label["text"]=full[..count];
        }
        Write(root.Child("Typewriter"));
        if(script=="FunCutsceneScript")Write(root.Child("JapanTypewriter"));
    }
    void LegacyState(Slot state){
        switch(script){
            case "SceneLoader":
                state["darkLoading"]=DarkLoading();
                break;
            case "DisclaimerScript":
                state["ready"]=root.Child("Darkness").Num("alpha")<.0001f;
                state["anyButton"]=root.Int("AnyButton")!=0;
                state["fading"]=root.Int("Fade");
                break;
            case "RivalRejectionProgressScript":
                state["picture"]=ImageKey(root.Child("RivalHead").Read("mainTexture"));
                state["ready"]=root.Int("Phase")==2;
                state["fading"]=I(root.Int("Phase")==3);
                state["line"]=root.Child("Label").Read("text");
                break;
            case "WeekLimitScript":
                state["ready"]=true;
                state["anyButton"]=true;
                break;
            case "NoAnimationWarningScript":
                state["ready"]=root.Num("Alpha")==0;
                state["fading"]=root.Int("FadeOut");
                break;
            case "FunScript":
            case "FunCutsceneScript":
                state["line"]=root.Child("Label").Read("text");
                state["ready"]=script=="FunScript"?root.Child("Controls").Int("active")!=0:root.Int("Phase")==1;
                state["timer"]=root.Num("Timer");
                if(script=="FunScript"){
                    var wobble=items["WobbleScript"];
                    state["wobble"]=new[]{Coords(wobble.Child("WobbleAmount")),Coords(wobble.Child("WobbleSpeed"))};
                }
                break;
            case "OsanaJokeScript":
                state["line"]=root.Child("Label").Read("text");
                state["advanced"]=root.Int("Advance")!=0;
                state["ready"]=root.Child("ReturnLabel").Int("active")!=0;
                break;
            case "SuicideCutsceneScript":
                state["door"]=root.Num("Rotation");
                state["light"]=root.Child("PointLight").Child("color").Num("r");
                break;
            case "SuicideCutsceneEndScript":
                state["second"]=true;
                state["light"]=root.Child("Light").Child("color").Num("r");
                break;
        }
    }
}
