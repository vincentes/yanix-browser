sealed partial class Player
{
    void VerifyTitleStories(){
        Slot StartTitle(int week,int specific,int kills,bool censored=false){
            preferences["Eighties"]=0;
            preferences["Profile_1_Week"]=week;
            preferences["Profile_1_Kills"]=kills;
            preferences["Profile_1_SchoolAtmosphereSet"]=1;
            preferences["Profile_1_SchoolAtmosphere"]=.4f;
            preferences["Profile_1_SpecificEliminationID"]=specific;
            preferences["Profile__CensorBlood"]=censored?1:0;
            Load("NewTitleScene");
            Tick("",3,1f/30);
            return TitleDisplay();
        }
        var t=StartTitle(1,13,0);
        EventRequire(t.Int("letter")==1&&t.Int("knife")==0&&t.Int("projected")==-1,"Clean title props");
        EventRequire(t.Int("rival")==5472&&t.Int("darkPortraits")==1,"First week title scene");
        Run("NewTitleScreenScript","EnableEightiesEffects",root);
        EventRequire(TitleRival()==0,"Modern rival visible in 1989");
        Run("NewTitleScreenScript","DisableEightiesEffects",root);
        EventRequire(TitleRival()==5472,"Modern rival missing after returning to 2026");
        t=StartTitle(2,2,3);
        EventRequire(t.Int("rival")==5384&&t.Int("letter")==0&&t.Int("knife")==1&&t.Int("projected")==3,"Second week title scene");
        Run("NewSettingsScript","Start",items["NewSettingsScript"]);
        EventRequire(TitleDisplay().Int("projected")==3,"Opening settings lost the selected projector map");
        t=StartTitle(2,99,15,true);
        EventRequire(t.Int("rival")==0&&t.Int("projected")==11,"Missing variant or censored texture");
        t=StartTitle(1,0,16);
        EventRequire(t.Int("projected")==10,"Clamped title projection");
        preferences["Profile_1_RivalEliminationID"]=1;
        preferences["NonlethalElimination"]=0;
        t=StartTitle(1,0,0);
        EventRequire(t.Int("knife")==1&&t.Int("projected")==0,"Rival elimination without player kill");
        preferences["NonlethalElimination"]=1;
        t=StartTitle(1,0,0);
        EventRequire(t.Int("letter")==1&&t.Int("knife")==0,"Nonlethal title selection");
        Console.WriteLine("Title props match active week, save, elimination and display preferences");
    }
    public void VerifyDisplay(){
        void Phone(params string[] keys){
            foreach(string command in keys)SchoolPhone(command);
        }
        string Label(int n)=>((Slot)items["NewSettingsScript"].ArrayOf("Labels")[n]!).Read("text") as string??"";
        string Effects()=>string.Join(' ',Enumerable.Range(1,7).Select(Label));
        void Check(string text){
            if(Effects()!=text)throw new InvalidDataException($"Post-processing panel showed {Effects()}, expected {text}");
        }
        const string defaults="On On On Off On On On";
        Phone("Open","Down","A","A");
        Check(defaults);
        Phone("Right");
        Check("Off On On Off On On On");
        Phone("X");
        Check("Off Off Off Off Off Off Off");
        Phone("Y");
        Check(defaults);
        Phone("B");
        for(int page=2;page<=6;page++){
            for(int i=1;i<page;i++)Phone("Down");
            Phone("A");
            var panel=items["NewSettingsScript"];
            EventRequire(panel.Int("Menu")==page,"Settings page "+page);
            int limit=I(panel.ArrayOf("Limit")[page]);
            for(int row=1;row<=limit;row++){
                EventRequire(panel.Int("Selection")==row,"Settings row "+page+"/"+row);
                Phone("Left","Right","Down");
            }
            if(page==2){
                Phone("X");
                EventRequire(Label(15)=="50m"&&Label(16)=="None","Lowest graphics");
                Phone("Y");
                EventRequire(Label(15)=="350m"&&Label(16)=="High","Restore graphics");
            }
            if(page==6){
                Phone("Right");
                EventRequire(Label(44)=="1600 x 900","Display resolution change");
                Phone("Down","Right");
                EventRequire(fullscreen,"Missing fullscreen request");
                BrowserScreen(false);
                Phone("");
                EventRequire(Label(14)=="Yes"&&Label(45)=="Yes","Denied fullscreen request");
                BrowserScreen(true);
                Phone("");
                EventRequire(Label(14)=="No"&&Label(45)=="No","Browser fullscreen confirmation");
                BrowserScreen(false);
            }
            Phone("B");
            Console.WriteLine("Checked settings page "+page+" with "+limit+" rows");
        }
        Phone("A","Down","Down","Down","Right","Down","Left","B","B","B");
        EventRequire(preferences.Int("Profile_0_DisableBloom")==1&&preferences.Int("Profile_0_MotionBlur")==1,"School effects saved");
        Load("NewTitleScene");
        Tick("",120,1f/30);Tick("Start",60,1f/30);Tick("",120,1f/30);
        foreach(string command in new[]{"A","Down","Down","Down","Down","A","A"}){
            Tick(command,2,1f/30);Tick("",90,1f/30);
        }
        Check("On On On On Off On On");
        EventRequire(Label(44)=="1600 x 900"&&Label(45)=="Yes","Display changed across scenes");
        EventRequire(preferences.Int("Profile_0_DisableBloom")==1,"Menu overwrote saved bloom");
        var title=TitleDisplay();
        EventRequire(title.Int("motionBlur")==1&&title.Int("bloom")==0,"Title profile disagrees with its panel");
        EventRequire(Math.Abs(title.Num("focus")-2f)<.01f,"Title focus did not follow settings camera");
        Tick("X",2,1f/30);
        Check("Off Off Off Off Off Off Off");
        title=TitleDisplay();
        foreach(string lens in new[]{"antialiasing","ambientOcclusion","depthOfField","motionBlur","bloom","chromaticAberration","vignette"})
            EventRequire(title.Int(lens)==0,"Title effects preset did not disable "+lens);
        Tick("",2,1f/30);Tick("Y",2,1f/30);
        Check(defaults);
        title=TitleDisplay();
        EventRequire(title.Int("motionBlur")==0&&title.Int("bloom")==1&&title.Int("depthOfField")==1,"Title preset did not restore live effects");
        Load("ResolutionScene");
        EventRequire(root.Int("ResID")==1&&width==1600&&height==900,"Startup resolution");
        preferences["Profile_0_ResolutionID"]=17;
        Load("NewTitleScene");
        EventRequire(!preferences.ContainsKey("Profile_0_ResolutionID")&&width==1280&&height==720,"Invalid resolution index");
        Console.WriteLine("Settings survive scene changes and reflect active effects");
        VerifyTitleStories();
    }
}
