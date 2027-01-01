using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        readonly List<Slot> directors=[];
        object? DirectorCall(string id,Slot director,object?[] args)
        {
            switch(id){
                case "PlayableDirector.add_stopped":director["stop"]=args[0];return null;
                case "PlayableDirector.remove_stopped":director["stop"]=null;return null;
                case "PlayableDirector.Play":
                    director["state"]=1;director["time"]=0f;
                    if(!directors.Contains(director))directors.Add(director);
                    ReadDirector(director);
                    return null;
                case "PlayableDirector.Stop":StopDirector(director);return null;
            }
            return unbound;
        }
        void StopDirector(Slot director)
        {
            director["state"]=0;directors.Remove(director);
            ReadDirector(director);
            Callback(director.Read("stop"),director);
        }
        static float Elapsed(Slot director,JsonElement track)=>
            director.Num("time")-track.GetProperty("start").GetSingle();
        void ReadDirector(Slot director)
        {
            if(director.Read("tracks") is not JsonElement tracks)return;
            foreach(var track in tracks.EnumerateArray()){
                var target=Local(track.GetProperty("target").GetInt32());
                float elapsed=Elapsed(director,track);
                bool active=director.Int("state")==1&&elapsed>=0&&elapsed<track.GetProperty("length").GetSingle();
                switch(track.GetProperty("kind").GetString()){
                    case "ActivationTrack":case "ControlTrack":
                        target["active"]=I(active);break;
                    case "AnimationTrack":
                        target["timeline"]=active?Clip(track.GetProperty("clip").GetInt32()):null;
                        target["movieTime"]=elapsed*track.GetProperty("speed").GetSingle()+track.GetProperty("offset").GetSingle();
                        break;
                }
            }
        }
        void AdvanceDirectors()
        {
            if(directors.Count==0)return;
            foreach(var director in directors.ToArray()){
                director["time"]=director.Num("time")+player.delta*player.scale;
                if(director.Num("time")>=director.Num("duration"))StopDirector(director);
                else ReadDirector(director);
            }
        }
        // The gameplay rig steers a camera proxy. A director can temporarily
        // replace its view with one shot or a blend of two overlapping shots.
        void FollowRig()
        {
            if(mainCamera==null)return;
            var camera=mainCamera.Child("transform");var rig=Item("CameraRig").Child("transform");
            var p=Matrix(rig).Translation;var q=Orientation(rig);
            float fov=baseFieldOfView;
            foreach(var director in directors){
                if(director.Read("tracks") is not JsonElement tracks)continue;
                foreach(var track in tracks.EnumerateArray()){
                    if(!track.GetProperty("kind").ValueEquals("CinemachineTrack"))continue;
                    float elapsed=Elapsed(director,track);
                    if(elapsed<0||elapsed>=track.GetProperty("length").GetSingle())continue;
                    var shot=Local(track.GetProperty("target").GetInt32());
                    var target=shot.Child("transform");var lens=shot.Child("Lens");
                    float duration=track.GetProperty("blend").GetSingle();
                    float weight=duration>0?Math.Clamp(elapsed/duration,0,1):1;
                    weight=weight*weight*(3-2*weight);
                    p=Vector3.Lerp(p,Matrix(target).Translation,weight);
                    q=Quaternion.Slerp(q,Orientation(target),weight);
                    if(lens.Num("FieldOfView")>0)fov+=(lens.Num("FieldOfView")-fov)*weight;
                }
            }
            if(time-shakeTime<shakeDuration){
                float phase=(time-shakeTime)/shakeDuration;
                p+=Vector3.Transform(shake,q)*(MathF.Sin(phase*6*MathF.PI)*(1-phase));
            }
            camera["localPosition"]=Point(LocalPosition(camera,p));SetRotation(camera,q);
            mainCamera["fieldOfView"]=fov;
        }
        float baseFieldOfView;
    }
}
