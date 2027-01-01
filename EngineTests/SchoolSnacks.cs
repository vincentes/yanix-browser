using System.Text.Json;
using System.Numerics;

sealed partial class Player
{
    public void TestSnacks(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        ObservePlayer(0,0,-25,0,0,0,false,0,false,[]);
        bool soda=args.Contains("soda");
        int id=args.Contains("rival")||args.Contains("event")?manager.Int("RivalID"):args.Contains("council")?86:args.Contains("female")?52:21;
        var vendor=facilities[soda?278952:278288];
        var price=vendor.Script.Int("Price");
        inventory["Money"]=6f;
        JsonElement Take()=>JsonSerializer.Deserialize<JsonElement>(Carry("Take",-1));
        JsonElement Buy()=>JsonSerializer.Deserialize<JsonElement>(Facility(vendor.Key,0,[]));
        var purchase=Buy().GetProperty("purchases")[0];
        EventRequire(inventory.Num("Money")==6-price&&purchase.GetProperty("button").GetInt32()==(soda?0:3),"Incorrect purchase");
        Console.WriteLine(purchase);
        EventRequire(vendor.Script.Child("Prompt").Read("Text")!=null,"Missing vendor label");
        if(soda){
            int count=I(inventory.ArrayOf("ItemsCollected")[5]);
            EventRequire(Take().GetProperty("purchases").GetArrayLength()==0,"Can remained in scene");
            EventRequire(I(inventory.ArrayOf("ItemsCollected")[5])==count+1,"No soda");
            Take();
            EventRequire(I(inventory.ArrayOf("ItemsCollected")[5])==count+1,"Duplicate soda");
            return;
        }
        EventRequire(Take().GetProperty("snack").GetBoolean(),"R did not lift chips");
        EventRequire(root.Child("PickUp").Int("CarryAnimID")==3,"Incorrect hold");
        Carry("Menu",1);
        EventRequire(!OfferingSnack,"Key 1 did not drop chips");
        Take();
        if(args.Contains("book")){
            SchoolStorage(277854,0);
            EventRequire(!OfferingSnack&&carriers[277854].Pickup==Purchases[0],"Stash lost chips");
            SchoolStorage(277854,0);
            EventRequire(OfferingSnack&&carriers[277854].Pickup==null,"Chips not recovered");
        }
        if(args.Contains("save")){
            ResumeWitnessFrame([0,0,-25,0]);
            EventRequire(OfferingSnack&&Purchases[0]==root.Read("PickUp"),"PickUp lost from scene");
        }
        var p=people[id];
        var actor=p.Script;
        PlaceWitness(id,0,1,MathF.PI);
        actor["Indoors"]=1;
        if(args.Contains("fed"))actor["Fed"]=1;
        if(args.Contains("event")){
            schoolbag["BentoStolen"]=1;
            schoolClock["Period"]=5;schoolClock["HourTime"]=15.6f;
            p.Position=new Vector3(0,4,-27);p.Transform["position"]=Values(p.Position);
            root.Child("transform")["position"]=Vec(0,4,-28);
        }
        JsonElement Ask(string input)=>JsonSerializer.Deserialize<JsonElement>(SchoolDialogue(id,input));
        void Speaker(int id){
            var cues=JsonSerializer.Deserialize<JsonElement[]>(Dialogue(true))??[];
            EventRequire(cues.Any(e=>e.GetProperty("channel").GetString()=="subtitle"&&e.GetProperty("speaker").GetInt32()==id),"Wrong voice");
        }
        var offer=Ask("Open");
        Speaker(0);
        EventRequire(offer.GetProperty("player").GetInt32()==DialogueConstant("YandereInteractionType","GivingSnack"),"Expected Give Snack");
        var answer=Ask("A");
        Speaker(id);
        Console.WriteLine(offer.GetProperty("line")+" / "+answer.GetProperty("line"));
        EventRequire(actor.Int("Interaction")==DialogueConstant("StudentInteractionType","TakingSnack"),"No reply");
        EventRequire(Ask("A").GetProperty("done").GetBoolean(),"Reply did not finish");
        if(args.Contains("fed")||args.Contains("rival")){
            EventRequire(actor.Num("IgnoreFoodTimer")>0&&OfferingSnack&&actor.Int("EatingSnack")==0,"Refusal did not preserve chips");
            return;
        }
        EventRequire(actor.Int("EatingSnack")==1&&actor.Int("Fed")==1&&!OfferingSnack,"Missing eating");
        EventRequire(actor.Read("BagOfChips")==((Slot)Purchases[0]!).Child("gameObject"),"Snack was not passed");
        var artwork=JsonSerializer.Deserialize<JsonElement>(SchoolEvents()).GetProperty("cast").EnumerateArray().Single(e=>e.GetProperty("id").GetInt32()==id).GetProperty("snack");
        EventRequire(Math.Abs(artwork.GetProperty("hold")[0].GetSingle()+.02f)<.0001f&&artwork.GetProperty("turn")[2].GetSingle()==30,"Incorrect chip anchor");
        if(args.Contains("event")&&FirstModernWeek){
            var machine=items["OsanaVendingMachineEventScript"];
            int furthest=0;
            for(int i=0;i<1800&&machine.Int("enabled")!=0;i++){
                TickSchoolEvents(.05f);
                TickResident(p,.05f,15.6f);
                int step=machine.Int("Phase");
                if(step!=furthest||i%250==0){
                    Console.WriteLine($"Vending {i} / {step} {p.Position} {actor.Num("DistanceToDestination")} {actor.Child("CharacterAnimation").Read("clip")}");
                    furthest=step;
                }
                if(args.Contains("interrupt")&&step==3)actor["Alarmed"]=1;
            }
            EventRequire(furthest==(args.Contains("interrupt")?3:6)&&machine.Int("enabled")==0&&actor.Int("InEvent")==0&&actor.Int("Private")==0,"Osana event did not end");
            return;
        }
        int current=-1;
        int drank=0;
        int eating=0;

        for(int i=0;i<2400;i++){
            TickResident(p,.05f,7);
            var phase=actor.Int("SnackPhase");
            if(phase==0&&actor.Num("SnackTimer")>0)eating++;
            if(phase==2&&SnackView(actor)!=null)drank++;
            if(phase!=current||i%200==199){
                Console.WriteLine($"f {i} phase {phase} pos {p.Position} distance {actor.Num("DistanceToDestination")} clip {actor.Child("CharacterAnimation").Read("clip")} timer {actor.Num("SnackTimer")}");
                current=phase;
            }
            if(actor.Int("EatingSnack")==0)break;
        }
        EventRequire(eating is >=198 and <=201,"Wrong eating duration");
        EventRequire(drank>=80,"WaterStream did not run");
        EventRequire(current==2&&actor.Int("EatingSnack")==0&&actor.Int("Private")==0,"Did not finish drinking");
        EventRequire(actor.Child("DrinkingFountain").Int("Occupied")==0&&actor.Int("Routine")==1,"Fountain not released");
    }
}
