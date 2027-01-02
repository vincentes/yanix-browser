using Microsoft.JSInterop;
using System.Text.Json;
using System.Numerics;

sealed partial class Player
{
    public string SchoolRival(string buttons,float dt,float x,float y,float z,float yaw,bool visible)
    {
        if(scene!="SchoolScene"||arcade!=null||schoolVents==null||!schoolVents.SameCampus())return "null";
        var prior=(delta,fuel,scale,key,horizontal,vertical,checkingSight);
        try{
            arcade=schoolVents;delta=Math.Clamp(dt,0,.1f);fuel=2000000;scale=1;
            return schoolVents.RivalFrame(buttons,new(x,y,z),yaw,visible);
        }finally{arcade=null;(delta,fuel,scale,key,horizontal,vertical,checkingSight)=prior;}
    }

    sealed partial class ArcadeRuntime
    {
        sealed record ActionPoint(int Id,string Type,Slot Item,Vector3 At,Slot[] Owners)
        {
            public Slot Prompt=>Item.Child("Prompt");
            public bool Available=>Item.Int("enabled")!=0&&Owners.All(go=>go.Int("active")!=0);
        }
        readonly List<ActionPoint> rivalControls=[];
        Slot? lastRivalMeter;
        Slot ventilation=>Item("VentilationSystemScript");
        bool SelectingRoom=>ventilation.Int("Show")!=0;

        public void SetUpRival(bool restoring,bool ventsOnly,bool includeSale=false)
        {
            campusPlayer=root;
            FindPromptInput();
            var parents=metadata.GetProperty("parents");
            foreach(var row in metadata.GetProperty("controls").EnumerateArray()){
                int key=row.GetProperty("key").GetInt32();
                string type=row.GetProperty("type").GetString()!;
                var obj=Local(key);
                if(ventsOnly&&type!="VentilationSystemScript"&&
                   !(includeSale&&type=="ModernRivalSabotageScript"&&obj.Int("ID") is 1 or 6))continue;
                var at=row.GetProperty("at");
                var owners=new List<Slot>();
                int owner=row.GetProperty("owner").GetInt32();
                do{
                    owners.Add(Local(owner));
                    if(!parents.TryGetProperty(owner.ToString(),out var parent))break;
                    owner=parent.GetInt32();
                }while(owner!=0);
                var point=new ActionPoint(key,type,obj,V(Position(at)),owners.ToArray());
                rivalControls.Add(point);
                if(restoring)continue;
                var t=Local(row.GetProperty("tid").GetInt32());
                var go=owners[0];
                t["gameObject"]=obj["gameObject"]=go;
                go["transform"]=obj["transform"]=t;
                go[type]=obj;
                t["position"]=Position(at);t["rotation"]=Rotation(at[3].GetSingle());
                FromCampus(t);
                if(includeSale&&type=="ModernRivalSabotageScript")
                    foreach(var part in owners)if(!part.ContainsKey("active"))part["active"]=1;
                if(type=="VentilationSystemScript"){
                    foreach(var part in owners)if(!part.ContainsKey("active"))part["active"]=1;
                    var rooms=obj.ArrayOf("Rooms").OfType<Slot>().ToHashSet();
                    foreach(var entry in metadata.GetProperty("points").EnumerateObject()){
                        var room=Local(int.Parse(entry.Name));
                        if(!rooms.Contains(room))continue;
                        room["position"]=Position(entry.Value);
                        room["rotation"]=Rotation(entry.Value[3].GetSingle());
                        FromCampus(room);
                    }
                }
                var prompt=point.Prompt;
                SetupActivityPrompt(prompt,row.GetProperty("prompt"));
                prompt["enabled"]=prompt["InView"]=1;
                prompt["DistanceSqr"]=999f;
                if(type is "ModernRivalSabotageScript" or "VentilationSystemScript")
                    Call(type,"Start",obj);
            }
        }

        static int RivalButton(ActionPoint point)
        {
            var prompt=point.Prompt;
            var player=prompt.Child("Yandere");
            if(point.Type=="ModernRivalSabotageScript"&&point.Item.Int("ID")==6&&
                player.ArrayOf("Weapon")[player.Int("Equipped")] is Slot tool&&
                tool.Int("WeaponID")==24&&!Truth(prompt.ArrayOf("HideButton")[1]))return 1;
            for(int n=0;n<4;n++)
                if(Truth(prompt.ArrayOf("ButtonActive")[n])&&!Truth(prompt.ArrayOf("HideButton")[n]))return n;
            return -1;
        }

        public string RivalFrame(string buttons,Vector3 pos,float yaw,bool visible)
        {
            var body=root.Child("transform");
            body["position"]=Point(pos);body["rotation"]=Rotation(yaw);
            FromCampus(body);
            bool opened=SelectingRoom;
            ActionPoint? target=null;
            int index=0;
            var best=float.MaxValue;
            if(opened){
                Input(buttons);
                player.scale=.0001f;
                var manager=root.Child("PauseScreen").Child("InputManager");
                foreach(string direction in new[]{"Left","Right","Up","Down"})manager["Tapped"+direction]=Pressed("Down",direction);
                Call("VentilationSystemScript","Update",ventilation);
            }else{
                foreach(var spot in rivalControls){
                    if(!spot.Available)continue;
                    var item=spot.Item;
                    var prompt=spot.Prompt;
                    float d=Vector3.DistanceSquared(pos,spot.At);
                    if(item.Read("SabotageChecklist") is Slot panel&&(panel.Num("alpha")>0||d<5f||player.schoolClock.Num("HourTime")>item.Num("TimeLimit")))
                        Call(spot.Type,"Update",item);
                    if(d>=best||!ActionAllowed(prompt,spot.At,pos))continue;
                    int option=RivalButton(spot);
                    if(option<0)continue;
                    best=d;
                    target=spot;index=option;
                }
            }
            var handle=target?.Prompt;
            var meter=handle==null?null:WaterMeter(handle,index);
            if(lastRivalMeter!=null&&(meter!=lastRivalMeter||buttons==""))lastRivalMeter["fillAmount"]=1f;
            lastRivalMeter=meter;
            bool available=target!=null;
            var at=target?.At??pos;
            if(handle!=null&&target!=null&&meter!=null){
                at.Y+=Convert.ToSingle(handle.ArrayOf("OffsetY")[index]);
                if(buttons=="ABXY"[index].ToString()){
                    HoldAction(handle,buttons,pos,yaw);
                    if(meter.Num("fillAmount")<=0){
                        CheckWitnesses(pos,visible);
                        Call(target.Type,"Update",target.Item);
                        meter["fillAmount"]=1f;
                        available=false;
                    }
                }
            }
            bool fading=rivalControls.Any(p=>p.Item.Read("SabotageChecklist") is Slot panel&&panel.Num("alpha")>0);
            bool active=SelectingRoom;
            if(active!=opened)player.SettlePromptBar();
            else if(active)Call("PromptBarScript","Update",player.controls);
            string label=handle==null?"":((Slot)handle.ArrayOf("Label")[index]!).Read("text")?.ToString()?.Trim()??"";
            return JsonSerializer.Serialize(new{
                visible=true,available,active,fading,key="EQFR"[index].ToString(),label,held=meter?.Num("fillAmount")??1f,
                id=target?.Id??0,at=new[]{at.X,at.Y,at.Z},position=new[]{pos.X,pos.Y,pos.Z,yaw}
            });
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolRival(string buttons,float dt,float x,float y,float z,float yaw,bool visible)
        =>live!.SchoolRival(buttons,dt,x,y,z,yaw,visible);
}
