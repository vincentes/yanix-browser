using System.Text.Json;

sealed partial class Player{
    // Exercise weekend branches without simulating ten in-game school days first.
    internal void Weekend(int week,bool skip){
        fuel=400000;
        Run("DateGlobals","set_Week",null,week);
        Run("DateGlobals","set_Weekday",null,6);
        Run("DateGlobals","set_PassDays",null,0);
        Run("GameGlobals","set_RivalEliminationID",null,2);
        Run("GameGlobals","set_CorkboardScene",null,1);
        Load("CalendarScene");
        Tick("",115,1f/30);
        var snap=JsonSerializer.Deserialize<JsonElement>(Tick("A",100,1f/30));
        Console.WriteLine("Result "+Campaign.Travel(this,snap,skip));
    }
}
