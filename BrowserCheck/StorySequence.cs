sealed partial class Player
{
    // The short countdown turns off the basement camera and enables the
    // school courtyard's animation controller. It eventually reloads the
    // same scene with DarkEnding set, which selects a different Start branch.
    void BeginSequence(){
        script="GenericAnimationSequenceController";
        root=items[script];
        storyCamera=Node(0,13798);
        root.Child("mainCamera")["transform"]=storyCamera;
        root["currentSequenceIndex"]=-1;
        root["playbackSpeed"]=1f;
        root["originalFixedDeltaTime"]=.02f;
        root["sfxEvents"]=Array.Empty<object>();
        var chapter=data.GetProperty("story").GetProperty(scene);
        if(chapter.TryGetProperty("views",out var views)){
            storyProfile=null;
            BindStoryOptics(views.GetProperty("courtyard"));
        }
        root["currentDOFFocusDistance"]=root["targetDOFFocusDistance"]=2f;
        var clips=chapter.GetProperty("sequences");
        foreach(var obj in storyCast.Values)
            foreach(var clip in clips.EnumerateObject())
                obj.Child(clip.Name)["length"]=clip.Value.GetSingle();
        var json=root.Child("JSON");
        if(Truth(Run("GameGlobals","get_CustomMode",null))&&json.Read("students")==null){
            fuel=1400000;
            Run("JsonScript","Start",json);
        }
        Run(script,"Awake",root);
        Run(script,"Start",root);
    }
    object? SequenceBinding(string id,Slot? self,object? value,object? a,object? b){
        switch(id){
            case "TMP_Text.set_text":self!["text"]=a;return null;
            case "TMP_Text.get_text":return self!.Read("text")??"";
            case "Time.get_fixedDeltaTime":return .02f;
            case "Time.set_fixedDeltaTime":return null;
            case "List`1.GetEnumerator" when value is Array rows:return rows.GetEnumerator();
            case "Enumerator.MoveNext" when value is System.Collections.IEnumerator e:return I(e.MoveNext());
            case "Enumerator.get_Current" when value is System.Collections.IEnumerator e:return e.Current;
            case "List`1.Contains" when value is object?[] rows:return I(Array.IndexOf(rows,a)>=0);
            case "Debug.LogWarning":return null;
            case "Int32.Parse":
                int n=int.TryParse(a as string,out int parsed)?parsed:0;
                var styles=root.Child("YandereHair").ArrayOf("Hairstyles");
                return n>=0&&n<styles.Length&&styles[n]!=null?n:1;
            case "Animation.GetClip":return self!.Child((string)a!);
            case "Animation.IsPlaying":
                if(!Equals(self!.Read("clip"),a))return 0;
                var state=self.Child((string)a!);
                return I(state.Num("time")<state.Num("length"));
            case "Animation.Stop":self!["clip"]=null;return null;
            case "AnimationSequenceController.ApplyVisibility":
            case "GenericAnimationSequenceController.ApplyVisibilityToObject":
                ((Slot)a!)["visible"]=b;
                return null;
            case "CosmeticScript.PutOnStockings":
            case "UniformSetterScript.SetFemaleUniform":
            case "CosmeticScript.DisableHair":
            case "CosmeticScript.GrabCustomTextures":
                // Fitted meshes are already present in the stage packet.
                return null;
        }
        return unbound;
    }
    void SequenceState(Slot state){
        bool active=script=="GenericAnimationSequenceController";
        state["sequence"]=active;
        state["id"]=active?0:root.Int("SpeechPhase");
        state["frame"]=active?(int)(root.Num("sequenceTimer")*root.Num("cutsceneFPS")):0;
        state["line"]=root.Child(active?"debugSubtitleDisplay":"Subtitle").Read("text");
        state["timer"]=root.Num("Timer");
        state["canSkip"]=active||root.Int("EightiesEnding")!=0;
        state["ready"]=!active&&root.Int("EightiesEnding")!=0;
        if(!active)return;
        state["motion"]=root.Num("sequenceTimer");
        if(root.Read("currentDOFTarget") is Slot focus){
            state["focusTarget"]=focus.Int("storyId");
            state["focusPoint"]=Coords(PartValue(focus,"position"));
            state["focusSpeed"]=root.Num("dofTransitionDuration");
        }
        state["reading"]=Node(0,753).Int("visible")!=0;
        state["book"]=Node(0,4473).Int("visible")!=0;
        state["fading"]=root.Int("EndEarly");
    }
}
