using Microsoft.JSInterop;
using Mono.Cecil;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    ArcadeRuntime? guidance;

    void BeginCounselor(){
        var old=(arcade,delta,fuel,scale,key);
        try{
            delta=0;fuel=1200000;scale=1;key="";
            arcade=guidance=new ArcadeRuntime(this,data.GetProperty("counselor"));
            guidance.PrepareOffice();
        }finally{(arcade,delta,fuel,scale,key)=old;}
    }

    public string SchoolCounselor(string buttons,float dt,int clicked){
        if(scene!="SchoolScene"||arcade!=null)return "null";
        if(guidance==null||!guidance.SameCampus()){
            if(items["CounselorScript"].Int("Interrogating")==0)return "null";
            BeginCounselor();
        }
        var old=(arcade,delta,fuel,scale,key,horizontal,vertical);
        try{
            arcade=guidance;delta=Math.Clamp(dt,0,.1f);fuel=1600000;scale=1;
            return guidance!.OfficeFrame(buttons,clicked);
        }finally{(arcade,delta,fuel,scale,key,horizontal,vertical)=old;}
    }

    sealed partial class ArcadeRuntime
    {
        Slot Genka=>Item("CounselorScript");
        Slot OfficeDoor=>Genka.Child("CounselorDoor");
        Slot Choices=>Genka.Child("CounselorOptions").Child("transform");
        Slot Crosshair=>Genka.Child("Reticle").Child("transform");
        Slot OfficeSound=>Genka.Child("MyAudio");
        Slot[] options=[];
        Slot? clickedChoice;
        readonly HashSet<Slot> touching=[];

        public void PrepareOffice(){
            campusPlayer=root;
            var actor=Genka;
            var t=actor.Child("transform");
            t["gameObject"]=actor["gameObject"]=actor.Child("m_GameObject");
            actor.Child("gameObject")["transform"]=t;
            CampusTransform(t,null,metadata.GetProperty("body"));
            CampusTransform(actor.Child("CameraTarget"),null,metadata.GetProperty("target"));
            CampusTransform(actor.Child("Default"),t,metadata.GetProperty("focus"));
            var hero=root.Child("transform");
            FromCampus(hero);
            hero["localRotation"]=Quat(Angles(hero.Child("localEulerAngles")));
            FromCampus(GameCamera);
            // The avatar and office props are already in the live school.
            // The browser attaches the installed outfit to its animated bones.
            var face=actor.Child("Face");
            var faceNode=new Slot{{"gameObject",new Slot{{"SkinnedMeshRenderer",face}}}};
            actor.Child("PelvisRoot")["children"]=new object[]{new Slot(),faceNode};
            actor.Child("EightiesAttacher").Child("gameObject")["active"]=actor.Int("Eighties");
            actor.Child("ModernAttacher")["active"]=I(actor.Int("Eighties")==0);
            actor.Child("InputManager")["TappedUp"]=actor.Child("InputManager")["TappedDown"]=0;
            actor.Child("InputDevice")["Type"]=2;
            OfficeSound["isPlaying"]=0;OfficeSound["pitch"]=1f;
            foreach(var pair in metadata.GetProperty("times").EnumerateArray())
                ((Slot)player.Decode(pair[0])!)["length"]=pair[1].GetSingle();
            var pen=actor.Child("RedPen");
            pen["active"]=0;
            var prompt=OfficeDoor.Child("Prompt");
            SetupActivityPrompt(prompt,metadata.GetProperty("prompt"));
            prompt["enabled"]=1;
            Call("CounselorDoorScript","Start",OfficeDoor);
            options=actor.ArrayOf("CounselorOption").OfType<Slot>().ToArray();
            foreach(var option in options){
                var go=option.Child("m_GameObject");
                option["gameObject"]=go;
                option["transform"]=go.Child("transform");
                // A repeated referral reuses the same scene objects. Capture
                // the initial color only once, before any highlighted choice.
                if(option.TryAdd("officeStarted",1))Call("DetectClickScript","Start",option);
            }
            PlayClip(actor.Child("MyAnimation"),"CounselorArmsCrossed",0);
            PlayClip(root.Child("CharacterAnimation"),"f02_sit_00",0);
        }

        void CursorOverChoices(){
            var radius=V(Position(metadata.GetProperty("reticle")))*.5f;
            var center=Matrix(Crosshair).Translation;
            for(int i=0;i<options.Length;i++){
                var button=options[i];
                var tr=button.Child("transform");
                var rect=metadata.GetProperty("buttons")[i];
                var matrix=Matrix(tr);
                var offset=Vector3.Transform(V(Position(rect.GetProperty("center"))),matrix);
                var size=V(Position(rect.GetProperty("size")));
                var gap=Vector3.Abs(offset-center)-radius;
                bool hit=gap.X<size.X*matrix.M11*.5f&&gap.Y<size.Y*matrix.M22*.5f;
                if(hit&&touching.Add(button))Call("DetectClickScript","OnTriggerEnter",button);
                if(!hit&&touching.Remove(button))Call("DetectClickScript","OnTriggerExit",button);
            }
        }

        public string OfficeFrame(string buttons,int clicked){
            var c=Genka;
            var door=OfficeDoor;
            var audio=OfficeSound;
            var pc=root.Child("CharacterAnimation");
            var npc=c.Child("MyAnimation");
            Input(buttons);
            time+=player.delta;
            void Advance(Slot animation){
                if(animation.Read("clip") is not string name)return;
                var state=animation.Child(name);
                state["time"]=state.Num("time")+(state.ContainsKey("speed")?state.Num("speed"):1)*player.delta;
            }
            Advance(pc);Advance(npc);
            if(audio.Int("isPlaying")!=0){
                audio["time"]=audio.Num("time")+player.delta*audio.Num("pitch");
                if(audio.Num("time")>=audio.Child("clip").Num("length"))audio["isPlaying"]=0;
            }
            if(c.Int("Interrogating")!=0){
                if(c.Int("InterrogationPhase")==4&&clicked>=1&&clicked<=6){
                    clickedChoice=options[clicked-1];
                    Call("DetectClickScript","Update",clickedChoice);
                    clickedChoice=null;
                }
                Call("CounselorScript","Update",c);
                Call("CounselorScript","LateUpdate",c);
                if(c.Int("InterrogationPhase")==4)CursorOverChoices();
                else touching.Clear();
            }
            if(door.Int("FadeOut")!=0||door.Int("FadeIn")!=0)Call("CounselorDoorScript","Update",door);
            Call("PromptBarScript","Update",player.controls);
            var position=ToCampus(root.Child("transform"));
            bool suspended=player.police.Int("Suspended")!=0;
            bool active=!suspended&&(c.Int("Interrogating")!=0||door.Int("FadeIn")!=0||door.Int("FadeOut")!=0);
            if(!active){
                if(suspended){
                    // CounselorScript sets Police.FadeOut directly. Signal the
                    // same result transition used after school club meetings.
                    if(player.police.Int("FadeOut")!=0)player.police["DayOver"]=1;
                }else{
                    // Release the interrupted conversation once the office
                    // door has finished the original fade back to campus.
                    root["TargetStudent"]=null;
                    root["Talking"]=root["Rummaging"]=0;
                    root["CanMove"]=1;
                }
                player.Silence("counselor");
                player.guidance=null;
            }
            object Pose(Slot anim){
                string name=anim.Read("clip") as string??"";
                return new{clip=name,age=anim.Child(name).Num("time"),blend=anim.Num("blend")};
            }
            float[] RotationOf(Slot tr){
                var q=Q(tr.Child("localRotation"));
                return [q.X,q.Y,q.Z,q.W];
            }
            var angles=new Dictionary<int,float[]>{{Choices.Int("panelId"),RotationOf(Choices)}};
            foreach(var option in options){
                var tr=option.Child("transform");
                angles[tr.Int("panelId")]=RotationOf(tr);
            }
            var alpha=player.police.Child("Darkness").Child("color").Num("a");
            return JsonSerializer.Serialize(new{
                active,suspended,expelled=c.Int("Expelled")!=0,days=player.police.Int("SuspensionLength"),
                position,phase=c.Int("InterrogationPhase"),answer=c.Int("Answer"),timer=c.Num("Timer"),
                dark=Math.Clamp(alpha,0,1),shake=c.Child("Shake").Num("shakeAmount"),camera=CabinetPose(GameCamera),
                body=CabinetPose(c.Child("transform")),playerPose=Pose(pc),pose=Pose(npc),angles,
                options=options.Select(o=>o.Child("transform").Int("panelId")),
                shapes=c.Child("Face").Child("shapes"),pen=c.Child("RedPen").Int("active")!=0,
                message=c.Child("CounselorSubtitle").Read("text"),choice=Array.FindIndex(options,o=>touching.Contains(o))+1
            });
        }

        object? GuidanceCall(string id,MethodReference fn,Slot? self,object?[] args){
            var a=args.ElementAtOrDefault(0);
            switch(id){
                case "PromptBarScript.UpdateButtons":Call("PromptBarScript","UpdateButtons",self!);return null;
                case "Color.op_Subtraction":{
                    var result=new Slot();
                    foreach(var channel in new[]{"r","g","b","a"})
                        result[channel]=((Slot)a!).Num(channel)-((Slot)args[1]!).Num(channel);
                    return result;
                }
                case "AudioSource.Play":
                    if(self==OfficeSound){
                        if(self.Read("clip") is Slot clip&&clip.Int("recording")!=0)
                            player.Speak(clip,"counselor",pitch:self.Num("pitch"));
                        else player.Silence("counselor");
                    }
                    self!["time"]=0f;self["isPlaying"]=1;return null;
                case "AudioSource.Stop":
                    if(self==OfficeSound)player.Silence("counselor");
                    self!["isPlaying"]=0;return null;
                case "Input.GetMouseButtonDown":return I(clickedChoice!=null);
                case "Input.get_mousePosition":return Vec(0,0,0);
                case "Camera.ScreenPointToRay":return new Slot();
                case "Physics.Raycast" when clickedChoice!=null&&args.Length==3:{
                    var hit=new Slot{{"collider",clickedChoice.Read("MyCollider")}};
                    if(args[1] is LocalAddress addr)addr.Values[addr.Index]=hit;
                    else if(args[1] is Slot info)info["collider"]=hit["collider"];
                    return 1;
                }
                case "GamePad.SetVibration":case "CameraEffectsScript.UpdateDOF":
                case "Physics.SyncTransforms":return null;
            }
            return SparCall(id,fn,self,args);
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolCounselor(string buttons,float dt,int clicked)
        =>live!.SchoolCounselor(buttons,dt,clicked);
}
