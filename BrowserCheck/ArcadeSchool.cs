using Microsoft.JSInterop;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    ArcadeRuntime? cabinet;
    public string SchoolCabinet(string command,string held,int frames)
    {
        if(scene!="SchoolScene"||arcade!=null)throw new InvalidOperationException(scene);
        if(command=="Locate"){
            var prompt=items["DanceMinigamePromptScript"].Child("Prompt");
            var loc=data.GetProperty("locations").GetProperty(scene).EnumerateObject()
                .First(r=>r.Value.GetProperty("type").GetString()=="DanceMinigamePromptScript").Value;
            return JsonSerializer.Serialize(new{at=loc.GetProperty("at"),active=loc.GetProperty("active"),
                label=prompt.ArrayOf("Text")[0],distance=prompt.Num("MinimumDistance"),
                padlock=data.GetProperty("pocket").GetProperty("lock"),
                alarm=data.GetProperty("roofAlarm").GetProperty("at"),
                radio=SoundData.GetProperty("radio").GetProperty("ids"),
                workbench=data.GetProperty("bench").GetProperty("art").GetProperty("groups"),
                rival=data.GetProperty("rival").GetProperty("controls").EnumerateArray().Select(p=>p.GetProperty("at")),
                office=data.GetProperty("counselor").GetProperty("art").GetProperty("props"),
                faculty=new[]{"desk","gap"}.Select(k=>SoundData.GetProperty("rummage").GetProperty(k).GetProperty("at")),
                buckets=data.GetProperty("water").GetProperty("buckets").EnumerateArray()
                    .Concat(data.GetProperty("water").GetProperty("cleaning").EnumerateArray()).Select(row=>row.GetProperty("ids")),
                handset=data.GetProperty("handset").GetProperty("art").GetProperty("id"),
                cake=FridayCakeDay()?(JsonElement?)data.GetProperty("cake").GetProperty("at"):null,
                original=data.GetProperty("cabinets").GetProperty("original")});
        }
        if(cabinet==null||!cabinet.SameCampus())
            cabinet=new ArcadeRuntime(this,data.GetProperty("cabinets"));
        var input=(key,horizontal,vertical,delta);
        try{
            arcade=cabinet;
            return cabinet.UpdateCabinet(command,held,Math.Clamp(frames,1,180));
        }
        finally{
            arcade=null;
            (key,horizontal,vertical,delta)=input;
        }
    }

    sealed partial class ArcadeRuntime
    {
        public bool IsCabinet=>level==12;
        Slot? campusPlayer,scrolling;
        readonly List<Slot> uiElements=[];
        readonly List<string> remarks=[];
        readonly Dictionary<int,(string clip,float start)> danceLayers=[];
        Slot Dance=>Item("DDRManager");
        Slot Phone=>Item("RetroMinigameScript");
        Slot Prompt=>Item("DanceMinigamePromptScript");
        Slot DanceUi=>Dance.Child("ddrMinigame");
        Slot Timer=>Dance.Child("audioSource");
        bool Dancing=>Prompt.Child("DanceMinigame").Int("active")!=0;
        float residentElapsed,cameraSpeed;
        public bool SameCampus()=>campusPlayer==root;
        void CabinetNode(Slot go,JsonElement row)
        {
            var t=go.Child("transform");
            if(row.TryGetProperty("rect",out var rect)){
                go["RectTransform"]=t;
                t["anchoredPosition"]=t["localPosition"]=Vec(rect[0].GetSingle(),rect[1].GetSingle(),0);
                t["localScale"]=Vec(1,1,1);
                if(go.ContainsKey("Canvas")){
                    t["localRotation"]=Quat(Quaternion.Identity);t["parent"]=null;
                }
                if(row.TryGetProperty("ui",out var ui)){
                    var graphic=go.Child(ui.GetProperty("type").GetString()!);
                    go["graphic"]=graphic;
                    graphic["rectTransform"]=t;
                    graphic["color"]=Color(ui.GetProperty("color"));
                    if(ui.TryGetProperty("amount",out var fill))graphic["fillAmount"]=fill.GetSingle();
                    if(ui.TryGetProperty("text",out var value))graphic["text"]=value.GetString();
                }
                if(row.TryGetProperty("scroll",out var offset)){
                    scrolling=go.Child("ScrollingImage");
                    scrolling["image"]=Local(offset[0].GetInt32());
                    scrolling["scrollSpeed"]=offset[1].GetSingle();
                }
                if(go.Read("Animation") is Slot clip&&!go.ContainsKey("Canvas"))clip["startedAt"]=time;
                uiElements.Add(go);
            }
            if(row.TryGetProperty("sphere",out var shape)){
                var body=go.Child("SphereCollider");
                body["center"]=Position(shape[1]);body["radius"]=shape[2].GetSingle();
            }
        }
        void PrepareCabinets()
        {
            campusPlayer=root;cameraSpeed=Dance.Num("transitionSpeed");
            foreach(var entry in metadata.GetProperty("prefabs").EnumerateObject())
                prefabs[player.Node(library,long.Parse(entry.Name))]=entry.Value;
            foreach(var entry in metadata.GetProperty("levels").EnumerateObject()){
                var song=player.Node(library,long.Parse(entry.Name));
                foreach(var field in entry.Value.EnumerateObject())
                    song[field.Name]=player.Decode(field.Value);
            }
            LoadNodes(metadata.GetProperty("nodes"),false);
            foreach(var row in metadata.GetProperty("nodes").EnumerateArray())
                CabinetNode(Local(row.GetProperty("go").GetInt32()),row);
            Dance.Child("yandereAnim")["transform"]=root.Child("transform");
            var prompt=Prompt.Child("Prompt");
            prompt["Yandere"]=root;
            prompt.ArrayOf("Circle")[0]??=new Slot();
            Phone.Child("MyRenderer")["mainTexture"]=null;
        }
        public string UpdateCabinet(string command,string buttons,int frames)
        {
            if(campusPlayer==null)PrepareCabinets();
            player.fuel=2500000;player.delta=1f/60;
            if(command=="Retro")return RetroFrame(buttons,frames);
            if(command=="Begin"&&!Dancing){
                player.scale=1;
                previous=[];held=[];physicalInput="";
                Input("");routines.Clear();remarks.Clear();danceLayers.Clear();
                var manager=Dance;
                manager["transitionSpeed"]=cameraSpeed;
                if(manager.Int("booted")!=0)manager.Child("fadeImage").Child("color")["a"]=0f;
                manager["Timer"]=0f;
                manager["LoadedLevel"]=null;
                DanceUi["trackCache"]=null;
                ((Slot)Prompt.Child("Prompt").ArrayOf("Circle")[0]!)["fillAmount"]=0f;
                Call("DanceMinigamePromptScript","Update",Prompt);
                if(Dancing)Call("DDRManager","Start",Dance);
            }
            for(int i=0;i<frames&&Dancing;i++){
                player.fuel=2500000;
                // The browser supplies keydown pulses, including simultaneous lanes.
                if(held.Count>0)Input("");
                Input(i==0?buttons:"");
                var controller=Dance.Child("inputManager");
                foreach(string key in new[]{"Left","Down","Up","Right"})
                    controller["Tapped"+key]=Pressed("Down",key);
                time+=player.delta;
                if(Timer.Int("isPlaying")!=0){
                    float end=Timer.Child("clip").Num("length");
                    float next=Timer.Num("time")+Timer.Num("pitch")*player.delta;
                    Timer["time"]=Math.Min(end,next);
                    if(next>=end)Timer["isPlaying"]=0;
                }
                foreach(var (go,when) in expires)if(when<=time)go["destroyed"]=1;
                expires.RemoveAll(pair=>pair.when<=time);
                if(Dance.Read("target")!=null)Call("DDRManager","Update",Dance);
                if(scrolling!=null)Call("ScrollingImage","Update",scrolling);
                AdvanceRoutines();
                uiElements.RemoveAll(g=>g.Int("destroyed")!=0);
            }
            return DanceView();
        }
        static float[] CabinetPose(Slot transform){
            var pos=Matrix(transform).Translation;
            var q=Orientation(transform);
            return [pos.X,pos.Y,pos.Z,q.X,q.Y,q.Z,q.W];
        }
        string DanceView()
        {
            var transform=root.Child("transform");
            var p=transform.Child("position");
            var yaw=transform.Child("rotation").Num("yaw");
            var owner=Dance.Child("yandereAnim");
            var state=Dance.Child("GameState");
            var rows=new List<object?[]>();
            if(Dancing){
                foreach(var go in uiElements){
                    if(!Live(go))continue;
                    var t=go.Child("transform");
                    var pos=t.Child("anchoredPosition");
                    if(Math.Abs(pos.Num("y"))>1600)continue;
                    var graphic=go.Read("graphic") as Slot;
                    float age=go.Read("Animation") is Slot motion&&motion.ContainsKey("startedAt")?time-motion.Num("startedAt"):-1f;
                    rows.Add([t.Int("tid"),(t.Read("parent") as Slot)?.Int("tid")??0,pos.Num("x"),pos.Num("y"),
                        Euler(Q(t.Child("localRotation"))).Num("z"),graphic?.Read("text"),
                        graphic==null?null:RGBA(graphic.Child("color")),graphic?.Read("fillAmount"),
                        (graphic?.Read("sprite") as Slot)?.Read("sprite"),age]);
                }
            }
            return JsonSerializer.Serialize(new{
                active=Dancing,notices=remarks,rows,
                camera=CabinetPose(Dance.Child("minigameCamera")),
                machine=CabinetPose(Dance.Child("transform")),
                position=new[]{p.Num("x"),p.Num("y"),p.Num("z"),yaw},
                clip=owner.Read("clip"),age=time-owner.Num("startedAt"),
                layers=danceLayers.Values.Select(m=>new{m.clip,age=time-m.start}),
                scroll=scrolling?.Num("scroll"),selected=DanceUi.Int("selectedLevel"),
                playing=Dance.Read("LoadedLevel")!=null,won=Dance.Child("endScreen").Int("active")!=0,
                failed=Dance.Child("defeatScreen").Int("active")!=0,
                score=state.Int("Score"),combo=state.Int("Combo"),health=state.Num("Health")
            });
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolCabinet(string command,string buttons,int frames)
        =>live!.SchoolCabinet(command,buttons,frames);
}
