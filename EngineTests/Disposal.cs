using System.Text.Json;

sealed partial class Player
{
    public void TestDisposal(string[] args)
    {
        if(nav==null)
            PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        static void Require(bool ok,string msg){if(!ok)throw new Exception("Disposal check failed: "+msg);}
        JsonElement Call(string cmd,int id=0,int arg=0,float dt=1f/30)=>
            JsonSerializer.Deserialize<JsonElement>(SchoolDisposal(cmd,id,arg,dt));

        // 1. Verify discovery of all disposal stations in SchoolScene.
        var init=Call("List");
        var chipList=init.GetProperty("chippers").EnumerateArray().ToArray();
        var holeList=init.GetProperty("holes").EnumerateArray().ToArray();
        var lockerList=init.GetProperty("lockers").EnumerateArray().ToArray();
        var dumpList=init.GetProperty("dumpsters").EnumerateArray().ToArray();
        var handleList=init.GetProperty("handles").EnumerateArray().ToArray();
        var roofList=init.GetProperty("rooftops").EnumerateArray().ToArray();
        var manholeList=init.GetProperty("manholes").EnumerateArray().ToArray();
        var maidenList=init.GetProperty("ironMaidens").EnumerateArray().ToArray();
        var freezerList=init.GetProperty("freezers").EnumerateArray().ToArray();
        var tarpList=init.GetProperty("tarps").EnumerateArray().ToArray();

        Require(chipList.Length>=3,$"expected >=3 WoodChipperScripts (woodchipper/acid/kiln), got {chipList.Length}");
        Require(holeList.Length>=9,$"expected >=9 garden holes, got {holeList.Length}");
        Require(lockerList.Length>=10,$"expected >=10 body hiding containers, got {lockerList.Length}");
        Require(dumpList.Length>=1,"expected dumpster");
        Require(handleList.Length>=2,$"expected >=2 dumpster handles, got {handleList.Length}");
        Require(roofList.Length>=10,$"expected >=10 rooftop drop spots, got {roofList.Length}");
        Require(manholeList.Length>=1,"expected manhole");
        Require(maidenList.Length>=1,"expected iron maiden");
        Require(freezerList.Length>=1,"expected walk-in freezer");
        Require(tarpList.Length>=1,"expected tarp");

        int woodId=chipList.First(c=>!c.GetProperty("acid").GetBoolean()&&!c.GetProperty("kiln").GetBoolean()).GetProperty("id").GetInt32();
        int acidId=chipList.First(c=>c.GetProperty("acid").GetBoolean()).GetProperty("id").GetInt32();
        int kilnId=chipList.First(c=>c.GetProperty("kiln").GetBoolean()).GetProperty("id").GetInt32();

        // 2. WoodChipper: place empty bucket, dump corpse (student 2), shred -> fills bucket with blood, victim disposed!
        var emptyBucket=cleanupBuckets.Values.First();
        emptyBucket["Full"]=0;emptyBucket["Bloodiness"]=0f;
        var bPick=emptyBucket.Child("PickUp");
        bPick["Bucket"]=emptyBucket;
        root["PickUp"]=bPick;
        var placed=Call("PlaceBucket",woodId);
        Require(placed.GetProperty("chippers").EnumerateArray().First(c=>c.GetProperty("id").GetInt32()==woodId).GetProperty("hasBucket").GetBoolean(),
            "WoodChipper did not accept empty bucket");

        Call("Carry",2);
        var dumped=Call("DumpChipper",woodId);
        var wcState=dumped.GetProperty("chippers").EnumerateArray().First(c=>c.GetProperty("id").GetInt32()==woodId);
        Require(wcState.GetProperty("occupied").GetBoolean(),"WoodChipper should be occupied after dumping corpse");

        Call("ActivateChipper",woodId);
        var shredded=Call("Tick",0,0,10.5f);
        var wcAfter=shredded.GetProperty("chippers").EnumerateArray().First(c=>c.GetProperty("id").GetInt32()==woodId);
        Require(!wcAfter.GetProperty("shredding").GetBoolean()&&!wcAfter.GetProperty("occupied").GetBoolean(),"WoodChipper should finish shredding");
        Require(wcAfter.GetProperty("victims").GetInt32()==1,"WoodChipper Victims should be 1");
        Require(emptyBucket.Int("Full")!=0&&emptyBucket.Num("Bloodiness")>=100f,"WoodChipper should fill bucket with blood");

        // 3. Acid Vat: dissolve corpse (student 3) + dissolve bloody weapon + dissolve dismembered body part (student 4).
        Call("Carry",3);
        var acidDumped=Call("DumpChipper",acidId);
        var acidAfter=acidDumped.GetProperty("chippers").EnumerateArray().First(c=>c.GetProperty("id").GetInt32()==acidId);
        Require(acidAfter.GetProperty("victims").GetInt32()==1&&!acidAfter.GetProperty("occupied").GetBoolean(),"AcidVat should immediately dissolve corpse");

        // Dismember student 4 and dissolve a limb in AcidVat.
        var dism=Call("Dismember",4);
        Require(dism.GetProperty("spawnedParts").GetInt32()>=6,$"Dismember should spawn 6 body parts, got {dism.GetProperty("spawnedParts").GetInt32()}");
        police["BodyParts"]=6;
        Call("TakeBodyPart",4);
        var acidLimb=Call("Dissolve",acidId);
        var acidAfterLimb=acidLimb.GetProperty("chippers").EnumerateArray().First(c=>c.GetProperty("id").GetInt32()==acidId);
        Require(acidAfterLimb.GetProperty("limbs").GetInt32()==1,"AcidVat should dissolve body part");
        Require(acidLimb.GetProperty("bodyParts").GetInt32()==5,"AcidVat should decrement Police.BodyParts");

        // 4. Art Room Kiln: dump corpse (student 5), close lid -> starts 60s BurnTimer, counts victims.
        Call("Carry",5);
        Call("DumpChipper",kilnId);
        var kilnTick=Call("Tick",0,0,1.5f);
        var kilnState=kilnTick.GetProperty("chippers").EnumerateArray().First(c=>c.GetProperty("id").GetInt32()==kilnId);
        Require(kilnState.GetProperty("victims").GetInt32()==1,"ArtRoomKiln should burn corpse");
        Require(kilnState.GetProperty("burnTimer").GetSingle()>0f,"ArtRoomKiln should start BurnTimer");

        // 5. GardenHoleScript: dig hole with Shovel (WeaponID == 10), place corpse (student 6), bury!
        int holeId=holeList[0].GetProperty("id").GetInt32();
        var shovelWep=props.Values.First(p=>p.Type=="WeaponScript"&&p.Script.Int("WeaponID")==10).Script;
        root["Armed"]=1;root["Equipped"]=1;root["EquippedWeapon"]=shovelWep;root.ArrayOf("Weapon")[1]=shovelWep;
        var dug=Call("DigHole",holeId);
        Require(dug.GetProperty("holes").EnumerateArray().First(h=>h.GetProperty("id").GetInt32()==holeId).GetProperty("dug").GetBoolean(),"Shovel should dig garden hole");
        Call("DropInHole",holeId,6);
        var buried=Call("DigHole",holeId);
        var hAfter=buried.GetProperty("holes").EnumerateArray().First(h=>h.GetProperty("id").GetInt32()==holeId);
        Require(!hAfter.GetProperty("dug").GetBoolean()&&hAfter.GetProperty("victimId").GetInt32()==6&&!hAfter.GetProperty("enabled").GetBoolean(),
            "Burying corpse in GardenHole should record VictimID and disable hole");
        root["Armed"]=0;root["Equipped"]=0;root["EquippedWeapon"]=null;root.ArrayOf("Weapon")[1]=null;

        // 6. BodyHidingLockerScript: hide corpse (student 7) in locker, close door, then retrieve corpse!
        int lockerId=lockerList.First(l=>l.GetProperty("kind").GetString()=="locker").GetProperty("id").GetInt32();
        Call("Carry",7);
        var hid=Call("HideLocker",lockerId);
        var lState=hid.GetProperty("lockers").EnumerateArray().First(l=>l.GetProperty("id").GetInt32()==lockerId);
        Require(lState.GetProperty("occupied").GetBoolean()&&lState.GetProperty("studentId").GetInt32()==7,"Locker should hold student 7");
        var closedLocker=Call("Tick",0,0,3f);
        Require(closedLocker.GetProperty("lockers").EnumerateArray().First(l=>l.GetProperty("id").GetInt32()==lockerId).GetProperty("rotation").GetSingle()==0f,"Locker door should close");
        var retrieved=Call("HideLocker",lockerId);
        Require(!retrieved.GetProperty("lockers").EnumerateArray().First(l=>l.GetProperty("id").GetInt32()==lockerId).GetProperty("occupied").GetBoolean(),"Retrieving corpse should empty locker");

        // 7. Dumpster + Handle + RooftopCorpseDisposal + FallChecker: slide dumpster, open, drop corpse (student 8), fill with garbage!
        int dumpId=dumpList[0].GetProperty("id").GetInt32();
        int handleId=handleList[0].GetProperty("id").GetInt32();
        int roofId=roofList[0].GetProperty("id").GetInt32();
        Call("SlideDumpster",handleId,1,0.5f);
        var openedDump=Call("ToggleDumpster",dumpId);
        Require(openedDump.GetProperty("dumpsters").EnumerateArray().First(d=>d.GetProperty("id").GetInt32()==dumpId).GetProperty("open").GetBoolean(),"Dumpster should open");
        Call("Carry",8);
        var roofDropped=Call("RooftopDrop",roofId);
        Require(roofDropped.GetProperty("dumpsters").EnumerateArray().First(d=>d.GetProperty("id").GetInt32()==dumpId).GetProperty("hasCorpse").GetBoolean(),
            "Rooftop drop should land corpse in open dumpster via FallChecker");
        var garbagePick=new Slot{{"Garbage",1}};
        garbagePick.Child("gameObject")["active"]=1;
        root["PickUp"]=garbagePick;
        Call("FillDumpster",dumpId);
        var filledDump=Call("Tick",0,0,2f);
        var dAfter=filledDump.GetProperty("dumpsters").EnumerateArray().First(d=>d.GetProperty("id").GetInt32()==dumpId);
        Require(!dAfter.GetProperty("fill").GetBoolean()&&dAfter.GetProperty("missing").GetInt32()==8,"Filling dumpster should conceal student 8 as missing");
        root["PickUp"]=null;

        // 8. ManholeScript: pry open with Crowbar (WeaponID == 19), dump corpse (student 9), tick sewer disposal!
        int manholeId=manholeList[0].GetProperty("id").GetInt32();
        var crowbar=props.Values.FirstOrDefault(p=>p.Type=="WeaponScript"&&p.Script.Int("WeaponID") is 19 or 29)?.Script
            ??new Slot{{"WeaponID",19}};
        root["Armed"]=1;root["Equipped"]=1;root["EquippedWeapon"]=crowbar;root.ArrayOf("Weapon")[1]=crowbar;
        var openedManhole=Call("OpenManhole",manholeId);
        Require(openedManhole.GetProperty("manholes").EnumerateArray().First(m=>m.GetProperty("id").GetInt32()==manholeId).GetProperty("open").GetBoolean(),"Crowbar should open manhole");
        root["Armed"]=0;root["Equipped"]=0;root["EquippedWeapon"]=null;root.ArrayOf("Weapon")[1]=null;
        Call("Carry",9);
        Call("DumpManhole",manholeId);
        var flushed=Call("Tick",0,0,5.5f);
        var mhAfter=flushed.GetProperty("manholes").EnumerateArray().First(m=>m.GetProperty("id").GetInt32()==manholeId);
        Require(mhAfter.GetProperty("victims").GetInt32()==1&&mhAfter.GetProperty("sewerTimer").GetSingle()<=0f,"Manhole should dispose of student 9 down sewer");

        // 9. IronMaidenScript: shove student 21 inside (needs PhysicalGrade > 0), slam shut -> bloody, open -> spit out, clean with bleached mop!
        int maidenId=maidenList[0].GetProperty("id").GetInt32();
        root.Child("Class")["PhysicalGrade"]=1;
        Call("ShoveIronMaiden",maidenId,21);
        var maidenSlammed=Call("Tick",0,0,8f);
        var imState=maidenSlammed.GetProperty("ironMaidens").EnumerateArray().First(m=>m.GetProperty("id").GetInt32()==maidenId);
        Require(imState.GetProperty("shut").GetBoolean()&&imState.GetProperty("bloody").GetBoolean(),"IronMaiden should slam shut and become bloody");
        Call("OpenIronMaiden",maidenId);
        var maidenOpened=Call("Tick",0,0,5f);
        var imOpen=maidenOpened.GetProperty("ironMaidens").EnumerateArray().First(m=>m.GetProperty("id").GetInt32()==maidenId);
        Require(!imOpen.GetProperty("shut").GetBoolean()&&!imOpen.GetProperty("hasCorpse").GetBoolean(),"Opening IronMaiden should spit corpse out");

        // Clean bloody IronMaiden with a bleached mop!
        var mopSlot=mops.Values.First().Script;
        mopSlot["Bleached"]=1;mopSlot["Bloodiness"]=0f;
        root["PickUp"]=mopSlot.Child("PickUp");root["Mop"]=mopSlot;
        Call("CleanIronMaiden",maidenId);
        var maidenClean=Call("Tick",0,0,3f);
        var imClean=maidenClean.GetProperty("ironMaidens").EnumerateArray().First(m=>m.GetProperty("id").GetInt32()==maidenId);
        Require(!imClean.GetProperty("bloody").GetBoolean(),"Bleached mop should clean IronMaiden");
        Require(mopSlot.Num("Bloodiness")>=100f,"Cleaning IronMaiden should saturate mop bloodiness");
        root["PickUp"]=null;root["Mop"]=null;

        // 10. FreezerKillScript: shove student 22 into walk-in freezer -> freezes victim -> open door!
        int freezerId=freezerList[0].GetProperty("id").GetInt32();
        Call("ShoveFreezer",freezerId,22);
        var frozen=Call("Tick",0,0,42f);
        var fzState=frozen.GetProperty("freezers").EnumerateArray().First(f=>f.GetProperty("id").GetInt32()==freezerId);
        Require(fzState.GetProperty("phase").GetInt32()==0&&fzState.GetProperty("alpha").GetSingle()>0f,"FreezerKillScript should complete freeze sequence");
        var st22=(Slot)manager.ArrayOf("Students")[22]!;
        Require(st22.Int("DeathCause")==12,"Frozen student should have DeathCause == 12");
        Call("OpenFreezer",freezerId);
        var fzOpened=Call("Tick",0,0,3f);
        Require(!fzOpened.GetProperty("freezers").EnumerateArray().First(f=>f.GetProperty("id").GetInt32()==freezerId).GetProperty("shut").GetBoolean(),"Walk-in freezer door should open");

        // 11. TarpScript: unwrap Science Club tarp -> enables MechaScript!
        int tarpId=tarpList[0].GetProperty("id").GetInt32();
        var unwrapped=Call("UnwrapTarp",tarpId);
        var tpState=unwrapped.GetProperty("tarps").EnumerateArray().First(t=>t.GetProperty("id").GetInt32()==tarpId);
        Require(tpState.GetProperty("unwrap").GetBoolean()&&tpState.GetProperty("mechaEnabled").GetBoolean(),"Unwrapping tarp should enable MechaScript");

        Console.WriteLine($"Disposal OK chippers={chipList.Length} holes={holeList.Length} lockers={lockerList.Length} rooftops={roofList.Length} manholes={manholeList.Length} maidens={maidenList.Length} freezers={freezerList.Length}");
    }
}
