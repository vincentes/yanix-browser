using Microsoft.JSInterop;
using System.Text.Json;

sealed partial class Player
{
    readonly Dictionary<int,Prop> shops=[];
    Slot streetHero=>items["StalkerYandereScript"];
    Slot market=>items["StreetShopInterfaceScript"];
    int browsing;
    void LinkWorld(Slot s,JsonElement meta){
        var t=Node(0,meta.GetProperty("tid").GetInt64());
        s["transform"]=t;
        var pos=meta.GetProperty("at");
        t["position"]=Vec(pos[0].GetSingle(),pos[1].GetSingle(),pos[2].GetSingle());
        t["rotation"]=Rotation(pos[3].GetSingle());
        s["gameObject"]=s.Read("m_GameObject")??new Slot();
        var go=s.Child("gameObject");
        go["active"]=I(meta.GetProperty("active").GetBoolean());
        go["transform"]=t;
        t["gameObject"]=go;
    }
    public string Street(){
        if(script!="HomeClockScript")throw new InvalidOperationException(scene);
        fuel=500000;delta=1f/30;
        var exit=items["HomeExitScript"];
        var fade=items["HomeDarknessScript"];
        Run("HomeExitScript","Start",exit);
        exit["ID"]=2;
        fade.Child("HomeCamera")["ID"]=1;
        exit.Child("HomeYandere")["CanMove"]=0;
        exit.Child("HomeYandere").Child("transform")["localScale"]=Vec(1,1,1);
        exit.Child("HomeWindow").Child("Sprite").Child("color")["a"]=1f;
        ((Slot)exit.ArrayOf("Labels")[2]!).Child("color")["a"]=1f;
        Control(exit,"A");
        Run("HomeExitScript","Update",exit);
        key="";
        for(int f=0;f<60 && requested=="";f++)Run("HomeDarknessScript","Update",fade);
        if(requested=="")exit.Child("HomeYandere")["CanMove"]=1;
        return SettleTransition();
    }
    void PrepareStreet(){
        fuel=2000000;delta=1f/30;key="";vertical=horizontal=0;
        shops.Clear();browsing=0;
        BindStreetStories();
        var locations=data.GetProperty("locations").GetProperty(scene);
        foreach(var pair in locations.EnumerateObject()){
            int id=int.Parse(pair.Name);
            var meta=pair.Value;
            var s=Node(0,id);
            LinkWorld(s,meta);
        }
        Run("HomeClockScript","Start",items["HomeClockScript"]);
        Run("StreetManagerScript","Start",root);
        Run("StalkerYandereScript","Start",streetHero);
        streetHero.Child("PauseScreen")["active"]=0;
        Run("StreetShopInterfaceScript","Start",market);
        foreach(var pair in locations.EnumerateObject()){
            var meta=pair.Value;var kind=meta.GetProperty("type").GetString()!;
            if(kind!="StreetShopScript")continue;
            var id=int.Parse(pair.Name);
            var s=Node(0,id);
            if(s.Int("MaidCafe")!=0&&!Night&&I(Run("DateGlobals","get_Weekday",null))!=0)continue;
            if(s.Int("Binoculars")!=0){
                s.Child("BinocularCamera").Child("gameObject")["active"]=0;
                s.Child("BinocularCamera")["fieldOfView"]=60f;
            }
            Run(kind,"Start",s);
            string name=s.Int("Exit")!=0?"Return home":s.Int("Binoculars")!=0?"Binoculars":s.Int("MaidCafe")!=0?"Maid Café":s.Read("StoreName")?.ToString()??"Store";
            shops[id]=new Prop(id,kind,name,meta.GetProperty("tid").GetInt64(),s);
        }
        for(int i=0;i<48;i++)Run(script,"Update",root);
        BindDealer();
    }
    void StreetView(Slot state){
        StreetStoryState(state);
        var h=items["HomeClockScript"];
        state["night"]=Night;state["hour"]=h.Child("HourLabel").Read("text");
        state["weekday"]=h.Child("DayLabel").Read("text");state["money"]=h.Child("MoneyLabel").Read("text");
        state["at"]=PropXYZ(streetHero);
        state["shops"]=shops.Values.Select(p=>new{id=p.Key,name=p.Name,at=PropXYZ(p.Script),kind=p.Script.Int("StoreType"),exit=p.Script.Int("Exit")!=0,scope=p.Script.Int("Binoculars")!=0});
        if(!shops.TryGetValue(browsing,out var shop)||browsing==DealerId)return;
        var m=market;
        if(shop.Script.Int("Binoculars")!=0){
            state["scope"]=shop.Script.Child("BinocularCamera").Child("gameObject").Int("active")!=0;
            return;
        }
        if(m.Int("ShowMaid")!=0){state["cafe"]=true;return;}
        if(m.Int("Show")==0)return;
        object? Label(string field,int index,string property="text")=>(m.ArrayOf(field)[index] as Slot)?.Read(property);
        state["store"]=new{
            id=browsing,name=shop.Name,selected=m.Int("Selected"),
            description=m.Child("DescriptionBox").Int("active")!=0?m.Child("DescriptionLabel").Read("text"):null,
            speech=m.Child("SpeechBubbleLabel").Read("text"),
            portrait=shop.Script.Int("StoreType")==9?null:ImageKey(m.Child("Shopkeeper").Read("mainTexture")),
            products=Enumerable.Range(1,m.Int("Limit")).Select(i=>new{index=i,name=Label("ProductsLabel",i),price=Label("PricesLabel",i),owned=Label("Icons",i,"spriteName")?.ToString()=="Yes"})
        };
    }
    public string Shop(int id,string command){
        if(scene!="StreetScene"||!shops.TryGetValue(id,out var shop))throw new InvalidOperationException("Unknown shop");
        fuel=2000000;delta=1f/30;key="";
        if(id==DealerId){
            DealerInput(command);
            return JsonSerializer.Serialize(Snapshot());
        }
        if(VisitingBarber&&browsing==id)return StreetStory(command,1);
        if(command is "Open" or "Enter"&&browsing==0){
            browsing=id;
            var s=shop.Script;
            for(int i=0;i<5;i++)Run(shop.Type,"Update",s);
            key="A";Run(shop.Type,"Update",s);
            key="";
            if(market.Int("Show")!=0||market.Int("ShowMaid")!=0){
                Control(market,"");
                for(int i=0;i<(command=="Enter"?1:17);i++)Run("StreetShopInterfaceScript","Update",market);
            }
        }else if(browsing==id){
            Control(market,command);
            if(shop.Script.Int("Binoculars")!=0)Run(shop.Type,"Update",shop.Script);
            else Run("StreetShopInterfaceScript","Update",market);
            Control(market,"");
        }
        if(root.Int("FadeOut")!=0){
            for(int i=0;i<100&&requested=="";i++)Run(script,"Update",root);
            return SettleTransition();
        }
        if(market.Int("Show")==0&&market.Int("ShowMaid")==0&&shop.Script.Child("BinocularCamera").Child("gameObject").Int("active")==0)browsing=0;
        return JsonSerializer.Serialize(Snapshot());
    }
}
public static partial class BrowserPlayer{
    [JSInvokable]public static string Street()=>live!.Street();
    [JSInvokable]public static string Shop(int id,string command)=>live!.Shop(id,command);
}
