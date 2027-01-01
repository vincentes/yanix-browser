using System.Numerics;

sealed partial class Player
{
    Slot clubs=>items["ClubManagerScript"];
    Slot membership=>items["ClubWindowScript"];
    Slot practice=>items["PracticeWindowScript"];

    void PrepareClubs(){
        practiceResumed=false;
        fuel=1200000;
        root["Club"]=Run("ClubGlobals","get_Club",null);
        if(manager.Int("Eighties")!=0)root["ClubAccessories"]=root.Read("EightiesClubAccessories");
        if(SchoolData.TryGetProperty("clubViews",out var views))
            foreach(var angle in views.EnumerateObject())
                Node(0,long.Parse(angle.Name)).Child("rotation")["pitch"]=angle.Value.GetSingle();
        if(SchoolData.TryGetProperty("gameChairs",out var chairs))
            foreach(var chair in chairs.EnumerateObject())
                Node(0,long.Parse(chair.Name))["transform"]=Node(0,chair.Value.GetInt64());
        var shed=clubs.Child("ShedDoor");
        if(shed.Int("Initialized")==0)Run("DoorScript","Start",shed);
        PrepareClubComputer();
        Run("ClubManagerScript","Start",clubs);
        Run("ClubWindowScript","Start",membership);
        Run("PracticeWindowScript","Start",practice);
        var students=manager.ArrayOf("Students");
        foreach(var person in pupils){
            int id=person.Int("StudentID"),club=person.Int("Club");
            // This section of StudentScript.Start runs after prefab attachment.
            bool elected=id==12&&club==1||id>=21&&id<=71&&id%5==1&&club!=0&&
                (id!=21||students[12]==null);
            if(elected&&Truth(Run("ClubGlobals","GetClubClosed",null,club)))elected=false;
            person["ClubLeader"]=I(elected);
            person.Child("Armband")["active"]=I(elected);
            person["ClubManager"]=clubs;
            if(club is 4 or 6 or 8 or 9 or 10)
                person["ChangingBooth"]=manager.ArrayOf("ChangingBooths")[club];
            person["Police"]=police;
            if(id>=21&&id<=75)person["ClubMemberID"]=(id-21)%5+1;
            if(club==12&&person.Int("Slave")==0)
                ContactBlock("StudentScript","Start",person,0x4719,0x472b);
        }
        ClubAssignments();
        if(root.Int("Club")!=0){
            Run("YandereScript","ClubAccessory",root);
            Run("ClubManagerScript","ActivateClubBenefit",clubs);
        }
    }

    bool ClubGreeting(Slot person){
        int id=person.Int("StudentID"),club=person.Int("Club");
        if(id==76){
            int persona=root.Int("Persona");
            var members=manager.ArrayOf("Students");
            return root.Int("Club")==DialogueConstant("ClubType","Delinquent")||
                Truth(Run("GameGlobals","get_BlondeHair",null))&&rep.Num("Reputation")<=-33.33333f&&
                (persona==DialogueConstant("YanderePersonaType","Tough")||persona==DialogueConstant("YanderePersonaType","Edgy"))&&
                Enumerable.Range(76,5).All(n=>members[n] is Slot member&&member.Int("Friend")!=0);
        }
        if(person.Int("ClubLeader")==0)return false;
        if(manager.Int("CustomMode")!=0)return true;
        if(!people.TryGetValue(id,out var p))return false;
        if(!new[]{"ClubAction","SitAndSocialize","Socializing","Sleuth","Lyrics","Patrol","Rehearse",
            "SitAndEatBento","BakeSale","Clean","Paint"}.Any(a=>p.Current.Code==DialogueConstant("StudentActionType",a)))return false;
        float Distance(object? target)=>target is Slot t&&t.Read("position")!=null?Vector3.Distance(p.Position,At(t)):float.PositiveInfinity;
        if(Distance(p.Destination)<10)return true;
        var zones=manager.ArrayOf("ClubZones");
        if(club<zones.Length&&zones[club] is Slot zone&&Math.Abs(p.Position.Y-At(zone).Y)<2.5f&&Distance(zone)<person.Num("ClubThreshold"))return true;
        if(club==DialogueConstant("ClubType","Drama")&&Distance(manager.ArrayOf("DramaSpots")[1])<12)return true;
        return club==DialogueConstant("ClubType","MartialArts")&&p.Position.Y<1&&Distance(manager.Child("Clubs").ArrayOf("List")[id])<12;
    }
    void ClubFrame(string input){
        key=input;
        if(membership.Num("Timer")<=.5f){
            // The first half-second only debounces the button that opened it.
            key="";delta=.1f;scale=1;
            for(int n=0;n<6;n++)Run("ClubWindowScript","Update",membership);
            key=input;
        }
        Run("ClubWindowScript","Update",membership);
        key="";
        if(membership.Child("Window").Int("active")==0)scale=1;
    }

    void PracticeFrame(string input){
        Control(practice,input);
        Run("PracticeWindowScript","Update",practice);
        key="";
    }
}
