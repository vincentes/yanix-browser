using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    Slot socialBar=>items.TryGetValue("PromptBarScript",out var pb)?pb:root.Child("PromptBar");
    Slot? datingMinigame;
    Slot? adviceWindow;
    Slot? matchmakingResults;
    Slot? noteWindow;
    Slot? findStudentLocker;
    Slot? ringEvent;
    Slot? ringTheft;
    Slot? answerSheet;
    Slot? safeScript;
    Slot? roseBush;
    Slot? idCard;
    Slot? cigs;
    Slot? sake;
    readonly Dictionary<int,Prop> suitorBoosts=[];
    readonly Dictionary<int,Prop> noteLockers=[];
    readonly Dictionary<int,Prop> rings=[];
    readonly Dictionary<int,Prop> lockpicks=[];

    void PrepareSocialFrame(){
        datingMinigame=null;adviceWindow=null;matchmakingResults=null;noteWindow=null;findStudentLocker=null;
        ringEvent=null;ringTheft=null;answerSheet=null;safeScript=null;roseBush=null;idCard=null;cigs=null;sake=null;
        suitorBoosts.Clear();noteLockers.Clear();rings.Clear();lockpicks.Clear();

        var locations=data.GetProperty("locations").GetProperty("SchoolScene");
        var savedFuel=fuel;
        try{
            fuel=2500000;
            foreach(var entry in locations.EnumerateObject()){
                var meta=entry.Value;
                string kind=meta.GetProperty("type").GetString()!;
                if(kind is not ("DatingMinigameScript" or "AdviceWindowScript" or "MatchmakingResultsWindowScript"
                    or "SuitorBoostScript" or "RoseBushScript" or "NoteLockerScript" or "NoteWindowScript"
                    or "FindStudentLockerScript" or "RingScript" or "RingEventScript" or "RingTheftScript"
                    or "IDCardScript" or "AnswerSheetScript" or "SafeScript" or "LockpickScript"
                    or "CigsScript" or "SakeScript"))continue;

                int id=int.Parse(entry.Name);
                string label=meta.GetProperty("name").GetString()!;
                long tid=meta.GetProperty("tid").GetInt64();
                var pose=meta.GetProperty("at");
                float yaw=pose[3].GetSingle();
                var worldPos=Vec(pose[0].GetSingle(),pose[1].GetSingle(),pose[2].GetSingle());
                var s=Node(0,id);
                var t=Node(0,tid);
                var go=s.Child("m_GameObject");
                t["position"]=worldPos;t["rotation"]=Rotation(yaw);t["localScale"]=Vec(1,1,1);
                t["gameObject"]=s["gameObject"]=go;
                go["name"]=label;go["transform"]=s["transform"]=t;go[kind]=s;

                switch(kind){
                    case "DatingMinigameScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=s["Yandere"]=root;
                        s["StudentManager"]=manager;s["JSON"]=manager.Child("JSON");
                        if(items.TryGetValue("LoveManagerScript",out var lm))s["LoveManager"]=lm;
                        s["PromptBar"]=socialBar;
                        manager["DatingMinigame"]=s;
                        datingMinigame=s;
                        break;
                    }
                    case "AdviceWindowScript":{
                        s["StudentManager"]=manager;s["Yandere"]=root;s["PromptBar"]=socialBar;s["JSON"]=manager.Child("JSON");
                        adviceWindow=s;
                        break;
                    }
                    case "MatchmakingResultsWindowScript":{
                        matchmakingResults=s;
                        break;
                    }
                    case "SuitorBoostScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=s["Yandere"]=root;p["enabled"]=1;
                        s["PromptBar"]=socialBar;
                        if(items.TryGetValue("LoveManagerScript",out var lm))s["LoveManager"]=lm;
                        var dark=s.Child("Darkness");
                        dark["color"]=new Slot{{"r",0f},{"g",0f},{"b",0f},{"a",0f}};
                        s.Child("Label");
                        s.Child("TextBox")["localScale"]=Vec(0,0,0);
                        s.Child("TextBox").Child("gameObject")["active"]=0;
                        foreach(var spot in new[]{"YandereSitSpot","SuitorSitSpot","YandereChair","SuitorChair","YandereSpot","SuitorSpot","LookTarget","BoostSpot"}){
                            var tr=s.Child(spot);tr["transform"]=tr;
                            if(tr.Read("position")==null)tr["position"]=worldPos;
                            if(tr.Read("localPosition")==null)tr["localPosition"]=Vec(0,0,0);
                            if(tr.Read("eulerAngles")==null)tr["eulerAngles"]=Vec(0,0,0);
                        }
                        s["enabled"]=1;
                        suitorBoosts[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "RoseBushScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        roseBush=s;
                        break;
                    }
                    case "NoteLockerScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=s["Yandere"]=root;p["enabled"]=1;
                        s["StudentManager"]=manager;s["PromptBar"]=socialBar;
                        s["enabled"]=1;s["CanLeaveNote"]=1;
                        s.Child("Note");s.Child("Ball");
                        noteLockers[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "NoteWindowScript":{
                        s["Yandere"]=root;s["PromptBar"]=socialBar;
                        if(items.TryGetValue("ClockScript",out var clk))s["Clock"]=clk;
                        noteWindow=s;
                        break;
                    }
                    case "FindStudentLockerScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s.Child("TutorialWindow");
                        s["enabled"]=1;
                        findStudentLocker=s;
                        break;
                    }
                    case "RingScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        rings[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "RingEventScript":{
                        go["active"]=1;
                        s["StudentManager"]=manager;s["Yandere"]=root;
                        if(items.TryGetValue("ClockScript",out var clk))s["Clock"]=clk;
                        Run("RingEventScript","Start",s);
                        ringEvent=s;
                        break;
                    }
                    case "RingTheftScript":{
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s.Child("BasuRing")["active"]=1;
                        if(s.Read("Rings") is not object?[] ra||ra.Length<11){
                            var arr=new object?[11];
                            for(int i=0;i<11;i++)arr[i]=new Slot{{"active",1}};
                            s["Rings"]=arr;
                        }
                        s["enabled"]=1;
                        Run("RingTheftScript","Start",s);
                        go["active"]=1;
                        ringTheft=s;
                        break;
                    }
                    case "IDCardScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        idCard=s;
                        break;
                    }
                    case "AnswerSheetScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        var mf=s.Child("MyMesh");
                        if(mf.Read("mesh")==null)mf["mesh"]=new Slot{{"name","AnswerSheetMesh"}};
                        s.Child("DoorGap").Child("Prompt");
                        s["Schemes"]=schemes;
                        if(items.TryGetValue("ClockScript",out var clk))s["Clock"]=clk;
                        s["enabled"]=1;
                        Run("AnswerSheetScript","Start",s);
                        answerSheet=s;
                        break;
                    }
                    case "SafeScript":{
                        go["active"]=1;
                        var sp=PreparePrompt(s.Child("SafePrompt"));sp["Yandere"]=root;
                        if(sp.Read("Text") is not object?[] spt||spt.Length<4)sp["Text"]=new object?[]{"","","",""};
                        var kp=PreparePrompt(s.Child("KeyPrompt"));kp["Yandere"]=root;kp["enabled"]=1;
                        s.Child("Key")["active"]=1;
                        s.Child("Contents")["active"]=1;
                        s.Child("Headmaster")["active"]=1;
                        s.Child("Door")["localEulerAngles"]=Vec(0,0,0);
                        if(items.TryGetValue("MissionModeScript",out var mm))s["MissionMode"]=mm;
                        s["enabled"]=1;
                        Run("SafeScript","Start",s);
                        safeScript=s;
                        break;
                    }
                    case "LockpickScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        lockpicks[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "CigsScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        cigs=s;
                        break;
                    }
                    case "SakeScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        sake=s;
                        break;
                    }
                }
            }
            if(matchmakingResults!=null&&adviceWindow!=null){
                matchmakingResults["AdviceWindow"]=adviceWindow;
                adviceWindow["ResultsScreen"]=matchmakingResults.Child("gameObject");
            }
            if(noteWindow!=null){
                foreach(var nl in noteLockers.Values){
                    nl.Script["NoteWindow"]=noteWindow;
                    if(findStudentLocker!=null)nl.Script["FindStudentLocker"]=findStudentLocker;
                }
            }
            if(ringEvent!=null)foreach(var r in rings.Values)r.Script["RingEvent"]=ringEvent;
            // The pause screen references the populated scheme catalog. The
            // last SchemesScript in the scene is a separate menu template.
            root.Child("Inventory")["Schemes"]=schemes;
            manager["Schemes"]=schemes;
        }finally{fuel=savedFuel;}
    }

    void EnsureDatingBindings(){
        if(datingMinigame==null)return;
        var d=datingMinigame;
        d["Yandere"]=root;d["StudentManager"]=manager;d["PromptBar"]=socialBar;
        if(items.TryGetValue("LoveManagerScript",out var lm))d["LoveManager"]=lm;
        d.Child("DatingSimHUD").Child("gameObject");
        d.Child("Panel");
        d.Child("AffectionBar")["localScale"]=Vec(0,1,1);
        d.Child("Highlight")["localPosition"]=Vec(0,0,0);
        d.Child("TopicHighlight")["localPosition"]=Vec(0,0,0);
        d.Child("Topics")["localScale"]=Vec(0,0,0);
        d.Child("ComplimentSet")["localScale"]=Vec(0,0,0);
        d.Child("ShowOff")["localScale"]=Vec(0,0,0);
        d.Child("GiveGift")["localScale"]=Vec(0,0,0);
        d.Child("DialogueLabel");d.Child("MultiplierLabel");d.Child("TopicNameLabel");
        d.Child("StrengthLabel");d.Child("WisdomLabel");d.Child("CourageLabel");
        d.Child("PsychologyLabel");d.Child("SeductionLabel");
        d.Child("MainCamera").Child("transform");
        if(d.Read("Trait") is not object?[] tr||tr.Length<4){var a=new object?[4];for(int i=0;i<4;i++)a[i]=0;d["Trait"]=a;}
        if(d.Read("TraitDemonstrated") is not object?[] td||td.Length<4){var a=new object?[4];for(int i=0;i<4;i++)a[i]=0;d["TraitDemonstrated"]=a;}
        if(d.Read("ComplimentsGiven") is not object?[] cg||cg.Length<11){var a=new object?[11];for(int i=0;i<11;i++)a[i]=0;d["ComplimentsGiven"]=a;}
        if(d.Read("TopicsDiscussed") is not object?[] tdi||tdi.Length<26){var a=new object?[26];for(int i=0;i<26;i++)a[i]=0;d["TopicsDiscussed"]=a;}
        if(d.Read("GiftsPurchased") is not object?[] gp||gp.Length<5){var a=new object?[5];for(int i=0;i<5;i++)a[i]=0;d["GiftsPurchased"]=a;}
        if(d.Read("GiftsGiven") is not object?[] gg||gg.Length<5){var a=new object?[5];for(int i=0;i<5;i++)a[i]=0;d["GiftsGiven"]=a;}
        if(d.Read("Options") is not object?[] opts||opts.Length<6){
            var a=new object?[6];for(int i=0;i<6;i++)a[i]=new Slot{{"localPosition",Vec(800,0,0)}};d["Options"]=a;
        }
        if(d.Read("ComplimentLabels") is not object?[] cl||cl.Length<11){
            var a=new object?[11];for(int i=0;i<11;i++)a[i]=new Slot{{"color",new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",1f}}}};d["ComplimentLabels"]=a;
        }
        if(d.Read("ComplimentBGs") is not object?[] cb||cb.Length<11){
            var a=new object?[11];for(int i=0;i<11;i++)a[i]=new Slot{{"color",new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",1f}}}};d["ComplimentBGs"]=a;
        }
        if(d.Read("TraitBGs") is not object?[] tb||tb.Length<4){
            var a=new object?[4];for(int i=0;i<4;i++)a[i]=new Slot{{"color",new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",1f}}}};d["TraitBGs"]=a;
        }
        if(d.Read("GiftBGs") is not object?[] gb||gb.Length<5){
            var a=new object?[5];for(int i=0;i<5;i++)a[i]=new Slot{{"color",new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",1f}}}};d["GiftBGs"]=a;
        }
        if(d.Read("GiftIcons") is not object?[] gi||gi.Length<5){
            var a=new object?[5];for(int i=0;i<5;i++)a[i]=new Slot();d["GiftIcons"]=a;
        }
        if(d.Read("TopicIcons") is not object?[] ti||ti.Length<26){
            var a=new object?[26];for(int i=0;i<26;i++)a[i]=new Slot();d["TopicIcons"]=a;
        }
        if(d.Read("OpinionIcons") is not object?[] oi||oi.Length<26){
            var a=new object?[26];for(int i=0;i<26;i++)a[i]=new Slot();d["OpinionIcons"]=a;
        }
        if(d.Read("MultiplierIcons") is not object?[] mi||mi.Length<7){
            var a=new object?[7];for(int i=0;i<7;i++)a[i]=new Slot();d["MultiplierIcons"]=a;
        }
        if(d.Read("Labels") is not object?[] lbl||lbl.Length<6){
            var a=new object?[6];for(int i=0;i<6;i++)a[i]=new Slot{{"color",new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",1f}}}};d["Labels"]=a;
        }
    }

    void EnsureAdviceBindings(){
        if(adviceWindow==null)return;
        var a=adviceWindow;
        a["StudentManager"]=manager;a["Yandere"]=root;a["PromptBar"]=socialBar;a["JSON"]=manager.Child("JSON");
        a.Child("Highlight")["localPosition"]=Vec(0,0,0);
        foreach(var f in new[]{"PositiveLabel","NegativeLabel","ComplimentLabel","ShowOffLabel","GiftLabel","AdviceLabel","StatsLabel","AttractionLabel","ResultLabel"})
            a.Child(f);
        if(a.Read("HUDElement") is not object?[] he||he.Length<4){
            var arr=new object?[4];for(int i=0;i<4;i++)arr[i]=new Slot{{"active",1}};a["HUDElement"]=arr;
        }
        if(a.Read("AttractionText") is not object?[] at||at.Length<7){
            var arr=new object?[7];for(int i=0;i<7;i++)arr[i]="";a["AttractionText"]=arr;
        }
        if(a.Read("Outcomes") is not object?[] oc||oc.Length<10){
            var arr=new object?[10];for(int i=0;i<10;i++)arr[i]="Outcome "+i;a["Outcomes"]=arr;
        }
        if(a.Read("RivalComplimentsDesired") is not object?[] rc||rc.Length<11){
            var arr=new object?[11];for(int i=0;i<11;i++)arr[i]=0;a["RivalComplimentsDesired"]=arr;
        }
        if(a.Read("TopicsDiscussed") is not object?[] td||td.Length<26){var arr=new object?[26];for(int i=0;i<26;i++)arr[i]=0;a["TopicsDiscussed"]=arr;}
        if(a.Read("ComplimentsGiven") is not object?[] cg||cg.Length<11){var arr=new object?[11];for(int i=0;i<11;i++)arr[i]=0;a["ComplimentsGiven"]=arr;}
        if(a.Read("GiftsInPossession") is not object?[] gp||gp.Length<5){var arr=new object?[5];for(int i=0;i<5;i++)arr[i]=0;a["GiftsInPossession"]=arr;}
        if(a.Read("GiftsGiven") is not object?[] gg||gg.Length<5){var arr=new object?[5];for(int i=0;i<5;i++)arr[i]=0;a["GiftsGiven"]=arr;}
        if(a.Read("TraitsDemonstrated") is not object?[] trd||trd.Length<4){var arr=new object?[4];for(int i=0;i<4;i++)arr[i]=0;a["TraitsDemonstrated"]=arr;}
        if(a.Read("RivalOpinions") is not object?[] ro||ro.Length<26){var arr=new object?[26];for(int i=0;i<26;i++)arr[i]=0;a["RivalOpinions"]=arr;}
        var bag=manager.Child("RivalBookBag");
        bag["StudentManager"]=manager;
        bag["JSON"]=manager.Child("JSON");
        bag.Child("Prompt")["Yandere"]=root;
        if(bag.Int("DesiredTrait")==0)bag["DesiredTrait"]=2;
    }

    void EnsureNoteWindowBindings(){
        if(noteWindow==null)return;
        var nw=noteWindow;
        nw["Yandere"]=root;nw["PromptBar"]=socialBar;
        nw.Child("SubMenu")["transform"]=nw.Child("SubMenu");
        nw.Child("SubHighlight")["localPosition"]=Vec(0,0,0);
        nw.Child("NotPrivate");nw.Child("Private");
        nw.Child("Stationery");nw.Child("Background1");nw.Child("Background2");
        if(nw.Read("OriginalText") is not object?[] ot||ot.Length<4){var a=new object?[4];for(int i=0;i<4;i++)a[i]="";nw["OriginalText"]=a;}
        if(nw.Read("SlotsFilled") is not object?[] sf||sf.Length<4){var a=new object?[4];for(int i=0;i<4;i++)a[i]=0;nw["SlotsFilled"]=a;}
        if(nw.Read("SlotLabels") is not object?[] sl||sl.Length<4){var a=new object?[4];for(int i=0;i<4;i++)a[i]=new Slot{{"text",""}};nw["SlotLabels"]=a;}
        if(nw.Read("SlotHighlights") is not object?[] sh||sh.Length<4){var a=new object?[4];for(int i=0;i<4;i++)a[i]=new Slot();nw["SlotHighlights"]=a;}
        if(nw.Read("SubLabels") is not object?[] sbl||sbl.Length<11){var a=new object?[11];for(int i=0;i<11;i++)a[i]=new Slot{{"text",""}};nw["SubLabels"]=a;}
        if(nw.Read("MapIcons") is not object?[] mi||mi.Length<11){
            var parent=new Slot();parent["transform"]=parent;
            var a=new object?[11];for(int i=0;i<11;i++)a[i]=new Slot{{"parent",parent}};nw["MapIcons"]=a;
        }
        if(started.Add("NoteWindowStart"))Run("NoteWindowScript","Start",nw);
    }

    void TickSocialFrame(float dt){
        if(scene!="SchoolScene")return;
        var savedDelta=delta;delta=dt;
        try{
            foreach(var sb in suitorBoosts.Values)
                if(sb.Script.Int("Boosting")!=0)Run("SuitorBoostScript","Update",sb.Script);
            foreach(var nl in noteLockers.Values)
                if((manager.Int("LockerReady")==0||nl.Script!=selectedLocker)&&
                    (nl.Script.Int("NoteLeft")!=0||nl.Script.Int("CheckingNote")!=0))Run("NoteLockerScript","Update",nl.Script);
            if(safeScript!=null&&safeScript.Int("Open")!=0&&safeScript.Int("enabled")!=0)
                Run("SafeScript","Update",safeScript);
            if(datingMinigame!=null&&datingMinigame.Int("Matchmaking")!=0)
                Run("DatingMinigameScript","Update",datingMinigame);
        }finally{delta=savedDelta;}
    }

    object SocialFrameState(string? note=null){
        var inv=root.Child("Inventory");
        return new{
            note,
            counts=new{
                dating=datingMinigame!=null?1:0,
                advice=adviceWindow!=null?1:0,
                results=matchmakingResults!=null?1:0,
                suitorBoosts=suitorBoosts.Count,
                roseBush=roseBush!=null?1:0,
                noteLockers=noteLockers.Count,
                noteWindow=noteWindow!=null?1:0,
                findLocker=findStudentLocker!=null?1:0,
                rings=rings.Count,
                ringEvent=ringEvent!=null?1:0,
                ringTheft=ringTheft!=null?1:0,
                idCard=idCard!=null?1:0,
                answerSheet=answerSheet!=null?1:0,
                safe=safeScript!=null?1:0,
                lockpicks=lockpicks.Count,
                cigs=cigs!=null?1:0,
                sake=sake!=null?1:0
            },
            dating=datingMinigame==null?null:new{
                initialized=datingMinigame.Int("Initialized")!=0,
                matchmaking=datingMinigame.Int("Matchmaking")!=0,
                phase=datingMinigame.Int("Phase"),
                affection=datingMinigame.Num("Affection"),
                affectionLevel=datingMinigame.Int("AffectionLevel"),
                courage=datingMinigame.Int("CourageTrait"),
                wisdom=datingMinigame.Int("WisdomTrait"),
                strength=datingMinigame.Int("StrengthTrait"),
                dialogue=datingMinigame.Child("DialogueLabel").Read("text")?.ToString()??""
            },
            advice=adviceWindow==null?null:new{
                initialized=adviceWindow.Int("Initialized")!=0,
                selected=adviceWindow.Int("Selected"),
                positiveId=adviceWindow.Int("PositiveID"),
                multiplier=adviceWindow.Int("Multiplier"),
                affection=adviceWindow.Num("Affection"),
                adviceText=adviceWindow.Child("AdviceLabel").Read("text")?.ToString()??"",
                resultsActive=matchmakingResults?.Child("gameObject").Int("active")!=0
            },
            suitorBoosts=suitorBoosts.Values.Select(p=>new{
                id=p.Key,name=p.Name,traitId=p.Script.Int("TraitID"),
                boosting=p.Script.Int("Boosting")!=0,taught=p.Script.Int("TaughtSuitor")!=0,
                phase=p.Script.Int("Phase"),pos=PropXYZ(p.Script)
            }).ToArray(),
            noteLockers=noteLockers.Values.Select(p=>new{
                id=p.Key,name=p.Name,owner=p.Script.Int("LockerOwner"),studentId=p.Script.Int("StudentID"),
                noteLeft=p.Script.Int("NoteLeft")!=0,checking=p.Script.Int("CheckingNote")!=0,
                success=p.Script.Int("Success")!=0,meetId=p.Script.Int("MeetID"),meetTime=p.Script.Num("MeetTime"),
                pos=PropXYZ(p.Script)
            }).ToArray(),
            noteWindow=noteWindow==null?null:new{
                show=noteWindow.Int("Show")!=0,
                slot=noteWindow.Int("Slot"),
                meetId=noteWindow.Int("MeetID"),
                timeId=noteWindow.Num("TimeID"),
                subject=noteWindow.Int("NoteSubject"),
                targetStudent=noteWindow.Int("TargetStudent")
            },
            findLocker=findStudentLocker==null?null:new{
                finding=root.Child("PauseScreen").Child("StudentInfoMenu").Int("FindingLocker")!=0,
                phase=findStudentLocker.Int("Phase"),
                hasTarget=findStudentLocker.Read("TargetedStudent")!=null
            },
            safe=safeScript==null?null:new{
                open=safeScript.Int("Open")!=0,
                rotation=safeScript.Num("Rotation"),
                keyActive=safeScript.Child("Key").Int("active")!=0,
                contentsActive=safeScript.Child("Contents").Int("active")!=0,
                docsStolen=safeScript.Child("MissionMode").Int("DocumentsStolen")!=0,
                safeKey=inv.Int("SafeKey")!=0
            },
            answerSheet=answerSheet==null?null:new{
                phase=answerSheet.Int("Phase"),
                hasSheet=inv.Int("AnswerSheet")!=0,
                doorGapEnabled=answerSheet.Child("DoorGap").Child("Prompt").Int("enabled")!=0,
                meshPresent=answerSheet.Child("MyMesh").Read("mesh")!=null
            },
            inventory=new{
                rose=inv.Int("Rose")!=0,
                ring=inv.Int("Ring")!=0,
                ringStolen=ringEvent?.Int("RingStolen")!=0,
                ringTheftStolen=ringTheft?.Int("Stolen")!=0,
                idCard=inv.Int("IDCard")!=0,
                fakeId=inv.Int("FakeID")!=0,
                lockpicks=inv.Int("LockPicks"),
                cigs=inv.Int("Cigs")!=0,
                sake=inv.Int("Sake")!=0
            },
            meetStudentId=manager.Int("MeetStudentID"),
            meetId=manager.Int("MeetID"),
            meetTime=manager.Num("MeetTime")
        };
    }

    public string SchoolSocial(string cmd,int id,int arg,float val){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var savedFuel=fuel;var savedDelta=delta;var savedAction=disposalAction;
        try{
            fuel=4000000;delta=val>0?val:1f/30f;disposalAction=true;key="";
            string note=cmd;
            switch(cmd){
                case "State":break;
                case "StartDating":{
                    if(datingMinigame==null)throw new InvalidOperationException("No DatingMinigameScript");
                    EnsureDatingBindings();
                    Run("DatingMinigameScript","Start",datingMinigame);
                    datingMinigame["Affection"]=val>0?val:30f;
                    Run("DatingMinigameScript","CalculateAffection",datingMinigame);
                    note="Started dating minigame";
                    break;
                }
                case "AdviceStart":{
                    if(adviceWindow==null)throw new InvalidOperationException("No AdviceWindowScript");
                    EnsureDatingBindings();
                    EnsureAdviceBindings();
                    if(datingMinigame!=null&&datingMinigame.Int("Initialized")==0)Run("DatingMinigameScript","Start",datingMinigame);
                    adviceWindow.Child("gameObject")["active"]=1;
                    Run("AdviceWindowScript","Start",adviceWindow);
                    note="Started advice window";
                    break;
                }
                case "AdviceInput":{
                    if(adviceWindow==null)throw new InvalidOperationException("No AdviceWindowScript");
                    string inp=arg switch{1=>"Down",2=>"Up",3=>"Right",4=>"Left",5=>"B",_=>""};
                    Control(adviceWindow,inp);
                    Run("AdviceWindowScript","Update",adviceWindow);
                    key="";
                    note="Advice input "+inp;
                    break;
                }
                case "CloseMatchResults":{
                    if(matchmakingResults==null)throw new InvalidOperationException("No MatchmakingResultsWindowScript");
                    EnsureAdviceBindings();
                    matchmakingResults.Child("gameObject")["active"]=1;
                    root.Child("PromptParent")["gameObject"]=root.Child("PromptParent");
                    Control(matchmakingResults,"B");
                    Run("MatchmakingResultsWindowScript","Update",matchmakingResults);
                    key="";
                    note="Closed matchmaking results";
                    break;
                }
                case "SuitorBoost":{
                    if(!suitorBoosts.TryGetValue(id,out var sb))throw new ArgumentException("Unknown SuitorBoostScript");
                    EnsureDatingBindings();
                    var s=sb.Script;
                    int suitorId=arg>0?arg:s.Child("LoveManager").Int("SuitorID");
                    if(suitorId<=0)suitorId=6;
                    s.Child("LoveManager")["SuitorID"]=suitorId;
                    var suitor=(Slot)manager.ArrayOf("Students")[suitorId]!;
                    EnsureStudentEliminationFields(suitor);
                    suitor["DistanceToPlayer"]=1f;
                    suitor["enabled"]=1;
                    root["Followers"]=1;root["Follower"]=suitor;root["Chased"]=0;root["Chasers"]=0;
                    root.Child("RPGCamera")["enabled"]=1;
                    root.Child("MainCamera").Child("transform");
                    s["TaughtSuitor"]=0;s["Boosting"]=0;s["Phase"]=1;s["Timer"]=0f;
                    s.Child("Darkness")["color"]=new Slot{{"r",0f},{"g",0f},{"b",0f},{"a",0f}};
                    Press(s,"SuitorBoostScript",0);
                    // Step through FadeOut (Phase 1->2), TextBox scale + Xbox_A (Phase 2->3->4), FadeOut (4->5), completion!
                    for(int i=0;i<160&&s.Int("Boosting")!=0;i++){
                        delta=0.1f;
                        string inp=s.Int("Phase")==2&&s.Child("TextBox").Child("localScale").Num("x")>0.9f?"A":"";
                        Control(s,inp);
                        Run("SuitorBoostScript","Update",s);
                    }
                    key="";
                    note="Boosted suitor trait "+s.Int("TraitID");
                    break;
                }
                case "PickRose":{
                    if(roseBush==null)throw new InvalidOperationException("No RoseBushScript");
                    Press(roseBush,"RoseBushScript",0);
                    note="Picked rose";
                    break;
                }
                case "FindLocker":{
                    if(findStudentLocker==null)throw new InvalidOperationException("No FindStudentLockerScript");
                    root.Child("PauseScreen")["StudentInfoMenu"]=directory;
                    StartDirectory();
                    if(started.Add("StudentInfoMenuStart"))Run("StudentInfoMenuScript","Start",directory);
                    root.Child("PauseScreen").Child("MainMenu");
                    root.Child("PauseScreen").Child("Panel");
                    root["PromptBar"]=socialBar;
                    Press(findStudentLocker,"FindStudentLockerScript",0);
                    note="Opened find student locker menu";
                    break;
                }
                case "LeaveNote":{
                    if(!noteLockers.TryGetValue(id,out var nl))throw new ArgumentException("Unknown NoteLockerScript");
                    EnsureNoteWindowBindings();
                    var s=nl.Script;
                    int sid=arg>0?arg:22;
                    var st=(Slot)manager.ArrayOf("Students")[sid]!;
                    EnsureStudentEliminationFields(st);
                    s["LockerOwner"]=sid;s["StudentID"]=sid;s["Student"]=st;
                    s["CanLeaveNote"]=1;s["NoteLeft"]=0;s["Success"]=0;
                    s["Prompt"]=PreparePrompt(s.Child("Prompt"));
                    s.Child("Prompt")["enabled"]=1;
                    // Place student far away so NoteLocker Prompt stays active, open NoteWindow via Prompt!
                    var lpos=At(s.Child("transform"));
                    st.Child("transform")["position"]=Vec(lpos.X+5f,lpos.Y,lpos.Z);
                    root["Armed"]=0;
                    Press(s,"NoteLockerScript",0);
                    // Fill all 3 slots in NoteWindow and confirm with Xbox_X!
                    var nw=noteWindow!;
                    nw["NoteSubject"]=val>0?(int)val:1; // 1 = MakingFriends (matches Loner/Coward/Sleuth)
                    nw["MeetID"]=1;
                    nw["TimeID"]=8f;
                    var sf=nw.ArrayOf("SlotsFilled");sf[1]=1;sf[2]=1;sf[3]=1;
                    nw["Selecting"]=0;nw["Show"]=1;
                    nw.Child("transform")["localPosition"]=Vec(0,0,0);
                    Control(nw,"X");
                    Run("NoteWindowScript","Update",nw);
                    key="";
                    note="Left note in locker for student "+sid;
                    break;
                }
                case "CheckNote":{
                    if(!noteLockers.TryGetValue(id,out var nl))throw new ArgumentException("Unknown NoteLockerScript");
                    var s=nl.Script;
                    var st=s.Read("Student") as Slot??(Slot)manager.ArrayOf("Students")[s.Int("StudentID")]!;
                    EnsureStudentEliminationFields(st);
                    st["Routine"]=1;st["Phase"]=1;st["InEvent"]=0;st["ChangingShoes"]=0;st["SentToLocker"]=1;
                    st["MyLocker"]=s.Child("transform");
                    st["TossNoteAnim"]="f02_tossNote_00";st["KeepNoteAnim"]="f02_keepNote_00";
                    st.Child("CharacterAnimation").Child("f02_tossNote_00")["length"]=1.5f;
                    st.Child("CharacterAnimation").Child("f02_keepNote_00")["length"]=1.5f;
                    st.Child("LeftHand")["transform"]=st.Child("LeftHand");
                    st.Child("LeftHand")["position"]=At(s.Child("transform")) is var lp?Values(lp):Vec(0,1,0);
                    st.Child("transform")["position"]=s.Child("transform")["position"];
                    // First Update triggers CheckingNote=true; advance anim time past length to complete!
                    Run("NoteLockerScript","Update",s);
                    if(s.Int("CheckingNote")!=0){
                        st.Child("CharacterAnimation").Child("f02_keepNote_00")["time"]=2f;
                        st.Child("CharacterAnimation").Child("f02_tossNote_00")["time"]=2f;
                        Run("NoteLockerScript","Update",s);
                    }
                    note="Student checked locker note";
                    break;
                }
                case "StealRing":{
                    var r=id>0&&rings.TryGetValue(id,out var rp)?rp.Script:rings.Values.First().Script;
                    manager["YandereVisible"]=0;
                    Press(r,"RingScript",0);
                    note="Stole ring via RingScript";
                    break;
                }
                case "ToggleRingTheft":{
                    if(ringTheft==null)throw new InvalidOperationException("No RingTheftScript");
                    manager["YandereVisible"]=0;
                    ringTheft.Child("gameObject")["active"]=1;
                    Press(ringTheft,"RingTheftScript",0);
                    note=ringTheft.Int("Stolen")!=0?"Stole ring via RingTheft":"Returned ring via RingTheft";
                    break;
                }
                case "StealIDCard":{
                    if(idCard==null)throw new InvalidOperationException("No IDCardScript");
                    Press(idCard,"IDCardScript",0);
                    note="Stole ID card";
                    break;
                }
                case "AnswerSheet":{
                    if(answerSheet==null)throw new InvalidOperationException("No AnswerSheetScript");
                    answerSheet.Child("Prompt")["enabled"]=1;
                    Press(answerSheet,"AnswerSheetScript",0);
                    note="AnswerSheet phase "+answerSheet.Int("Phase");
                    break;
                }
                case "SafeKey":{
                    if(safeScript==null)throw new InvalidOperationException("No SafeScript");
                    safeScript.Child("Headmaster")["active"]=arg; // 0 = absent, 1 = watching
                    var kp=safeScript.Child("KeyPrompt");
                    ((Slot)kp.ArrayOf("Circle")[0]!)["fillAmount"]=0f;
                    Run("SafeScript","Update",safeScript);
                    note="Tried safe key";
                    break;
                }
                case "SafeOpen":{
                    if(safeScript==null)throw new InvalidOperationException("No SafeScript");
                    if(arg!=0)safeScript["CurrentlyInMissionMode"]=1;
                    var sp=safeScript.Child("SafePrompt");
                    sp["enabled"]=1;
                    ((Slot)sp.ArrayOf("Circle")[0]!)["fillAmount"]=0f;
                    Run("SafeScript","Update",safeScript);
                    for(int i=0;i<20;i++){delta=0.1f;Run("SafeScript","Update",safeScript);}
                    note="Interacted with safe";
                    break;
                }
                case "PickLockpick":{
                    var lp=id>0&&lockpicks.TryGetValue(id,out var p)?p.Script:lockpicks.Values.First().Script;
                    Press(lp,"LockpickScript",0);
                    note="Picked up lockpick";
                    break;
                }
                case "PickCigs":{
                    if(cigs==null)throw new InvalidOperationException("No CigsScript");
                    Press(cigs,"CigsScript",0);
                    note="Picked up cigarettes";
                    break;
                }
                case "PickSake":{
                    if(sake==null)throw new InvalidOperationException("No SakeScript");
                    Press(sake,"SakeScript",0);
                    note="Picked up sake";
                    break;
                }
                default:throw new ArgumentException("Unknown social command "+cmd);
            }
            return JsonSerializer.Serialize(SocialFrameState(note));
        }finally{fuel=savedFuel;delta=savedDelta;disposalAction=savedAction;key="";}
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolSocial(string cmd,int id,int arg,float val)=>live!.SchoolSocial(cmd,id,arg,val);
}
