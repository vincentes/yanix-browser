using Microsoft.JSInterop;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    ArcadeRuntime? portableRadio;
    Slot RadioControl=>Node(0,SoundData.GetProperty("radio").GetProperty("key").GetInt64());

    void PrepareRadio()
    {
        if(nav==null)return;
        var prior=(arcade,delta,fuel,inHearing);
        try{
            inHearing=true;delta=0;fuel=800000;
            arcade=portableRadio=new ArcadeRuntime(this,SoundData);
            portableRadio.InitRadio();
            portableRadio.InitRummage();
            arcade=bench=new ArcadeRuntime(this,data.GetProperty("bench"));
            bench.InitBench();
        }finally{(arcade,delta,fuel,inHearing)=prior;}
    }
    void TickRadio(float dt)
    {
        if(portableRadio==null||!portableRadio.SameCampus())return;
        var radio=RadioControl;
        if(radio.Int("On")!=0){
            radio["playTime"]=radio.Num("playTime")+dt;
            if(radio.Read("Victim") is Slot actor){
                if(actor.Int("TurnOffRadio")!=0&&actor.Read("Radio")==radio&&
                   (actor.Int("WitnessedMurder")!=0||actor.Int("WitnessedCorpse")!=0||
                    actor.Int("Fleeing")!=0||actor.Int("Dying")!=0||actor.Int("Attacked")!=0)){
                    // ForgetRadio normally resumes the schedule. A witness has
                    // already committed to a different routine and destination.
                    var routine=actor.Int("Routine");
                    Run("StudentScript","ForgetRadio",actor);
                    actor["Routine"]=routine;
                }
                if(actor.Int("TurnOffRadio")==0||actor.Read("Radio")!=radio)radio["Victim"]=null;
            }
        }else radio["playTime"]=0f;
        if(radio.Int("On")!=0||radio.Num("CooldownTimer")>0)Run("RadioScript","Update",radio);
    }
    void ReleasePortable()
    {
        var prior=(arcade,fuel,inHearing);
        try{
            inHearing=true;fuel=800000;arcade=portableRadio;
            var body=root.Child("transform");
            portableRadio!.DropRadio(At(body),Angle(body));
        }finally{(arcade,fuel,inHearing)=prior;}
    }

    public string SchoolRadio(string buttons,float dt,float x,float y,float z,float yaw)
    {
        if(scene!="SchoolScene"||arcade!=null||portableRadio==null||!portableRadio.SameCampus())return "null";
        var prior=(delta,fuel,scale,key,horizontal,vertical,inHearing);
        try{
            inHearing=true;arcade=portableRadio;delta=Math.Clamp(dt,0,.1f);fuel=800000;scale=1;
            return portableRadio.RadioFrame(buttons,new(x,y,z),yaw);
        }finally{arcade=null;(delta,fuel,scale,key,horizontal,vertical,inHearing)=prior;}
    }

    sealed partial class ArcadeRuntime
    {
        Slot radio=null!,receiver=null!;
        Slot RadioPrompt=>radio.Child("Prompt");
        bool HoldingRadio=>root.Read("PickUp")==receiver;

        public void InitRadio(){
            campusPlayer=root;
            var info=metadata.GetProperty("radio");
            radio=Local(info.GetProperty("key").GetInt32());
            receiver=Local(info.GetProperty("item").GetInt32());
            if(radio.Int("setup")!=0){FindPromptInput();return;}
            var go=radio.Child("m_GameObject");
            var t=Local(info.GetProperty("tid").GetInt32());
            t["gameObject"]=radio["gameObject"]=receiver["gameObject"]=go;
            go["transform"]=receiver["transform"]=radio["transform"]=t;
            go["active"]=1;
            go["RadioScript"]=radio;
            go["PickUpScript"]=receiver;
            go["Collider"]=receiver.Child("MyCollider");
            go["Rigidbody"]=receiver.Child("MyRigidbody");
            go["Renderer"]=radio.Child("MyRenderer");
            go.Child("MeshFilter");
            go.Child("Renderer").Child("material")["mainTexture"]=radio.Read("OffTexture");
            var at=info.GetProperty("at");
            t["position"]=Position(at);t["rotation"]=Rotation(at[3].GetSingle());FromCampus(t);
            SetupActivityPrompt(RadioPrompt,info.GetProperty("prompt"));
            RadioPrompt["enabled"]=RadioPrompt["InView"]=1;
            RadioPrompt["DistanceSqr"]=999f;
            radio.Child("RadioNotes")["active"]=0;
            Call("PickUpScript","Start",receiver);
            radio["setup"]=1;
        }
        public void DropRadio(Vector3 pos,float yaw){
            if(!HoldingRadio)return;
            Call("PickUpScript","Drop",receiver);
            if(HoldingRadio)return;
            var target=pos+new Vector3(MathF.Sin(yaw),0,MathF.Cos(yaw))*.6f;
            var t=radio.Child("transform");
            t["position"]=Point(player.nav!.Ground(target));t["rotation"]=Rotation(yaw);
            FromCampus(t);
            RadioPrompt["enabled"]=1;
        }
        public string RadioFrame(string buttons,Vector3 pos,float yaw){
            var spot=radio.Child("transform");
            var p=RadioPrompt;
            var body=root.Child("transform");
            body["position"]=Point(pos);body["rotation"]=Rotation(yaw);
            FromCampus(body);
            if(buttons=="Drop")DropRadio(pos,yaw);
            var at=At(spot);
            bool hidden=receiver.Int("InsideBookbag")!=0;
            bool allowed=!hidden&&!HoldingRadio&&radio.Num("CooldownTimer")<=0&&ActionAllowed(p,at,pos);
            int index=buttons=="Y"?3:0;
            foreach(var id in new[]{0,3})
                if(!allowed||buttons!="ABXY"[id].ToString())WaterMeter(p,id)["fillAmount"]=1f;
            if(allowed&&buttons is "A" or "Y"){
                HoldAction(p,buttons,pos,yaw);
                if(WaterMeter(p,index).Num("fillAmount")<=0){
                    if(index==3)Call("PickUpScript","LateUpdate",receiver);
                    else Call("RadioScript","Update",radio);
                    WaterMeter(p,index)["fillAmount"]=1f;
                    allowed=false;
                }
            }
            if(HoldingRadio)Call("PickUpScript","LateUpdate",receiver);
            object Choice(int n)=>new{
                key=n==3?"R":"E",button=n==3?"Y":"",
                label=((Slot)p.ArrayOf("Label")[n]!).Read("text")?.ToString()?.Trim(),
                at=new[]{at.X,at.Y+Convert.ToSingle(p.ArrayOf("OffsetY")[n]),at.Z},
                held=WaterMeter(p,n).Num("fillAmount")
            };
            return JsonSerializer.Serialize(new{
                available=allowed,hidden,carrying=HoldingRadio,on=radio.Int("On")!=0,
                giggle=root.Num("AnnoyingGiggleTimer"),time=radio.Num("playTime"),listener=(radio.Read("Victim") as Slot)?.Int("StudentID")??0,
                pose=HoldingRadio?LocalPose(spot):CabinetPose(spot),choices=allowed?new[]{Choice(0),Choice(3)}:null
            });
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolRadio(string buttons,float dt,float x,float y,float z,float yaw)
        =>live!.SchoolRadio(buttons,dt,x,y,z,yaw);
}
