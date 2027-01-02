using System.Text.Json;

sealed partial class Player
{
    public void VerifyPreferences(byte[] bytes,string data){
        fuel=300000;
        EventRequire(Options()=="{}","Fresh player changed settings");
        Run("GameGlobals","set_Profile",null,1);
        foreach(string local in new[]{"CensorCorpses","CensorWeapons","HideKillingAnims"})
            Run("GameGlobals","set_"+local,null,1);
        EventRequire(Options()=="{}","A save-specific flag was made global");
        foreach(int round in new[]{0,1}){
            var flags=new Dictionary<string,int>{
                ["CensorBlood"]=1-round,["CensorPanties"]=round,["BlurKillingAnims"]=1-round
            };
            foreach(var pair in flags)Run("GameGlobals","set_"+pair.Key,null,pair.Value);
            string saved=Options();
            var values=JsonSerializer.Deserialize<Dictionary<string,int>>(saved)!;
            EventRequire(values.Count==flags.Count&&flags.All(pair=>values["Profile_0_"+pair.Key]==pair.Value),"Settings encoding");
            using var second=new Player(bytes,data);
            second.fuel=300000;
            second.Restore("{\"0\":"+saved+"}");
            foreach(var pair in flags)
                EventRequire(I(second.Run("GameGlobals","get_"+pair.Key,null))==pair.Value,"Lost "+pair.Key);
        }
        Console.WriteLine("Verified both values for all three global display flags");
        TestTitleChecklist(bytes,data);
    }
}
