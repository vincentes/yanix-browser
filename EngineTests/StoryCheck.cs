using System.Text.Json;
sealed partial class Player{
    internal void Movie(string test){
        var flags=test.Split('/');
        bool Have(string flag)=>flags.Contains(flag);
        fuel=500000;
        Run("DateGlobals","set_Week",null,Have("week2")?2:Have("week3")?3:Have("classic")?11:1);
        Run("DateGlobals","set_Weekday",null,0);
        if(Have("sunday"))Run("GameGlobals","set_CorkboardScene",null,1);
        if(Have("accept"))Run("GameGlobals","set_SenpaiLove",null,100);
        if(Have("female")){
            Run("GameGlobals","set_FemaleSenpai",null,1);
            Run("GameGlobals","set_CustomMode",null,1);
        }
        if(Have("rival"))Run("GameGlobals","set_SenpaiMeetsNewRival",null,1);
        if(Have("cat"))Run("EventGlobals","set_OsanaConversation",null,1);
        if(Have("classic"))Run("GameGlobals","set_Eighties",null,1);
        if(Have("sister"))Run("GameGlobals","set_SisterCutscene",null,1);
        if(Have("custom"))Run("GameGlobals","set_CustomMode",null,1);
        if(Have("alt"))Run("GameGlobals","set_AlternateTimeline",null,1);
        foreach(string flag in flags)if(flag.StartsWith("chapter"))Run("GameGlobals","set_EightiesCutsceneID",null,int.Parse(flag[7..]));
        string start=flags[0]+"Scene";
        if(Have("debug"))preferences["DebugNumber"]=3;
        Load(start);
        if(requested==scene)Load(start);
        string prev="";
        for(int j=0;j<450;j++){
            int phase=root.Int("Phase");
            string k=(root.Int("WaitingForInput")!=0||phase==100)&&Have("betray")?"B":"A";
            if(Have("idle"))k="";
            if(Have("skip") && script!="PhoneScript"&&(script!="CourtroomScript"||phase<66) && (script!="LivingRoomCutsceneScript"|| (phase is >=4 and <100 && root.Int("WaitingForInput")==0 && root.Int("DecisionMade")==0)))k="hold";
            var snap=JsonSerializer.Deserialize<JsonElement>(script=="ThanksForPlayingScript"&&root.Child("Yandere").Child("position").Num("z")<130&&!Have("skip")?GalleryInput(0,1,true,60):k=="hold"?Hold("X",66):Tick(k,60,1f/30));
            string sig=scene+" "+script+" "+root.Int("Phase")+" "+requested;
            if(sig!=prev||j%30==0||script=="EightiesCutsceneScript"&&Have("trace")){
               Console.WriteLine(test+" "+j+" "+sig+" i"+root.Int("ID")+" t"+Math.Round(root.Num("Timer"),1)+" speech"+root.Int("SpeechID")+" input"+root.Int("WaitingForInput")+" fade"+root.Int("FadeOut")+" clock"+(root.Read("MyAudio") as Slot)?.Num("time")+" line"+snap.TryGetProperty("line",out _)+(snap.TryGetProperty("chapterFrames",out var pictures)?" imgs"+pictures.GetArrayLength():""));
            }
            prev=sig;
            if(requested!=""||scene!=start)break;
        }
    }
}
