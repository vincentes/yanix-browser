using Microsoft.JSInterop;
using System.Text.Json;

sealed partial class Player
{
    string PhonePage(){
        if(phone.Int("Show")==0)return "";
        if(scene=="SchoolScene"&&tutorial.Int("Show")!=0)return "Tutorial";
        if(phone.Int("Quitting")!=0)return "Quit";
        if(phone.Int("ShowMissionModeDetails")!=0)return "Targets";
        if(phone.Child("MainMenu").Int("active")!=0)return "Phone";
        if(phone.Child("ControlMenu").Int("active")!=0)return "Help";
        if(favor.Child("BountyMenu").Int("active")!=0)return "Bounty";
        if(phone.Child("SchemesSubMenu").Int("active")!=0)return "SchemeCategories";
        if(phone.Child("SchemesMenu").Int("active")!=0)return "Schemes";
        if(scene=="SchoolScene"&&serviceMessages.Child("gameObject").Int("active")!=0)return "TextMessage";
        if(phone.Child("DropsMenu").Int("active")!=0)return "Drops";
        foreach(var (key,tag) in new[]{
            ("SaveLoadMenu","SaveLoad"),("PhotoGallery","Gallery"),("PassTime","Time"),("Stats","Stats"),("TaskList","Tasks"),("Tutorials","Tutorials"),
            ("Schedule","Schedule"),("InventoryMenu","Inventory"),("NewSettings","Settings"),("ServiceMenu","Services"),
            ("StudentInfoMenu","Students"),("FavorMenu","Favor"),("IdeasMenu","Ideas")
        })if(phone.Child(key).Child("gameObject").Int("active")!=0)return tag;
        if(phone.Child("StudentInfo").Int("active")!=0)return "Student";
        throw new InvalidOperationException("Unbound phone screen");
    }
    void PhoneFrame(string input){
        Control(phone,input);
        Run("PauseScreenScript","Update",phone);
        key="";
    }
    Slot directory=>items["StudentInfoMenuScript"];
    Slot profile=>items["StudentInfoScript"];

    Slot serviceMessages=>phone.Child("ServiceMenu").Child("TextMessageManager");
    static Slot SpawnServiceMessage(){
        var go=new Slot{{"active",1}};
        var tr=go.Child("transform");
        tr["gameObject"]=go;
        var script=go.Child("TextMessageScript");
        script["transform"]=tr;
        script["gameObject"]=go;
        script.Child("Label");
        go.Child("UISprite");
        return go;
    }
    object? ServiceReply(){
        if(serviceMessages.Read("NewMessage") is not Slot go)return null;
        return new{
            text=go.Child("TextMessageScript").Child("Label").Read("text"),
            height=go.Child("UISprite").Int("height"),
            at=Coords(go.Child("transform").Child("localPosition"))
        };
    }

