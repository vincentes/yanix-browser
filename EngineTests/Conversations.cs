using System.Text.Json;

static class Conversations{
 public static void Strategy(Player p,JsonElement topics,int target,int stopAt=-100){
    if(!JsonSerializer.Deserialize<JsonElement>(p.Students()).EnumerateArray().Any(e=>e.GetProperty("id").GetInt32()==target))return;
    int count=0;
    foreach(var e in JsonSerializer.Deserialize<JsonElement>(p.Students()).EnumerateArray()){
       int id=e.GetProperty("id").GetInt32();
       if(id<=1||id>=90||id==target||e.GetProperty("club").GetInt32()==14)continue;
       var interests=topics[id-1];
       int topic=Enumerable.Range(1,25).FirstOrDefault(i=>interests.GetProperty(i.ToString()).GetString()=="2");
       if(topic==0)continue;
       JsonElement Input(string key)=>JsonSerializer.Deserialize<JsonElement>(p.Converse(id,key));
       void Select(int value,int cols){
          for(int j=0;j<(value-1)/cols;j++)Input("Down");
          for(int j=0;j<(value-1)%cols;j++)Input("Right");
          Input("A");
       }
       var init=Input("Open");
       if(init.GetProperty("enabled")[1].GetBoolean()){
           Input("Down");var choices=Input("A");
           topic=Enumerable.Range(1,25).FirstOrDefault(i=>choices.GetProperty("enabled")[i-1].GetBoolean()&&interests.GetProperty(i.ToString()).GetString()=="2");
           if(topic!=0)Select(topic,5);else Input("B");
       } else Input("Down");
       var row=Input("Down");
       if(row.GetProperty("enabled")[2].GetBoolean()){
           var menu=Input("A");
           if(menu.GetProperty("mode").GetString()=="compliment")
              Select(Math.Clamp(e.GetProperty("persona").GetInt32(),1,18),3);
       }
       var choice=Input("Gossip:"+target);
       if(choice.GetProperty("mode").GetString()!="topics"){Input("B");continue;}
       var allowed=Enumerable.Range(1,25).Where(i=>choice.GetProperty("enabled")[i-1].GetBoolean()&&interests.GetProperty(i.ToString()).GetString() is "1" or "2").ToArray();
       if(allowed.Length==0){Input("B");Input("B");continue;}
       int aim=allowed[0], selected=choice.GetProperty("selected").GetInt32();
       for(int j=0;j<((aim-1)/5-(selected-1)/5+5)%5;j++)Input("Down");
       for(int j=0;j<((aim-1)%5-(selected-1)%5+5)%5;j++)Input("Right");
       if(choice.GetProperty("positive").GetBoolean()!=(interests.GetProperty(aim.ToString()).GetString()=="1"))Input("X");
       var reaction=Input("A");Input("B");
       count++;
       if(reaction.TryGetProperty("targetRep",out var value)){
          if(count%10==0||value.GetInt32()<=-100)Console.WriteLine("Reputations "+value+" "+reaction.GetProperty("pending"));
          if(value.GetInt32()<=stopAt)break;
       }
    }
 }
 public static void All(Player p){
    int total=0,done=0;
    foreach(var e in JsonSerializer.Deserialize<JsonElement>(p.Students()).EnumerateArray()){
       int id=e.GetProperty("id").GetInt32();
       if(id<=1||id>=90)continue;
       total++;
       try{
         string Test(string command)=>p.Converse(id,command);
         foreach(var key in new[]{"Open","Down","A","A","Down","A"})Test(key);
         int persona=Math.Clamp(e.GetProperty("persona").GetInt32(),1,18)-1;
         for(int j=0;j<persona%3;j++)Test("Right");
         for(int j=0;j<persona/3;j++)Test("Down");
         Test("A");
         if(id!=11&&e.GetProperty("club").GetInt32()!=14){
           Test("Gossip:11");Test("X");Test("A");
         }
         Test("B");
         done++;
       }catch(Exception ex){Console.WriteLine("Problem "+id+" "+ex.Message);}
    }
    Console.WriteLine("Total "+done+"/"+total);
 }
 public static void Check(Player p,int id){
    void Command(string command){
        var state=p.Converse(id,command);
        if(command is "Open" or "A" or "B")Console.WriteLine("Talk "+command+" "+state);
    }
    Command("Open");
    foreach(string key in new[]{"A","A","Down","A","Right","A","Down","A","Right","A","Down","A","A","Down","A","B"})Command(key);
    Command("Open");Command("B");
 }
}
