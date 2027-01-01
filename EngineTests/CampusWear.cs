using System.Text.Json;

sealed partial class Player
{
    public void TestWear(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        ObservePlayer(0,0,-25,0,0,0,false,0,false,[]);
        bool pad=args.Contains("pad");
        int id=args.Contains("box")?279024:args.Contains("gloves")?280582:
            args.Contains("robe")?280727:args.Contains("mask")?275629:277774;
        var w=wearables[id];
        JsonElement Act(int key,int button,bool seen=false)=>JsonSerializer.Deserialize<JsonElement>(WearableAction(key,button,seen?[21]:[]));
        void Save(){
            if(args.Contains("save"))ResumeWitnessFrame([0,0,-25,0]);
        }
        EventRequire(wearables.Count==10,"Unexpected equipment list");
        if(w.Name is not ("Raincoat" or "WearableCardboardBox")){
            EventRequire(WearChoice(w,0)==null&&WearChoice(w,3)==null,"Club locked item usable");
            root["Club"]=DialogueConstant("ClubType",args.Contains("robe")?"Occult":"Drama");
            Run("ClubManagerScript","ActivateClubBenefit",clubs);
        }
        if(args.Contains("legacy")){
            if(w.Kind=="MaskScript")w.Body.Clear();
            RestoreWearables();
            w=wearables[id];
        }
        if(args.Contains("banned")){
            Run("GameGlobals","set_MasksBanned",null,1);
            RestoreWearables();
            EventRequire(!WearAvailable(wearables[275629])&&WearChoice(wearables[279371],0)==null,"Mask ban ignored");
            return;
        }
        EventRequire(WearChoice(w,0)=="Wear","Missing wear prompt");
        if(!w.Box){
            EventRequire(WearChoice(w,3)=="Carry","Missing carry prompt");
            if(args.Contains("stash"))SchoolStorage(277854,3);
            Act(id,3);
            EventRequire(Holding(w)&&WearChoice(w,0)==null,"Item not being carried");
            if(args.Contains("stash")){
                SchoolVision(true,false);
                SchoolStorage(0,2);
                if(w.Pickup!.Int("TooBig")!=0)EventRequire(Holding(w)&&carriers[277854].Pickup==null,
                    "Bulky coat should not fit a bookbag");
                else{
                    EventRequire(!Holding(w)&&carriers[277854].Pickup==w.Pickup&&!WearAvailable(w),"Stored clothing still visible");
                    Save();
                    SchoolVision(true,false);
                    SchoolStorage(0,2);
                    EventRequire(Holding(w),"Could not retrieve clothing");
                }
                SchoolVision(false,false);
            }
            Act(0,1);
            EventRequire(!Holding(w)&&WearChoice(w,0)=="Wear"&&w.Pickup!.Int("placed")!=0,"Item not dropped");
        }
        if(w.Kind=="MaskScript"){
            var blocked=Act(id,0,true);
            Console.WriteLine("Blocked mask "+blocked.GetProperty("message"));
            EventRequire(!Wearing(w),"Witness allowed mask");
            Act(id,0);
            EventRequire(Wearing(w)&&w.Transform.Read("parent")==root.Read("Head")&&
                WearChoice(wearables[279371],0)==null,"Mask not on head");
            Save();
            EventRequire(Wearing(w),"Lost worn mask");
            if(args.Contains("witness")){
                // Resume clears the old eye frame until the next observation.
                ObservePlayer(0,0,-25,0,0,0,false,0,false,[]);
                PlaceWitness(21,0,-2,0);
                PlaceWitness(22,0,.8f,MathF.PI);
                Carry("Take",277223);
                var observer=people[21].Script;
                Encounter(22,[21]);
                Console.WriteLine("Observed "+observer.Int("WitnessedMurder")+" grudge "+observer.Int("Grudge")+" mask "+observer.Int("SawMask"));
                EventRequire(observer.Int("WitnessedMurder")!=0&&observer.Int("SawMask")!=0&&observer.Int("Grudge")==0,
                    "Masked identification failed");
                return;
            }
            blocked=Act(0,5,true);
            Console.WriteLine("Blocked removal "+blocked.GetProperty("message"));
            EventRequire(Wearing(w),"Witness allowed removal");
            Act(0,5);
            EventRequire(!Wearing(w)&&WearChoice(w,0)=="Wear","Mask not removed");
        }else if(w.Box){
            Act(id,0);
            Save();
            EventRequire(Wearing(w)&&w.Transform.Read("parent")==root.Read("Hips"),"Box not on hips");
            Act(id,-1);
            EventRequire(!Wearing(w)&&WearChoice(w,0)=="Wear","RB failed to drop box");
        }else{
            if(args.Contains("restrictions")){
                root["ClubAttire"]=1;
                EventRequire(WearChoice(w,0)==null,"Wear prompt in club gear");
                root["ClubAttire"]=0;
                root["Schoolwear"]=2;Act(id,0);
                EventRequire(!Wearing(w),"Wore a coat over swimwear");
                root["Schoolwear"]=1;
            }
            if(args.Contains("blood"))root["bloodiness"]=20f;
            Act(id,0);
            if(args.Contains("blood"))EventRequire(root.Int("GloveBlood")!=0&&w.Pickup!.Int("Evidence")==1,"Blood missing on clothing");
            EventRequire(Wearing(w)&&root.Int("Gloved")==1&&manager.Int("GloveID")==w.Body.Int("GloveID"),"Gloves not worn");
            Save();
            EventRequire(Wearing(w),"Lost gloves");
            EventRequire(root.Int("WearingRaincoat")==w.Body.Int("Raincoat")&&root.Int("OccultRobe")==w.Body.Int("OccultRobe"),"Unexpected coat");
            void Frame(bool held=true)=>WearFrame(held,pad,.04f,1.2f);
            void Start(){
                for(int i=0;i<(pad?12:2);i++)Frame();
                EventRequire(root.Int("Degloving")==0,"Glove removal started too soon");
                Frame();
                EventRequire(root.Int("Degloving")==1&&root.Int("CanMove")==0,"Hold did not start animation");
            }
            Start();Frame(false);
            EventRequire(Wearing(w)&&root.Int("Degloving")==0&&root.Int("CanMove")==1,"Release failed to cancel");
            Start();
            for(int i=0;i<35;i++)Frame();
            EventRequire(!Wearing(w)&&root.Int("Gloved")==0&&manager.Int("GloveID")==0&&
                WearChoice(w,0)=="Wear"&&root.Int("CanMove")==1,"Failed to remove gloves");
        }
        Console.WriteLine("GEAR passed "+w.Name);
    }
}
