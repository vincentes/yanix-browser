using System.Text.Json;

sealed partial class Player
{
    public void TestEliminations(string[] args)
    {
        if(nav==null)
            PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        static void Require(bool ok,string msg){if(!ok)throw new Exception("Elimination check failed: "+msg);}
        JsonElement Call(string cmd,int id=0,int arg=0,float val=0f)=>
            JsonSerializer.Deserialize<JsonElement>(SchoolElimination(cmd,id,arg,val));

        // 1. Verify discovery of all environmental elimination systems in SchoolScene.
        var init=Call("List");
        var swList=init.GetProperty("switches").EnumerateArray().ToArray();
        var outList=init.GetProperty("outlets").EnumerateArray().ToArray();
        var coolerList=init.GetProperty("coolers").EnumerateArray().ToArray();
        var vendList=init.GetProperty("vendingSabotage").EnumerateArray().ToArray();
        var btList=init.GetProperty("blowtorches").EnumerateArray().ToArray();
        var gasList=init.GetProperty("gasLeaks").EnumerateArray().ToArray();
        var barrelList=init.GetProperty("barrels").EnumerateArray().ToArray();
        var fallList=init.GetProperty("fallingObjects").EnumerateArray().ToArray();
        var fanList=init.GetProperty("fanCovers").EnumerateArray().ToArray();
        var ropeList=init.GetProperty("cutRopes").EnumerateArray().ToArray();
        var drainList=init.GetProperty("drainPools").EnumerateArray().ToArray();
        var fountList=init.GetProperty("fountains").EnumerateArray().ToArray();
        var showerList=init.GetProperty("emergencyShowers").EnumerateArray().ToArray();

        Require(swList.Length>=10,$"expected >=10 power switches, got {swList.Length}");
        Require(outList.Length>=10,$"expected >=10 power outlets, got {outList.Length}");
        Require(init.GetProperty("puddles").GetInt32()>=10,"expected electrified puddles");
        Require(coolerList.Length>=1,"expected water cooler");
        Require(vendList.Length>=1,"expected sabotageable vending machine");
        Require(init.GetProperty("matches").GetInt32()>=1,"expected match triggers");
        Require(btList.Length>=1,"expected blowtorches");
        Require(gasList.Length>=1,"expected gas leak");
        Require(barrelList.Length>=1,"expected barrel");
        Require(fallList.Length>=1,"expected falling objects");
        Require(init.GetProperty("crushers").GetInt32()>=1,"expected student crusher");
        Require(fanList.Length>=1,"expected rooftop fan cover");
        Require(ropeList.Length>=1,"expected cuttable rope");
        Require(drainList.Length>=1,"expected pool drain");
        Require(init.GetProperty("poolSigns").GetInt32()>=1,"expected pool sign");
        Require(fountList.Length>=1,"expected fountain");
        Require(showerList.Length>=1,"expected emergency shower");

        // 2. Electrocution chain: PlugIn power strip -> Sabotage with screwdriver -> Flip power switch -> Electrocute student 23!
        int outId=outList[0].GetProperty("id").GetInt32();
        var outletSlot=powerOutlets[outId].Script;
        var linkedSwitch=outletSlot.Child("PowerSwitch");
        linkedSwitch["On"]=0;
        var elecPick=new Slot{{"Electronic",1},{"Yandere",root},{"cleanup",1}};
        var elecGo=elecPick.Child("gameObject");elecGo["active"]=1;
        elecPick["transform"]=elecGo.Child("transform");
        elecPick["Prompt"]=PreparePrompt(new Slot());
        elecPick.Child("MyCollider");elecPick.Child("MyRigidbody");
        elecPick["Outline"]=new object?[]{new Slot()};
        root["PickUp"]=elecPick;
        var plugged=Call("PlugOutlet",outId);
        Require(plugged.GetProperty("outlets").EnumerateArray().First(o=>o.GetProperty("id").GetInt32()==outId).GetProperty("pluggedIn").GetBoolean(),"PowerOutlet should plug in power strip");

        var screwdriver=props.Values.FirstOrDefault(p=>p.Type=="WeaponScript"&&p.Script.Int("WeaponID")==6)?.Script??new Slot{{"WeaponID",6}};
        root["Armed"]=1;root["Equipped"]=1;root["EquippedWeapon"]=screwdriver;root.ArrayOf("Weapon")[1]=screwdriver;
        var sabotaged=Call("SabotageOutlet",outId);
        Require(sabotaged.GetProperty("outlets").EnumerateArray().First(o=>o.GetProperty("id").GetInt32()==outId).GetProperty("sabotaged").GetBoolean(),"Screwdriver should sabotage power outlet");

        int swId=powerSwitches.Values.FirstOrDefault(p=>p.Script==linkedSwitch)?.Key??swList[0].GetProperty("id").GetInt32();
        var swSlot=powerSwitches[swId].Script;
        swSlot["On"]=0;
        swSlot.Child("PowerOutlet")["SabotagedOutlet"]=outletSlot.Child("SabotagedOutlet");
        swSlot.Child("DrinkingFountain").Child("Puddle").Child("gameObject")["active"]=1;
        swSlot.Child("DrinkingFountain").Child("Puddle").Child("transform")["position"]=Vec(0,0,0);
        var flipped=Call("ToggleSwitch",swId);
        Require(flipped.GetProperty("switches").EnumerateArray().First(s=>s.GetProperty("id").GetInt32()==swId).GetProperty("on").GetBoolean(),"PowerSwitch should toggle ON");

        int puddleId=electricPuddles.Keys.First();
        Call("Electrocute",puddleId,23);
        var st23=(Slot)manager.ArrayOf("Students")[23]!;
        Require(st23.Int("Electrified")!=0,"ElectrifiedPuddle should electrocute student 23");

        // 3. Sabotage Vending Machine + Fill WaterCooler with Gasoline.
        int vendId=vendList[0].GetProperty("id").GetInt32();
        var vSab=Call("SabotageVending",vendId);
        Require(vSab.GetProperty("vendingSabotage").EnumerateArray().First(v=>v.GetProperty("id").GetInt32()==vendId).GetProperty("sabotaged").GetBoolean(),"Screwdriver should sabotage vending machine");
        root["Armed"]=0;root["Equipped"]=0;root["EquippedWeapon"]=null;root.ArrayOf("Weapon")[1]=null;

        int coolerId=coolerList[0].GetProperty("id").GetInt32();
        waterCoolers[coolerId].Script["Empty"]=1;
        var jerry=additives.Values.FirstOrDefault(a=>a.Script.Int("JerryCan")!=0)?.Script
            ??new Slot{{"JerryCan",1},{"Bucket",null}};
        root["PickUp"]=jerry;
        var filledCooler=Call("FillWaterCooler",coolerId);
        var cState=filledCooler.GetProperty("coolers").EnumerateArray().First(c=>c.GetProperty("id").GetInt32()==coolerId);
        Require(!cState.GetProperty("empty").GetBoolean()&&cState.GetProperty("gasoline").GetBoolean(),"JerryCan should fill water cooler with gasoline");
        root["PickUp"]=null;

        // 4. Fire / Gas: MatchTrigger combusts gasoline-soaked student 24, Blowtorch 5s cauterization, GasLeak explosion, Barrel drop.
        int matchId=matchTriggers.Keys.First();
        Call("IgniteStudent",matchId,24);
        var st24=(Slot)manager.ArrayOf("Students")[24]!;
        Require(st24.Int("Burning")!=0&&st24.Int("Dying")!=0,"MatchTrigger should combust gasoline-soaked student 24");

        int btId=btList[0].GetProperty("id").GetInt32();
        Call("Cauterize",btId);
        var btDone=Call("Tick",0,0,5.5f);
        Require(!btDone.GetProperty("blowtorches").EnumerateArray().First(b=>b.GetProperty("id").GetInt32()==btId).GetProperty("enabled").GetBoolean(),"Blowtorch should finish after 5s");
        Require(root.Int("Cauterizing")==0,"Yandere.Cauterizing should clear after blowtorch completes");

        int gasId=gasList[0].GetProperty("id").GetInt32();
        var flamePick=new Slot{{"OpenFlame",1}};
        flamePick.Child("Flame").Child("gameObject")["active"]=1;
        root["PickUp"]=flamePick;
        var boom=Call("TriggerGasLeak",gasId);
        Require(boom.GetProperty("gasLeaks").EnumerateArray().First(g=>g.GetProperty("id").GetInt32()==gasId).GetProperty("exploded").GetBoolean(),"Open flame should ignite GasLeak explosion");
        root["PickUp"]=null;

        int barrelId=barrelList[0].GetProperty("id").GetInt32();
        SchoolDisposal("Carry",25);
        var loadedBarrel=Call("LoadBarrel",barrelId);
        Require(loadedBarrel.GetProperty("barrels").EnumerateArray().First(b=>b.GetProperty("id").GetInt32()==barrelId).GetProperty("hasCorpse").GetBoolean(),"Barrel should accept carried corpse");
        Call("Tick",0,0,0.2f);

        // 5. Crushing / Fan: CutRope with knife -> FallingObject Senpai dodge (1) + crush student 26 -> Mecha crush student 27 -> FanCover Osana murder (11)!
        int ropeId=ropeList[0].GetProperty("id").GetInt32();
        var knife=props.Values.First(p=>p.Type=="WeaponScript"&&p.Script.Int("Type")==1).Script; // WeaponType.Knife == 1
        root["Armed"]=1;root["Equipped"]=1;root["EquippedWeapon"]=knife;root.ArrayOf("Weapon")[1]=knife;
        var cut=Call("CutRope",ropeId);
        Require(!cut.GetProperty("cutRopes").EnumerateArray().First(r=>r.GetProperty("id").GetInt32()==ropeId).GetProperty("enabled").GetBoolean(),"Knife should cut rope");

        int fallId=fallList[0].GetProperty("id").GetInt32();
        Call("CrushStudent",fallId,1);
        var senpai=(Slot)manager.ArrayOf("Students")[1]!;
        Require(senpai.Int("Dodging")!=0,"Senpai should dodge falling object");
        Call("CrushStudent",fallId,26);
        var st26=(Slot)manager.ArrayOf("Students")[26]!;
        Require(st26.Int("Alive")==0&&st26.Int("DeathType")!=0,"FallingObject should crush student 26");

        int crusherId=crushers.Keys.First();
        Call("MechaCrush",crusherId,27,6f);
        var st27=(Slot)manager.ArrayOf("Students")[27]!;
        Require(st27.Int("Alive")==0&&st27.Child("Ragdoll").Int("Dismembered")!=0,"High-speed Mecha should crush and dismember student 27");

        int fanId=fanList[0].GetProperty("id").GetInt32();
        root["Armed"]=1;root["Equipped"]=1;root["EquippedWeapon"]=screwdriver;root.ArrayOf("Weapon")[1]=screwdriver;
        var osana=(Slot)manager.ArrayOf("Students")[11]!;
        var fanStart=Call("FanMurder",fanId);
        var fanDone=Call("Tick",0,0,12f);
        var fanState=fanDone.GetProperty("fanCovers").EnumerateArray().First(f=>f.GetProperty("id").GetInt32()==fanId);
        if(manager.Int("Eighties")!=0||manager.Int("Week")>1){
            Require(fanStart.GetProperty("note").GetString()=="Unavailable"&&!fanState.GetProperty("enabled").GetBoolean()&&
                !fanState.GetProperty("explosion").GetBoolean(),"Fan should stay disabled outside the modern first week");
        }else{
            Require(fanState.GetProperty("explosion").GetBoolean()&&!fanState.GetProperty("enabled").GetBoolean(),"FanCoverScript should complete Osana fan elimination");
            Require(osana.Child("Ragdoll").Int("Decapitated")!=0,"FanCoverScript should decapitate Osana");
        }
        root["Armed"]=0;root["Equipped"]=0;root["EquippedWeapon"]=null;root.ArrayOf("Weapon")[1]=null;

        // 6. Pool / Fountain / EmergencyShower: DrainPool recovers drowned rival -> PoolSign turns away sunbather -> FountainDrown -> EmergencyShower!
        int drainId=drainList[0].GetProperty("id").GetInt32();
        ((Slot)manager.ArrayOf("Students")[manager.Int("RivalID")]!)["DeathType"]=3; // DeathType.Drowning == 3
        Call("DrainPool",drainId);
        var drained=Call("Tick",0,0,4f);
        Require(!drained.GetProperty("drainPools").EnumerateArray().First(d=>d.GetProperty("id").GetInt32()==drainId).GetProperty("enabled").GetBoolean(),"DrainPool should finish recovering drowned rival");

        int signId=poolSigns.Keys.First();
        var sign=poolSigns[signId].Script;
        Require(sign==PoolNotice.Child("PoolSign"),"School must only bind the sign once");
        var signPos=sign.Child("transform")["position"];
        sign["enabled"]=1;
        var st28=(Slot)manager.ArrayOf("Students")[28]!;
        EnsureStudentEliminationFields(st28);
        st28["Alive"]=1;st28["Schoolwear"]=2;st28["Phase"]=0;
        st28.ArrayOf("Actions")[0]=DialogueConstant("StudentActionType","Sunbathe");
        st28.Child("transform")["position"]=signPos;
        poolSigns[signId].Script["Timer"]=4.9f;
        Call("Tick",0,0,0.3f);
        Require(dialogueSubtitle.Read("Speaker")==st28&&dialogueSubtitle.Child("Label").Read("text")?.ToString()?.Contains("closed")==true,
            "PoolSign should deter sunbathing student with their own reaction");

        int fountId=fountList[0].GetProperty("id").GetInt32();
        var fdStart=Call("FountainDrown",fountId);
        var fStartState=fdStart.GetProperty("fountains").EnumerateArray().First(f=>f.GetProperty("id").GetInt32()==fountId);
        Require(fStartState.GetProperty("drowning").GetBoolean(),"FountainScript should start drowning sequence");
        var fdDone=Call("Tick",0,0,10f);
        Require(!fdDone.GetProperty("fountains").EnumerateArray().First(f=>f.GetProperty("id").GetInt32()==fountId).GetProperty("drowning").GetBoolean(),"FountainScript drowning should finish after 9s");

        int showerId=showerList[0].GetProperty("id").GetInt32();
        root["Schoolwear"]=2;root["bloodiness"]=50f;
        var shStart=Call("EmergencyShower",showerId);
        Require(shStart.GetProperty("emergencyShowers").EnumerateArray().First(s=>s.GetProperty("id").GetInt32()==showerId).GetProperty("bathing").GetBoolean(),"EmergencyShower should start bathing when bloody in swimsuit");

        Console.WriteLine($"Eliminations OK switches={swList.Length} outlets={outList.Length} fan=1 drain=1 fountain=1");
    }
}
