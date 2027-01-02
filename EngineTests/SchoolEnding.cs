using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void TestSchoolEnding(string[] args){
        fuel=900000;Run("GameGlobals","set_EightiesTutorial",null,0);Run("DateGlobals","set_Weekday",null,1);Load("SchoolScene");Clock(30);
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if(people[7].Finished)WaitForCampusTime(8,0,false);
        int limit=police.Int("DeathLimit");

        var targets=order.Where(p=>p.Id>1&&p.Id!=21&&!p.Finished).OrderBy(p=>p.Id).Take(limit).ToArray();
        // Route every earlier result through a live controller. Position
        // defenders at the device trigger, as in the school collision tests.
        EventRequire(targets.Length==limit,"Not enough students on Monday");
        void Use(string command,int site){
            var option=CurrentCampusActions().Single(a=>a.Key==command&&a.Site==site);
            IndirectStand(nav!.Point(nav.Nearest(option.At)));
            EventRequire(IndirectCall(command,site).GetProperty("ok").GetBoolean(),"Missing "+command);
        }
        void Equip(int id){
            IndirectStand(At(props[id].Script.Child("transform")));
            Carry("Take",id);
            EventRequire(Equipped==props[id].Script,"Not equipped "+id);
        }
        Use("TakeDevice",276298);Use("PlugOutlet",281801);
        Equip(278513);Use("PowerOff",281711);Use("SabotageOutlet",281801);
        Carry("Drop",0);
        Equip(278707);Use("LeakFountain",282112);Carry("Drop",0);
        var contact=At(powerSwitches[281711].Script.Child("Electricity").Child("transform"));
        foreach(var p in targets.Where(p=>p.Script.Int("Teacher")!=0||p.Script.Int("Strength")==9)){
            p.Position=contact;p.Transform["position"]=Values(contact);
            Use("PowerOn",281711);
            IndirectStand(contact+Vector3.UnitZ*2);
            for(int i=0;i<115&&!p.Finished;i++)StepCampusActions(.1f);
            EventRequire(p.Finished&&p.Script.Int("DeathType")==5,"Missing device result "+p.Id);
        }
        Equip(277223);
        foreach(var p in targets.Where(p=>!p.Finished)){
            IndirectStand(p.Position-Pos(Facing(p.Yaw)));
            var hit=Encounter(p.Id,[]);
            EventRequire(p.Finished,"Controller failed for "+p.Id+" "+hit);
        }
        Clock(1);
        EventRequire(!dayEnded&&police.Int("Deaths")==limit,"Threshold triggered early");
        if(args.Contains("save"))SaveIndirectTest();
        var hero=people[1].Script;
        var last=people[21];
        IndirectStand(last.Position-Pos(Facing(last.Yaw)));
        if(Equipped==null)Carry("Take",277223);
        // Encounter finishes by advancing the clock, so hold the transition
        // only in the negative test while each native guard is checked.
        bool guards=args.Contains("guards");
        if(guards)police["Invalid"]=1;
        var result=Encounter(last.Id,[]);
        EventRequire(last.Finished&&police.Int("Deaths")==limit+1,"Final interaction failed "+result);
        if(guards){
            police["Invalid"]=0;
            foreach(var pair in new (Slot comp,string field,int value)[]{
                (police,"Invalid",1),(root,"Egg",1),(root,"Noticed",1),
                (schoolClock,"Weekday",2),(manager,"Week",2),(hero,"Alarmed",1),(hero,"Fleeing",1),(hero.Child("gameObject"),"active",0)}){
                var old=pair.comp.Read(pair.field);
                pair.comp[pair.field]=pair.value;
                Clock(1);
                EventRequire(!dayEnded&&police.Int("GenocideEnding")==0,"Invalid run passed "+pair.field);
                pair.comp[pair.field]=old;
            }
            Clock(1);
        }
        EventRequire(dayEnded&&police.Int("GenocideEnding")!=0,"Ending did not start");
        var next=JsonSerializer.Deserialize<JsonElement>(EndSchool("Results"));
        EventRequire(scene=="GenocideScene"&&next.GetProperty("scene").GetString()==scene,"Unexpected ending transition");
        for(int i=0;i<300&&scene=="GenocideScene";i++)Tick("A",60,1/30f,true);
        EventRequire(scene=="CreditsScene"&&preferences.Int("Genocide")==1,"Missing credits or checklist "+scene);
        Console.WriteLine("Ending follow-up "+scene);
    }
}
