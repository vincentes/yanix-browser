using System.Text.Json;
using Microsoft.JSInterop;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    float vertical, horizontal, yaw, dx, dz;
    Instruction? endOfLocomotion, endOfAimMovement;
    readonly Slot camera = new();
    static Slot Vec(float x, float y, float z) => new Slot { { "x", x }, { "y", y }, { "z", z } };
    static Slot ScaleVec(Slot p, float m) => Vec(p.Num("x") * m, p.Num("y") * m, p.Num("z") * m);
    static Slot Sum(Slot p, Slot q) => Vec(p.Num("x") + q.Num("x"), p.Num("y") + q.Num("y"), p.Num("z") + q.Num("z"));
    static float Length(Slot v) => MathF.Sqrt(v.Num("x") * v.Num("x") + v.Num("y") * v.Num("y") + v.Num("z") * v.Num("z"));
    static Slot Facing(float rad) => Vec(MathF.Sin(rad), 0, MathF.Cos(rad));
    static Slot Rotation(float rad) => new Slot { { "yaw", rad } };
    static Slot Interpolate(Slot a, Slot b, float t)
    {
        var start = a.Num("yaw");
        var angle = MathF.IEEERemainder(b.Num("yaw") - start, 2 * MathF.PI) * .5f;
        t = Math.Clamp(t, 0, 1);
        return Rotation(start + 2 * MathF.Atan2(t * MathF.Sin(angle), 1 - t + t * MathF.Cos(angle)));
    }
    void PrepareSchool()
    {
        root["CanMove"] = 1; root["sanity"]=100f; root["Health"]=10;
        root.Child("YandereFilter");manager.Child("Tag").Child("Sprite");
        nav=null; people.Clear();order.Clear();inConfession=false;observing=false;
        fuel=500000;
        PrepareSchoolScreens();
        Run("InventoryScript","Start",items["InventoryScript"]);
        SpawnStudents();
        if(manager.Int("Eighties")!=0){
            root["Eighties"]=1;
            foreach(string action in new[]{"Idle","Walk","Run"})
                root[action+"Anim"]=root["Original"+action+"Anim"]="f02_ryoba"+action+"_00";
        }
        if(manager.Int("CustomMode")!=0){
            root["StudentManager"]=manager;
            Run("YandereScript","Customize",root);
        }
        Run("LoveManagerScript","Start",items["LoveManagerScript"]);
        PrepareDoors();
        PrepareClass();
        PrepareConversations();
        Run("PoliceScript","Start",police);
        Run("ClockScript", "Start", items["ClockScript"]);
        PrepareItems();
        PrepareEncounters();
        PrepareFacilities();
        PrepareHandling();
        if(manager.Int("MissionMode")!=0)PrepareMission();
        ConfigureDetectors();
        PrepareClubs();
        StartSchoolScreens();
        PrepareSchemeGuide();
        // The school script combines movement with unrelated inventory, camera and combat code.
        // Stop at the boundary between locomotion and the mouse input block in this build.
        var code = module.GetType(script).Methods.Single(m => m.Name == "UpdateMovement").Body.Instructions;
        var mouse = code.First(i => i.Operand is MethodReference r && r.Name == "GetMouseButton");
        var guard = code.TakeWhile(i => i != mouse).Last(i => i.Operand is FieldReference f && f.Name == "NearSenpai");
        endOfLocomotion = guard.Previous;
        endOfAimMovement = code.First(i => i.OpCode.Code == Code.Ldstr && i.Operand as string == "Mouse X");
        ApplySchoolStance(0);
        if (endOfLocomotion.OpCode.Code != Code.Ldarg_0) throw new InvalidDataException("Locomotion guard not found");
        skipped.Add("YandereScript.Start / non-movement logic");
    }
    // The capsule in the serialized scene is slightly taller than the one
    // Uncrouch creates. Keep both the initial and restored dimensions.
    void ApplySchoolStance(int next)
    {
        var state = root.Child("Stance");
        var body = root.Child("MyController");
        next = Math.Clamp(next, 0, 2);
        playerStance = next;
        if (state.Int("current") != next) Run("Stance", "set_Current", state, next);
        if (!body.ContainsKey("posture"))
        {
            body.TryAdd("radius", bodyRadius);
            body["height"] = bodyHeight;
            body["center"] = Vec(0, bodyCenter, 0);
            body["posture"] = 0;
        }
        if (body.Int("posture") == next) return;
        Run("YandereScript", next == 1 ? "Crouch" : next == 2 ? "Crawl" : "Uncrouch", root);
        body["posture"] = next;
    }

    public string Move(float x, float y, float z, float look, float h, float v, bool sprint, float elapsed,
                       int posture = -1, bool aiming = false)
    {
        bool street=scene=="StreetScene";
        if (!street&&scene != "HomeScene" && scene != "SchoolScene") throw new InvalidOperationException(scene);
        var home = scene == "HomeScene";
        var actor = street?streetHero:home ? items["HomeYandereScript"] : root;
        var transform = actor.Child("transform");
        transform["position"] = Vec(x, y, z);
        if (!transform.ContainsKey("rotation")) transform["rotation"] = Rotation(look);
        yaw = look; dx = dz = 0; horizontal = h; vertical = v; key = sprint ? "LB" : "";
        // Match the school clock and crowd during slow frames. Integrate turns
        // in short intervals so one late render does not snap the actor around.
        var interval = Math.Clamp(elapsed, 0, .1f);
        int count = interval > .05f ? 2 : 1;
        delta = interval / count; fuel = 100000;
        bool atSchool = !(home || street);
        if(atSchool&&Riding)return MoveMecha(x,y,z,count);
        if (atSchool && posture >= 0)
        {
            ApplySchoolStance(posture);
            // The browser already resolves the toggle preference into a held input.
            actor["ToggleRun"] = 0;
            actor["Aiming"] = I(aiming);
            if (aiming) transform["rotation"] = Rotation(look);
        }
        var previousStop = stopAt;
        try
        {
            if (atSchool) stopAt = endOfAimMovement;
            for (int i = 0; i < count; ++i)
                Run(street?"StalkerYandereScript":home ? "HomeYandereScript" : "YandereScript", home ? "Update" : "UpdateMovement", actor);
        }
        finally { stopAt = previousStop; }
        if (atSchool && posture >= 0)
        {
            // The controller raises a crawling runner to a crouch.
            playerStance = actor.Child("Stance").Int("current");
            actor.Child("MyController")["posture"] = playerStance;
        }
        var animation = actor.Child(street?"MyAnimation":"CharacterAnimation");
        var angle = transform.Child("rotation").Num("yaw");
        if (atSchool && posture >= 0)
            return JsonSerializer.Serialize(new object?[] { dx, dz, angle, animation.Read("clip"), animation.Num("blend"), playerStance });
        return JsonSerializer.Serialize(new object?[] { dx, dz, angle, animation.Read("clip"), animation.Num("blend") });
    }
    public string Clock(int frames)
    {
        if (scene != "SchoolScene") throw new InvalidOperationException(scene);
        var c = items["ClockScript"];
        delta = 1f / 30; key = "";
        bool challenge=manager.Int("MissionMode")!=0;
        for (int i = 0; i < Math.Clamp(frames, 0, 90) && (challenge?mission.Int("Phase")==2:c.Num("PresentTime") < 1080); i++)
        {
            fuel = 300000; Run("ClockScript", "Update", c);
            FacilityTick();
            SchoolHudTick();
            if(challenge)UpdateMission();
        }
        fuel=100000;
        float atmosphere=Truth(Run("SchoolGlobals","get_SchoolAtmosphereSet",null))
            ? Math.Clamp(Convert.ToSingle(Run("SchoolGlobals","get_SchoolAtmosphere",null)),0f,1f):1f;
        return JsonSerializer.Serialize(new[] { c.Read("TimeText"), c.Child("DayLabel").Read("text"), c.Child("PeriodLabel").Read("text"), c.Num("PresentTime"),c.Num("HourTime"),challenge?MissionReport():null,dayEnded,NoticeState(),atmosphere,c.Int("bellCue"),root.Num("sanity"),HeldItemHint() });
    }
    public string Depart()
    {
        if (scene != "HomeScene") throw new InvalidOperationException(scene);
        var exit = items["HomeExitScript"];
        var fade = items["HomeDarknessScript"];
        exit["ID"] = 1;
        fade.Child("HomeCamera")["ID"] = 1;
        fuel = 100000;
        Run("HomeExitScript", "GoToSchool", exit);
        delta = 1f / 30; key = "";
        for (int i = 0; i < 45 && requested == ""; i++) Run("HomeDarknessScript", "Update", fade);
        if (requested == "LoadingScene")
        {
            Load(requested);
            for (int i = 0; i < 15 && requested == ""; i++) Run(script, "Update", root);
        }
        if(requested!="" && data.GetProperty("data").TryGetProperty(requested,out _))Load(requested);
        return JsonSerializer.Serialize(Snapshot());
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string Move(float x, float y, float z, float look, float h, float v, bool sprint, float elapsed) => live!.Move(x, y, z, look, h, v, sprint, elapsed);
    [JSInvokable] public static string SchoolMove(float x, float y, float z, float look, float h, float v, bool sprint, float elapsed, int posture, bool aiming)
        => live!.Move(x, y, z, look, h, v, sprint, elapsed, posture, aiming);
    [JSInvokable] public static string Clock(int frames) => live!.Clock(frames);
    [JSInvokable] public static string MissionChoice(string cmd)=>live!.MissionButton(cmd);
    [JSInvokable] public static string Depart() => live!.Depart();
}
