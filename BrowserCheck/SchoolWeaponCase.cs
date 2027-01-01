sealed partial class Player
{
    // Store the reconstructed component under the school inventory. Existing
    // in-progress snapshots have the inventory but no case state. No new
    // compulsory scene pointers are needed to load them.
    Slot? WeaponCase(){
        if(!SchoolData.GetProperty("grid").TryGetProperty("weaponCase",out var data))return null;
        var s=inventory.Child("weaponCase");
        if(s.ContainsKey("CasePrompt"))return s;
        void Prompt(string field,string source){
            var prompt=PreparePrompt(s.Child(field));
            prompt["enabled"]=1;
            prompt["HideButton"]=Decode(data.GetProperty(source).GetProperty("hidden"));
            prompt["Yandere"]=root;
        }
        Prompt("CasePrompt","latch");
        Prompt("KeyPrompt","key");
        s.Child("Door")["eulerAngles"]=Vec(0,180,0);
        s["Rotation"]=data.GetProperty("rotation").GetSingle();
        s["enabled"]=1;
        Run("KatanaCaseScript","Start",s);
        var unlocked=inventory.Int("CaseKey")!=0;
        s.Child("Key")["active"]=I(!unlocked);
        if(unlocked){
            s.Child("CasePrompt")["enabled"]=1;
            s.Child("CasePrompt").ArrayOf("HideButton")[0]=0;
        }
        return s;
    }

    object? WeaponCaseView(){
        if(WeaponCase() is not Slot s)return null;
        return new{
            visible=s.Child("Key").Int("active")!=0,
            steal=s.Child("Key").Int("active")!=0&&s.Child("KeyPrompt").Int("enabled")!=0,
            unlocked=inventory.Int("CaseKey")!=0,pick=inventory.Int("LockPicks")>0,
            open=s.Int("Open")!=0,rotation=s.Num("Rotation")
        };
    }

    void UseWeaponCase(int button){
        if(WeaponCase() is not Slot s||s.Int("Open")!=0||root.Int("CanMove")==0)return;
        var key=s.Child("KeyPrompt");
        var latch=s.Child("CasePrompt");
        var meter=button switch{
            0 when s.Child("Key").Int("active")!=0&&key.Int("enabled")!=0=>key.ArrayOf("Circle")[0],
            1 when inventory.Int("CaseKey")!=0=>latch.ArrayOf("Circle")[0],
            2 when inventory.Int("LockPicks")>0=>latch.ArrayOf("Circle")[2],
            _=>null
        };
        if(meter is not Slot circle)return;
        // The script consumes the pick, handles the stolen key and sets the
        // hinge's target. The streamed panel animates to it over render frames.
        var prior=delta;
        try{
            delta=.1f;
            circle["fillAmount"]=0f;
            Run("KatanaCaseScript","Update",s);
        }finally{circle["fillAmount"]=1f;delta=prior;}
    }
}
