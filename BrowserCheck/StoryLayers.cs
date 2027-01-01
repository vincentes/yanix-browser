sealed partial class Player
{
    // Legacy Animation.Play replaces the state on its own layer. For example
    // a lip-sync cue can replace a mouth pose while the body keeps moving.
    readonly Dictionary<Slot,SortedDictionary<int,string>> storyLayers=new();
    readonly Dictionary<Slot,(string Name,float Time,float Speed,float Length,float Age)> storyFades=new();
    void StoryAction(Slot actor,string name,float fade){
        var next=actor.Child(name);
        int layer=next.Int("layer");
        if(layer>0){
            if(!storyLayers.TryGetValue(actor,out var layers))storyLayers[actor]=layers=new();
            if(layers.TryGetValue(layer,out var old)){
                if(old==name)return;
                actor.Child(old)["isPlaying"]=0;
            }
            layers[layer]=name;
            next["time"]=0f;
            next["isPlaying"]=1;
            return;
        }
        string? previous=actor.Read("clip") as string;
        if(previous==name)return;
        storyFades.Remove(actor);
        if(!string.IsNullOrEmpty(previous)){
            var from=actor.Child(previous);
            if(fade>0)storyFades[actor]=(previous,from.Num("time"),ClipSpeed(from),fade,0);
            from["isPlaying"]=0;
            // Stopped clips rewind. The bakery controller polls the old
            // state's clock to begin a transition exactly once.
            if(script=="BusStopScript")from["time"]=0f;
        }
        next["time"]=0f;
        next["isPlaying"]=1;
        actor["clip"]=name;
        actor["blend"]=fade;
    }
    static float ClipSpeed(Slot clip)=>clip.ContainsKey("speed")?clip.Num("speed"):1;
    void AdvanceStoryLayers(Slot actor,float dt){
        if(storyFades.TryGetValue(actor,out var fade)){
            fade.Age+=dt;
            fade.Time+=dt*fade.Speed;
            if(fade.Age>=fade.Length)storyFades.Remove(actor);
            else storyFades[actor]=fade;
        }
        if(!storyLayers.TryGetValue(actor,out var layers))return;
        foreach(var name in layers.Values){
            var clip=actor.Child(name);
            clip["time"]=clip.Num("time")+dt*ClipSpeed(clip);
        }
    }
    void LayerState(Slot state,string key,Slot actor){
        if(storyFades.TryGetValue(actor,out var fade))
            state.Child("transitions")[key]=new object[]{fade.Name,fade.Time,1-fade.Age/fade.Length};
        if(!storyLayers.TryGetValue(actor,out var layers))return;
        state.Child("layers")[key]=layers.Values.Select(name=>{
            var clip=actor.Child(name);
            return new object[]{name,clip.Num("time"),clip.ContainsKey("weight")?clip.Num("weight"):1f};
        }).ToArray();
    }
}
