using System.Text.Json;
using Microsoft.JSInterop;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    float vertical, horizontal, yaw, dx, dz;
    Instruction? endOfLocomotion;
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
        if(manager.Int("MissionMode")!=0)PrepareMission();
        PrepareClubs();
        StartSchoolScreens();
        PrepareSchemeGuide();
        // The school script combines movement with unrelated inventory, camera and combat code.
        // Stop at the boundary between locomotion and the mouse input block in this build.
        var code = module.GetType(script).Methods.Single(m => m.Name == "UpdateMovement").Body.Instructions;
        var mouse = code.First(i => i.Operand is MethodReference r && r.Name == "GetMouseButton");
        var guard = code.TakeWhile(i => i != mouse).Last(i => i.Operand is FieldReference f && f.Name == "NearSenpai");
        endOfLocomotion = guard.Previous;
        if (endOfLocomotion.OpCode.Code != Code.Ldarg_0) throw new InvalidDataException("Locomotion guard not found");
        skipped.Add("YandereScript.Start / non-movement logic");
    }
    public string Move(float x, float y, float z, float look, float h, float v, bool sprint, float elapsed)
    {
        bool street=scene=="StreetScene";
        if (!street&&scene != "HomeScene" && scene != "SchoolScene") throw new InvalidOperationException(scene);
        var home = scene == "HomeScene";
        var actor = street?streetHero:home ? items["HomeYandereScript"] : root;
        var transform = actor.Child("transform");
        transform["position"] = Vec(x, y, z);
        if (!transform.ContainsKey("rotation")) transform["rotation"] = Rotation(look);
        yaw = look; dx = dz = 0; horizontal = h; vertical = v; key = sprint ? "LB" : "";
        delta = Math.Clamp(elapsed, 0, .05f); fuel = 100000;
        Run(street?"StalkerYandereScript":home ? "HomeYandereScript" : "YandereScript", home ? "Update" : "UpdateMovement", actor);
        var animation = actor.Child(street?"MyAnimation":"CharacterAnimation");
        return JsonSerializer.Serialize(new object?[] { dx, dz, transform.Child("rotation").Num("yaw"), animation.Read("clip"), animation.Num("blend") });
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
            if(challenge)Run("MissionModeScript","Update",mission);
        }
        fuel=100000;
        float atmosphere=Truth(Run("SchoolGlobals","get_SchoolAtmosphereSet",null))
            ? Math.Clamp(Convert.ToSingle(Run("SchoolGlobals","get_SchoolAtmosphere",null)),0f,1f):1f;
        return JsonSerializer.Serialize(new[] { c.Read("TimeText"), c.Child("DayLabel").Read("text"), c.Child("PeriodLabel").Read("text"), c.Num("PresentTime"),c.Num("HourTime"),challenge?MissionReport():null,dayEnded,NoticeState(),atmosphere,c.Int("bellCue") });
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
    [JSInvokable] public static string Clock(int frames) => live!.Clock(frames);
    [JSInvokable] public static string MissionChoice(string cmd)=>live!.MissionButton(cmd);
    [JSInvokable] public static string Depart() => live!.Depart();
}
