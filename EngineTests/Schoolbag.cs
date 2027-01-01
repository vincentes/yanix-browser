using System.Text.Json;

sealed partial class Player
{
    void TestSchoolbag(string[] args){
        var bag=schoolbag;
        var person=people[manager.Int("RivalID")];
        var rival=person.Script;
        bool natural=args.Contains("natural");
        EventRequire(!BagAvailable&&rival.Child("BookBag").Int("active")!=0,"The desk prop appeared before placement.");
        if(natural){
            for(int i=0;i<2700&&!BagAvailable;i++){Clock(6);Advance(.2f);}
        }else EventClass();
        EventRequire(BagAvailable&&rival.Child("BookBag").Int("active")==0,"The bag did not transfer to the desk.");
        var seat=At(rival.Child("Seat"));
        var at=At(bag.Child("transform"));
        EventRequire(Math.Abs(seat.X-at.X)<.35f&&Math.Abs(seat.Z-at.Z)<.4f&&Math.Abs(seat.Y+.342f-at.Y)<.01f,
            "Bag moved to the wrong classroom.");
        JsonElement Press(string input,int[]? witnesses=null)=>JsonSerializer.Deserialize<JsonElement>(InspectRivalBag(input,witnesses??[]));
        var failed=Press("Open",[22]);
        EventRequire(!failed.GetProperty("open").GetBoolean()&&failed.GetProperty("message").GetString()?.Length>0,"A witness allowed inspection.");
        EventRequire(Press("Open").GetProperty("open").GetBoolean()&&root.Int("CanMove")==0,"Bag did not open.");
        EventRequire(guiTree.Any(n=>n.Tag=="RivalBag"&&n.Go.Int("active")!=0),"Missing panel.");
        if(args.Contains("books")){
            Press("A");Press("Down");Press("A");Press("A");
            EventRequire(bag.Int("ShowMagazine")!=0&&bag.Int("Menu")==5,"Missing magazine.");
            for(int i=0;i<20;i++)Press("Tick");
            Press("Right");
            EventRequire(bag.Int("Page")==2,"Missing second page.");
            Press("Left");Press("B");Press("B");
            Press("Down");Press("Down");Press("A");Press("A");
            EventRequire(bag.Int("ShowDiary")!=0&&manager.Int("EmbarassingSecret")!=0,"Missing diary.");
            Press("B");Press("B");
            Press("Up");Press("A");
        }
        Press("Down");Press("A");
        bool expected=natural&&(manager.Int("Eighties")==0?manager.Int("Week")!=1||schoolClock.Int("Weekday")!=1:manager.Int("Week")!=4);
        EventRequire((bag.Int("Menu")==3)==expected,"Wrong bento availability.");
        if(expected){
            Press("Up");Press("Up");Press("A");
            EventRequire(bag.Int("BentoStolen")!=0&&person.Plan[4].Action is "Shamed" or "Search Patrol","Taking the bento did not change the lunch schedule.");
        }else Press("Up");
        Press("Up");Press("A");
        EventRequire(root.Int("CanMove")!=0&&bag.Child("Window").Int("active")==0,"Bag remained open.");
        if(args.Contains("files")){
            var state=SchoolEvents();
            var file=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new float[]{at.X,seat.Y,at.Z-.8f,0,0,3,0,1})))!;
            for(int k=0;k<45;k++)Advance(.2f);
            SchoolResume(1,file);
            EventRequire(SchoolEvents()==state&&BagAvailable&&schoolbag.Int("BentoStolen")==I(expected),"The desk prop changed on restore.");
        }
        Console.WriteLine($"Bag at {at}, week {manager.Int("Week")}, menu activity complete, lunch changed {expected}.");
        if(args.Contains("clean")){
            if(schoolClock.Int("Period")<3)EventClass();
            EventClass();
            for(int k=0;k<300&&BagAvailable;k++){Clock(6);Advance(.2f);}
            Console.WriteLine($"Bag cleanup {person.Current.Action}, role {rival.Int("Rival")}, on desk {BagAvailable}.");
            EventRequire(person.Current.Action!="Clean"||!BagAvailable&&rival.Child("BookBag").Int("active")!=0,"Desk prop remained during cleaning.");
        }
    }
}
