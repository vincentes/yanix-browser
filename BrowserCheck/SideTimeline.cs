using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // This shot list is animated on a separate controller. Camera switching
    // comes from clip events, even while the actor's clip is slowed down.
    readonly List<(float Time,string Method)> events=[];
    readonly List<(Slot Node,bool Position,float[][] Keys)> tracks=[];
    float filmTime;
    int nextEvent;
    void BindSequence(JsonElement sceneInfo){
        events.Clear();tracks.Clear();filmTime=0;nextEvent=0;
        if(!sceneInfo.TryGetProperty("sequence",out var seq)||seq.ValueKind!=JsonValueKind.Object)return;
        foreach(var pair in seq.GetProperty("lengths").EnumerateObject()){
            var actor=Node(0,long.Parse(pair.Name));
            actor.Child((string)actor["defaultClip"]!)["length"]=pair.Value.GetSingle();
        }
        foreach(var note in seq.GetProperty("events").EnumerateArray()){
            var action=note[1].GetString()!;
            if(action is "ChangeCamera" or "DarkScene" or "TimingFixInOut" or "AnimationChange" or "HeartbeatSpeed"
                or "PlayBasuBGNoise" or "DestroyHeatbeat" or "sisterVoices")events.Add((note[0].GetSingle(),action));
        }
        foreach(var part in seq.GetProperty("curves").EnumerateObject()){
            var tr=Node(0,long.Parse(part.Name));
            foreach(var curve in part.Value.EnumerateObject()){
                var points=curve.Value.EnumerateArray().Select(key=>key.EnumerateArray().Select(n=>n.GetSingle()).ToArray()).ToArray();
                if(points.Length>0)tracks.Add((tr,curve.Name=="p",points));
            }
        }
    }
    void Sequence(){
        filmTime+=delta*scale;
        while(nextEvent<events.Count&&events[nextEvent].Time<=filmTime+.00001f)
            Run(script,events[nextEvent++].Method,root);
        foreach(var (tr,pos,points) in tracks){
            int i=Array.FindIndex(points,a=>a[0]>=filmTime);
            if(i<0)i=points.Length-1;
            var a=points[Math.Max(0,i-1)];
            var b=points[i];
            float t=Math.Clamp((filmTime-a[0])/Math.Max(.0001f,b[0]-a[0]),0,1);
            if(pos)MovePart(tr,"localPosition",Values(Vector3.Lerp(new(a[1],a[2],a[3]),new(b[1],b[2],b[3]),t)));
            else MovePart(tr,"localEulerAngles",AnglesOf(Quaternion.Slerp(new(a[1],a[2],a[3],a[4]),new(b[1],b[2],b[3],b[4]),t)));
        }
        var camera=(Slot)root.ArrayOf("Camera")[root.Int("CurentCamera")]!;
        sideCamera=camera.Child("Camera");
    }
    void SwordSequenceState(Slot state){
        state["shot"]=root.Int("Shot");
        state["second"]=root.Child("CameraShot_2").Int("active")!=0;
        state["animated"]=root.Child("InteractableObjectsAnimated").Int("active")!=0;
        state["blackout"]=root.Child("DarknessCubes").Int("active")!=0;
        state["endEarly"]=root.Int("EndEarly")!=0;
        state["events"]=nextEvent;
    }
}
