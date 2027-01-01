sealed partial class Player
{
    void SpawnStoryLabel(Slot source,Slot go){
        var tr=go.Child("transform");
        var label=go.Child("UILabel");
        label["transform"]=tr;
        label["gameObject"]=tr["gameObject"]=go;
        if(script=="TimelineScript"){
            label["layout"]=source==root.Read("YearObject")?1:source==root.Read("LongTextObject")?2:0;
            dates.Add(label);
            return;
        }
        string prefab=source==root.Read("BigCreditsLabel")?"BigCreditsLabel":"SmallCreditsLabel";
        var movement=data.GetProperty("panels").GetProperty(scene).GetProperty("motion").GetProperty(prefab);
        var motion=new Slot{
            {"gameObject",go},{"transform",tr},{"RotationSpeed",movement[0].GetSingle()},
            {"MovementSpeed",movement[1].GetSingle()},{"large",I(prefab=="BigCreditsLabel")}
        };
        // The instantiation point and new parent share the same panel space.
        tr["localPosition"]=root.Child("SpawnPoint").Read("localPosition");
        Run("CreditsLabelScript","Start",motion);
        creditRows.Add(motion);
    }
    void ScrollStoryLabels(){
        if(script=="CreditsScript"){
            foreach(var row in creditRows)Run("CreditsLabelScript","Update",row);
            creditRows.RemoveAll(row=>row.Child("gameObject").Int("destroyed")!=0);
        }
        if(script=="TimelineScript"){
            var input=root.Child("InputManager");
            input["DPadDown"]=I(key=="Down");
            input["DPadUp"]=I(key=="Up");
        }
    }
    static object?[] ScrollLabel(Slot label,int kind,float rotation){
        var tr=label.Child("transform");
        float[]? color=label.Read("color") is Slot c?[c.Num("r"),c.Num("g"),c.Num("b"),c.Num("a")]:null;
        return [label.Read("text"),kind,Coords(tr.Child("localPosition")),rotation,color];
    }
    void ScrollState(Slot state){
        if(script=="TimelineScript"){
            float y=root.Child("transform").Child("localPosition").Num("y");
            state["position"]=y;
            state["rows"]=dates.Where(row=>Math.Abs(y+row.Child("transform").Child("localPosition").Num("y")*.001f)<.8f)
                .Select(row=>ScrollLabel(row,row.Int("layout"),0)).ToArray();
            state["final"]=Coords(root.Child("FinalLabel").Child("transform").Child("localPosition"));
        }
        if(script=="CreditsScript"){
            state["rows"]=creditRows.Select(m=>ScrollLabel(m.Child("gameObject").Child("UILabel"),m.Int("large"),m.Num("Rotation"))).ToArray();
            state["era"]=root.Int("Eighties");
            state["musicTimer"]=root.Num("MusicTimer");
            state["darkCredits"]=root.Int("Dark")!=0;
            state["fading"]=root.Int("FadeOut");
        }
    }
}
