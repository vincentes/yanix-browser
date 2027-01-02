using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player{
    Slot mission=>items["MissionModeScript"];
    void UpdateMission(){
        // Freezer and pillow set DeathCause to a method number (12 or 13).
        // The objective controller reads that same field as a weapon ID.
        // Keep its native failure path without changing the saved incident.
        if(mission.Int("RequiredWeaponID")>0&&people.TryGetValue(mission.Int("TargetID"),out var target)&&
            target.Script.Int("DeathType") is not (0 or 8)&&target.Script.Int("DeathCause")!=0){
            var cause=target.Script["DeathCause"];
            target.Script["DeathCause"]=0;
            try{Run("MissionModeScript","Update",mission);}
            finally{target.Script["DeathCause"]=cause;}
        }else Run("MissionModeScript","Update",mission);
    }
    void PrepareMission(){
        fuel=800000;
        mission.Child("MissionModeMenu")["JSON"]=manager["JSON"];
        mission.Child("NewMissionWindow")["JSON"]=manager["JSON"];
        mission["Yandere"]=root;
        mission["StudentManager"]=manager;
        PreparePrompt(mission.Child("ExitPortalPrompt"));
        Run("MissionModeScript","Start",mission);
        if(mission.Int("MultiMission")!=0)Run("MissionModeScript","UpdateStudentsPhotographed",mission);
        delta=1f/30;
        for(int i=0;i<180&&mission.Int("Phase")<2;i++){
            key="A";
            UpdateMission();
        }
        key="";
        UpdateMission();
    }
    bool PendingMissionLine=>mission.Int("Phase")==4&&mission.Int("GameOverPhase")==1&&
        mission.Int("Chastise")!=0&&mission.Read("InfoFailure") is Slot take&&take.Int("recording")>0;

    public string MissionButton(string cmd){
        if(scene!="SchoolScene"||manager.Int("MissionMode")==0)throw new InvalidOperationException("No active mission");
        key="";delta=1f/30;
        if(cmd=="ResultVoice"&&PendingMissionLine){
            // Update uses a fixed 1/60 step while the world clock is stopped.
            // Let the native failure branch deliver its own delayed line.
            for(int n=0;n<125&&PendingMissionLine;n++){
                fuel=400000;
                UpdateMission();
            }
        }else if(cmd=="Exit"&&mission.Int("Phase")==2&&mission.Child("ExitPortal").Int("active")!=0){
            ((Slot)mission.Child("ExitPortalPrompt").ArrayOf("Circle")[0]!)["fillAmount"]=0f;
            for(int n=0;n<185&&mission.Int("Phase")<4;n++){
                fuel=400000;
                UpdateMission();
                if(mission.Int("Phase")==2)break;
            }
        }else if(cmd is "A" or "B" or "X" && mission.Int("Phase")==4){
            for(int n=0;n<225&&requested=="";n++){
                key=n==94?cmd:"";fuel=800000;
                UpdateMission();
            }
            if(requested!=""){scale=1;return SettleTransition();}
        }
        return JsonSerializer.Serialize(MissionReport());
    }
    object MissionReport(){
        var menu=mission.Child("MissionModeMenu");
        bool multi=mission.Int("MultiMission")!=0;
        return new{
            phase=mission.Int("Phase"),alarm=mission.Int("GameOverID"),title=mission.Child("GameOverHeader").Read("text"),
            reason=mission.Child("GameOverReason").Read("text"),target=mission.Int("TargetID"),multi,
            goals=multi?mission.ArrayOf("Target").Skip(1).Select(I).ToArray():[mission.Int("TargetID")],
            voiceDelay=PendingMissionLine?Math.Max(0,2f-mission.Num("Timer")):-1,
            failed=mission.Int("GameOverPhase")!=0,methods=multi?mission.Child("NewMissionWindow").ArrayOf("MethodLabel").Skip(1).Select(l=>(l as Slot)?.Read("text")).ToArray():[],
            checking=multi?mission.ArrayOf("Checking").Skip(1).Select(Truth).ToArray():[mission.Int("TargetDead")==0],
            lines=multi?mission.Child("NewMissionWindow").ArrayOf("NameLabel").Skip(1).OfType<Slot>().Select(o=>o.Read("text")).ToArray():
                menu.ArrayOf("Descs").Skip(1).OfType<Slot>().Select(o=>o.Read("text")).Take(I(Run("MissionModeGlobals","get_MissionDifficulty",null))).ToArray(),
            exit=mission.Child("ExitPortal").Int("active")!=0,remaining=mission.Child("TimeLabel").Read("text"),done=mission.Int("TargetDead")!=0
        };
    }
    void MissionMenu(){
        int phase=root.Int("Phase");
        var multiple=root.Child("MultiMission");
        if(phase==7&&key.StartsWith("ID:")){
            string digits=key.Substring(3);
            if(digits.Length>19||!digits.All(char.IsAsciiDigit))throw new InvalidDataException("Invalid digits");
            root["Valid"]=0;
            root.Child("LoadMissionLabel")["text"]=digits;
            key="";
        }
        Run(script,"Update",root);
        if(phase==6&&multiple.Int("enabled")!=0){
            if(started.Add("NewMissionWindowScript"))Run("NewMissionWindowScript","Start",multiple);
            Run("NewMissionWindowScript","Update",multiple);
        }
    }

    void MissionMenuState(Slot state){
        var m=root.Child("MultiMission");
        state["era"]=root.Int("Eighties");
        state["camera"]=Coords(root.Child("transform").Child("position"));
        state["angles"]=Coords(root.Child("transform").Child("localEulerAngles"));
        state["motion"]=root.Child("InfoAnim").Read("clip") as string;
        state["selected"]=root.Int("Selected");
        state["target"]=root.Int("TargetID");
        state["targetName"]=root.Read("TargetName");
        state["difficulty"]=root.Int("Difficulty");
        state["opponent"]=root.Int("NemesisDifficulty");
        state["aggressive"]=root.Int("NemesisAggression")!=0;
        state["conditions"]=root.ArrayOf("Descs").OfType<Slot>().Select(o=>o.Read("text")).ToArray();
        state["fading"]=I(root.Int("Phase")==4);
        if(root.Int("Phase")==4){
            var farewell=root.Int("Exiting")!=0?root.Child("MyAudio").Read("clip"):root.ArrayOf("InfoLines")[6];
            if(farewell is Slot take&&take.Int("recording")>0)state["voiced"]=true;
        }
        state["prompts"]=root.Child("PromptBar").ArrayOf("Label").Select(l=>(l as Slot)?.Read("text")).ToArray();
        if(root.Int("Phase")==5){
            state["customChoice"]=root.Int("CustomSelected");
            state["goalLabels"]=root.ArrayOf("CustomObjectives").Select((o,i)=>{
                var label=(root.ArrayOf("CustomDescs").ElementAtOrDefault(i) as Slot)?.Read("text")?.ToString();
                int index=i<6?i-1:i<12?i-2:i-3;
                return string.IsNullOrEmpty(label)?root.ArrayOf("ConditionDescs").ElementAtOrDefault(index):label;
            }).ToArray();
            state["options"]=root.ArrayOf("CustomObjectives").Select(o=>(o as Slot)?.Num("alpha")??0f).ToArray();
            state["missionID"]=root.Read("MissionID");
        }
        if(root.Int("Phase")==6){
            state["row"]=m.Int("Row");state["column"]=m.Int("Column");
            state["names"]=m.ArrayOf("NameLabel").Skip(1).Select(o=>(o as Slot)?.Read("text")).ToArray();
            state["methods"]=m.ArrayOf("MethodLabel").Skip(1).Select(o=>(o as Slot)?.Read("text")).ToArray();
            state["opponent"]=m.Int("NemesisDifficulty");
            state["editing"]=m.Int("ChangingDifficulty")!=0;
        }
        if(root.Int("Phase")==7){
            state["code"]=root.Child("LoadMissionLabel").Read("text");
            state["error"]=root.Child("ErrorLabel").Read("text");
            state["valid"]=root.Int("Valid")!=0;
        }
    }
}
