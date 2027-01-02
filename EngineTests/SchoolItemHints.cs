using System.Text.Json;
using System.Numerics;

sealed partial class Player
{
    public void TestConfiscatedTool(){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        const int tool=279819;
        var where=WitnessOrigin;
        PlaceWitness(91,0,2,MathF.PI);
        var teacher=people[91];
        teacher.Paused=true;
        teacher.Script["Indoors"]=1;
        int[] blocked=order.Where(p=>p.Id!=91).Select(p=>p.Id).ToArray();
        float[] frame=[where.X,where.Y,where.Z,0,0,0,0,0,0];
        ReactionFrame(.05f,frame,blocked);
        var picked=JsonSerializer.Deserialize<JsonElement>(Carry("Take",tool));
        EventRequire(picked.GetProperty("hint").GetProperty("title").GetString()=="Manhole Tool","Missing tool hint");
        for(int tick=0;tick<60&&Equipped!=null;tick++)ReactionFrame(.05f,frame,blocked);
        var item=props[tool];
        EventRequire(teacher.Script.Int("Alarmed")!=0&&Equipped==null&&OnFloor(item),"Teacher did not confiscate the tool");
        var spot=At(item.Script.Child("transform"));
        EventRequire(Vector3.Distance(spot,new(-28.7075f,1,5.45f))<.01f,$"Wrong faculty box position {spot}");
        EventRequire(HeldItemHint()==null,"Confiscated item hint stayed visible");
        Console.WriteLine("PASS teacher returned the tool to the faculty box");
    }

    public void TestItemHints(){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        JsonElement CarryState(string command,int id=0)=>JsonSerializer.Deserialize<JsonElement>(Carry(command,id));
        JsonElement Live()=>JsonSerializer.Deserialize<JsonElement>(Clock(0))[11];
        string? Title(JsonElement hint)=>hint.ValueKind==JsonValueKind.Null?null:hint.GetProperty("title").GetString();
        void Expect(string? name,string use=""){
            var hint=Live();
            EventRequire(Title(hint)==name&&(use==""||hint.GetProperty("use").GetString()!.Contains(use)),
                $"Held hint {hint}, expected {name} {use}");
        }
        Expect(null);
        var screwdriver=CarryState("Take",278513).GetProperty("hint");
        EventRequire(Title(screwdriver)=="Screwdriver"&&screwdriver.GetProperty("slot").GetInt32()==1,"Wrong weapon shortcut");
        Expect("Screwdriver","vending");
        var pins=CarryState("Take",275142);
        EventRequire(Title(pins.GetProperty("pickup"))=="Hairpins"&&Title(pins.GetProperty("hint"))=="Screwdriver","Shelf pickup lost");
        EventRequire(pins.GetProperty("pickup").GetProperty("more").GetString()=="Find paper clips in the Faculty Room","Missing lockpick ingredient or room");
        EventRequire(!JsonSerializer.Serialize(NoticeState()).Contains("Hairpins",StringComparison.OrdinalIgnoreCase),"Duplicate pickup alert");
        EventRequire(Stocked(props[275142]),"Hairpins should be in inventory");
        EventRequire(CarryState("Take",275142).GetProperty("pickup").ValueKind==JsonValueKind.Null,"Duplicate hairpins");
        var clips=CarryState("Take",275559).GetProperty("pickup");
        EventRequire(Title(clips)=="Paper Clips"&&clips.GetProperty("more").ValueKind==JsonValueKind.Null,"Stale lockpick requirement");
        EventRequire(CarryState("List").GetProperty("pickup").ValueKind==JsonValueKind.Null,"Pickup replayed on refresh");
        EventRequire(CarryState("Take",0).GetProperty("pickup").ValueKind==JsonValueKind.Null,"Invalid pickup");
        CarryState("Menu",1);
        Expect(null);
        CarryState("Menu",2);
        Expect("Screwdriver");
        CarryState("Drop");
        Expect(null);
        var spot=new Vector3(0,0,5);
        WaterAction(new(25.5f,0,-29.9f),"Y","Carry");
        Expect("Empty bucket","sink");
        WaterAction(new(24.9f,0,-30.8f),"A","Fill Bucket");
        Expect("Water bucket","bleach");
        WaterStep(spot,"Drop");
        Expect(null);
        WaterAction(new(25.5f,0,-31.35f),"Y","Carry");
        WaterStep(spot);
        Expect("Mop","Add bleach");
        foreach(string key in new[]{"TakeTape","TakeThread"}){
            JsonElement Use(int id)=>JsonSerializer.Deserialize<JsonElement>(CampusActions(key,id,0));
            EventRequire(Use(0).GetProperty("pickup").ValueKind==JsonValueKind.Null,"Missing supply counted");
            var option=CurrentCampusActions().First(o=>o.Key==key);
            var at=option.At;
            ObservePlayer(at.X,at.Y,at.Z,0,0,0,false,0,false,[]);
            var taken=Use(option.Site).GetProperty("pickup");
            EventRequire(Title(taken)==(key=="TakeTape"?"Masking tape":"Spool of thread"),"Station pickup "+key);
            EventRequire(Use(option.Site).GetProperty("pickup").ValueKind==JsonValueKind.Null,"Supply pickup repeated");
        }
        CheckMaterialHints();
        var options=JsonSerializer.Deserialize<JsonElement>(CampusActions("List",0,0)).GetProperty("options");
        foreach(var tap in options.EnumerateArray().Where(o=>o.GetProperty("key").GetString()=="SetCoolerTrap")){
            var fixture=tap.GetProperty("fixture").GetInt32();
            EventRequire(devicePickups.ContainsKey(fixture),"Cooler and carry prompt are separate");
        }
        Console.WriteLine("PASS school item hints");
    }

    void CheckMaterialHints(){
        // For each recipe, collect the supplies in either order. Only send
        // players to a second room when they still need to visit it.
        var supplies=props.Values.Where(p=>p.Type=="CraftableItemScript").ToDictionary(p=>p.Script.Int("ID"));
        lesson["ChemistryGrade"]=5;
        lesson["ChemistryBonus"]=0;
        void Check(int first,int other,string field,string location){
            inventory[field]=0;
            var initial=MaterialHint(supplies[first]);
            EventRequire(initial.more?.Contains(location)==true,$"No direction for {first} to {other}: {initial}");
            inventory[field]=1;
            var ready=MaterialHint(supplies[first]);
            EventRequire(ready.more==null||ready.more=="Ready to craft",$"Stale direction for {first}: {ready}");
        }
        Check(1,2,"Balloons","gym");
        Check(2,1,"Ammonium","Science Lab");
        Check(5,8,"PaperClips","Faculty Room");
        Check(8,5,"Hairpins","Drama Club");
        Check(7,9,"SilverFulminate","Science Lab");
        Check(9,7,"Paper","Faculty Room");
        string[] lab={"Mustard","Salt","Tyramine","Phenylethylamine","Acetone","Chloroform","AceticAcid","BariumCarbonate","PotassiumNitrate","Sugar"};
        for(int i=0;i<lab.Length;i++){
            int other=11+i;
            Check(11+(i^1),other,lab[i],other switch{11 or 12=>"Cooking Club",20=>"Home Ec",_=>"lab"});
        }
    }
}
