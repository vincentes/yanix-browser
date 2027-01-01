using Microsoft.JSInterop;
using Mono.Cecil;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public string SchoolCake(string buttons,float dt,float x,float y,float z,float yaw,bool visible)
    {
        if(scene!="SchoolScene"||arcade!=null||cake==null||!cake.SameCampus())return "null";
        var prior=(delta,fuel,scale,key,horizontal,vertical,checkingSight);
        try{
            arcade=cake;delta=Math.Clamp(dt,0,.1f);fuel=2000000;scale=1;
            return cake.CakeFrame(buttons,new(x,y,z),yaw,visible);
        }finally{arcade=null;(delta,fuel,scale,key,horizontal,vertical,checkingSight)=prior;}
    }

    sealed partial class ArcadeRuntime
    {
        Slot Cream=>player.icing;
        Slot Decoration=>player.sculpture;
        Slot CakePrompt=>Cream.Child("Prompt");
        Slot Holder=>Cream.Child("DollopParent");
        Slot Cursor=>Cream.Child("Reticle");
        bool Editing=>Cream.Child("m_GameObject").Int("active")!=0;
        bool Posting=>Decoration.Int("Animate")!=0&&Decoration.Int("enabled")!=0;

        public void SetUpCake(bool restoring)
        {
            campusPlayer=root;
            if(restoring&&Holder.ContainsKey("dollops")){
                FindPromptInput();
                return;
            }
            SetupActivityPrompt(CakePrompt,metadata.GetProperty("prompt"));
            foreach(var item in new[]{Cream,Decoration}){
                var go=item.Child("m_GameObject");
                item["gameObject"]=go;
                item["transform"]=go.Child("transform");
            }
            var t=Cream.Child("transform");
            CampusTransform(t,null,metadata.GetProperty("game"));
            CampusTransform(Cursor,t,metadata.GetProperty("cursor"));
            CampusTransform(Holder,t,metadata.GetProperty("holder"));
            Holder["dollops"]=Array.Empty<object?>();
            Call("ModernRivalSabotageScript","Start",Decoration);
        }
        readonly Dictionary<Slot,Slot> cakeHands=[];
        object[] CakeActors()
        {
            var cast=new List<object>(2);
            foreach(int id in new[]{player.manager.Int("RivalID"),1}){
                if(!player.people.TryGetValue(id,out var member)||member.Script.Int("InEvent")==0||member.Pose!=20)continue;
                var actor=member.Script;
                var anim=actor.Child("CharacterAnimation");
                if(anim.Read("clip") is not string name)continue;
                var state=anim.Child(name);
                float age=state.Num("time");
                int role=actor.Int("Male")+1;
                var record=metadata.GetProperty("actors")[role];
                if(!cakeHands.TryGetValue(actor,out var hand)){
                    BindCampusMotion(actor,record,true);
                    animations.Remove(anim);
                    state["time"]=age;
                    hand=actor.Child("phoneAnchor");cakeHands.Add(actor,hand);
                }
                if(!campusTracks.TryGetValue(state,out var samples))continue;
                float[]? phone=null;
                if(actor.Child("SmartPhone").Int("active")!=0){
                    FromCampus(member.Transform);
                    foreach(var track in samples)track.Sample(age);
                    var prop=actor.Child("SmartPhone").Child("transform");
                    var grip=new Slot();
                    CampusTransform(grip,hand,record.GetProperty("phone"));
                    if(prop.Read("localEulerAngles") is Slot angles&&prop.Read("localPosition") is Slot at){
                        grip["localPosition"]=at;grip["localRotation"]=Quat(Angles(angles));
                    }
                    phone=CabinetPose(grip);
                }
                cast.Add(new{id,role,clip=name,age,phone});
            }
            return cast.ToArray();
        }
        void InitCakePhoto()
        {
            FromCampus(root.Child("transform"));
            var actor=metadata.GetProperty("actors")[0];
            if(!animations.Contains(root.Child("CharacterAnimation")))BindCampusMotion(root,actor,true);
            var handset=root.Child("Phone");
            handset.Child("Renderer").Child("material");
            var rival=(Slot)player.manager.ArrayOf("Students")[player.manager.Int("RivalID")]!;
            rival.Child("SmartPhone").Child("Renderer").Child("material");
            CampusTransform(handset.Child("transform"),root.Child("phoneAnchor"),actor.GetProperty("phone"));
            root.Child("MyController")["enabled"]=1;
        }
        void CheckWitnesses(Vector3 pos,bool visible)
        {
            player.checkingSight=true;
            player.manager["YandereVisible"]=I(visible);
            foreach(var member in player.order)
                member.Script["DistanceToPlayer"]=member.Finished?float.MaxValue:Vector3.Distance(member.Position,pos);
        }

        object? CakeCall(string id,MethodReference fn,Slot? self,object?[] args)
        {
            if(id=="Object.Instantiate"&&args[0]==Cream.Read("Dollop")){
                var go=new Slot{{"active",1}};
                var t=go.Child("transform");t["gameObject"]=go;
                CampusTransform(t,null,(Slot)args[1]!,Quat(Quaternion.Identity));
                Holder["dollops"]=Holder.ArrayOf("dollops").Append(t).ToArray();
                return go;
            }
            return SparCall(id,fn,self,args);
        }

        public string CakeFrame(string buttons,Vector3 pos,float yaw,bool visible)
        {
            var at=V(Position(metadata.GetProperty("at")));
            var cake=player.cakeMorning.Child("ObjectToActivate");
            if(cake.Int("active")==0)return "null";
            bool decorated=Decoration.Child("m_GameObject").Int("active")!=0;
            bool active=Editing||Posting;
            bool available=decorated&&!active&&Decoration.Int("enabled")!=0&&ActionAllowed(CakePrompt,at,pos);
            if(!active){
                if(!available)ActionMeter(CakePrompt)["fillAmount"]=1f;
                else if(HoldAction(CakePrompt,buttons,pos,yaw)){
                    CheckWitnesses(pos,visible);
                    int phase=Decoration.Int("Phase");
                    if(phase==1)FromCampus(GameCamera);
                    if(phase==2&&player.inventory.Int("RivalPhone")!=0)InitCakePhoto();
                    Call("ModernRivalSabotageScript","Update",Decoration);
                }
            }else{
                time+=player.delta;
                Input(buttons);
                if(Editing)Call("VandalizeCakeMinigameScript","Update",Cream);
                else{
                    AdvanceMotion();SampleJoints();
                    Call("ModernRivalSabotageScript","Update",Decoration);
                }
            }
            bool playing=Editing||Posting;
            if(playing!=active)player.SettlePromptBar();
            var anim=root.Child("CharacterAnimation");
            var clip=anim.Read("clip") as string;
            return JsonSerializer.Serialize(new{
                cast=CakeActors(),active=playing,available=available&&!playing&&Decoration.Int("enabled")!=0,visible=true,decorated,
                phase=Decoration.Int("Phase"),at=metadata.GetProperty("at"),label=ActionLabel(CakePrompt),
                held=ActionMeter(CakePrompt).Num("fillAmount"),fov=metadata.GetProperty("fov"),near=metadata.GetProperty("near"),
                position=active||playing?ToCampus(root.Child("transform")):null,
                camera=Editing?CabinetPose(GameCamera):null,cursor=Editing?CabinetPose(Cursor):null,
                holder=CabinetPose(Holder),size=Holder.Child("localScale").Num("x"),
                drops=Holder.ArrayOf("dollops").OfType<Slot>().Select(t=>V3(t.Child("localPosition"))),
                photo=Posting?clip:null,time=Posting&&clip!=null?anim.Child(clip).Num("time"):0,
                phone=Posting&&root.Child("Phone").Int("active")!=0?CabinetPose(root.Child("Phone").Child("transform")):null,
                success=Decoration.Int("Sabotaged")!=0
            });
            static float[] V3(Slot p)=>[p.Num("x"),p.Num("y"),p.Num("z")];
        }
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolCake(string buttons,float dt,float x,float y,float z,float yaw,bool visible)=>
        live!.SchoolCake(buttons,dt,x,y,z,yaw,visible);
}
