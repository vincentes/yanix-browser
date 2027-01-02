using System.Text.Json;
using Mono.Cecil;
using Microsoft.JSInterop;
using System.Security.Cryptography;

sealed partial class Player : IDisposable
{
    readonly JsonDocument document;
    readonly JsonElement data;
    readonly HashSet<string> buildScenes;
    readonly Dictionary<string, Slot> items = new();
    readonly Dictionary<(int, long), Slot> pointers = new();
    readonly HashSet<string> started = new();
    readonly List<string> route = [];
    string scene = "", script = "";
    Slot root = new();
    public Player(byte[] assembly, string json) : this(assembly, JsonDocument.Parse(json)) {}
    public Player(byte[] assembly, JsonDocument document)
    {
        module = ModuleDefinition.ReadModule(new MemoryStream(assembly, false));
        this.document = document;
        data = document.RootElement;
        buildScenes = data.GetProperty("scenes").EnumerateArray().Select(x => x.GetString()!).ToHashSet();
    }
    Slot Node(int file, long id)
    {
        if (!pointers.TryGetValue((file, id), out var result)) pointers[(file, id)] = result = new Slot();
        return result;
    }
    object? Decode(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                if (value.TryGetProperty("m_PathID", out var id))
                    return id.GetInt64() == 0 ? null : Node(value.GetProperty("m_FileID").GetInt32(), id.GetInt64());
                var v = new Slot();
                foreach (var p in value.EnumerateObject()) v[p.Name] = Decode(p.Value);
                return v;
            case JsonValueKind.Array: return value.EnumerateArray().Select(Decode).ToArray();
            case JsonValueKind.Number: if (value.TryGetInt32(out int i)) return i; return value.GetSingle();
            case JsonValueKind.String: return value.GetString();
            case JsonValueKind.True: return 1;
            case JsonValueKind.False: return 0;
            default: return null;
        }
    }
    public void Load(string name)
    {
        requested = ""; key = ""; fuel = 250000;
        if (!data.GetProperty("data").TryGetProperty(name, out var level)) { requested = name; return; }
        if(LoadArcade(name)){PrepareDialogue();return;}
        scene = name; route.Add(scene);
        pointers.Clear(); items.Clear(); started.Clear();
        foreach (var entry in level.EnumerateObject())
        {
            string type = entry.Value.GetProperty("type").GetString()!;
            var item = Node(0, long.Parse(entry.Name));
            items[type] = item;
            foreach (var field in entry.Value.GetProperty("fields").EnumerateObject()) item[field.Name] = Decode(field.Value);
            item["enabled"] = item["m_Enabled"];
        }
        if(data.TryGetProperty("labels",out var textByScene)&&textByScene.TryGetProperty(name,out var labels))
            foreach(var label in labels.EnumerateObject())Node(0,long.Parse(label.Name))["text"]=label.Value.GetString();
        script = arcade?.EntryPoint ?? scene switch {
            "OriginDreamScene" or "OutlanderDreamScene"=>"DreamYandereScript",
            "StalkerHouseScene" or "RivalBakeryScene"=>"StalkerIntroScript",
            "AsylumScene"=>"AsylumIntroScript","BurazaTownScene"=>"TownManagerScript",
            "CustomModeScene"=>"CustomModeScript","PortraitScene"=>"PortraitSceneManagerScript",
            "SwordScene"=>"CamShotHandler",
            "YancordScene"=>"YancordManager", "DiscordScene"=>"DiscordVerificationScript",
            "LoadingScene"=>"SceneLoader",
            "MissionModeScene"=>"MissionModeMenuScript","StreetScene"=>"StreetManagerScript",
            "ConfessionScene"=>"AlternateConfessionScript","NewIntroScene" or "IntroScene"=>"IntroScript",
            "FunScene" or "VeryFunScene"=>"FunScript","FunGameOverScene"=>"FunCutsceneScript",
            "SuicideScene"=>"SuicideCutsceneScript","OsanaJokeScene"=>"OsanaJokeScript",
            "CourtroomScene"=>"CourtroomScript","TrueEndingScene"=>"TrueEndingScript","AbductionScene"=>"AbductionScript",
            "MaidMenuScene"=>"GameController","MaidGameScene"=>"GameController",
            "ThanksForPlayingScene"=>"ThanksForPlayingScript","GenocideScene"=>"GenocideEndingScript",
            "LivingRoomScene"=>"LivingRoomCutsceneScript","BusStopScene"=>"BusStopScript","VisualNovelScene"=>"VisualNovelScript","PostAmaiScene"=>"NextRivalCutsceneScript",
            "CalendarScene"=>"CalendarScript","NewTitleScene"=>"NewTitleScreenScript","HomeScene"=>"HomeClockScript","SchoolScene"=>"YandereScript",
            "KokonaTutorialScene"=>"KokonaTutorialIntroScript","OsanaWarningScene"=>"OsanaWarningScript",
            "WalkToSchoolScene"=>"WalkToSchoolManagerScript","EightiesCutsceneScene"=>"EightiesCutsceneScript",
            "WeekSelectScene"=>"WeekSelectScript","CreditsScene"=>"CreditsScript","PhoneScene"=>"PhoneScript",
            _=>items.Keys.Single()
        };
        if(script=="YandereScript"&&I(Run("DateGlobals","get_Week",null))>10&&Truth(Run("GameGlobals","get_Eighties",null)))script="EightiesEndCutsceneScript";
        if(script=="HomeClockScript"&& !Truth(Run("GameGlobals","get_Eighties",null)) && I(Run("DateGlobals","get_Weekday",null))==0 && Truth(Run("GameGlobals","get_CorkboardScene",null)))script="SundayRivalCutsceneScript";
        root = items[script];
        if(script=="ResolutionScript")RestoreDisplay(root);
        else if(items.TryGetValue("NewSettingsScript",out var display))RestoreDisplay(display);
        BindPanels();
        if(scene=="YancordScene")BeginChat();
        PrepareDialogue();
        BeginStory();
        BindSide();
        if(arcade!=null){arcade.Begin();return;}
        root.Child("InputDevice")["Type"] = 2;
        if(scene is "MaidMenuScene" or "MaidGameScene"){PrepareCafe();return;}
        if (script == "YandereScript") { PrepareSchool(); return; }
        if (script == "StreetManagerScript") { PrepareStreet(); return; }
        if (script == "HomeClockScript")
        {
            var person = items["HomeYandereScript"];
            if(Truth(Run("GameGlobals","get_CustomMode",null))){
                fuel=1250000;
                Run("JsonScript","Start",person.Child("JSON"));
                var actor=person.Child("Yandere");
                actor["Home"]=1;
                actor.Child("StudentManager")["JSON"]=person.Child("JSON");
            }
            Run("HomeYandereScript", "Start", person);
            person["enabled"] = 1;
            person["CanMove"] = 1;
            person.Child("Disc")["active"] = 0;
        }
        if(script=="SundayRivalCutsceneScript"){
            root.Child("HomeYandere").Child("Pajamas").Child("newRenderer")["enabled"]=1;
            root.Child("HomeYandere").Child("CharacterAnimation").Child("f02_endOfWeek_00").TryAdd("length",695f/30);
        }
        if (script == "CustomizationScript") Run(script, "Awake", root);
        if (script == "ResolutionScript")
        {
            root.Child("ResolutionLabel")["text"]=$"{width} x {height}";
            root.Child("FullScreenLabel")["text"]=fullscreen?"Yes":"No";
            root.Child("QualityLabel")["text"]=root.ArrayOf("Qualities")[quality];
            skipped.Add("ResolutionScript.Start");
        }
        else if(module.GetType(script).Methods.Any(m=>m.Name=="Start"&&m.Parameters.Count==0))Run(script, "Start", root);
        if(side&&Stealth)PrepareStealth();
        if(script=="PortraitSceneManagerScript")BeginPortraits();
        if(script=="SceneLoader"){
            if(requested=="FunScene"){Load(requested);return;}
            PrepareLoadingPanel();
        }
        if(script=="SuicideCutsceneScript")SelectReaction();
        if(script is ("NextRivalCutsceneScript" or "AbductionScript")&&requested==scene){
            requested="";
            Run(script,"Start",root);
        }
        if(script=="NewTitleScreenScript")BindTitleStories(level);
        if(script=="NewTitleScreenScript"&&items.TryGetValue("PlaytimeDisplayScript",out var tracker))
            Run("PlaytimeDisplayScript","Start",tracker);
        if(script=="CalendarScript"&&items.TryGetValue("EightiesStatsScript",out var stats)){
            StartStatistics(stats);
        }
    }
    void Step(string command, float seconds)
    {
        if (arcade!=null)return;
        if (requested.Length != 0 || script == "YandereScript"||scene is "MaidMenuScene" or "MaidGameScene") return;
        delta = Math.Clamp(seconds, 0, .06f); key = command; fuel = 300000;
        foreach (string direction in new[] { "Left", "Right", "Up", "Down" })
            root.Child("InputManager")["Tapped" + direction] = I(command == direction);
        var enabled = new[] { "TitleSaveFilesScript", "TitleDemoChecklistScript", "TitleSponsorScript", "NewSettingsScript","TitleExtrasScript" }
            .Where(n => scene=="NewTitleScene" && items.TryGetValue(n, out var obj) && obj.Int("enabled") != 0).ToArray();
        StoryTime();
        StoryLetters();
        if(script=="ThanksForPlayingScript")GalleryMovement();
        if(side)StepSide();
        else if(script=="MissionModeMenuScript")MissionMenu();
        else if(script=="NextRivalCutsceneScript"){
            Run("FixedFrameAnimation","Update",root.Child("Cutscene"));
            Run(script,"LateUpdate",root);
            KitchenVoice();
            if(root.Child("InfoTextConvo").Int("active")!=0){
                script="PhoneScript";root=items[script];
                root.Child("Buttons").Child("gameObject")["active"]=1;
                Run(script,"Start",root);
            }
        }else{
            Run(script, "Update", root);
            if(script=="NewTitleScreenScript")StartTitleStories();
            if(script=="GenocideEndingScript"&&root.Child("GenocideCutscene").Int("active")!=0&&root.Child("gameObject").Int("active")==0)
                BeginSequence();
            if(script is "LivingRoomCutsceneScript" or "BusStopScript" or "WalkToSchoolManagerScript"
                or "TrueEndingScript" or "AlternateConfessionScript")LateStoryPose();
            if(script=="IntroScript"&&scene=="NewIntroScene")LateIntro();
            if(script=="TrueEndingScript"&&root.Int("enabled")==0&&root.Child("TimelinePanel").Int("active")!=0){
                script="TimelineScript";root=items[script];fuel=1500000;
                Run(script,"Start",root);
            }
            if(script=="SundayRivalCutsceneScript"&&root.Int("Phase")>=6){
                script="PhoneScript";root=items[script];
                root.Child("Buttons").Child("gameObject")["active"]=1;
                Run(script,"Start",root);
            }
        }
        foreach (string n in enabled)
        {
            if (started.Add(n)) Run(n, "Start", items[n]);
            Run(n, "Update", items[n]);
        }
        if (requested != "" && data.GetProperty("data").TryGetProperty(requested, out _)) Load(requested);
    }
    Slot Snapshot()
    {
        var state = new Slot{
            {"scene",scene},{"next",requested},{"customVersion",customVersion},{"phase",root.Int("Phase")},{"selection",root.Int("Selection")},
            {"era",script=="NewTitleScreenScript"?root.Int("Eighties"):preferences.Int("Eighties")},{"frame",root.Int("Frame")},{"speed",root.Num("Speed")},
            {"id",root.Int("ID")},{"position",root.Int("PositionX")},{"ready",true},
            {"profile",preferences.Int("Profile")},{"controller",script}
        };
        if (script == "ResolutionScript")
        {
            state["resolution"] = width + " × " + height; state["fullscreen"] = fullscreen;
            state["quality"] = root.ArrayOf("Qualities")[quality];
            state["ready"]=MathF.Abs(root.Child("Highlight").Child("localPosition").Num("y")-(250-100*root.Int("ID")))<.01f;
        }
        if (script == "CustomizationScript")
        {
            state["selected"] = root.Int("Selected");
            state["camera"]=root.Int("Phase")<=2?new float[]{-1.5f,0,.5f}:Coords(root.Child("transform").Child("position"));
            state["angles"]=root.Int("Phase")<=2?new float[]{0,45,0}:Coords(root.Child("transform").Child("eulerAngles"));
            state["senpai"]=Coords(root.Child("Senpai").Child("position"));
            state["partner"]=Coords(root.Child("Yandere").Child("position"));
            state["pan"]=root.Num("ScrollSpeed");
            state["confirm"] = root.Child("AreYouSurePanel").Int("active");
            state["quick"] = root.Child("QuickStartWindow").Int("active");
            state["fading"] = root.Int("FadeOut");
            state["custom"] = new[] { "skinColor", "hairstyle", "hairColor", "eyeColor", "eyewear", "facialHair", "maleUniform", "femaleUniform" }
                .Select(k => root.Child("Data").Child(k).Int("value")).ToArray();
            state["hair"] = root.Read("HairColorName"); state["eyes"] = root.Read("EyeColorName");
        }
        if(arcade!=null)state["arcade"]=arcade.View();
        if(scene is "MaidMenuScene" or "MaidGameScene")CafeState(state);
        if(script=="StreetManagerScript")StreetView(state);
        if (scene is "HomeScene" or "SchoolScene" or "SenpaiScene" or "StreetScene"){
            if(scene!="SenpaiScene")state["customHero"]=CustomLead();
            state["uniforms"]=new[]{Math.Max(1,I(Run("StudentGlobals","get_FemaleUniform",null))),Math.Max(1,I(Run("StudentGlobals","get_MaleUniform",null)))};
        }
        if(script=="YandereScript"&&manager.Int("MissionMode")!=0)state["mission"]=MissionReport();
        if (script == "HomeClockScript")
        {
            state["night"]=Night;
            state["hour"] = root.Child("HourLabel").Read("text");
            state["weekday"] = root.Child("DayLabel").Read("text");
            state["money"] = root.Child("MoneyLabel").Read("text");
        }
        if (script == "CalendarScript")
        {
            // The controller owns the day change, the highlight easing and both
            // panel fades. The browser sleeps again once those have settled.
            float target=-750f+root.Num("Offset")+root.Num("Target");
            bool moving=root.Int("Incremented")!=0&&(
                MathF.Abs(root.Child("Highlight").Child("localPosition").Num("x")-target)>.1f||
                MathF.Abs(root.Child("Continue").Child("localPosition").Num("y")+500f)>.1f);
            state["calendarMotion"]=root.Num("Timer")<=1f||root.Int("Skipping")!=0||root.Int("Switch")!=0||
                root.Int("FadeOut")!=0||moving;
            state["skipDay"]=root.Child("SkipButton").Int("active")!=0;
            state["confirmSkip"]=root.Child("SkipConfirmationWindow").Int("active")!=0;
            state["won"]=root.Child("CongratulationsWindow").Int("active")!=0;
            state["clubWarning"]=root.Child("ClubKickWindow").Int("active")!=0;
            state["reset"]=root.Child("ResetWeekWindow").Int("active")!=0;
            state["stats"]=root.Int("ViewingStats")!=0;
            state["resetConfirmation"]=root.Child("ConfirmationWindow").Int("active")!=0;
            state["resetError"]=root.Child("ResetWeekErrorWindow").Int("active")!=0;
            state["week"] = root.Child("WeekNumber").Read("text");
            state["day"] = preferences.Int("Profile_" + preferences.Int("Profile") + "_Weekday");
            state["dates"] = root.ArrayOf("DayNumber").Skip(1).Select(x => (x as Slot)?.Read("text")).ToArray();
            state["fading"] = root.Int("FadeOut");
        }
        if(script=="WalkToSchoolManagerScript"){
            state["speaker"]=root.Child("NameLabel").Read("text");
            state["line"]=root.Child("Typewriter").Child("mLabel").Read("text");
            state["lines"]=root.ArrayOf("Lines").Length;
            state["fading"]=I(root.Int("Ending")!=0||root.Int("FadeOut")!=0);
            state["ready"]=root.Int("Talk")!=0;
        }
        if (script == "WelcomeScript")
        {
            state["page"] = root.Int("CurrentLabel"); state["pages"] = root.ArrayOf("Labels").Length;
        }
        if (script == "NewTitleScreenScript")
        {
            state["titleDisplay"]=TitleDisplay();
            var prompt=root.Child("PromptBar");
            bool congratulations=root.Int("Phase")==0&&root.Child("CongratulationsWindow").Int("active")!=0;
            state["congratulations"]=congratulations;
            if((root.Int("Phase")>2||congratulations)&&prompt.Read("Label") is object?[] buttons)
                state["prompts"]=prompt.Int("Show")==0?Array.Empty<string>():buttons.Select(b=>(b as Slot)?.Read("text") as string??"").ToArray();
            if(root.Int("Phase")==6){
                var panel=items["NewSettingsScript"];
                state["submenu"]=panel.Int("Menu");
                state["choice"]=panel.Int("Selection");
                state["values"]=panel.ArrayOf("Labels").Select(o=>(o as Slot)?.Read("text")).ToArray();
                state["busy"]=panel.Int("Transition")!=0||panel.Child("Cursor").Num("alpha")<1;
            }
            if(root.Int("Phase")==7){
                var panel=items["TitleExtrasScript"];
                state["submenu"]=panel.Int("Menu");
                state["choice"]=panel.Int("Selected");
                state["entry"]=panel.Int("Video");
                state["heading"]=panel.Child("Header").Read("text");
                state["entries"]=panel.ArrayOf("VideoTitleLabels").Select(o=>(o as Slot)?.Read("text")).ToArray();
                state["busy"]=panel.Int("FadeIn")!=0||panel.Int("FadeOut")!=0;
            }
            var slot = root.Child("TitleSaveFiles");
            state["ready"] = root.Int("Phase") switch
            {
                0 => root.Num("BloomIntensity") < 1.1f,
                1 => root.Child("ModeSelection").Num("alpha") >= 1f,
                2 => root.Child("Cursor").Num("alpha") >= 1f,
                _ => root.Num("Speed") > 3f
            };
            state["fading"] = root.Int("FadeOut");
            state["slot"] = slot.Int("ID");
            state["deleting"]=slot.Child("ConfirmationWindow").Int("active")!=0;
            state["files"]=FileCards(slot.Int("EightiesPrefix"));
            state["prefix"] = slot.Int("EightiesPrefix");
            state["challenge"] = slot.Child("ChallengeWindow").Int("active");
            state["challengeId"] = slot.Int("ChallengeID");
            state["challengeNames"] = slot.ArrayOf(root.Int("Eighties") == 0 ? "ChallengeNames" : "EightiesChallengeNames");
            state["checks"] = slot.ArrayOf("ChallengeCheckmarks").Select(o => (o as Slot)?.Int("enabled") ?? 0).ToArray();
            state["newGame"] = slot.Child("WouldYouLikeToWindow").Int("active");
            state["difficulty"] = slot.Child("DifficultyWindow").Int("active");
            state["difficultyId"] = slot.Int("DifficultyID");
            state["toggles"] = slot.ArrayOf("DifficultySettings");
            state["rating"] = slot.ArrayOf("DifficultyNames")[slot.Int("Difficulty")]; state["limit"] = slot.Int("TopLimit");
            var list = root.Child("TitleDemoChecklist");
            state["zoom"] = list.Int("Zoom"); state["offset"] = list.Int("Offset"); state["listColumns"] = list.Int("Columns"); state["listRows"] = list.Int("Rows"); state["item"] = list.Int("Selected"); if (root.Int("Phase") == 4) state["itemNames"] = list.Read("ItemNames");
            var ads = root.Child("TitleSponsor");
            state["column"] = ads.Int("Column"); state["row"] = ads.Int("Row"); state["columns"] = ads.Int("Columns"); state["rows"] = ads.Int("Rows");
        }
        StoryState(state);
        if(side)SideState(state);
        if(script==ChatController)ChatState(state);
        return state;
    }
    public string Tick(string button, int steps, float seconds, bool stopAtCalendar=false)
    {
        var initial=root;
        for (int n = 0; n < Math.Clamp(steps, 1, 180); n++){
            Step(n == 0 ? button : "", seconds);
            if(initial!=root&&(VoicedStory||stopAtCalendar&&script=="CalendarScript"))break;
        }
        return JsonSerializer.Serialize(Snapshot());
    }
    public string Trace() => JsonSerializer.Serialize(new { route, visits, skipped });
}
public static partial class BrowserPlayer
{
    static Player? live;
    [JSInvokable]
    public static string Open(byte[] bytes, string json, string start)=>OpenGame(bytes,json,start,"{}");
    // Byte arrays use Blazor's binary interop. Do not stringify and escape the
    // entire scene database for a second JSON parse on the WASM heap.
    [JSInvokable]
    public static string OpenPacked(byte[] bytes, byte[] utf8, string start, string profiles)
        => OpenGame(bytes, () => JsonDocument.Parse(utf8.AsMemory()), start, profiles);
    static string OpenGame(byte[] bytes, string json, string start, string profiles)
        => OpenGame(bytes, () => JsonDocument.Parse(json), start, profiles);
    static string OpenGame(byte[] bytes, Func<JsonDocument> parse, string start, string profiles)
    {
        if (!OperatingSystem.IsBrowser() || Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() != RuntimeCheck.Expected)
            throw new InvalidDataException("Original Windows build required.");
        live?.Dispose();
        live = new Player(bytes, parse());
        live.Restore(profiles);
        live.Load(start);
        return live.Tick("", 1, .016f);
    }
    [JSInvokable] public static string Tick(string button, int steps, float seconds) => live!.Tick(button, steps, seconds, stopAtCalendar:true);
    [JSInvokable] public static string Trace() => live!.Trace();
}
