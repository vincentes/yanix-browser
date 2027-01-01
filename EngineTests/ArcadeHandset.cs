using System.Text.Json;
using System.Numerics;

sealed partial class Player
{
    JsonElement TestDeskCommand(bool seen=false)
    {
        JsonElement Step(string buttons,Vector3 p)=>JsonSerializer.Deserialize<JsonElement>(SchoolHandset(buttons,.05f,p.X,p.Y,p.Z,0,seen));
        var state=Step("",Vector3.Zero);
        if(state.ValueKind==JsonValueKind.Null)throw new Exception("Missing phone prompt");
        var at=state.GetProperty("at");
        var pos=new Vector3(at[0].GetSingle(),at[1].GetSingle()-.85f,at[2].GetSingle()+.45f);
        state=Step("",pos);
        Console.WriteLine($"Handset {seen} {state}");
        if(!state.GetProperty("available").GetBoolean())throw new Exception("No prompt");
        for(int i=0;i<14;i++){
            state=Step("A",pos);
            if(state.GetProperty("held").GetSingle()==1f)break;
        }
        return state;
    }
    void TestPhonePickup(Resident member)
    {
        Console.WriteLine($"Handset start {member.Id} locker {member.Script.Int("GirlID")} rival {member.Script.Int("Rival")} phase {member.Phase} action {member.Current.Action} at {member.Position}");
        LeavePhone(member);
        Console.WriteLine($"Handset deposit {foundPhone.Int("StudentID")} active {foundPhone.Child("gameObject").Int("active")}");
        TestDeskCommand(true);
        if(foundPhone.Int("Stolen")!=0||inventory.Int("RivalPhone")!=0)throw new Exception("Missed witness");
        TestDeskCommand();
        if(foundPhone.Int("Stolen")==0||inventory.Int("RivalPhone")==0||inventory.Int("RivalPhoneID")!=member.Id)
            throw new Exception("Missed pickup");
        NoticeLostPhone(member);
        Console.WriteLine($"Handset lost {member.Script.Int("Phoneless")} schedule {member.Current.Place} at {member.Position}");
        if(member.Script.Int("Phoneless")==0)throw new Exception("Did not notice");
    }
    void TestPhoneReturn(Resident member)
    {
        TestDeskCommand(true);
        if(inventory.Int("RivalPhone")==0)throw new Exception("Return while watched");
        TestDeskCommand();
        if(inventory.Int("RivalPhone")!=0||foundPhone.Child("gameObject").Int("active")==0)
            throw new Exception("Missing phone on desk");
        for(int i=0;i<900&&foundPhone.Int("Stolen")!=0;i++){
            if(i%100==0)Console.WriteLine($"Handset search {i} at {member.Position} index {member.Script.Int("PatrolID")} target {At(member.Script.Child("CurrentDestination"))} phase {member.Phase} {member.Current.Action} {member.Script.Child("CharacterAnimation").Read("clip")}");
            Advance(.2f);Clock(6);
        }
        Console.WriteLine($"Handset returned {member.Script.Int("EndSearch")} schedule {member.Current.Place} at {member.Position}");
        if(foundPhone.Int("Stolen")!=0||foundPhone.Child("gameObject").Int("active")!=0||
           member.Script.Int("Phoneless")!=0||member.Script.Int("EndSearch")!=0||
           member.Script.Int("SearchingForPhone")!=0||member.Script.Int("Routine")==0)
            throw new Exception("Search did not resolve");
    }
    public void TestHandset(string[] args)
    {
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if(manager.Int("Eighties")!=0){
            if(handset!=null)throw new Exception("Modern phone in 1989");
            return;
        }
        int id=args.Contains("rival")?manager.Int("RivalID"):2;
        var owner=people[id];
        SetPhase(owner,2);
        TestPhonePickup(owner);
        if(args.Contains("save")){
            string snapshot=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[0,0,-62,0,0,3,0,1]"))!;
            SchoolResume(1,snapshot);owner=people[id];
        }
        if(args.Contains("late")){
            for(int i=0;i<420;i++){Advance(.2f);Clock(6);}
        }
        TestPhoneReturn(owner);
        Console.WriteLine("Handset passed");
    }
}
