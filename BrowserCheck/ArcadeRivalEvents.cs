using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    ArcadeRuntime? rivalDay,schoolVents;
    readonly List<Slot> rivalEvents=[];
    readonly HashSet<int> rivalActors=[];

    void PrepareRivalDay(bool restoring)
    {
        rivalDay=schoolVents=null;rivalEvents.Clear();rivalActors.Clear();
        fuel=1800000;
        if(!restoring)PrepareKitchenAttire();
        var info=data.GetProperty("rival");
        var day=schoolClock.Int("Weekday").ToString();
        // The rooftop panel is installed throughout the year, in both eras.
        schoolVents=new ArcadeRuntime(this,info);
        if(!SaleScheduled||manager.ArrayOf("Students")[1] is not Slot||
            !info.GetProperty("days").TryGetProperty(day,out var script)){
            schoolVents.SetUpRival(restoring,true,SaleScheduled);
            if(!restoring&&SaleScheduled)PrepareBakeSale(info);
            return;
        }
        rivalDay=schoolVents;
        rivalDay.SetUpRival(restoring,false);
        foreach(var n in script.GetProperty("events").EnumerateArray()){
            var episode=Node(0,n.GetInt64());
            rivalEvents.Add(episode);
            foreach(var index in episode.ArrayOf("CharIDs"))if(I(index)>0)rivalActors.Add(I(index));
        }
        if(restoring)return;
        // A direct class transition can pre-empt the first Update. EndEvents
        // uses each active morning cast even if the gate hasn't opened yet.
        foreach(var episode in portal.ArrayOf("ModernMorningEvents").OfType<Slot>())
            if(rivalEvents.Contains(episode)&&episode.Child("gameObject").Int("active")!=0&&
               episode.Int("enabled")!=0&&episode.Int("DynamicPopulation")==0&&episode.ArrayOf("Char")[0]==null)
                Run("ModernRivalEventScript","PopulateCharacterList",episode);
        foreach(var row in info.GetProperty("active").EnumerateObject()){
            var go=Node(0,long.Parse(row.Name));
            if(!go.ContainsKey("active"))go["active"]=I(row.Value.GetBoolean());
        }
        foreach(var pair in info.GetProperty("points").EnumerateObject()){
            var point=Node(0,long.Parse(pair.Name));
            var values=pair.Value;
            point["position"]=Vec(values[0].GetSingle(),values[1].GetSingle(),values[2].GetSingle());
            point["rotation"]=Rotation(values[3].GetSingle());
            point["transform"]=point;
        }
        foreach(var voice in info.GetProperty("audio").EnumerateObject()){
            var key=voice.Name.Split('-');
            Node(int.Parse(key[0]),long.Parse(key[1]))["length"]=voice.Value.GetSingle();
        }
        foreach(var id in rivalActors){
            if(manager.ArrayOf("Students")[id] is not Slot actor)continue;
            var anim=actor.Child("CharacterAnimation");
            foreach(var entry in info.GetProperty("actors")[actor.Int("Male")].GetProperty("lengths").EnumerateObject()){
                var state=anim.Child(entry.Name);
                state["length"]=entry.Value.GetSingle();
                state["speed"]=1f;
            }
            foreach(string prop in new[]{"SmartPhone","GiftBag","PicnicBlanket","PhoneCallScreen","CrushedCan","SodaCan"})
                if(actor.Read(prop) is Slot item)item["active"]=0;
        }
        var bag=manager.Child("RivalBookBag");
        PreparePrompt(bag.Child("Prompt"))["Yandere"]=root;
        Run("GenericRivalBagScript","Start",bag);
        Run("StudentScript","CheckIfWeNeedToPlaceBag",manager.ArrayOf("Students")[12] as Slot);
        PrepareBakeSale(info);
    }

    void TickRivalDay(float dt)
    {
        if(rivalDay==null||!rivalDay.SameCampus()||dt<=0||schoolClock.Int("Period")==0)return;
        var input=(delta,scale,key,fuel,inSchoolEvent);
        delta=dt;scale=1;key="";fuel=2000000;inSchoolEvent=true;
        try{
            foreach(int id in rivalActors){
                if(MorningDue&&id is 1 or 12)continue;
                if(people.TryGetValue(id,out var p))EventParticipant(p,dt);
            }
            foreach(var item in rivalEvents){
                if(item.Int("enabled")==0||item.Child("gameObject").Int("active")==0)continue;
                bool casting=item.Int("DynamicPopulation")!=0;
                TickRivalEpisode(item,dt);
                if(casting&&item.Int("DynamicPopulation")==0)
                    foreach(var actor in item.ArrayOf("Char").OfType<Slot>())rivalActors.Add(actor.Int("StudentID"));
            }
        }finally{(delta,scale,key,fuel,inSchoolEvent)=input;}
    }

    bool SkipRivalDay(float elapsed,float hour)
    {
        if(rivalDay==null||!rivalDay.SameCampus())return false;
        if(!MorningDue&&!rivalEvents.Any(e=>e.Int("enabled")!=0&&e.Child("gameObject").Int("active")!=0&&
            (e.Int("Phase")>=0||hour>=e.Num("StartTime")&&hour<e.Num("EndTime")+.3f)))return false;
        var pair=AmbientAt(hour);
        int count=Math.Max(1,(int)MathF.Ceiling(elapsed/.2f));
        float step=elapsed/count;
        for(int j=0;j<count;j++){
            TickSchoolEvents(step);
            TickRivalDay(step);
            TickAmbientPair(pair,step,hour);
            foreach(int id in rivalActors)if(pair?.Includes(id)!=true&&people.TryGetValue(id,out var p))TickResident(p,step,hour);
        }
        foreach(var p in order)if(!rivalActors.Contains(p.Id)&&pair?.Includes(p.Id)!=true)TickResident(p,elapsed,hour);
        return true;
    }
}
