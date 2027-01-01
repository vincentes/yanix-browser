using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    bool inObservationOrbit;
    float orbitHorizontal,orbitVertical,orbitZoom;
    Slot? CurrentObserver(){
        var meeting=ClassicMeetingAt(schoolClock.Num("HourTime"))??
            (MorningDue?GateMorning:ExitDue(schoolClock.Num("HourTime"))?GateAfter:
            mondayLunch.Int("enabled")!=0&&mondayLunch.Int("Phase")>0?mondayLunch:RivalObserver);
        var spy=meeting?.Read("Spy") as Slot;
        return spy!=null&&spy.Child("gameObject").Int("active")!=0&&spy.Child("Prompt").Int("enabled")!=0?spy:null;
    }

    void PrepareObserver(Slot spy){
        spy["Yandere"]=root;
        spy["StudentManager"]=manager;
        var prompt=PreparePrompt(spy.Child("Prompt"));
        prompt["Yandere"]=root;
        if(spy.Read("SpyTarget") is Slot target)target["transform"]=target;
        Run("SpyScript","Start",spy);
    }
    object? ObserverView(){
        var spy=CurrentObserver();
        if(spy==null)return null;
        var prompt=spy.Child("Prompt");
        return new{caption=prompt.ArrayOf("Text")[0],distance=prompt.Num("MinimumDistance"),
            at=PropXYZ(spy),spot=Coords(spy.Child("SpySpot").Child("position")),phase=spy.Int("Phase")};
    }

    static Slot OrbitRotation(float x,float y){
        var result=Rotation(y*MathF.PI/180);
        result["pitch"]=x*MathF.PI/180;
        return result;
    }
    static Slot OrbitOffset(Slot angles,Slot vector){
        var q=Quaternion.CreateFromYawPitchRoll(angles.Num("yaw"),angles.Num("pitch"),0);
        var v=Vector3.Transform(Pos(vector),q);
        return Vec(v.X,v.Y,v.Z);
    }

    public string Observe(string button,float elapsed,float x,float y,float zoom){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var spy=CurrentObserver();
        if(spy==null||button!="Start"&&spy.Int("Phase")==0)return "{\"phase\":0}";
        var view=spy.Child("Orbit");
        var prompt=spy.Child("Prompt");
        var circle=(Slot)prompt.ArrayOf("Circle")[0]!;
        var controller=root.Child("MyController");
        var hero=root.Child("transform");
        var previous=delta;
        var held=key;
        var rate=scale;
        try{
            delta=Math.Clamp(elapsed,.001f,.1f);key=button;scale=1;
            inSchoolEvent=true;fuel=400000;
            controller["eventActor"]=hero;
            if(button=="Start"){
                var range=prompt.Num("MinimumDistance");
                if(Vector3.DistanceSquared(At(hero),At(spy.Child("SpySpot")))>range*range)return "{\"phase\":0}";
                circle["fillAmount"]=0f;
            }
            if(button=="B"&&spy.Int("Phase")==1)Run("SpyScript","End",spy);
            else Run("SpyScript","Update",spy);
            if(spy.Int("Phase")==2){
                orbitHorizontal=x;orbitVertical=y;orbitZoom=zoom;
                if(view.Int("orbitReady")==0){
                    Run("MouseOrbitAndZoom","Start",view);
                    view["orbitReady"]=1;
                }
                inObservationOrbit=true;
                try{Run("MouseOrbitAndZoom","LateUpdate",view);}
                finally{inObservationOrbit=false;}
            }
            SettlePromptBar();
        }finally{
            circle["fillAmount"]=1f;
            controller.Remove("eventActor");
            delta=previous;key=held;scale=rate;
            inSchoolEvent=false;
        }
        return JsonSerializer.Serialize(new{
            phase=spy.Int("Phase"),recording=spy.Int("Recording")!=0&&root.Child("Microphone").Int("active")!=0,eye=PropXYZ(view),fov=view.Num("fieldOfView"),
            pitch=view.Num("y"),look=view.Num("x"),yaw=Angle(hero),
            position=Coords(hero.Child("position")),clip=root.Child("CharacterAnimation").Read("clip")
        });
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string Observe(string input,float dt,float dx,float dy,float wheel)=>live!.Observe(input,dt,dx,dy,wheel);
}
