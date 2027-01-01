using System.Text.Json;

sealed partial class Player
{
    public void TestSocialFrame(string[] args){
        static void Require(bool ok,string msg){if(!ok)throw new Exception("Social/Frame check failed: "+msg);}
        JsonElement Call(string cmd,int id=0,int arg=0,float val=0)=>JsonDocument.Parse(SchoolSocial(cmd,id,arg,val)).RootElement;

        // 1. Discovery of all 18 Milestone 6 script categories.
        var st=Call("State");
        var counts=st.GetProperty("counts");
        Require(counts.GetProperty("dating").GetInt32()==1,"Expected DatingMinigameScript");
        Require(counts.GetProperty("advice").GetInt32()==1,"Expected AdviceWindowScript");
        Require(counts.GetProperty("results").GetInt32()==1,"Expected MatchmakingResultsWindowScript");
        Require(counts.GetProperty("suitorBoosts").GetInt32()==3,"Expected 3 SuitorBoostScripts");
        Require(counts.GetProperty("roseBush").GetInt32()==1,"Expected RoseBushScript");
        Require(counts.GetProperty("noteLockers").GetInt32()>=1,"Expected NoteLockerScript");
        Require(counts.GetProperty("noteWindow").GetInt32()==1,"Expected NoteWindowScript");
        Require(counts.GetProperty("findLocker").GetInt32()==1,"Expected FindStudentLockerScript");
        Require(counts.GetProperty("rings").GetInt32()>=1,"Expected RingScript");
        Require(counts.GetProperty("ringTheft").GetInt32()==1,"Expected RingTheftScript");
        Require(counts.GetProperty("idCard").GetInt32()==1,"Expected IDCardScript");
        Require(counts.GetProperty("answerSheet").GetInt32()==1,"Expected AnswerSheetScript");
        Require(counts.GetProperty("safe").GetInt32()==1,"Expected SafeScript");
        Require(counts.GetProperty("lockpicks").GetInt32()>=1,"Expected LockpickScript");
        Require(counts.GetProperty("cigs").GetInt32()==1,"Expected CigsScript");
        Require(counts.GetProperty("sake").GetInt32()==1,"Expected SakeScript");

        // 2. Matchmaking / Dating: DatingMinigame Start & Affection -> AdviceWindow Start & navigation -> MatchmakingResultsWindow close -> SuitorBoost -> RoseBush!
        var dStart=Call("StartDating",0,0,55f);
        Require(dStart.GetProperty("dating").GetProperty("initialized").GetBoolean()&&dStart.GetProperty("dating").GetProperty("affectionLevel").GetInt32()==3,"DatingMinigame should compute AffectionLevel 3 for affection 55");

        var advStart=Call("AdviceStart");
        Require(advStart.GetProperty("advice").GetProperty("initialized").GetBoolean(),"AdviceWindow should initialize");
        var advNav=Call("AdviceInput",0,1); // Down -> Selected 2
        Require(advNav.GetProperty("advice").GetProperty("selected").GetInt32()==2,"AdviceWindow should move selection down");
        var resClosed=Call("CloseMatchResults");
        Require(!resClosed.GetProperty("advice").GetProperty("resultsActive").GetBoolean(),"MatchmakingResultsWindow should close on B");

        int boostId=st.GetProperty("suitorBoosts").EnumerateArray().First().GetProperty("id").GetInt32();
        var boosted=Call("SuitorBoost",boostId,6);
        var bEntry=boosted.GetProperty("suitorBoosts").EnumerateArray().First(b=>b.GetProperty("id").GetInt32()==boostId);
        Require(bEntry.GetProperty("taught").GetBoolean()&&!bEntry.GetProperty("boosting").GetBoolean(),"SuitorBoostScript should complete boosting and set TaughtSuitor");
        int bTrait=bEntry.GetProperty("traitId").GetInt32();
        Require(boosted.GetProperty("dating").GetProperty(bTrait==1?"courage":bTrait==2?"wisdom":"strength").GetInt32()>=1,"SuitorBoostScript should increment suitor trait in DatingMinigame");

        var rose=Call("PickRose");
        Require(rose.GetProperty("inventory").GetProperty("rose").GetBoolean(),"RoseBushScript should grant Inventory.Rose");

        // 3. Locker Notes: FindStudentLocker -> LeaveNote via NoteWindow (matching persona!) -> Student checks note -> MeetStudentID set!
        var fl=Call("FindLocker");
        Require(fl.GetProperty("findLocker").GetProperty("finding").GetBoolean(),"FindStudentLockerScript should open StudentInfoMenu.FindingLocker");

        int lockerId=st.GetProperty("noteLockers").EnumerateArray().First().GetProperty("id").GetInt32();
        // Student 22: force Persona=1 (Loner) so NoteSubject=1 (MakingFriends) succeeds cleanly!
        ((Slot)manager.ArrayOf("Students")[22]!)["Persona"]=1;
        var left=Call("LeaveNote",lockerId,22,1f);
        var lState=left.GetProperty("noteLockers").EnumerateArray().First(l=>l.GetProperty("id").GetInt32()==lockerId);
        Require(lState.GetProperty("noteLeft").GetBoolean()&&lState.GetProperty("success").GetBoolean(),"NoteWindowScript should leave a successful note in NoteLockerScript");
        var checkedNote=Call("CheckNote",lockerId);
        Require(checkedNote.GetProperty("meetStudentId").GetInt32()==22,"NoteLockerScript should schedule MeetStudentID 22 after student reads note");

        // 4. Framing & Theft: RingScript, RingTheftScript (steal + return), IDCardScript, AnswerSheetScript (steal + return), SafeScript (key + open + steal docs), Lockpick, Cigs, Sake!
        var r1=Call("StealRing");
        Require(r1.GetProperty("inventory").GetProperty("ring").GetBoolean()&&r1.GetProperty("inventory").GetProperty("ringStolen").GetBoolean(),"RingScript should steal ring");
        root.Child("Inventory")["Ring"]=0;
        var rt1=Call("ToggleRingTheft");
        Require(rt1.GetProperty("inventory").GetProperty("ring").GetBoolean()&&rt1.GetProperty("inventory").GetProperty("ringTheftStolen").GetBoolean(),"RingTheftScript should steal ring");
        var rt2=Call("ToggleRingTheft");
        Require(!rt2.GetProperty("inventory").GetProperty("ring").GetBoolean()&&!rt2.GetProperty("inventory").GetProperty("ringTheftStolen").GetBoolean(),"RingTheftScript should return ring");

        var idc=Call("StealIDCard");
        Require(idc.GetProperty("inventory").GetProperty("idCard").GetBoolean(),"IDCardScript should steal faculty ID card");

        var as1=Call("AnswerSheet");
        Require(as1.GetProperty("answerSheet").GetProperty("hasSheet").GetBoolean()&&as1.GetProperty("answerSheet").GetProperty("doorGapEnabled").GetBoolean()&&!as1.GetProperty("answerSheet").GetProperty("meshPresent").GetBoolean(),"AnswerSheetScript Phase 1 should steal sheet and enable DoorGap");
        var as2=Call("AnswerSheet");
        Require(!as2.GetProperty("answerSheet").GetProperty("hasSheet").GetBoolean()&&as2.GetProperty("answerSheet").GetProperty("meshPresent").GetBoolean(),"AnswerSheetScript Phase 2 should return sheet and restore mesh");

        var skBlocked=Call("SafeKey",0,1); // Headmaster watching -> blocked
        Require(!skBlocked.GetProperty("safe").GetProperty("safeKey").GetBoolean(),"SafeScript should block key theft while Headmaster is present");
        var skOk=Call("SafeKey",0,0); // Headmaster absent -> key taken!
        Require(skOk.GetProperty("safe").GetProperty("safeKey").GetBoolean(),"SafeScript should grant SafeKey when Headmaster is absent");
        var safeOpened=Call("SafeOpen",0,1); // Open safe in MissionMode
        Require(safeOpened.GetProperty("safe").GetProperty("open").GetBoolean()&&safeOpened.GetProperty("safe").GetProperty("rotation").GetSingle()<-100f,"SafeScript should open and swing door");
        var safeStolen=Call("SafeOpen",0,1); // Steal documents
        Require(safeStolen.GetProperty("safe").GetProperty("docsStolen").GetBoolean(),"SafeScript should steal MissionMode documents");

        var lp=Call("PickLockpick");
        Require(lp.GetProperty("inventory").GetProperty("lockpicks").GetInt32()>=1,"LockpickScript should increment Inventory.LockPicks");
        var cg=Call("PickCigs");
        Require(cg.GetProperty("inventory").GetProperty("cigs").GetBoolean(),"CigsScript should grant Inventory.Cigs");
        var sk=Call("PickSake");
        Require(sk.GetProperty("inventory").GetProperty("sake").GetBoolean(),"SakeScript should grant Inventory.Sake");

        Console.WriteLine($"SocialFrame OK boosts={suitorBoosts.Count} lockers={noteLockers.Count} lockpicks={lp.GetProperty("inventory").GetProperty("lockpicks").GetInt32()}");
    }
}
