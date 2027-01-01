using System.Numerics;

sealed partial class Player
{
    bool Stealth=>scene is "StalkerHouseScene" or "RivalBakeryScene" or "AsylumScene" or "BurazaTownScene";
    Slot StealthActor=>items["StalkerYandereScript"];
    Slot? MapTransform=>items.TryGetValue("TownMapScript",out var map)?map.Child("transform"):null;
    bool IsMap=>MapTransform is Slot tr&&ActivePart(tr);
    List<Slot> SideGroup(string kind)=>sideScripts.GetValueOrDefault(kind)??[];
    bool SideEnabled(Slot part)=>part.Int("enabled")!=0&&part.Int("destroyed")==0&&part.Child("transform").Int("destroyed")==0&&ActivePart(part.Child("transform"));
    void PrepareStealth(){
        fuel=2400000;
        var actor=StealthActor;
        actor.Child("InputDevice")["Type"]=2;
        sideCamera=actor.Child("MainCamera");
        PrepareAim();
        foreach(var outline in SideGroup("OutlineScript"))Run("OutlineScript","Awake",outline);
        var rpg=actor.Child("RPGCamera");
        rpg.Child("InputDevice")["Type"]=2;
        if(items.TryGetValue("PickpocketMinigameScript",out var pocket))PreparePickpocket(pocket);
        notifications.Clear();
        if(items.ContainsKey("NotificationManagerScript"))Run("NotificationManagerScript","Awake",notices);
        if(scene=="BurazaTownScene")Run("StalkerYandereScript","Start",actor);
        foreach(string name in new[]{"BefriendBetrayPauseScript","StalkerPromptScript","EvilPhotographerScript","StruggleBarScript","FamilyVoiceScript"}){
            foreach(var o in SideGroup(name))if(SideEnabled(o))Run(name,"Start",o);
        }
        var pivot=rpg.Child("cameraPivot");
        if(pivot.Int("story")==0)rpg["cameraPivot"]=actor.Child("CameraTarget");
        rpg["lastDistance"]=rpg.Num("distance");
        rpg["mouseYMax"]=89.5f;
        rpg["mouseYMin"]=-89.5f;
    }
    void StealthStep(){
        var actor=StealthActor;
        UpdateMissionBounds();
        if(items.ContainsKey("NotificationManagerScript")){
            Run("NotificationManagerScript","Update",notices);
            foreach(var note in notifications)Run("NotificationScript","Update",note);
            if(notifications.RemoveAll(n=>n.Child("gameObject").Int("destroyed")!=0)>0)
                notices.Child("NotificationParent")["children"]=notifications.Select(n=>n["transform"]).ToArray();
        }
        bool map=IsMap;
        if(!map && root.Int("enabled")!=0)Run(script,"Update",root);
        if(map){
            Run("TownMapScript","Update",items["TownMapScript"]);
            return;
        }
        if(items.TryGetValue("PickpocketMinigameScript",out var pocket)&&pocket.Int("Show")!=0){
            TickPickpocket(pocket,key,delta);
            return;
        }
        foreach(var end in SideGroup("HeartbrokenScript"))if(SideEnabled(end)){
            if(started.Add("HeartbrokenScript"))Run("HeartbrokenScript","Start",end);
            var selector=end.Child("Cursor");
            if(started.Add("HeartbrokenCursorScript"))Run("HeartbrokenCursorScript","Start",selector);
            foreach(string dir in new[]{"Up","Down"})selector.Child("InputManager")["Tapped"+dir]=I(key==dir);
            Run("HeartbrokenScript","Update",end);
            Run("HeartbrokenCursorScript","Update",selector);
            return;
        }
        foreach(var shot in SideGroup("StealthCinematicScript"))if(SideEnabled(shot)){
            if(started.Add("StealthCinematicScript"))Run("StealthCinematicScript","Start",shot);
            Run("StealthCinematicScript","Update",shot);
        }
        if(!SideEnabled(actor))return;
        Slot rpg=actor.Child("RPGCamera");
        bool begin=rpg.Int("enabled")!=0&&started.Add("RPG_Camera");
        if(begin){
            Run("RPG_Camera","Awake",rpg);
            Run("RPG_Camera","Start",rpg);
            rpg["mouseXSmooth"]=rpg.Num("mouseX");
            rpg["mouseYSmooth"]=rpg.Num("mouseY");
        }
        if(items.TryGetValue("BefriendBetrayPauseScript",out var pause)&&SideEnabled(pause))Run("BefriendBetrayPauseScript","Update",pause);
        Run("StalkerYandereScript","Update",actor);
        if(requested!="")return;
        if(scale>.0001f){
            foreach(string name in new[]{"EvilPhotographerScript","StalkerScript","FamilyVoiceScript"}){
                foreach(var enemy in SideGroup(name))
                    if(SideEnabled(enemy))Run(name,"Update",enemy);
            }
            foreach(var meter in SideGroup("StruggleBarScript"))if(SideEnabled(meter))Run("StruggleBarScript","Update",meter);
            foreach(var o in SideGroup("StalkerPromptScript")){
                if(SideEnabled(o))Run("StalkerPromptScript","Update",o);
            }
        }
        StepAim();
        Run("StalkerYandereScript","LateUpdate",actor);
        if(SideEnabled(rpg))Run("RPG_Camera","LateUpdate",rpg);
    }
    void StealthState(Slot state){
        var actor=StealthActor;
        state["body"]=Basis(actor.Child("transform"));
        if(missionProps.Count>0){
            state["props"]=missionProps.Where(p=>ActivePart(p.Value)&&p.Value.Int("destroyed")==0)
                .ToDictionary(p=>p.Key,p=>Basis(p.Value));
            if(actor.Read("Object") is Slot held&&held.Read("parent")==actor.Read("RightHand")){
                state["carried"]=held.Int("storyId");
                state["grip"]=new[]{Coords(held.Child("localPosition")),Coords(held.Child("localEulerAngles")),Coords(held.Child("localScale"))};
            }
        }
        state["night"]=Night;
        state["canMove"]=SideEnabled(actor)&&actor.Int("CanMove")!=0;
        state["stance"]=actor.Child("Stance").Int("current");
        if(scene=="AsylumScene")state["pebbles"]=actor.Int("Pebbles");
        state["pickpocket"]=items.TryGetValue("PickpocketMinigameScript",out var pocket)&&pocket.Int("Show")!=0;
        state["paused"]=actor.Child("PausePanel").Int("enabled")!=0||scale==0;
        var bearings=new Dictionary<int,float>();
        var centre=WorldPart(actor.Child("transform")).Position;
        var cameraForward=Vector3.Transform(Vector3.UnitZ,WorldPart(sideCamera?.Child("transform")).Rotation);
        var azimuth=MathF.Atan2(cameraForward.X,cameraForward.Z);
        foreach(var enemy in SideGroup("EvilPhotographerScript").Concat(SideGroup("FamilyVoiceScript"))){
            if(!SideEnabled(enemy)||enemy.Num("Alpha")<=0)continue;
            var marker=enemy.Child("Marker");
            if(marker.Read("transform") is not Slot tr||marker.Read("Target") is not Slot target)continue;
            var vector=WorldPart(target).Position-centre;
            bearings[tr.Int("storyId")]=azimuth-MathF.Atan2(vector.X,vector.Z);
        }
        state["detected"]=bearings.Count>0;
        state["bearings"]=bearings;
        state["loss"]=items.TryGetValue("HeartbrokenScript",out var loss)&&SideEnabled(loss);
        if(notifications.Count>0)state["notices"]=NoticeState();
        AimState(state);
        state["map"]=IsMap;
        if(IsMap)state["view"]=Basis(MapTransform!);
        if(scene!="BurazaTownScene")state["dark"]=root.Child("Darkness").Child("material").Child("color").Num("a");
        state["prompt"]=SideGroup("StalkerPromptScript").Where(p=>SideEnabled(p)&&p.Num("Alpha")>.01f).Select(p=>new{
            sprite=guiTree.SelectMany(r=>r.Widgets).FirstOrDefault(w=>w.Value==p.Read("MySprite")).Id,
            id=p.Int("ID"),alpha=p.Num("Alpha"),title=p.Child("Label").Read("text"),
            at=Coords(PartValue(p.Child("transform"),"position"))
        }).ToArray();
    }
}
