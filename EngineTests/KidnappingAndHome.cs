using System.Text.Json;

sealed partial class Player
{
    public void TestKidnappingAndHome(string[] args){
        static void Require(bool ok,string msg){if(!ok)throw new Exception("Kidnap/Home check failed: "+msg);}
        JsonElement CallHome(string cmd,int id=0,int arg=0,float val=0)=>JsonDocument.Parse(HomeExtra(cmd,id,arg,val)).RootElement;
        JsonElement CallKidnap(string cmd,int id=0,int arg=0,float val=0)=>JsonDocument.Parse(SchoolKidnapping(cmd,id,arg,val)).RootElement;

        // ===== PART 1: HOME SCENE EXTRAS =====
        Load("HomeScene");
        var hs=CallHome("State");
        var talkers=hs.GetProperty("talkers").EnumerateArray().ToArray();
        Require(talkers.Length==5,"Expected 5 HomeTalkScript family members, got "+talkers.Length);

        // 1a. HomeTalkScript: talk to family member and advance dialogue through to completion.
        int talkId=talkers[0].GetProperty("id").GetInt32();
        var t1=CallHome("Talk",talkId);
        var tk1=t1.GetProperty("talkers").EnumerateArray().First(t=>t.GetProperty("id").GetInt32()==talkId);
        Require(tk1.GetProperty("talking").GetBoolean()&&tk1.GetProperty("lineId").GetInt32()==1,"HomeTalkScript should start talking on first press");
        Require(!string.IsNullOrEmpty(tk1.GetProperty("dialogue").GetString()),"HomeTalkScript should populate DialogueLabel");
        int totalLines=tk1.GetProperty("lines").GetInt32();
        JsonElement tkLast=tk1;
        for(int i=1;i<=totalLines;i++){
            var tn=CallHome("Talk",talkId);
            tkLast=tn.GetProperty("talkers").EnumerateArray().First(t=>t.GetProperty("id").GetInt32()==talkId);
            if(!tkLast.GetProperty("talking").GetBoolean())break;
        }
        Require(!tkLast.GetProperty("talking").GetBoolean(),"HomeTalkScript should finish dialogue cleanly");

        // 1b. HomePantyChangerScript: open, purchase panties #1, cycle right, equip panties #1, verify PlayerGlobals.PantiesEquipped.
        Run("CollectibleGlobals","SetPantyPurchased",null,1,1);
        CallHome("OpenPanties");
        var pRight=CallHome("PantiesInput",0,1); // Right -> Selected 1
        Require(pRight.GetProperty("panties").GetProperty("selected").GetInt32()==1,"HomePantyChanger should advance selection right");
        var pEquip=CallHome("PantiesInput",0,3); // A -> Equip
        Require(pEquip.GetProperty("panties").GetProperty("equipped").GetInt32()==1,"HomePantyChanger should equip purchased panties #1");
        CallHome("PantiesInput",0,4); // B -> Close

        // 1c. HomePrisonerScript: feed meal (X), torture 1h (A + 15s tick -> sanity drops!), bring 0-sanity slave to school, dispose 0-health corpse.
        Run("PlayerGlobals","set_Meals",null,3);
        var pFeedSetup=CallHome("SetupPrisoner",25,100,80);
        Require(pFeedSetup.GetProperty("prisoner").GetProperty("health").GetSingle()==80f,"SetupPrisoner should initialize health 80");
        var pFed=CallHome("PrisonerInput",0,5); // X -> Feed meal (+10 health, -1 meal)
        Require(pFed.GetProperty("prisoner").GetProperty("health").GetSingle()==90f&&pFed.GetProperty("prisoner").GetProperty("meals").GetInt32()==2,"Feeding prisoner should raise health by 10 and consume 1 meal");

        // Torture option 1 (morning) -> ZoomIn=true -> tick 16s -> sanity reduced!
        Run("HomeGlobals","set_Night",null,0);
        Run("HomeGlobals","set_LateForSchool",null,0);
        Run("DateGlobals","set_Weekday",null,1); // Monday
        CallHome("SetupPrisoner",25,100,90);
        var pTortStart=CallHome("PrisonerInput",0,3); // A -> Start torture
        Require(pTortStart.GetProperty("prisoner").GetProperty("zoomIn").GetBoolean(),"HomePrisoner should enter torture ZoomIn");
        requested="";
        var pTortDone=CallHome("PrisonerTick",0,0,16f);
        int newSanity=I(Run("StudentGlobals","GetStudentSanity",null,25));
        Require(newSanity<100,"Torturing prisoner should reduce StudentGlobals sanity (got "+newSanity+")");

        // Dispose dead prisoner (Health == 0): Y -> confirmation window -> A -> StudentDead=true, Prisoners--!
        requested="";
        CallHome("SetupPrisoner",26,50,0);
        var pConf=CallHome("PrisonerInput",0,6); // Y -> Open confirmation
        Require(pConf.GetProperty("prisoner").GetProperty("confirming").GetBoolean(),"Y on 0-health prisoner should open corpse disposal confirmation");
        var pDisp=CallHome("PrisonerInput",0,3); // A -> Confirm disposal
        Require(Truth(Run("StudentGlobals","GetStudentDead",null,26))&&I(Run("StudentGlobals","get_Prisoners",null))==0,"Confirming prisoner corpse disposal should mark dead and decrement Prisoners");

        // 1d. HomeVideoCameraScript: record ransom video at night -> subtitle & FadeOut -> PhoneScene!
        requested="";
        var vRec=CallHome("RecordVideo",0,0,6f);
        Require(vRec.GetProperty("videoCamera").GetProperty("audioPlayed").GetBoolean(),"HomeVideoCamera should play ransom audio");
        Require(vRec.GetProperty("videoCamera").GetProperty("fadeOut").GetBoolean()||vRec.GetProperty("requested").GetString()=="PhoneScene","HomeVideoCamera should fade out to PhoneScene");

        // ===== PART 2: SCHOOL SCENE KIDNAPPING =====
        requested="";
        Run("HomeGlobals","set_Night",null,0);
        Load("SchoolScene");
        Clock(30);
        var ks=CallKidnap("State");
        Require(ks.GetProperty("hasCase").GetBoolean()&&ks.GetProperty("hasDetector").GetBoolean(),"SchoolScene should load both TranqCaseScript and TranqDetectorScript");

        // 2a. TranqDetectorScript checklist: satisfy all 5 requirements (Sedative, BiologyGrade>=1, Follower facing away, Syringe WeaponID==3, Door closed).
        // Note: Student 25 was kidnapped and Student 26 died in Part 1, so use Student 27!
        root.Child("Inventory")["SedativePoisons"]=2;
        root.Child("Class")["BiologyGrade"]=1;
        var st27=(Slot)manager.ArrayOf("Students")[27]!;
        EnsureStudentEliminationFields(st27);
        root["Followers"]=1;
        root["Follower"]=st27;
        var detPos=At(tranqDetector!.Child("transform"));
        // Place follower slightly ahead along +Z facing +Z so -follower.forward == (0,0,-1) aligns with (yandere - follower) == (0,0,-0.5).
        st27.Child("transform")["position"]=Vec(detPos.X,detPos.Y,detPos.Z+0.5f);
        st27.Child("transform")["rotation"]=Rotation(0f);
        var syringe=new Slot{{"WeaponID",3},{"Type",1}};
        root["Armed"]=1;root["Equipped"]=1;root.ArrayOf("Weapon")[1]=syringe;root["EquippedWeapon"]=syringe;
        tranqDetector.Child("Door")["Open"]=0;
        tranqDetector.Child("Door")["Timer"]=2f;
        var chk=CallKidnap("CheckChecklist");
        var det=chk.GetProperty("detector");
        Require(det.GetProperty("tranquilizer").GetString()=="Yes"&&det.GetProperty("biology").GetString()=="Yes"
            &&det.GetProperty("follower").GetString()=="Yes"&&det.GetProperty("syringe").GetString()=="Yes"
            &&det.GetProperty("door").GetString()=="Yes","All 5 TranqDetector checklist icons should be Yes: "+det.GetRawText());

        // 2b. TranqCheck consumes sedative, enables CanTranq, locks door!
        var tc=CallKidnap("TranqCheck");
        Require(tc.GetProperty("detector").GetProperty("canTranq").GetBoolean(),"TranqCheck should enable Yandere.CanTranq");
        Require(tc.GetProperty("detector").GetProperty("sedatives").GetInt32()==1,"TranqCheck should consume 1 sedative poison");
        Require(tc.GetProperty("tranqCase").GetProperty("doorBlocker").GetBoolean(),"TranqCheck should enable DoorBlocker");

        // 2c. TranqCaseScript: store tranquilized student 27 in instrument case -> close case!
        var stored=CallKidnap("StoreVictim",0,27);
        var cOpen=stored.GetProperty("tranqCase");
        Require(cOpen.GetProperty("occupied").GetBoolean()&&cOpen.GetProperty("victimId").GetInt32()==27&&cOpen.GetProperty("open").GetBoolean(),"TranqCase should open and occupy with student 27");
        var closed=CallKidnap("CloseCase",0,0,3f);
        var cDone=closed.GetProperty("tranqCase");
        Require(!cDone.GetProperty("animate").GetBoolean()&&cDone.GetProperty("doorEnabled").GetBoolean(),"TranqCase should finish closing and re-enable Door");

        // 2d. GarroteAttack via TranqDetectorScript.
        CallKidnap("Garrote",0,24);
        Require(root.Child("AttackManager").Int("Stealth")!=0,"GarroteAttack should set AttackManager.Stealth");

        Console.WriteLine($"KidnapHome OK talkers={talkers.Length} panties=1 sanity={newSanity} tranqVictim=27");
    }
}
