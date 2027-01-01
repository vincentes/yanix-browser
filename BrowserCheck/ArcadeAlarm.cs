using Microsoft.JSInterop;
using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    ArcadeRuntime? roofAlarm;

    void AdvanceRoofAlarm(float dt)
    {
        if(roofAlarm==null||!roofAlarm.SameCampus()||!roofAlarm.AlarmRaised||dt<=0||arcade!=null)return;
        var prior=(delta,fuel,scale);
        try{
            arcade=roofAlarm;delta=dt;fuel=1800000;scale=1;
            roofAlarm.UpdateAlarmWitness();
        }finally{arcade=null;(delta,fuel,scale)=prior;}
    }

    public string SchoolAlarm(string buttons,float dt,float x,float y,float z,float yaw)
    {
        if(scene!="SchoolScene"||arcade!=null||manager.Int("Eighties")!=0||manager.Int("MissionMode")!=0)return "null";
        var evt=manager.Child("OsanaThursdayAfterClassEvent");
        if(evt.Read("Rival") is not Slot)return "null";
        if(roofAlarm==null||!roofAlarm.SameCampus()){
            if(evt.Int("enabled")==0||evt.Int("Phase") is <5 or >7)return "null";
            roofAlarm=new ArcadeRuntime(this,data.GetProperty("roofAlarm"));
        }
        var prior=(delta,fuel,scale,key,horizontal,vertical);
        try{
            arcade=roofAlarm;delta=Math.Clamp(dt,0,.1f);fuel=3000000;scale=1;
            return roofAlarm.AlarmFrame(buttons,new(x,y,z),yaw);
        }finally{arcade=null;(delta,fuel,scale,key,horizontal,vertical)=prior;}
    }

    sealed partial class ArcadeRuntime
    {
        Slot RoofEvent=>player.manager.Child("OsanaThursdayAfterClassEvent");
        Slot Sleepy=>RoofEvent.Child("Rival");
        Slot PhoneGame=>RoofEvent.Child("PhoneMinigame");
        Slot PhonePrompt=>PhoneGame.Child("Prompt");
        Slot PhoneBody=>Sleepy.Child("SmartPhone").Child("transform");
        Slot GameCamera=>root.Child("MainCamera").Child("transform");
        public bool AlarmRaised{get;private set;}

        void SetupActivityPrompt(Slot prompt,JsonElement fields)
        {
            FindPromptInput();
            foreach(var prop in fields.EnumerateObject())prompt[prop.Name]=player.Decode(prop.Value);
            prompt["Yandere"]=root;
            prompt["Circle"]=new Slot[]{new(),new(),new(),new()};
            prompt["Label"]=new Slot[]{new(),new(),new(),new()};
            prompt["AcceptingInput"]=new object[]{1,1,1,1};
            for(int i=0;i<4;i++){
                ((Slot)prompt.ArrayOf("Circle")[i]!)["fillAmount"]=1f;
                ((Slot)prompt.ArrayOf("Label")[i]!)["text"]=prompt.ArrayOf("Text")[i];
            }
        }

        static Slot ActionMeter(Slot prompt)=>(Slot)prompt.ArrayOf("Circle")[0]!;
        static string ActionLabel(Slot prompt)=>((Slot)prompt.ArrayOf("Label")[0]!).Read("text")?.ToString()?.Trim()??"";
        bool ActionAllowed(Slot prompt,Vector3 at,Vector3 pos)
        {
            if(root.Int("CanMove")==0||root.Int("Aiming")!=0||root.Int("Attacking")!=0||
               root.Int("Chased")!=0||root.Int("Chasers")!=0||prompt.Int("enabled")==0)return false;
            var d=at-pos;
            float reach=prompt.Num("MinimumDistance");
            return MathF.Abs(d.Y)<1.5f&&d.X*d.X+d.Z*d.Z<reach*reach;
        }
        bool HoldAction(Slot prompt,string buttons,Vector3 pos,float yaw)
        {
            var body=root.Child("transform");
            body["position"]=Point(pos);body["rotation"]=Rotation(yaw);
            FromCampus(body);
            root.Child("MyController")["transform"]=body;
            var old=root.Read("NearestPrompt");
            root["NearestPrompt"]=prompt;
            Input(buttons);
            try{Segment(promptFrame,prompt,holdFrom,holdUntil);}
            finally{root["NearestPrompt"]=old;}
            return ActionMeter(prompt).Num("fillAmount")<=0;
        }

        void SetupAlarm()
        {
            campusPlayer=root;
            SetupActivityPrompt(PhonePrompt,metadata.GetProperty("prompt"));
            player.PreparePickpocket(keyGame);
            var go=PhoneGame.Child("m_GameObject");
            PhoneGame["gameObject"]=go;go["active"]=1;
            // Event scripts on the campus store world-space positions and Euler
            // angles. The activity camera also needs the roll of the handset.
            var t=PhoneBody;
            if(t.Read("position") is Slot position)
                CampusTransform(t,null,position,Quat(Angles(t.Child("eulerAngles"))));
            else if(t.Read("localRotation")==null)FromCampus(t);
        }

        void CatchSabotage()
        {
            var rival=Sleepy;
            var t=rival.Child("transform");
            var pose=ToCampus(t);
            if(!player.people.TryGetValue(rival.Int("StudentID"),out var resident))return;
            resident.Position=Matrix(t).Translation;resident.Yaw=pose[3];
            rival["CameraEffects"]=cameraEffects;
            rival["Clock"]=Item("ClockScript");
            rival["Paranoia"]=2f-Convert.ToSingle(Call("SchoolGlobals","get_SchoolAtmosphere",null));
            Call("StudentScript","BecomeAlarmed",rival);
            AlarmRaised=rival.Int("Alarmed")!=0;
            resident.Paused=AlarmRaised;
        }

        public void UpdateAlarmWitness()
        {
            var rival=Sleepy;
            if(!player.people.TryGetValue(rival.Int("StudentID"),out var resident)){AlarmRaised=false;return;}
            FromCampus(root.Child("transform"));
            FromCampus(resident.Transform);
            if(!player.observing&&root.Num("TheftTimer")>0){
                var theft=movement.Body.Instructions.First(i=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference{Name:"TheftTimer"});
                Segment(movement,root,theft.Previous,(Instruction)theft.Next.Next.Operand);
            }
            if(!player.observing||rival.Int("Talking")!=0){
                bool awaiting=rival.Int("Reacted")==0;
                Call("StudentScript","UpdateAlarmed",rival);
                if(awaiting&&rival.Int("Reacted")!=0&&player.dialogueSubtitle.Num("Timer")>0)
                    player.dialogueSubtitle["Timed"]=1;
                resident.Yaw=ToCampus(resident.Transform)[3];
            }
            Call("CameraEffectsScript","Update",cameraEffects);
            if(rival.Int("Alarmed")==0){
                AlarmRaised=false;resident.Paused=false;
                player.Destination(resident);
            }
        }

        public string AlarmFrame(string buttons,Vector3 pos,float yaw)
        {
            if(campusPlayer==null)SetupAlarm();
            bool active=PhoneGame.Int("Tampering")!=0;
            var at=V(Position(metadata.GetProperty("at")));
            bool visible=RoofEvent.Int("enabled")!=0&&RoofEvent.Int("Phase") is >=5 and <=7;
            bool available=visible&&!active&&RoofEvent.Int("Phase")==6&&RoofEvent.Int("Sabotaged")==0&&
                ActionAllowed(PhonePrompt,at,pos);
            if(!active){
                if(!available)ActionMeter(PhonePrompt)["fillAmount"]=1f;
                else if(HoldAction(PhonePrompt,buttons,pos,yaw)){
                    FromCampus(GameCamera);FromCampus(Sleepy.Child("transform"));
                    keyGame["Success"]=keyGame["Failure"]=0;
                    Call("PhoneMinigameScript","Update",PhoneGame);
                    ActionMeter(PhonePrompt)["fillAmount"]=1f;
                    active=PhoneGame.Int("Tampering")!=0;
                }
            }else{
                time+=player.delta;
                if(held.Count>0)Input("");
                Input(buttons);
                player.TickPickpocket(keyGame,player.key,player.delta);
                Call("PhoneMinigameScript","Update",PhoneGame);
                if(PhoneGame.Int("Tampering")==0){
                    if(Sleepy.Num("Alarm")>=100)CatchSabotage();
                    keyGame["Sabotage"]=keyGame["Failure"]=keyGame["Success"]=0;
                }
            }
            bool playing=PhoneGame.Int("Tampering")!=0;
            return JsonSerializer.Serialize(new{
                active=playing,available=available&&!playing,visible=visible&&RoofEvent.Int("enabled")!=0,
                at=metadata.GetProperty("at"),label=ActionLabel(PhonePrompt),held=ActionMeter(PhonePrompt).Num("fillAmount"),
                camera=playing?CabinetPose(GameCamera):null,fov=metadata.GetProperty("fov"),near=metadata.GetProperty("near"),
                phone=CabinetPose(PhoneBody),off=Sleepy.Child("SmartPhoneScreen").Child("material").Read("mainTexture")==PhoneGame.Read("AlarmOff"),
                position=active?ToCampus(root.Child("transform")):null,success=RoofEvent.Int("Sabotaged")!=0,alarm=AlarmRaised
            });
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolAlarm(string buttons,float dt,float x,float y,float z,float yaw)=>
        live!.SchoolAlarm(buttons,dt,x,y,z,yaw);
}
