using Microsoft.JSInterop;

sealed partial class Player
{
    // Check imported graphs before a single destination record is replaced.
    // The normal SchoolResume path still checks all live scene bindings.
    public static bool VerifyTransfer(int profile,int owner,int slot,string encoded){
        if(!ValidSlot(profile)||slot is <1 or >10)return false;
        try{
            var file=(Slot)SchoolState.Unpack(encoded)[0];
            if(file.Int("profile")!=profile||file.Int("owner")!=owner||file.Int("slot")!=slot||
                file.Read("build") as string!=RuntimeCheck.Expected)return false;
            if(file.ContainsKey("bindings")&&file.Int("bindings") is <2 or >SchoolBindings)return false;
            var camera=file.ArrayOf("view");
            var prefs=file.Child("prefs");
            return camera.Length==8&&camera.All(n=>n is float f&&float.IsFinite(f))&&
                prefs.Int($"Profile_{profile}_PlaythroughID")==owner&&
                file.ArrayOf("actors").Length<=100&&file.ArrayOf("residents").Length<=100&&
                file.ArrayOf("links").Length%3==0&&file.ArrayOf("images").Length%2==0;
        }catch(Exception){return false;}
    }

    // Only snapshot ordinary free movement. The JS host also excludes menus,
    // aiming, guidance, scripted events and the period around a scene switch.
    public bool CanRecoverSchool()=>scene=="SchoolScene"&&script=="YandereScript"&&
        manager.Int("MissionMode")==0&&ValidSlot(SchoolProfile)&&root.Int("CanMove")!=0&&
        root.Int("Attacking")==0&&root.Int("Chased")==0&&root.Int("Dragging")==0&&
        root.Int("Carrying")==0&&root.Int("Struggling")==0&&root.Int("Dying")==0&&
        manager.Int("PinningDown")==0&&liveAttack==null&&liveHelp==null&&!OverheadShot;
}
public static partial class BrowserPlayer
{
    [JSInvokable]public static string VerifySchoolFile(int profile,int owner,int slot,string data)
        =>Player.VerifyTransfer(profile,owner,slot,data)?"true":"false";
    [JSInvokable]public static string SchoolRecoveryReady()=>live!.CanRecoverSchool()?"true":"false";
}
