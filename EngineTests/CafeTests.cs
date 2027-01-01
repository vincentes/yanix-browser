using System.Text.Json;

static class CafeTests{
    static int Index(JsonElement value,string key)=>value.GetProperty(key).GetInt32();
    public static void Play(Player player,int difficulty){
        player.Load("MaidMenuScene");player.Cafe("A",1);
        for(int i=0;i<difficulty;i++)player.Cafe("Down",1);
        JsonElement Get(string key="",int frames=1){
            var page=JsonSerializer.Deserialize<JsonElement>(player.Cafe(key,frames));
            var shift=page.GetProperty("shift");
            if(key!="")Console.WriteLine("Action "+key+" "+shift.GetProperty("player")+" menu "+Index(shift,"menu")+" tray "+Index(shift,"tray"));
            return shift;
        }
        var state=Get("A");
        void Act(string k="",int frames=1){
            state=Get(k,frames);
            if(state.GetProperty("done").GetBoolean())return;
            if(k!="")state=Get();
        }
        void Walk(float x){
            float d=x-state.GetProperty("player").GetSingle();
            if(Math.Abs(d)>.03f)Act(d>0?"Right":"Left",(int)Math.Round(15*Math.Abs(d)));
        }
        for(int k=0;k<110&&!state.GetProperty("done").GetBoolean();k++){
            var customer=state.GetProperty("diners").EnumerateArray().FirstOrDefault(c=>Index(c,"state")==1);
            if(customer.ValueKind==JsonValueKind.Undefined){Act("",20);continue;}
            if(Index(customer,"hair")<=0)throw new InvalidOperationException("Customer hair missing");
            // At the fast spawn rate, stop on the counter side of the chair.
            // Walking all the way to each centre can lose the shift to the queue.
            float x=customer.GetProperty("x").GetSingle()+(difficulty==2?.29f:0f);
            Walk(x); Act("A");
            var placed=state.GetProperty("diners").EnumerateArray().FirstOrDefault(c=>Index(c,"state")==2);
            if(placed.ValueKind==JsonValueKind.Undefined)continue;
            int order=Index(placed,"order");
            Walk(difficulty==2?1f:1.17f);Act("A");
            if(Index(state,"menu")!=3)throw new InvalidOperationException("Kitchen not open "+state);
            for(int j=0;j<12 && Index(state,"choice")!=order;j++)Act("Right");
            if(Index(state,"choice")!=order)throw new InvalidOperationException("Incorrect food "+state);
            Act("A");Act("B");
            if(state.GetProperty("remaining").GetSingle()<6)break;
            Act("",90);Act("",8);
            Console.WriteLine("Plates "+state.GetProperty("ready"));
            Act("A");Act("A");Act("A");Act("B");
            if(Index(state,"tray")!=order)throw new InvalidOperationException("Incorrect plate "+state);
            Walk(x);Act("A");
            Console.WriteLine("Served "+state.GetProperty("tips"));
            if(state.GetProperty("remaining").GetSingle()<10)break;
        }
        for(int cycle=0;cycle<50&&!state.GetProperty("done").GetBoolean();cycle++)Act("",80);
        Console.WriteLine("Shift "+state);
        if(state.GetProperty("failed").GetBoolean()||state.GetProperty("tips").GetArrayLength()==0||state.GetProperty("wages").GetSingle()<=state.GetProperty("pay").GetSingle())throw new InvalidOperationException("No payout");
        Console.WriteLine("Cafe exit "+player.Cafe("A",1));
    }
}
