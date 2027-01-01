using System.Text.Json;
using Microsoft.JSInterop;
using Mono.Cecil;

sealed partial class Player {
    const string CafeNS="MaidDereMinigame.";
    readonly List<Slot> chairs=[], diners=[],cafeMenus=[];
    Slot? shiftSettings;
    int book;
    bool clockedOut,failedShift;
    float countdown;
    Slot cafe=>items["GameController"];
    Slot cook=>items["Chef"];
    Slot kitchen=>items["ServingCounter"];
    Slot server=>items["YandereController"];
    Slot specials=>items["FoodMenu"];
    Slot visitors=>items["CustomerSpawner"];
    Slot cafeClock=>items["Timer"];
    static readonly object unbound=new();
    static Slot ListSlot(IEnumerable<object?> values)=>new(){{"entries",values.ToList()}};
    static List<object?> GetList(Slot item,string field)=>(List<object?>)item.Child(field)["entries"]!;
    object? CafeMethod(string name,string method,params object?[] values)=>Run(CafeNS+name,method,items[name],values);
    void AfterCafeFade(string method){
        // The animation coroutine in this build invokes a compiler-generated
        // callback. Run the callback itself so all campaign effects stay native.
        var type=module.GetType(CafeNS+"GameController");
        var done=type.NestedTypes.Append(type).SelectMany(t=>t.Methods).Single(m=>m.Name.StartsWith("<"+method+">b__"));
        Execute(done,new Slot(),[]);
    }
    object? CafeObject(Slot original){
        int index=Array.IndexOf(visitors.ArrayOf("customerPrefabs"),original);
        if(index>=0){
            var row=data.GetProperty("cafe").GetProperty("prefabs")[index];
            var customer=new Slot{{"Male",I(row[0].GetBoolean())},{"distanceThreshold",row[1].GetSingle()}};
            var obj=new Slot{{"AIController",customer},{"active",1}};
            customer["gameObject"]=obj;
            customer["transform"]=obj.Child("transform");
            customer.Child("throbObject");
            customer.Child("happinessMeter").Child("fillBar");
            customer.Child("speechBubble");
            var hair=customer.Child("CharacterHairPlacer");
            hair["hairSprites"]=Decode(row[2]);
            Run(CafeNS+"CharacterHairPlacer","Awake",hair);
            diners.Add(customer);
            return obj;
        }
        if(original==kitchen.Read("platePrefab")){
            var plate=new Slot{{"timeToCool",data.GetProperty("cafe").GetProperty("cool").GetSingle()}};
            plate.Child("warmthMeter").Child("fillBar");
            return plate;
        }
        if(original.ContainsKey("cookTimeMultiplier")){
            var clone=new Slot();
            foreach(var pair in original)clone.Add(pair.Key,pair.Value);
            return clone;
        }
        throw new InvalidOperationException("Unknown café prefab");
    }
    object? CafeBinding(string id,MethodReference fn,Slot? self,object?[] args){
        var a=args.ElementAtOrDefault(0);
        switch(id){
            case "GameController.get_Instance":return cafe;
            case "Chef.get_Instance":return cook;
            case "FoodMenu.get_Instance":return specials;
            case "FlipBook.get_Instance":return items["FlipBook"];
            case "YandereController.get_Instance":return server;
            case "Object.FindObjectOfType":return items[((GenericInstanceMethod)fn).GenericArguments[0].Name];
            case "Object.Instantiate":return CafeObject((Slot)a!);
            case "Component.GetComponentInChildren":return self!.Child(((GenericInstanceMethod)fn).GenericArguments[0].Name);
            case "GameController.LoadScene":
                shiftSettings=cafe.Child("activeDifficultyVariables");
                AfterCafeFade("LoadScene");return null;
            case "GameController.GoToExitScene":AfterCafeFade("GoToExitScene");return null;
            case "FlipBook.FlipToPage":book=I(a);return null;
            case "InteractionMenu.SetAButton":items["InteractionMenu"]["action"]=I(a);return null;
            case "InteractionMenu.SetBButton":items["InteractionMenu"]["back"]=I(a);return null;
            case "InteractionMenu.SetADButton":items["InteractionMenu"]["move"]=I(a);return null;
            case "FlipBook.StopInputs":
            case "GameController.SetPause":case "SFXController.PlaySound":
            case "TipCard.SetTip":case "Animator.SetBool":case "Animator.SetTrigger":case "Animator.SetFloat":case "GameObject..ctor":
                return null;
            case "FailGame.GameFailed":failedShift=true;clockedOut=true;return null;
            case "GameStarter.EndGame":clockedOut=true;return null;
            case "Chair.get_RandomChair":{
                var open=chairs.Where(c=>c.Int("available")!=0).ToArray();
                if(open.Length==0)return null;
                var chair=open[Random.Shared.Next(open.Length)];chair["available"]=0;
                return chair;
            }
            case "Mathf.Round":return MathF.Round(Convert.ToSingle(a));
            case "Input.GetMouseButtonDown":return 0;
            case "List`1.Insert":((List<object?>)self!["entries"]!).Insert(I(a),args[1]);return null;
            case "ReorderableArray`1.get_Count":return ((List<object?>)self!["entries"]!).Count;
            case "ReorderableArray`1.get_Item":return ((List<object?>)self!["entries"]!)[I(a)];
            case "ReorderableArray`1.RemoveAt":((List<object?>)self!["entries"]!).RemoveAt(I(a));return null;
            case "ReorderableArray`1.Add":((List<object?>)self!["entries"]!).Add(a);return null;
            default:return unbound;
        }
    }
    void PrepareCafe(){
        fuel=500000;key="";delta=1f/30;horizontal=vertical=0;
        script=CafeNS+"GameController";
        book=1;clockedOut=failedShift=false;
        diners.Clear();chairs.Clear();cafeMenus.Clear();
        foreach(var o in data.GetProperty("locations").GetProperty(scene).EnumerateObject()){
            var s=Node(0,long.Parse(o.Name));
            LinkWorld(s,o.Value);
            string kind=o.Value.GetProperty("type").GetString()!;
            if(kind=="Chair")chairs.Add(s);
            if(kind=="Menu")cafeMenus.Add(s);
        }
        if(scene=="MaidMenuScene"){
            shiftSettings=null;
            cafeMenus.Sort((a,b)=>b.ArrayOf("mainMenuButtons").Length.CompareTo(a.ArrayOf("mainMenuButtons").Length));
            foreach(var m in cafeMenus)Run(CafeNS+"Menu","Start",m);
            return;
        }
        chairs.Sort((a,b)=>SceneX(a).CompareTo(SceneX(b)));
        shiftSettings??=cafe.Child("easyVariables");
        cafe["activeDifficultyVariables"]=shiftSettings;
        cafe["tips"]=ListSlot([]);
        countdown=4f+shiftSettings.Num("transitionTime");
        var table=data.GetProperty("cafe");
        foreach(var pair in table.GetProperty("points").EnumerateObject()){
            var t=Node(0,long.Parse(pair.Name));var a=pair.Value;
            t["position"]=Vec(a[0].GetSingle(),a[1].GetSingle(),a[2].GetSingle());
            if(a.GetArrayLength()>4)t["children"]=a[4].EnumerateArray().Select(id=>(object?)Node(0,id.GetInt64())).ToArray();
        }
        var foods=specials.Child("foodItems").ArrayOf("array");
        for(int i=0;i<foods.Length;i++){
            var f=(Slot)foods[i]!;var row=table.GetProperty("foods")[i];
            f["name"]=row[0].GetString();f["cookTimeMultiplier"]=row[1].GetSingle();
            f["largeSprite"]=row[2].GetInt32();f["smallSprite"]=row[3].GetInt32();
        }
        specials["foodItems"]=ListSlot(foods);
        CafeMethod("FoodMenu","Awake");
        CafeMethod("InteractionMenu","Awake");
        items["TipPage"]["cards"]=ListSlot(data.GetProperty("data").GetProperty(scene).EnumerateObject().Where(o=>o.Value.GetProperty("type").GetString()=="TipCard").Select(o=>Node(0,long.Parse(o.Name))).Where(card=>card!=items["TipPage"].Read("wageCard")&&card!=items["TipPage"].Read("totalCard")));
        CafeMethod("Timer","Awake");CafeMethod("Timer","SetPause",0);
        CafeMethod("ServingCounter","Awake");
        CafeMethod("CustomerSpawner","Start");CafeMethod("CustomerSpawner","Pause",0);
        CafeMethod("YandereController","Awake");CafeMethod("YandereController","Pause",0);
        cook["cookQueue"]=ListSlot([]);cook.Child("animator");
        cook["cookTime"]=shiftSettings.Num("baseCookingTime");
    }
    void CafeMenu(string command){
        if(command=="B"){
            if(book==1){AfterCafeFade("GoToExitScene");return;}
            book=1;
        }
        if(book>2){if(command=="A")book=1;return;}
        var menu=cafeMenus[book-1];
        key=command;vertical=command=="Up"?1:command=="Down"?-1:0;
        Run(CafeNS+"Menu","Update",menu);
        key="";vertical=0;
        Run(CafeNS+"Menu","Update",menu);
    }
    int FoodIndex(object? obj)=>obj is Slot food?GetList(specials,"foodItems").FindIndex(item=>(item as Slot)?.Read("name")?.ToString()==food.Read("name")?.ToString()):-1;
    static float SceneX(Slot s)=>s.Child("transform").Child("position").Num("x");
    void CafeFrame(string command){
        key=command;horizontal=command=="Right"?1:command=="Left"?-1:0;vertical=0;
        if(clockedOut){
            if(command=="A")AfterCafeFade("GoToExitScene");
            return;
        }
        if(countdown>0){countdown-=delta;return;}
        var x=SceneX(server);
        bool menu=kitchen.Int("state")!=0;
        var target=diners.Where(p=>p.Int("state") is 1 or 2 or 3).MinBy(p=>Math.Abs(SceneX(p)-x));
        bool range=x>=.94f;
        if(range!=(kitchen.Int("interactionRange")!=0))
            CafeMethod("ServingCounter",range?"OnTriggerEnter2D":"OnTriggerExit2D",new Slot());
        var guest=target!=null&&!range&&!menu&&MathF.Abs(SceneX(target)-x)<=.37f?target:null;
        if(guest!=server.Read("aiTarget")){
            if(server.Read("aiTarget") is Slot old)CafeMethod("YandereController","OnTriggerExit2D",new Slot{{"AIController",old}});
            if(guest!=null)CafeMethod("YandereController","OnTriggerEnter2D",new Slot{{"AIController",guest}});
        }
        CafeMethod("YandereController","Update");
        if(kitchen.Int("state")==3)CafeMethod("FoodMenu","Update");
        CafeMethod("ServingCounter","Update");
        if(menu||kitchen.Int("state")!=0)return;
        if(horizontal!=0){
            var input=(Slot)CafeMethod("YandereController","GetInput")!;
            server.Child("transform").Child("position")["x"]=Math.Clamp(x+input.Num("horizontal")*server.Num("moveSpeed")*delta,server.Child("leftBounds").Child("position").Num("x"),server.Child("rightBounds").Child("position").Num("x"));
        }
        CafeMethod("CustomerSpawner","Update");
        diners.RemoveAll(c=>c.Child("gameObject").Int("destroyed")!=0);
        foreach(var c in diners){
            if(!c.ContainsKey("moveSpeed"))Run(CafeNS+"AIController","Start",c);
            if(c.Int("state") is 0 or 5){
                var input=(Slot)Run(CafeNS+"AIController","GetInput",c)!;
                var t=c.Child("transform");
                t["position"]=Sum(t.Child("position"),Vec(input.Num("horizontal")*c.Num("moveSpeed")*delta,0,0));
            }
            Run(CafeNS+"AIController","Update",c);
        }
        CafeMethod("Chef","Update");
        if(cook.Int("state")==2){
            CafeMethod("Chef","Deliver");CafeMethod("Chef","Queue");
        }
        foreach(var plate in GetList(kitchen,"plates").OfType<Slot>()){
            if(!plate.ContainsKey("heat"))Run(CafeNS+"FoodInstance","Start",plate);
            Run(CafeNS+"FoodInstance","Update",plate);
        }
        CafeMethod("Timer","Update");
        if(clockedOut&&!failedShift)CafeMethod("TipPage","DisplayTips",cafe.Read("tips"));
    }
    void CafeState(Slot state){
        if(scene=="MaidMenuScene"){
            state["book"]=book;
            state["choice"]=book<=2?cafeMenus[book-1].Child("activeMenuButton").Int("index"):0;
            state["wages"]=new[]{"easy","medium","hard"}.Select(k=>cafe.Child(k+"Variables").Num("basePay"));
            return;
        }
        var tips=cafe.Read("tips") is Slot?GetList(cafe,"tips"):[];
        state["shift"]=new{
            countdown,remaining=cafeClock.Num("gameTime"),duration=shiftSettings!.Num("gameTime"),pay=shiftSettings.Num("basePay"),
            missed=cafe.Int("angryCustomers"),limit=shiftSettings.Int("failQuantity"),failed=failedShift,done=clockedOut,tips,
            wages=cafe.Num("totalPayout"),
            player=SceneX(server),tray=FoodIndex(server.Read("heldItem")),range=kitchen.Int("interactionRange")!=0,
            stations=chairs.Select(SceneX),
            diners=diners.Select(c=>new{x=SceneX(c),male=c.Int("Male")!=0,hair=c.Child("CharacterHairPlacer").Child("hairInstance").Int("sprite"),order=c.Int("state")==2?FoodIndex(c.Read("desiredFood")):-1,seat=chairs.IndexOf(c.Child("targetChair")),state=c.Int("state"),patience=c.Num("happiness"),target=c==server.Read("aiTarget")}),
            action=items["InteractionMenu"].Int("action"),back=items["InteractionMenu"].Int("back")!=0,
            selector=specials.Child("menuSelector").Child("position").Num("x"),
            menu=kitchen.Int("state"),option=kitchen.Int("selectedIndex"),choice=specials.Int("activeIndex"),
            queue=GetList(cook,"cookQueue").Select(FoodIndex),
            cooking=cook.Int("state")==1?FoodIndex(cook.Read("currentPlate")):-1,seconds=cook.Num("timeToFinishDish"),
            progress=1-cook.Num("timeToFinishDish")/Math.Max(.001f,cook.Num("cookTime")),
            heat=GetList(kitchen,"plates").OfType<Slot>().Select(plate=>plate.Num("heat")/plate.Num("timeToCool")),
            ready=GetList(kitchen,"plates").OfType<Slot>().Select(plate=>FoodIndex(plate.Read("food")))
        };
    }
    public string Cafe(string command,int frames){
        if(scene!="MaidMenuScene"&&scene!="MaidGameScene")throw new InvalidOperationException(scene);
        key="";delta=1f/30;fuel=400000;
        if(scene=="MaidMenuScene")CafeMenu(command);
        else{
            bool steady=kitchen.Int("state")==0&&command is "Left" or "Right";
            for(int i=0;i<Math.Clamp(frames,1,90)&&requested=="";i++){
                fuel=400000;
                CafeFrame(i==0||steady?command:"");
            }
        }
        horizontal=vertical=0;
        return SettleTransition();
    }
}
public static partial class BrowserPlayer{
    [JSInvokable]public static string Cafe(string command,int frames)=>live!.Cafe(command,frames);
}
