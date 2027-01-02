using Microsoft.JSInterop;
using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public string SchoolRummage(string buttons,float dt,float x,float y,float z,float yaw)
    {
        if(scene!="SchoolScene"||arcade!=null||portableRadio==null||!portableRadio.SameCampus())return "null";
        var prior=(delta,fuel,scale,key,horizontal,vertical);
        try{
            arcade=portableRadio;delta=Math.Clamp(dt,0,.1f);fuel=1200000;scale=1;
            return portableRadio.RummageFrame(buttons,new(x,y,z),yaw);
        }finally{arcade=null;(delta,fuel,scale,key,horizontal,vertical)=prior;}
    }

    sealed partial class ArcadeRuntime
    {
        Slot facultyDesk=null!,paperGap=null!;
        Slot[] gapPapers=[];
        Instruction rummageFrom=null!,rummageUntil=null!;
        Slot DeskPrompt=>facultyDesk.Child("Prompt");
        Slot GapPrompt=>paperGap.Child("Prompt");

        public void InitRummage(){
            var info=metadata.GetProperty("rummage");
            Slot BindDesk(string name,string kind){
                var row=info.GetProperty(name);
                var controller=Local(row.GetProperty("key").GetInt32());
                if(controller.Int("setup")!=0)return controller;
                var t=Local(row.GetProperty("tid").GetInt32());
                var go=controller.Child("m_GameObject");
                t["gameObject"]=controller["gameObject"]=go;
                go["transform"]=controller["transform"]=t;
                go["active"]=controller["enabled"]=1;
                go[kind]=controller;
                go.Child("AudioSource");
                var at=row.GetProperty("at");
                t["position"]=Position(at);t["rotation"]=Rotation(at[3].GetSingle());FromCampus(t);
                var prompt=controller.Child("Prompt");
                SetupActivityPrompt(prompt,row.GetProperty("prompt"));
                prompt["enabled"]=prompt["InView"]=1;
                prompt["DistanceSqr"]=999f;
                return controller;
            }
            facultyDesk=BindDesk("desk","RummageSpotScript");
            paperGap=BindDesk("gap","DoorGapScript");
            gapPapers=paperGap.ArrayOf("Papers").OfType<Slot>().ToArray();
            var search=movement.Body.Instructions.Single(i=>i.OpCode.Code==Code.Ldfld&&
                i.Operand is FieldReference{Name:"Rummaging"});
            rummageFrom=search.Previous;
            rummageUntil=(Instruction)search.Next.Operand;
            if(facultyDesk.Int("setup")!=0)return;
            var pose=info.GetProperty("target");
            var target=facultyDesk.Child("Target");
            target["position"]=Position(pose);target["rotation"]=Rotation(pose[3].GetSingle());FromCampus(target);
            var parent=info.GetProperty("parent");
            var holder=new Slot{{"position",Position(parent)},{"rotation",Rotation(parent[3].GetSingle())}};
            FromCampus(holder);
            for(int i=0;i<gapPapers.Length;i++){
                var t=gapPapers[i];
                CampusTransform(t,holder,info.GetProperty("poses")[i]);
                var paper=t.Child("gameObject");
                paper["transform"]=t;paper["active"]=1;
            }
            GapPrompt["enabled"]=0;
            Call("RummageSpotScript","Start",facultyDesk);
            Call("DoorGapScript","Start",paperGap);
            facultyDesk["setup"]=paperGap["setup"]=1;
        }

        public string RummageFrame(string buttons,Vector3 pos,float yaw){
            bool hadSheet=player.inventory.Int("AnswerSheet")!=0;
            bool active=root.Int("Rummaging")!=0;
            var body=root.Child("transform");
            var chosen=facultyDesk.Int("Phase")==1||paperGap.Int("Phase")==3?facultyDesk:paperGap;
            var prompt=chosen.Child("Prompt");
            var at=At(chosen.Child("transform"));
            bool allowed=!active&&chosen.Child("gameObject").Int("active")!=0&&ActionAllowed(prompt,at,pos)&&
                (chosen==facultyDesk||player.manager.Int("Eighties")==0);
            if(!allowed||buttons!="A")ActionMeter(prompt)["fillAmount"]=1f;
            else if(HoldAction(prompt,buttons,pos,yaw)&&chosen==paperGap){
                Call("DoorGapScript","Update",paperGap);
                ActionMeter(prompt)["fillAmount"]=1f;
                allowed=false;
            }
            if(paperGap.Int("Phase")==2&&buttons!="A")Call("DoorGapScript","Update",paperGap);
            if(active||chosen==facultyDesk&&allowed&&ActionMeter(prompt).Num("fillAmount")<=0){
                body["position"]=Point(pos);body["rotation"]=Rotation(yaw);FromCampus(body);
                root.Child("MyController")["transform"]=body;
                Call("RummageSpotScript","Update",facultyDesk);
                Segment(movement,root,rummageFrom,rummageUntil);
                allowed=false;
            }
            bool busy=root.Int("Rummaging")!=0;
            ItemHint? pickup=null;
            if(!hadSheet&&player.inventory.Int("AnswerSheet")!=0&&player.manager.Int("Eighties")==0)
                pickup=player.inventory.Int("DuplicateSheet")==0?new("Answer sheet","Take to Info-chan's Room on 3F"):
                    new("Copied answer sheet","Return the original to the Faculty Room");
            at.Y+=Convert.ToSingle(prompt.ArrayOf("OffsetY")[0]);
            return JsonSerializer.Serialize(new{
                pickup,waiting=paperGap.Int("Phase")==2&&GapPrompt.Int("enabled")==0,
                active=busy,available=allowed,held=ActionMeter(prompt).Num("fillAmount"),label=ActionLabel(prompt),
                at=new[]{at.X,at.Y,at.Z},position=active||busy?ToCampus(body):null,
                clip=root.Child("CharacterAnimation").Read("clip"),time=root.Num("RummageTimer")*.5f,
                papers=gapPapers.Select(t=>new{visible=t.Child("gameObject").Int("active")!=0,pose=CabinetPose(t)})
            });
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolRummage(string buttons,float dt,float x,float y,float z,float yaw)
        =>live!.SchoolRummage(buttons,dt,x,y,z,yaw);
}
