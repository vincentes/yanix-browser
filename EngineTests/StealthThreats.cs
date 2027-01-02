using System.Text.Json;

sealed partial class Player
{
    public void TestStealthThreats(string[] args){
        static void Require(bool ok,string msg){if(!ok)throw new Exception("Stealth/Threats check failed: "+msg);}
        JsonElement Call(string cmd,int id=0,int arg=0,float val=0)=>JsonDocument.Parse(SchoolStealth(cmd,id,arg,val)).RootElement;

        // 1. Discovery of all 15 Milestone 7 script categories.
        var st=Call("State");
        var counts=st.GetProperty("counts");
        Require(counts.GetProperty("securitySystem").GetInt32()==1,"Expected SecuritySystemScript");
        Require(counts.GetProperty("cameras").GetInt32()==28,"Expected 28 SecurityCameraScripts");
        Require(counts.GetProperty("detectors").GetInt32()==12,"Expected 12 MetalDetectorScripts");
        Require(counts.GetProperty("trespass").GetInt32()==40,"Expected 40 TrespassScripts");
        Require(counts.GetProperty("hidingSpots").GetInt32()==10,"Expected 10 HidingSpotScripts");
        Require(counts.GetProperty("lightSwitches").GetInt32()==6,"Expected 6 LightSwitchScripts");
        Require(counts.GetProperty("bugs").GetInt32()==20,"Expected 20 BugScripts");
        Require(counts.GetProperty("jammer").GetInt32()==1,"Expected PhoneJammerScript");
        Require(counts.GetProperty("sanityPills").GetInt32()==1,"Expected SanityPillsScript");
        Require(counts.GetProperty("delinquentMgr").GetInt32()==1,"Expected DelinquentManagerScript");
        Require(counts.GetProperty("delinquents").GetInt32()==10,"Expected 10 DelinquentScripts");
        Require(counts.GetProperty("nemesis").GetInt32()==1,"Expected NemesisScript");
        Require(counts.GetProperty("journalist").GetInt32()==1,"Expected JournalistScript");
        Require(counts.GetProperty("snapped").GetInt32()==1,"Expected SnappedYandereScript");
        Require(counts.GetProperty("lowRep").GetInt32()==1,"Expected LowRepGameOverScript");

        Require(SchoolDetectors()=="false"&&st.GetProperty("security").GetProperty("enabledDetectors").GetInt32()==0,
            "Normal school day must start without metal detectors");
        Require(!Call("MetalDetect").GetProperty("yandere").GetProperty("sprayed").GetBoolean(),
            "Inactive detectors should ignore metal");
        manager["MissionMode"]=1;
        mission["MetalDetectors"]=1;
        ConfigureDetectors();
        Require(SchoolDetectors()=="true","Mission detector condition did not enable security");
        manager["MissionMode"]=0;
        mission["MetalDetectors"]=0;
        ConfigureDetectors();
        Require(SchoolDetectors()=="false","Mission security leaked into normal play");
        Run("SchoolGlobals","set_HighSecurity",null,1);
        ConfigureDetectors();
        Require(SchoolDetectors()=="true"&&Call("State").GetProperty("security").GetProperty("enabledDetectors").GetInt32()==12,
            "High security must activate all twelve detector sets");

        // 2. SecurityCamera -> MetalDetector (spray + screwdriver sabotage) -> SecuritySystem shutdown!
        var cam1=Call("CameraDetect",0,0);
        Require(cam1.GetProperty("security").GetProperty("evidence").GetBoolean(),"SecurityCamera should record evidence when Yandere is bloody");
        var camMasked=Call("CameraDetect",0,1);
        Require(camMasked.GetProperty("security").GetProperty("masked").GetBoolean(),"SecurityCamera should flag Masked when Yandere wears mask");

        var md1=Call("MetalDetect");
        Require(md1.GetProperty("yandere").GetProperty("sprayed").GetBoolean(),"MetalDetector should pepper-spray Yandere carrying metal weapon");
        int firstDetId=metalDetectors.Keys.First();
        Call("SabotageDetector",firstDetId);
        Require(metalDetectors[firstDetId].Script.Int("enabled")==0,"Screwdriver should disable MetalDetector");

        ConfigureDetectors(restoring:true);
        Require(SchoolDetectors()=="true"&&metalDetectors[firstDetId].Script.Int("enabled")==0,
            "Restoring a sabotaged detector should retain the arch but leave it disabled");

        var noId=Call("ShutdownSecurity",0,0);
        Require(!noId.GetProperty("security").GetProperty("shutDown").GetBoolean(),"SecuritySystem should refuse shutdown without ID card");
        var shut=Call("ShutdownSecurity",0,1);
        var sec=shut.GetProperty("security");
        Require(sec.GetProperty("shutDown").GetBoolean()&&!sec.GetProperty("evidence").GetBoolean()&&sec.GetProperty("activeCameras").GetInt32()==0&&sec.GetProperty("enabledDetectors").GetInt32()==0,"SecuritySystem.ShutDown should disable all 28 cameras and 12 detectors and clear evidence");

        // 3. Trespass -> HidingSpot -> LightSwitch (toggle + sabotage) -> Info Bug -> PhoneJammer -> SanityPills!
        var trIn=Call("Trespass",0,1);
        Require(trIn.GetProperty("yandere").GetProperty("trespassing").GetBoolean(),"TrespassScript should set Trespassing=true on enter");
        var trOut=Call("Trespass",0,0);
        Require(!trOut.GetProperty("yandere").GetProperty("trespassing").GetBoolean(),"TrespassScript should set Trespassing=false on exit");

        var hid=Call("Hide");
        Require(hid.GetProperty("yandere").GetProperty("hiding").GetBoolean(),"HidingSpotScript should set Yandere.Hiding=true");

        int lsId=lightSwitches.Keys.First();
        Call("LightSwitch",lsId,0);
        Require(lightSwitches[lsId].Script.Child("BathroomLight").Int("active")==0,"LightSwitchScript should toggle BathroomLight off");
        Call("LightSwitch",lsId,1);
        Require(lightSwitches[lsId].Script.Child("Panel").Int("useGravity")!=0,"Screwdriver should sabotage LightSwitch panel");

        var bug=Call("PlaceBug");
        Require(bug.GetProperty("yandere").GetProperty("pantyShots").GetInt32()>=5,"BugScript should grant +5 Info Points");

        var jam=Call("ActivateJammer");
        Require(jam.GetProperty("yandere").GetProperty("jammed").GetBoolean(),"PhoneJammerScript should set StudentManager.Jammed=true");

        var pills=Call("TakeSanityPills");
        Require(pills.GetProperty("yandere").GetProperty("sanityPills").GetBoolean()&&pills.GetProperty("yandere").GetProperty("cheats").GetInt32()>=2,"SanityPillsScript should grant SanityPills and increment Alphabet.Cheats");

        // 4. Threats & Modes: DelinquentManager aggro, Nemesis Start, Journalist corpse freeze, SNAP student attack + Senpai kill, LowRepGameOver!
        var dq=Call("DelinquentAggro");
        Require(dq.GetProperty("delinquentMgr").GetProperty("aggro").GetBoolean(),"DelinquentManager should trigger aggro when Attacker runs");

        Call("NemesisStart");
        Require(nemesisScript!.Child("NemesisHair").Int("active")!=0,"NemesisScript.Start should activate NemesisHair");

        var jr=Call("JournalistCheck");
        Require(jr.GetProperty("journalist").GetProperty("freeze").GetBoolean()&&jr.GetProperty("journalist").GetProperty("hasCorpse").GetBoolean(),"JournalistScript should freeze when spotting an unconcealed corpse at the gate");

        var snapStu=Call("SnapAttack",0,22);
        Require(snapStu.GetProperty("snapped").GetProperty("attacking").GetBoolean()&&snapStu.GetProperty("snapped").GetProperty("attacks").GetInt32()==1,"SnapStudentScript should start SNAP attack on regular student");
        var snapSen=Call("SnapAttack",0,1);
        Require(snapSen.GetProperty("snapped").GetProperty("killingSenpai").GetBoolean(),"SnapStudentScript should start KillingSenpai when armed near Senpai");

        var lr=Call("LowRepGameOver");
        Require(lr.GetProperty("lowRep").GetProperty("phase").GetInt32()==1,"LowRepGameOverScript should advance from Phase 0 to Phase 1");

        Console.WriteLine($"StealthThreats OK cams={securityCameras.Count} detectors={metalDetectors.Count} trespass={trespassZones.Count} bugs={infoBugs.Count}");
    }
}
