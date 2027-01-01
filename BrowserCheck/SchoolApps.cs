sealed partial class Player
{
    Slot tutorial=>items["TutorialWindowScript"];
    Slot gallery=>phone.Child("PhotoGallery");
    Slot favor=>phone.Child("FavorMenu");
    Slot settingsPanel=>phone.Child("NewSettings");
    Slot schemes=>phone.Child("Schemes");
    Slot schemeCategories=>items["SchemesSubMenuScript"];

    // The HUD and the phone refer to the same manager. A new morning can
    // already have a tracked scheme before the player opens the phone.
    Slot schemeManager=>items["SchemeManagerScript"];
    bool schemeStepHeld;
    void HideSchemeHud(){
        schemes.Child("HUDIcon")["active"]=0;
        schemes.Child("HUDInstructions")["text"]="";
        schemes.Child("NextStepInput")["active"]=0;
    }
    void PrepareSchemeGuide(){
        if(manager.Int("Eighties")!=0||manager.Int("MissionMode")!=0||
            preferences.Int($"Profile_{SchoolProfile}_CurrentScheme")==0){
            HideSchemeHud();
            return;
        }
        StartSchemes();
    }
    void StartSchemes(){
        if(!started.Add("SchemesSubMenuScript"))return;
        int old=fuel;
        try{
            fuel=1800000;
            phone.Child("SchemesSubMenu")["SchemesSubMenuScript"]=schemeCategories;
            Run("SchemesSubMenuScript","Start",schemeCategories);
            var task=schemeManager;
            int active=preferences.Int($"Profile_{SchoolProfile}_CurrentScheme");
            int category=preferences.Int($"Profile_{SchoolProfile}_SchemeCategory");
            // The control restores a relative list index, while stages and
            // unlocks are indexed by its global type. Rebind the original
            // instruction table before UpdateInstructions reads that type.
            Slot? catalog=category switch{
                1=>schemeCategories.Read("AdviceSchemes") as Slot,
                2=>schemeCategories.Read("GenericSchemes") as Slot,
                3=>schemeCategories.Read("RaibaruSchemes") as Slot,
                4 or 5=>schemeCategories.ArrayOf("RivalSchemes").ElementAtOrDefault(category-3) as Slot,
                _=>null
            };
            if(active>0&&catalog!=null&&catalog.ArrayOf("SchemeTypes").ElementAtOrDefault(active) is int id&&
               id>0&&id<task.ArrayOf("SchemeStage").Length&&
               catalog.ArrayOf("SchemeSteps").ElementAtOrDefault(active) is string steps&&!string.IsNullOrWhiteSpace(steps)){
                task["SchemeID"]=id;
                task["CurrentSteps"]=steps;
                task["ClockCheck"]=I(id==410);
            }else if(active!=0){
                // Older saves may refer to a retired catalog entry. Leave
                // unlocked schemes and progress intact and clear its route.
                preferences[$"Profile_{SchoolProfile}_CurrentScheme"]=0;
                preferences[$"Profile_{SchoolProfile}_SchemeCategory"]=0;
            }
            Run("SchemesScript","Start",schemes);
            Run("SchemeManagerScript","Start",task);
            task["enabled"]=I(task.Int("CurrentScheme")>0);
            if(task.Int("CurrentScheme")==0)HideSchemeHud();
        }finally{fuel=old;}
    }
    void PrepareSchemeChange(){
        // The original destination update clears the previous array in
        // place. Give it a fresh working buffer so switching a scheme off
        // and back on cannot erase the fixed destinations.
        var task=schemeManager;
        task["CurrentDestinations"]=new object?[task.ArrayOf("CurrentDestinations").Length];
        schemes["SchemeDestinations"]=new object?[schemes.ArrayOf("SchemeDestinations").Length];
    }
    void TrackScheme(){
        var task=schemeManager;
        task["enabled"]=I(task.Int("CurrentScheme")>0);
        if(task.Int("CurrentCategory")!=4||task.Int("CurrentScheme") is <6 or >10){
            task["CurrentDestinations"]=new object?[task.ArrayOf("CurrentDestinations").Length];
        }
        preferences[$"Profile_{SchoolProfile}_SchemeCategory"]=task.Int("CurrentCategory");
        preferences[$"Profile_{SchoolProfile}_CurrentScheme"]=task.Int("CurrentScheme");
    }
    void TickScheme(){
        if(!started.Contains("SchemesSubMenuScript")||schemeManager.Int("CurrentScheme")==0)return;
        int active=schemeManager.Int("CurrentScheme");
        Run("SchemeManagerScript","Update",schemeManager);
        if(active!=schemeManager.Int("CurrentScheme"))TrackScheme();
    }
    public bool SchemeStep(bool next){
        if(script!="YandereScript"||!started.Contains("SchemesSubMenuScript")||
            schemes.Child("NextStepInput").Int("active")==0||schemeManager.Int("CurrentScheme")==0)return false;
        var old=(key,fuel,delta);
        try{
            (key,fuel,delta)=(next?"RB":"LB",120000,0);
            schemeStepHeld=true;
            TickScheme();
        }finally{schemeStepHeld=false;(key,fuel,delta)=old;}
        return true;
    }
    void PreparePhoneInput(string page,string input){
        if(page=="Phone"&&input=="A"){
            // The home phone greys out school-only applications before
            // PauseScreenScript checks the icon. Respect that gate here too.
            if(phone.ArrayOf("PhoneIcons")[phone.Int("Selected")] is Slot icon&&icon.Child("color").Num("a")!=1)return;
            if(phone.Int("Selected")==1)Run("PhotoGalleryScript","Start",gallery);
            if(phone.Int("Selected") is 7 or 9&&ValidSlot(SchoolProfile)&&started.Add("SaveLoadMenuScript"))
                Run("SaveLoadMenuScript","Start",fileMenu);
            if(phone.Int("Selected")==8){
                controls["Show"]=0;
                var title=settingsPanel.Child("NewTitleScreen");
                title["InputManager"]=phone.Child("InputManager");
                settingsPanel.Child("QualityManager")["DoNothing"]=1;
                if(started.Add("NewSettingsScript"))Run("NewSettingsScript","Start",settingsPanel);
            }
        }
        if(page is "Favor" or "Tutorials"&&started.Add("TutorialWindowScript"))Run("TutorialWindowScript","Start",tutorial);
        if(page=="Schedule"&&input=="X")StartSchemes();
        if(page=="Tasks"&&input=="X"||page=="Services"&&input=="A"){
            StartDirectory();
            Run("StudentInfoMenuScript","Start",directory);
        }
        if(page=="Favor"&&input=="A"){
            switch(favor.Int("ID")){
                case 1:StartSchemes();break;
                case 2:if(started.Add("ServicesScript"))Run("ServicesScript","Start",phone.Child("ServiceMenu"));break;
                case 3:if(started.Add("DropsScript"))Run("DropsScript","Start",items["DropsScript"]);break;
                case 4:if(started.Add("BountyMenuScript"))Run("BountyMenuScript","Start",items["BountyMenuScript"]);break;
            }
        }
    }

    int[]? PhoneRows(string page){
        object?[]? rows=page switch{
            "Tasks"=>phone.Child("TaskList").ArrayOf("TaskNameLabels"),
            "Tutorials"=>phone.Child("Tutorials").ArrayOf("TaskNameLabels"),
            "Schemes"=>schemes.ArrayOf("SchemeNameLabels"),
            "Services"=>phone.Child("ServiceMenu").ArrayOf("NameLabels"),
            "Drops"=>items["DropsScript"].ArrayOf("NameLabels"),
            "Gallery"=>gallery.ArrayOf("Photographs"),
            "SaveLoad"=>fileMenu.ArrayOf("Thumbnails"),
            "Ideas"=>phone.Child("IdeasMenu").ArrayOf("Labels"),
            _=>null
        };
        return rows?.Select(r=>(r as Slot)?.Child("transform").Int("panelId")??0).ToArray();
    }
    void SettleSettings(){
        delta=.1f;
        Control(phone,"");
        for(int i=0;i<12;i++){
            Run("NewSettingsScript","Update",settingsPanel);
            if(settingsPanel.Int("Transition")==0&&settingsPanel.Child("Cursor").Num("alpha")>=1f){
                Run("NewSettingsScript","Update",settingsPanel);
                break;
            }
        }
    }
}
