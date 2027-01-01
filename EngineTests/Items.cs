using System.Text.Json;
static class CarryTests{
    public static void Check(Player p){
        foreach(var (cmd,id) in new (string,int)[]{("List",0),("Take",277223),("Slot",0),("Slot",1),("Take",279019),("Slot",1),("Drop",0),("Take",275676),("Slot",2),("Take",281834),("Take",282010),("Take",277358),("Take",275818)}){
            Console.WriteLine("[test] "+cmd+" "+id);
            var s=JsonSerializer.Deserialize<JsonElement>(p.Carry(cmd,id));
            Console.WriteLine("Inventory "+s.GetProperty("equipped")+" "+s.GetProperty("slots")+" "+s.GetProperty("supplies")+" "+s.GetProperty("message"));
        }
    }
}
sealed partial class Player{
    internal void CheckInteractions(){
        int success=0;
        int[] ids=props.Values.Where(p=>p.Type=="WeaponScript"&&OnFloor(p)).Select(p=>p.Key).ToArray();
        foreach(int k in ids){
            try{
                Load("SchoolScene");
                var held=JsonSerializer.Deserialize<JsonElement>(Carry("Take",k));
                var expected=root.ArrayOf("ArmedAnims")[props[k].Script.Int("AnimID")] as string;
                if(string.IsNullOrEmpty(expected)||held.GetProperty("grip").GetString()!=expected)
                    throw new Exception("Missing equipped hand animation");
                var state=JsonSerializer.Deserialize<JsonElement>(Encounter(11,[]));
                if(state.GetProperty("kills").GetInt32()!=1||state.GetProperty("corpses").GetInt32()!=1)throw new Exception("Missing consequences");
                var motion=state.GetProperty("motion");
                int count=motion.GetProperty("frames").GetArrayLength();
                if(count<2||string.IsNullOrEmpty(motion.GetProperty("clip").GetString())||
                    string.IsNullOrEmpty(motion.GetProperty("reply").GetString()))
                    throw new Exception("Missing paired animation");
                foreach(var impact in motion.GetProperty("effects").EnumerateArray())
                    if(impact.GetInt32()<0||impact.GetInt32()>=count)throw new Exception("Impact outside animation");
                if(k==277223&&motion.GetProperty("effects").GetArrayLength()==0)
                    throw new Exception("Knife impact missing");
                var floor=JsonSerializer.Deserialize<JsonElement>(Carry("Drop",0));
                if(floor.GetProperty("grip").GetString()!=null)throw new Exception("Hand animation still active after drop");
                success++;
            }catch(Exception e){Console.WriteLine("Bad "+k+" "+props[k].Name+" "+e.Message);}
        }
        Console.WriteLine("Passed "+success+"/"+ids.Length);
        // Interactive playback advances the same secondary prop motion on
        // the scaled step as the two character animations.
        foreach(var (item,channel,minimum) in new[]{(277223,"turn",3f),(279575,"blade",3f),(275728,"open",.99f)}){
            Load("SchoolScene");
            Carry("Take",item);
            Encounter(11,[],interactive:true);
            float peak=0;
            for(int n=0;n<200;n++){
                var frame=JsonSerializer.Deserialize<JsonElement>(EncounterStep(.05f));
                peak=Math.Max(peak,frame.GetProperty("tool").GetProperty(channel).GetSingle());
                if(frame.GetProperty("complete").ValueKind!=JsonValueKind.Null)break;
            }
            EventRequire(peak>=minimum,$"Missing prop motion {channel} for {item}");
            Console.WriteLine($"Tool {item} {channel} peak {peak:F2}");
        }
    }
}