    Slot SpawnStudentPortrait(){
        var go=new Slot();
        var tr=go.Child("transform");
        tr["gameObject"]=go;
        var portrait=go.Child("StudentPortraitScript");
        portrait["transform"]=tr;
        portrait["gameObject"]=go;
        foreach(string key in new[]{"FuneralFrame","PrisonBars","Darkness","Panties","Friend","Portrait"})portrait.Child(key);
        Run("StudentPortraitScript","Start",portrait);
        return go;
    }
    Slot ReadSchoolImages(Slot routine,string owner,string action){
        // The only yields in these routines are reads of local images. Their
        // image bytes are resolved by the view, after the panel is active.
        var type=module.GetType(owner).NestedTypes.Single(t=>t.Name.StartsWith("<"+action+">"));
        var tick=type.Methods.Single(m=>m.Name=="MoveNext");
        for(int n=0;n<103;n++)if(!Truth(Execute(tick,routine,[])))return new Slot();
        throw new InvalidOperationException(action+" did not finish");
    }
    void StartDirectory(){
        if(scene=="HomeScene"){PrepareHomeDirectory();return;}
        var wall=items["VoidGoddessScript"];
        if(wall.Int("Initialized")==0){
            wall.Child("Prompt")["Yandere"]=root;
            Run("VoidGoddessScript","Start",wall);
        }
    }
    void StartPhonePage(string page){
        if(page=="Bounty")Run("BountyMenuScript","Update",items["BountyMenuScript"]);
        if(page=="Student"&&started.Add("StudentInfoScript"))Run("StudentInfoScript","Start",profile);
        if(page=="Ideas"&&started.Add("IdeasMenuScript"))Run("IdeasMenuScript","Start",phone.Child("IdeasMenu"));
        if(page=="Stats"&&started.Add("StatsScript")){
            Run("StatsScript","Start",items["StatsScript"]);
        }
        if(page is "Tasks" or "Tutorials"&&started.Add(page)){
            Run("TaskListScript","Start",phone.Child(page=="Tasks"?"TaskList":"Tutorials"));
        }
        if(page=="Schedule"){
            var schedule=items["ScheduleScript"];
            var day=(DayOfWeek)schedule.Int("Weekday");
            schedule.Child("Header")["text"]=day+" Schedule";
        }
    }
    static bool PhoneAppSupported(int id)=>id is 1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 or 11 or 12 or 13 or 14 or 15 or 17;
    void PhonePageFrame(string page,string input){
        if(page=="Phone"&&input=="A"&&!PhoneAppSupported(phone.Int("Selected")))return;
        if(page=="Tutorial"&&input=="B"&&tutorial.Int("ForcingTutorial")!=0)input="A";
        PreparePhoneInput(page,input);
        if(page=="Phone"&&input=="A"&&phone.Int("Selected") is 6 or 17){
            StartDirectory();
            if(phone.Int("Selected")==6)Run("StudentInfoMenuScript","Start",directory);
        }
        if(page=="Time"&&input=="A"&&timetable.Int("TargetTime")<=schoolClock.Num("PresentTime"))return;
        Slot? controller=page switch{
            "Time" when Directions.Contains(input)=>timetable,
            "Stats"=>items["StatsScript"],
            "Tutorial"=>tutorial,"Gallery"=>gallery,"SaveLoad"=>fileMenu,
            "Favor" or "Bounty"=>favor,
            "SchemeCategories"=>schemeCategories,"Schemes"=>schemes,
            "Services"=>phone.Child("ServiceMenu"),"Drops"=>items["DropsScript"],
            "TextMessage"=>serviceMessages,
            "Settings"=>settingsPanel,
            "Students"=>directory,"Student"=>profile,
            "Ideas"=>phone.Child("IdeasMenu"),
            "Tasks"=>phone.Child("TaskList"),
            "Tutorials"=>phone.Child("Tutorials"),
            "Inventory"=>items["InventoryMenuScript"],
            "Schedule"=>items["ScheduleScript"],
            _=>null
        };
        if(controller!=null){
            Control(phone,input);
            Control(controller,input);
            var name=page switch{
                "Time"=>"PassTimeScript","Tasks" or "Tutorials"=>"TaskListScript",
                "Ideas"=>"IdeasMenuScript","Settings"=>"NewSettingsScript",
                "Tutorial"=>"TutorialWindowScript","Gallery"=>"PhotoGalleryScript","SaveLoad"=>"SaveLoadMenuScript",
                "SchemeCategories"=>"SchemesSubMenuScript","Favor" or "Bounty"=>"FavorMenuScript",
                "Students"=>"StudentInfoMenuScript","Student"=>"StudentInfoScript",
                "TextMessage"=>"TextMessageManagerScript",
                "Inventory"=>"InventoryMenuScript",_=>page+"Script"
            };
            bool selecting=page=="Schemes"&&input=="A";
            var previous=selecting?schemeManager.Read("CurrentDestinations"):null;
            var catalog=selecting?schemes.Read("SchemeDestinations"):null;
            if(selecting)PrepareSchemeChange();
            Run(name,"Update",controller);
            if(selecting){
                if(schemeManager.Int("CurrentScheme")>0&&schemeManager.ArrayOf("CurrentDestinations").All(v=>v==null)){
                    schemeManager["CurrentDestinations"]=previous;
                    schemes["SchemeDestinations"]=catalog;
                }
                TrackScheme();
            }
            key="";
            phone["PressedB"]=0;
        }else PhoneFrame(input);
    }
    object? StudentChart()=>profile.Int("ShowRep")!=0?new{
        era=profile.Child("ReputationChart").Int("Eighties"),
        fields=profile.Child("ReputationChart").ArrayOf("fields").OfType<Slot>().Select(f=>new{name=f.Read("Name"),value=f.Num("Value")})
    }:null;
    object PortraitState(){
        return directory.ArrayOf("StudentPortraits").Skip(1).OfType<Slot>().Select(p=>new{
            p=Coords(p.Child("transform").Child("localPosition")),
            texture=p.Child("Portrait").Read("mainTexture") is Slot image?guiResources.GetValueOrDefault(image):null,
            friend=p.Child("Friend").Int("active")!=0,frame=p.Child("FuneralFrame").Int("active")!=0,
            darkness=p.Child("Darkness").Int("active")!=0,bars=p.Child("PrisonBars").Int("active")!=0
        });
    }
    public string SchoolPhone(string input){
        if(script!="YandereScript")throw new InvalidOperationException(scene);
        fuel=1200000;key="";horizontal=vertical=0;delta=1f/30;
        fileAction="";
        string page=PhonePage();
        int highlighted=page=="Gallery"&&gallery.Int("Viewing")==0?gallery.Int("Column")+(gallery.Int("Row")-1)*5:0;
        bool occupied=highlighted>0&&I(gallery.ArrayOf("PhotographTaken")[highlighted])!=0;
        if(input=="Quit"&&page==""){
            phone.Child("YesLabel")["text"]="Yes";
            phone.Child("HomeButton")["active"]=0;
            Run("PauseScreenScript","JumpToQuit",phone);
        }else if(input=="Open"){
            if(page=="")PhoneFrame("Start");
        }else if(input=="Close"){
            if(page!=""){
                if(page=="TextMessage")PhonePageFrame(page,"B");
                Run("PauseScreenScript","DisableEverything",phone);
                Run("PauseScreenScript","ExitPhone",phone);
                phone["Sideways"]=0;
                requested="";
            }
        }else if(page!="")PhonePageFrame(page,input);
        if(phone.Int("Show")==0)CloseAssignmentPicker();
        if(page=="SaveLoad"&&fileMenu.Int("GrabScreenshot")!=0){
            // The button queues the capture for the next frame. The browser
            // supplies an image of the untouched world canvas.
            PhonePageFrame("SaveLoad","");
            int slot=fileMenu.Int("Selected");
            var label=preferences.Read(SlotKey(slot)) as string??"";
            var weekday=(DayOfWeek)I(Run("DateGlobals","get_Weekday",null));
            int comma=label.IndexOf(',');
            if(comma>0)label=weekday+label[comma..];
            preferences[SlotKey(slot)]=label;
            ((Slot)fileMenu.ArrayOf("DataLabels")[slot]!)["text"]=label;
        }
        if(page=="SaveLoad"&&requested=="LoadingScene"){
            requested="";
            preferences["LoadingSave"]=0;
            fileAction="load";
        }
        if(requested!=""){
            scale=1f;
            if(requested=="LoadingScene"){
                Load(requested);
                for(int i=0;i<60&&requested=="";i++)Run(script,"Update",root);
            }
            return SettleTransition();
        }
        page=PhonePage();
        if(page!=""){
            StartPhonePage(page);
            delta=.1f;
            PhoneFrame("");
            if(page is "Students" or "Student" or "Tutorial" or "Gallery")PhonePageFrame(page,"");
            if(tutorial.Int("Hide")!=0)PhonePageFrame("Tutorial","");
            if(page=="Settings")SettleSettings();
            Run("MoneyLabelScript","Update",items["MoneyLabelScript"]);
            SettlePromptBar();
        }else{
            scale=1f;
            if(schoolClock.Int("TimeSkip")!=0){
                root.Child("CameraEffects").Child("Streaks").Child("color")["a"]=0f;
                root.Child("CameraEffects").Child("MurderStreaks").Child("color")["a"]=0f;
            }
            phone["CorrectingTime"]=0;
            phone["PressedB"]=0;
        }
        int removed=0;
        if(occupied&&I(gallery.ArrayOf("PhotographTaken")[highlighted])==0){
            removed=highlighted;
            for(int i=0;i<PhotoFields.Length;i++)PhotoField(i,removed,0);
        }
        key="";
        return JsonSerializer.Serialize(new{
            message=page=="TextMessage"?ServiceReply():null,
            page,selected=phone.Int("Selected"),description=phone.Child("SelectionLabel").Read("text"),
            sideways=phone.Int("Sideways")!=0,skip=schoolClock.Int("TimeSkip")!=0,
            prompt=controls.ArrayOf("Label").OfType<Slot>().Select(l=>l.Read("text")),
            iconNames=page=="Phone"?phone.ArrayOf("SelectionNames").Skip(1).Select(v=>v as string):null,
            iconSupport=page=="Phone"?phone.ArrayOf("PhoneIcons").Skip(1).Select((_,i)=>PhoneAppSupported(i+1)):null,
            icons=page=="Phone"?phone.ArrayOf("PhoneIcons").Skip(1).OfType<Slot>().Select(v=>v.Child("transform").Int("panelId")):null,
            index=page switch{
                "Inventory"=>items["InventoryMenuScript"].Int("Category"),
                "Time"=>timetable.Int("Selected"),"Schedule"=>items["ScheduleScript"].Int("Index"),
                "Favor"=>favor.Int("ID"),"SchemeCategories"=>schemeCategories.Int("ID"),
                "Schemes"=>schemes.Int("ID"),"Services"=>phone.Child("ServiceMenu").Int("Selected"),
                "SaveLoad"=>fileMenu.Int("Selected"),
                "Tasks"=>phone.Child("TaskList").Int("ID"),"Tutorials"=>phone.Child("Tutorials").Int("ID"),
                "Ideas"=>phone.Child("IdeasMenu").Int("Selected"),"Gallery"=>gallery.Int("Column")+(gallery.Int("Row")-1)*5,
                "Settings"=>settingsPanel.Int("Selection"),"Drops"=>items["DropsScript"].Int("Selected"),
                _=>0
            },
            album=page=="Gallery"?new{viewing=gallery.Int("Viewing")!=0,removed}:null,
            files=page=="SaveLoad"?SaveMenuState():null,
            waitUntil=page=="Time"?new{
                description=timetable.Child("TimeDisplay").Read("text"),
                current=schoolClock.Child("TimeLabel").Read("text")??schoolClock.Read("TimeText"),
                available=timetable.Int("TargetTime")>schoolClock.Num("PresentTime")
            }:null,
            rows=PhoneRows(page),menu=page=="Settings"?settingsPanel.Int("Menu"):0,
            student=directory.Int("StudentID"),tagged=manager.Int("TagStudentID"),
            chart=page=="Student"?StudentChart():null,
            portraits=page=="Students"?PortraitState():null,
            hour=schoolClock.Num("HourTime"),show=phone.Int("Show")!=0
        });
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolPhone(string input)=>live!.SchoolPhone(input);
}
