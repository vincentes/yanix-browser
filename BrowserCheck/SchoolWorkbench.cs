using Microsoft.JSInterop;
using Mono.Cecil;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    ArcadeRuntime? bench;
    void ReleaseBundle(){
        var prior=(arcade,fuel);
        try{
            fuel=800000;arcade=bench;
            var body=root.Child("transform");
            bench!.DropBundle(At(body),Angle(body));
        }finally{(arcade,fuel)=prior;}
    }

    public string SchoolWorkbench(string buttons,float dt,float[] pose,float[] hits)
    {
        if(scene!="SchoolScene"||arcade!=null||bench==null||!bench.SameCampus())return "null";
        var prior=(delta,fuel,scale,key,horizontal,vertical);
        try{
            arcade=bench;delta=Math.Clamp(dt,0,.1f);fuel=1000000;scale=1;
            return bench.BenchFrame(buttons,pose,hits);
        }finally{arcade=null;(delta,fuel,scale,key,horizontal,vertical)=prior;}
    }

    sealed partial class ArcadeRuntime
    {
        readonly List<Slot> desks=[];
        Slot workbench=null!;
        ItemHint? benchPickup;
        string? BenchSupply()=>workbench.Int("Chemistry")!=0?workbench.Int("OutcomeID") switch{
            1=>"Emetic",2=>"Headache",3=>"Sedative",4=>"Lethal",_=>null
        }:workbench.Int("OutcomeID")==2?"Lockpick":null;
        Slot BenchPrompt=>workbench.Child("Prompt");
        Slot? Bundle=>desks[0].Read("bundle") as Slot;
        bool PortableSmoke=>Distraction?.Int("SmokeBomb")==1&&HasBundle;
        int ProductIndex=>Bundle?.Read("product") is int type?type:16;
        JsonElement Supply(int index)=>metadata.GetProperty("supplies").GetProperty(index.ToString());
        Slot? Distraction=>Bundle?.Child("PickUpScript");
        bool HasBundle=>Distraction!=null&&root.Read("PickUp")==Distraction;

        public void InitBench(){
            campusPlayer=root;
            foreach(var info in metadata.GetProperty("benches").EnumerateArray())PrepareDesk(info);
            PrepareArc();
            workbench=desks[0];
        }
        void PrepareDesk(JsonElement info){
            workbench=Local(info.GetProperty("key").GetInt32());
            desks.Add(workbench);
            SetupActivityPrompt(BenchPrompt,info.GetProperty("prompt"));
            if(workbench.Int("setup")!=0)return;
            var go=workbench.Child("m_GameObject");
            var t=Local(info.GetProperty("tid").GetInt32());
            t["gameObject"]=workbench["gameObject"]=go;
            go["transform"]=workbench["transform"]=t;
            go["active"]=1;
            go["WorkbenchScript"]=workbench;
            var at=info.GetProperty("at");
            t["position"]=Position(at);t["rotation"]=Rotation(at[3].GetSingle());FromCampus(t);
            BenchPrompt["enabled"]=BenchPrompt["InView"]=1;
            workbench["Inventory"]=player.inventory;
            workbench.Child("ConfirmationWindow")["active"]=0;
            workbench.Child("OutcomeCamera")["active"]=0;
            workbench.Child("Darkness")["alpha"]=0f;
            foreach(var product in workbench.ArrayOf("OutcomeModel").OfType<Slot>()){
                product["active"]=0;FromCampus(product.Child("transform"));
            }
            root.Child("PauseScreen").Child("FavorMenu").Child("DropsMenu")["InfoChanWindow"]=Item("InfoChanWindowScript");
            Call("WorkbenchScript","Start",workbench);
            workbench["setup"]=1;
        }

        Slot NewBundle(int index,Slot pos,Slot rot){
            var pack=Supply(index).GetProperty("pack");
            var go=LoadNodes(pack,true);
            go["product"]=index;
            desks[0]["bundle"]=go;
            var t=go.Child("transform");
            t["localPosition"]=pos;t["localRotation"]=rot;
            ToCampus(t);
            var item=go.Child("PickUpScript");
            var p=go.Child("PromptScript");
            var fields=pack[0].GetProperty("records").GetProperty(p.Int("componentId").ToString());
            SetupActivityPrompt(p,fields);
            p["PauseScreen"]=root.Child("PauseScreen");
            p["enabled"]=p["InView"]=1;
            p["DistanceSqr"]=999f;
            p["Button"]=Enumerable.Range(0,4).Select(i=>new Slot()).ToArray();
            ((Slot)p.ArrayOf("Button")[0]!).Child("gameObject").Child("PromptSwapScript");
            item["Prompt"]=p;
            Call("PickUpScript","Start",item);
            if(go.Read("MatchboxScript") is Slot box)Call("MatchboxScript","Start",box);
            return go;
        }

        public void DropBundle(Vector3 pos,float yaw){
            if(!HasBundle)return;
            if(AimingBundle)ResetAim();
            Call("PickUpScript","Drop",Distraction!);
            if(HasBundle)return;
            var target=player.release?.Front<.66666f?pos:player.DropLanding(pos,new Vector3(MathF.Sin(yaw),0,MathF.Cos(yaw))*.6f);
            var t=Bundle!.Child("transform");
            t["position"]=Point(target);t["rotation"]=Rotation(yaw);FromCampus(t);
            Bundle.Child("PromptScript")["enabled"]=1;
            SettleBundle(target);
        }

        void SettleBundle(Vector3? landing=null){
            if(Bundle is not Slot go||HasBundle)return;
            var t=go.Child("transform");
            var at=landing??At(t);
            if(!landing.HasValue)at.Y=player.nav!.FloorBelow(at)??at.Y;
            var c=go.Child("Collider");
            at.Y+=(c.Read("m_Size") is Slot size?size.Num("y")*.5f:c.Num("m_Radius"))-c.Child("m_Center").Num("y");
            t["position"]=Point(at);FromCampus(t);
            go.Child("Rigidbody")["isKinematic"]=1;
        }

        public string BenchFrame(string buttons,float[] pose,float[] hits){
            time+=player.delta;
            var pos=new Vector3(pose[0],pose[1],pose[2]);
            float yaw=pose[3];
            bool open=workbench.Int("Show")!=0;
            if(!open)workbench=desks.MinBy(d=>Vector3.DistanceSquared(pos,At(d.Child("transform"))))!;
            var body=root.Child("transform");
            var prompt=BenchPrompt;
            var at=At(workbench.Child("transform"));
            if(open){
                // The workbench receives individual menu presses. Two taps
                // on adjacent render frames have a release between them.
                if(buttons.Length>0&&held.Count>0)Input("");
                Input(buttons);
                foreach(var direction in new[]{"Up","Down"})
                    workbench.Child("InputManager")["Tapped"+direction]=I(held.Contains(direction)&&!previous.Contains(direction));
                player.scale=.0001f;
                // The preview can be declined or fail a grade check. Only a
                // change in the actual inventory earns a hint on exit.
                string? supply=BenchSupply();
                string? field=supply switch{null=>null,"Lockpick"=>"LockPicks",_=>supply+"Poisons"};
                int before=field==null?0:player.inventory.Int(field);
                Call("WorkbenchScript","Update",workbench);
                if(field!=null&&player.inventory.Int(field)>before)
                    benchPickup=supply=="Lockpick"?new("Lockpick","Unlock the katana display"):
                        new(supply+" poison","Use at a lunch bag");
            }else{
                body["position"]=Point(pos);body["rotation"]=Rotation(yaw);FromCampus(body);
                bool pack=Bundle is Slot go&&Live(go)&&!HasBundle;
                if(pack){
                    var target=At(Bundle!.Child("transform"));
                    if(ActionAllowed(Bundle.Child("PromptScript"),target,pos)){
                        prompt=Bundle.Child("PromptScript");at=target;
                    }
                }
                int n=prompt==BenchPrompt?0:3;
                bool can=!AimingBundle&&ActionAllowed(prompt,at,pos)&&!Truth(prompt.ArrayOf("HideButton")[n]);
                if(buttons=="Drop")DropBundle(pos,yaw);
                if(PortableSmoke){
                    var handle=Bundle!.Child("PromptScript");
                    if(buttons=="A"&&root.Int("CanMove")!=0)HoldAction(handle,buttons,pos,yaw);
                    else ActionMeter(handle)["fillAmount"]=1f;
                }else if(can&&buttons==(n==0?"A":"Y")){
                    HoldAction(prompt,buttons,pos,yaw);
                    if(WaterMeter(prompt,n).Num("fillAmount")<=0){
                        if(n==3)Call("PickUpScript","LateUpdate",Distraction!);
                        else{
                            FromCampus(GameCamera);
                            Call("WorkbenchScript","Update",workbench);
                        }
                        WaterMeter(prompt,n)["fillAmount"]=1f;
                        can=false;
                    }
                }else{
                    WaterMeter(prompt,n)["fillAmount"]=1f;
                    Input(buttons);
                }
                if(HasBundle)Call("PickUpScript","LateUpdate",Distraction!);
            }
            bool show=workbench.Int("Show")!=0;
            if(show||open){
                if(!open)benchPickup=null;
                Call("PromptBarScript","Update",player.controls);
                var product=(Slot)workbench.ArrayOf("OutcomeModel")[workbench.Int("OutcomeID")]!;
                if(!show)SettleBundle();
                return JsonSerializer.Serialize(new{
                    pickup=show||HasBundle?null:benchPickup,
                    show,selection=workbench.Int("Selection"),confirm=workbench.Child("ConfirmationWindow").Int("active")!=0,
                    camera=CabinetPose(GameCamera),position=ToCampus(body),outcome=workbench.Int("OutcomeID"),
                    result=product.Int("active")!=0?LocalPose(product.Child("transform")):null,
                    darkness=workbench.Child("Darkness").Num("alpha"),size=product.Child("transform").Child("localScale").Num("x"),
                    station=workbench.Int("Chemistry"),
                    models=desks.SelectMany(d=>d.ArrayOf("MaterialModel").Select(v=>d==workbench&&v is Slot model&&model.Int("active")!=0))
                });
            }
            var impact=StepBundle(pose,hits);
            bool carrying=HasBundle;
            int index=prompt==BenchPrompt?0:3;
            bool available=!AimingBundle&&ActionAllowed(prompt,at,pos)&&(!carrying||prompt==BenchPrompt)&&!Truth(prompt.ArrayOf("HideButton")[index]);
            at.Y+=Convert.ToSingle(prompt.ArrayOf("OffsetY")[index]);
            var t=Bundle?.Child("transform");
            return JsonSerializer.Serialize(new{
                show,available,carrying,product=ProductIndex,left=Distraction?.Int("LeftHand")==1,
                smoke=PortableSmoke,clouds=player.CloudView(),
                label=((Slot)prompt.ArrayOf("Label")[index]!).Read("text")?.ToString()?.Trim(),
                at=new[]{at.X,at.Y,at.Z},held=WaterMeter(prompt,index).Num("fillAmount"),button=index,
                pose=t==null?null:carrying?LocalPose(t):Live(Bundle!)?CabinetPose(t):null,
                ammo=(Bundle?.Read("MatchboxScript") as Slot)?.Int("Ammo")??0,impact
            });
        }

        object? BenchCall(string id,MethodReference fn,Slot? self,object?[] args)
        {
            if(id=="Object.Instantiate"&&args.Length==3&&args[0] is Slot prefab){
                int index=Array.IndexOf(Item("InfoChanWindowScript").ArrayOf("Drops"),prefab);
                if(index is 0 or 13 or 14 or 16)return NewBundle(index,(Slot)args[1]!, (Slot)args[2]!);
                if(prefab==Distraction?.Read("SmokeCloud")||flying.Any(p=>p.Game.Child("MatchScript").Read("GasCloud")==prefab)){
                    foreach(var entry in metadata.GetProperty("clouds").EnumerateObject()){
                        int idCloud=int.Parse(entry.Name);
                        if(player.Node(library,idCloud)==prefab)return player.CreateCloud(idCloud,(Slot)args[1]!);
                    }
                }
            }
            if(id=="PromptBarScript.UpdateButtons"){Call("PromptBarScript","UpdateButtons",self!);return null;}
            if(id=="PromptSwapScript.UpdateSpriteType")return null;
            var bound=ArcCall(id,fn,self,args);
            return bound!=unbound?bound:WaterCall(id,fn,self,args);
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolWorkbench(string buttons,float dt,float[] pose,float[] hits)
        =>live!.SchoolWorkbench(buttons,dt,pose,hits);
}
