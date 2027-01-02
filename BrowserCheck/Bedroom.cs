using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    static readonly Dictionary<int,(string Tag,string Field,string Type)> RoomWindows=new(){
        {1,("Exit","HomeExit","HomeExitScript")},
        {2,("Sleep","HomeSleep","HomeSleepScript")},
        {3,("Internet","HomeInternet","HomeInternetScript")},
        {4,("Corkboard","HomeCorkboard","HomeCorkboardScript")},
        {5,("Games","HomeVideoGames","HomeVideoGamesScript")},
        {6,("Shrine","HomeSenpaiShrine","HomeSenpaiShrineScript")},
        {7,("Panties","HomePantyChanger","HomePantyChangerScript")},
        {9,("Manga","HomeManga","HomeMangaScript")},
        {10,("Prisoner","HomePrisoner","HomePrisonerScript")},
        {12,("Anime","HomeAnime","HomeSleepScript")}
    };
    Slot room=>items["HomeCameraScript"];
    Slot resident=>items["HomeYandereScript"];
    Slot darkness=>items["HomeDarknessScript"];
    int roomId;
    bool roomIntro;
    readonly Dictionary<int,(Slot trigger,JsonElement descriptor)> roomSites=[];
    void PrepareRoom(){
        if(!started.Add("Bedroom"))return;
        roomSites.Clear();
        roomId=0;
        delta=1f/30;key="";fuel=1500000;
        var descriptor=data.GetProperty("bedroom");
        foreach(var rec in data.GetProperty("locations").GetProperty(scene).EnumerateObject()){
            var component=Node(0,long.Parse(rec.Name));
            if(component.Read("transform")==null)LinkWorld(component,rec.Value);
        }
        static Slot Point(JsonElement a)=>Vec(a[0].GetSingle(),a[1].GetSingle(),a[2].GetSingle());
        foreach(var entry in descriptor.GetProperty("points").EnumerateObject()){
            var pt=entry.Value;
            var tr=Node(0,long.Parse(entry.Name));
            var go=Node(0,pt.GetProperty("owner").GetInt64());
            go["name"]=tr["name"]=pt.GetProperty("name").GetString();
            go["gameObject"]=tr["gameObject"]=go;
            go["transform"]=tr["transform"]=tr;
            go["active"]=pt.GetProperty("active").GetInt32();
            tr["position"]=Point(pt.GetProperty("at"));
            tr["localPosition"]=Point(pt.GetProperty("local"));
            tr["localScale"]=Point(pt.GetProperty("scale"));
            var parent=pt.GetProperty("parent").GetInt64();
            if(parent!=0)tr["parent"]=Node(0,parent);
        }
        foreach(var entry in descriptor.GetProperty("triggers").EnumerateObject()){
            var info=entry.Value;
            var trigger=Node(0,long.Parse(entry.Name));
            trigger.Child("Label")["text"]=info.GetProperty("name").GetString();
            Run("HomeTriggerScript","Start",trigger);
        }
        var schemeCamera=items["CorkboardSchemeScript"];
        schemeCamera["gameObject"]=schemeCamera.Child("m_GameObject");
        var schemeTransform=schemeCamera["transform"]=schemeCamera.Child("gameObject").Child("transform");
        ((Slot)schemeTransform)["children"]=new object[]{ Node(0,23440) };
        ((Slot)schemeTransform)["eulerAngles"]=Vec(0,schemeCamera.Num("Rotation"),0);
        // Scrolling compares the highlight's world position to the stationary
        // background. Both are children of the scaled corkboard panel.
        foreach(var field in new[]{"Highlight","Reference"}){
            for(var tr=schemeCamera.Read(field) as Slot;tr?.ContainsKey("panelId")==true&&tr.Int("story")==0;tr=tr.Read("parent") as Slot)
                tr["story"]=1;
        }
        var video=schemeCamera.Child("Video");
        video["transform"]=Node(0,22737);
        resident.Child("transform")["localScale"]=Vec(1,1,1);
        resident.Child("gameObject")["active"]=1;
        resident["CanMove"]=1;
        room["ID"]=0;
        // The original Exit controller checks this same button before accepting X.
        // Shopping is a separate destination and stays available.
        room.Child("HomeExit").Child("TownPrototypeButton")["active"]=0;
        Run("HomeCameraScript","Start",room);
        Run("CorkboardSchemeScript","Start",schemeCamera);
        roomIntro=!Truth(Run("GameGlobals","get_CorkboardScene",null));
        foreach(var entry in descriptor.GetProperty("triggers").EnumerateObject()){
            var info=entry.Value;
            int id=info.GetProperty("id").GetInt32();
            if(!RoomWindows.ContainsKey(id))continue;
            var trigger=Node(0,long.Parse(entry.Name));
            if(room.ArrayOf("Triggers")[id]!=trigger)continue;
            if(id==10?HomePrisonerSlot().id==0:trigger.Child("gameObject").Int("active")==0)continue;
            roomSites[id]=(trigger,info);
        }
    }
    void PrepareHomeDirectory(){
        if(!started.Add("HomeDirectory"))return;
        foreach(var item in pointers.Values){
            if(item.Read("m_GameObject") is not Slot go||!go.ContainsKey("panelId"))continue;
            item["gameObject"]=go;
            item["transform"]=go.Read("transform");
        }
        Run("StatsScript","Awake",items["StatsScript"]);
        var json=directory.Child("JSON");
        if(json.Read("students") is not object?[]{Length:>=101})Run("JsonScript","Start",json);
        manager["Week"]=Run("DateGlobals","get_Week",null);
        manager["RivalID"]=10+manager.Int("Week");
        manager["CustomMode"]=Run("GameGlobals","get_CustomMode",null);
        Run("PauseScreenScript","Start",phone);
        Run("StudentInfoMenuScript","Start",directory);
        Run("StudentInfoScript","Start",profile);
    }
    bool Browsing=>roomId==3&&phone.Int("Show")!=0;
    bool AtProfile=>profile.Child("gameObject").Int("active")!=0;
    bool AtComputerPrompt=>roomId==3&&room.Child("CyberstalkWindow").Int("active")!=0;
    void OpenRoom(int id){
        var (trigger,info)=roomSites[id];
        var details=RoomWindows[id];
        var controller=room.Child(details.Field);
        var window=(Slot)room.ArrayOf("HomeWindows")[id]!;
        var triggerCollider=new Slot{{"tag","Player"}};
        Run("HomeTriggerScript","OnTriggerEnter",trigger,triggerCollider);
        if(room.Int("ID")!=id)throw new InvalidOperationException("Wrong home trigger");
        if(started.Add(details.Field)){
            Run("HomeWindowScript","Start",window);
            if(id==6){controller["Rows"]=5;controller["Columns"]=3;controller["X"]=1;controller["Y"]=3;}
            if(id==3){
                PrepareHomeDirectory();
                Run(details.Type,"Awake",controller);
            }
            if(id is 5 or 6 or 7 or 9 or 10){
                PrepareHomeExtras();
                if(id==7)EnsurePantyBindings(controller);
                if(id==10)BindHomePrisoner(controller);
                Run(details.Type,"Start",controller);
            }
        }
        resident["CanMove"]=1;
        room["CooldownTimer"]=0f;
        Control(room,"A");
        Run("HomeCameraScript","LateUpdate",room);
        key="";
        if(window.Int("Show")==0)throw new InvalidOperationException("Window did not open");
        roomId=id;
    }
    (string tag,string type,Slot controller,Slot? window) OpenedWindow(){
        var current=RoomWindows[roomId];
        var controller=room.Child(current.Field);
        if(roomId==1){
            var bringing=controller.Child("HomeBringItem");
            var choosing=bringing.Child("HomeWindow");
            if(choosing.Int("Show")!=0)return ("BringItem","BringItemScript",bringing,choosing);
            var working=controller.Child("PartTimeJobWindow");
            if(working.Int("Show")!=0)return ("PartTime","PartTimeJobWindowScript",items["PartTimeJobWindowScript"],working);
            var hardware=bringing.Child("HardwareMenu");
            if(hardware.Int("Show")!=0)return ("Hardware","HardwareMenuScript",hardware,null);
        }
        return (current.Tag,current.Type,controller,(Slot)room.ArrayOf("HomeWindows")[roomId]!);
    }
    string BoardIntro(string input){
        var film=items["CorkboardSchemeScript"];
        var bar=film.Child("PromptBar");
        int frames=input=="Intro"?1:input.StartsWith("Step:")?Math.Clamp(int.Parse(input[5..]),1,240):1;
        for(int frame=0;frame<frames&&requested=="";frame++){
            StoryTime();
            Control(film,frame==0?input:"");
            Run("CorkboardSchemeScript","Update",film);
        }
        key="";
        if(requested!="")return SettleTransition();
        var cam=film.Child("transform");
        var prompts=bar.ArrayOf("Label").Take(6).Select(x=>(x as Slot)?.Read("text") as string??"").ToArray();
        return JsonSerializer.Serialize(new {id=0,tag="Scheme",selected=film.Int("MethodID"),choice=film.Int("Raibaru"),
            phase=film.Int("Phase"),line=film.Int("MonologuePhase"),camera=Coords(cam.Child("position")),
            yaw=cam.Child("eulerAngles").Num("y"),visible=true,
            prompts=bar.Int("Show")==0?null:prompts});
    }
    public string Bedroom(string input){
        if(script!="HomeClockScript")throw new InvalidOperationException(scene);
        PrepareRoom();
        fuel=2500000;key="";delta=1f/30;horizontal=vertical=0;
        if(input=="View"){
            var destination=(Slot)room.ArrayOf("Destinations")[0]!;
            var target=(Slot)room.ArrayOf("Targets")[0]!;
            return JsonSerializer.Serialize(new{eye=Coords(destination.Child("position")),focus=Coords(target.Child("localPosition"))});
        }
        if(input=="Sites"){
            return JsonSerializer.Serialize(roomSites.Where(pair=>pair.Value.descriptor.TryGetProperty("center",out _)&&
                pair.Value.descriptor.TryGetProperty("radius",out _)).Select(pair=>new{
                id=pair.Key,meta=pair.Value.descriptor,tag=RoomWindows[pair.Key].Tag,
                text=pair.Value.trigger.Child("Label").Read("text")
            }));
        }
        if(input=="Decor"){
            var shrine=room.Child("Butsudan");
            var volumes=room.Child("HomeManga").Int("TotalManga");
            storySenpai=null;
            ReadStorySenpai();
            return JsonSerializer.Serialize(new {
                position=Coords(shrine.Child("localPosition")),
                rotation=Coords(shrine.Child("localEulerAngles")),
                collected=Enumerable.Range(0,11).Select(i=>i>0&&Truth(Run("PlayerGlobals","GetShrineCollectible",null,i))).ToArray(),
                books=Enumerable.Range(1,volumes).Select(i=>Truth(Run("CollectibleGlobals","GetMangaCollected",null,i))).ToArray(),
                senpai=storySenpai
            });
        }
        if(input=="Pins"){
            if(!roomSites.ContainsKey(4))return "{}";
            PrepareBoard();
            return JsonSerializer.Serialize(BoardState());
        }
        if(roomIntro)return BoardIntro(input);
        if(input=="Intro")return "{}";
        if(roomId==0&&(input is "Start" or "Quit"||phone.Int("Show")!=0))return HomePhone(input);
        if(input.StartsWith("Open:")&&int.TryParse(input[5..],out var id)){
            if(!roomSites.ContainsKey(id)||roomId!=0)throw new ArgumentException("Inactive home trigger");
            OpenRoom(id);
            input="";
        }
        if(roomId==0)return "{}";
        var current=OpenedWindow();
        // The browser models the bedroom, not the separate downstairs
        // level. Use the existing Basement destination to reach its window.
        if(current.tag=="Exit"&&input=="A"&&current.controller.Int("ID")==3&&roomSites.ContainsKey(10)){
            Run("HomeExitScript","Exit",current.controller);
            Run("HomeTriggerScript","OnTriggerExit",roomSites[1].trigger,new Slot{{"tag","Player"}});
            OpenRoom(10);
            current=OpenedWindow();
            input="";
        }
        if(current.tag=="BringItem"&&input=="Y"&&started.Add("HardwareMenuScript"))
            Run("HardwareMenuScript","Start",items["HardwareMenuScript"]);
        Slot controller=current.controller;
        var bar=room.Child("PromptBar");
        bool advancing=current.tag=="Prisoner"&&controller.Int("ZoomIn")!=0;
        int frames=advancing?30:40;
        if(advancing)input="";
        bool Posting()=>current.tag=="Internet"&&controller.Int("PostSequence")!=0;
        bool posting=Posting();
        if(posting){
            // PostSequence runs on the bedroom clock. The controller also
            // accepts a single confirm press to advance two seconds.
            frames=input=="A"?1:0;
            if(input.StartsWith("Step:")&&int.TryParse(input.AsSpan(5),out int ticks)){
                frames=Math.Clamp(ticks,0,240);
                input="";
            }
        }
        if(current.tag=="Corkboard"){
            PrepareBoard();
            delta=.1f;
            if(current.window!=null)Run("HomeWindowScript","Update",current.window);
            delta=input is "X" or "Y" or "LB" or "RB" ? .1f : 1f/30;
            BoardInput(input);
        }else for(int frame=0;frame<frames&&requested=="";frame++){
            Control(controller,frame==0?input:"");
            if(current.window!=null)Run("HomeWindowScript","Update",current.window);
            if(darkness.Int("FadeOut")!=0){
                key="";
                for(int j=0;j<150&&requested==""&&darkness.Int("FadeOut")!=0;j++)
                    Run("HomeDarknessScript","Update",darkness);
                break;
            }
            if(Browsing){
                PhonePageFrame(AtProfile?"Student":"Students",frame==0?input:"");
                if(Browsing)PhoneFrame("");
                continue;
            }
            if(AtComputerPrompt){
                Run("HomeCyberstalkScript","Update",items["HomeCyberstalkScript"]);
                continue;
            }
            if(controller.Int("enabled")!=0||current.tag is "BringItem" or "PartTime" or "Hardware")Run(current.type,"Update",controller);
            if(posting!=Posting())break;
            if(roomId==1){current=OpenedWindow();controller=current.controller;}
            if(!advancing&&roomId==10&&controller.Int("ZoomIn")!=0)break;
            if(resident.Int("CanMove")!=0)break;
        }
        key="";
        if(requested!=""){
            if(requested=="LoadingScene"){
                Load(requested);
                for(int n=0;n<15&&requested=="";n++)Run(script,"Update",root);
            }
            return SettleTransition();
        }
        if(resident.Int("CanMove")!=0){
            var trigger=roomSites[roomId].trigger;
            Run("HomeTriggerScript","OnTriggerExit",trigger,new Slot{{"tag","Player"}});
            roomId=0;
            return JsonSerializer.Serialize(new {close=true,money=Run("PlayerGlobals","get_Money",null)});
        }
        return JsonSerializer.Serialize(new {id=roomId,tag=Browsing?"Directory":AtComputerPrompt?"Cyberstalk":current.tag,
            selected=Browsing?directory.Int("StudentID"):controller.Int("ID"),choice=controller.Int("Selected"),
            page=Browsing?AtProfile?"Student":"Students":null,portraits=Browsing&&!AtProfile?PortraitState():null,
            sideways=Browsing&&phone.Int("Sideways")!=0,chart=Browsing&&AtProfile?StudentChart():null,
            board=current.tag=="Corkboard"?BoardState():null,
            playing=roomId==10&&controller.Int("ZoomIn")!=0,
            posting=Posting(),
            confirming=(current.tag is "Hardware" or "Prisoner")&&controller.Child("ConfirmationWindow").Int("active")!=0,
            shelf=roomId==6?Array.IndexOf(controller.ArrayOf("Destinations"),room.Read("Destination")):-1,
            angle=roomId==6?controller.Num("Rotation"):roomId==9?controller.Num("TargetRotation"):0f,
            camera=Coords(room.Child("Destination").Child("position")),focus=Coords(room.Child("Target").Child("position")),
            visible=resident.Child("gameObject").Int("active")!=0,
            tv=roomId==5?guiResources.GetValueOrDefault(controller.Child("TitleScreen").Child("mainTexture")):null,
            prompts=bar.Int("Show")==0?null:bar.ArrayOf("Label").Take(6).Select(x=>(x as Slot)?.Read("text") as string??"").ToArray()});
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string Bedroom(string input)=>live!.Bedroom(input);
}
