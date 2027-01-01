using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    Slot dialogueSubtitle=>items["SubtitleScript"];
    Slot taskManager=>items["TaskManagerScript"];
    Slot taskWindow=>items["TaskWindowScript"];
    Slot taskPopup=>taskWindow.Child("Window");

    void StartTasks(){
        if(started.Add("TaskManagerScript")){
            Run("TaskManagerScript","Start",taskManager);
            Run("TaskManagerScript","GetTaskStatus",taskManager);
            Run("TaskWindowScript","Start",taskWindow);
            PrepareTaskBanner();
        }
    }
    int DialogueConstant(string type,string member)=>I(module.GetType(type).Fields.Single(f=>f.Name==member).Constant);

    void OpenWheel(int id,bool club){
        conversation=null;conversationPartner=null;
        if(id<2||id>=90||manager.ArrayOf("Students")[id] is not Slot person)
            throw new ArgumentOutOfRangeException(nameof(id));
        StartTasks();
        if(people.TryGetValue(id,out var at)&&at.Destination is Slot target)
            person["DistanceToDestination"]=System.Numerics.Vector3.Distance(at.Position,At(target));
        club=club||ClubGreeting(person);
        if(club)person["Warned"]=0;
        dialogueSubtitle["Timed"]=0;
        dialogueSubtitle["Speaker"]=person;
        partner=person;
        root["Talking"]=person["Talking"]=person["Blind"]=1;
        root["Interaction"]=person["Interaction"]=0;
        root["TargetStudent"]=person;
        root["CanMove"]=0;
        // The browser camera maintains its own collision-corrected shoulder view.
        root.Child("ShoulderCamera")["Repositioning"]=1;
        wheel["ClubLeader"]=I(club);
        wheel["AskingFavor"]=wheel["Matchmaking"]=0;
        wheel.Child("MouseDelta")["x"]=wheel.Child("MouseDelta")["y"]=0f;
        int greeting=person.Int("Club");
        if(greeting==DialogueConstant("ClubType","Photography")&&person.Int("Sleuthing")!=0)greeting+=5;
        Run("SubtitleScript","UpdateLabel",dialogueSubtitle,DialogueConstant("SubtitleType",club?"ClubGreeting":"Greeting"),club?greeting:0,club?4f:3f);
        Run("DialogueWheelScript","HideShadows",wheel);
        wheel["Selected"]=0;
        wheel["Show"]=wheel.Child("Panel")["enabled"]=1;
        person["TalkTimer"]=0f;
        social["Show"]=0;
        social.Child("gameObject")["active"]=1;
        topics.Child("gameObject")["active"]=0;
        controls["Show"]=0;
    }

    string WheelPrefix()=>wheel.Int("ClubLeader")!=0?"Club":wheel.Int("AskingFavor")!=0?"Favor":wheel.Int("Matchmaking")!=0?"Love":"";
    int WheelCount()=>WheelPrefix() is "Favor" or "Love"?4:6;
    void WheelFrame(string input,int index){
        bool four=WheelCount()==4;
        horizontal=index==2||!four&&index==3?1:four&&index==4||!four&&index>=5?-1:0;
        vertical=index==1||!four&&index is 2 or 6?1:four&&index==3||!four&&index is 3 or 4 or 5?-1:0;
        delta=.1f;
        key=input;
        Run("DialogueWheelScript","Update",wheel);
        horizontal=vertical=0;key="";
    }
    void SelectWheel(string input){
        int current=wheel.Int("Selected"),n=WheelCount();
        int pick=input switch{
            "Up"=>1,"Down"=>n/2+1,
            "Left"=>current<=1?n:current-1,"Right"=>current%n+1,
            "B"=>n/2+1,
            _=>current
        };
        if(input.StartsWith("Select")&&int.TryParse(input[6..],out var point)&&point>=0&&point<=n)pick=point;
        // On the installed wheel the locker reminder occupies B while
        // its window is visible. Goodbye is still the bottom sector.
        if(input=="B"&&wheel.Child("LockerWindow").Int("active")==0)input="A";
        if(input=="A"&&(pick is 3 or 5&&WheelPrefix()==""||pick==4&&WheelPrefix()=="Favor")){
            StartDirectory();
            if(started.Add("StudentInfoMenuScript"))Run("StudentInfoMenuScript","Start",directory);
        }
        var kind=WheelPrefix();
        WheelFrame(input,pick);
        if(wheel.Int("Show")!=0&&kind!=WheelPrefix())WheelFrame("",0);
        if(phone.Int("Show")!=0)PhoneFrame("");
    }

    string DialogueMode(){
        if(membership.Int("PerformingActivity")!=0)return "Activity";
        if(membership.Child("Window").Int("active")!=0)return "Club";
        if(practice.Child("Window").Int("active")!=0)return "Practice";
        if(taskWindow.Int("TaskComplete")!=0)return "Complete";
        if(taskPopup.Int("active")!=0)return "Task";
        if(phone.Int("Show")!=0)return PhonePage();
        if(topics.Child("gameObject").Int("active")!=0)return "Topics";
        if(social.Int("Show")!=0&&social.Child("gameObject").Int("active")!=0)return social.Int("Complimenting")!=0?"Compliment":social.Int("ShowingOff")!=0?"Study":"Social";
        if(wheel.Int("Show")!=0)return "Wheel";
        return "Reply";
    }
    void SocialFrame(string mode,string command){
        bool topic=mode=="Topics";
        if(command=="B"&&mode=="Social"){
            social["Selected"]=6;
            command="A";
        }
        int lastVoice=CurrentSpeech;
        var active=topic?topics:social;
        Control(active,command);
        Run(topic?"TopicInterfaceScript":"SocialScript","Update",active);
        key="";
        // An unavailable option leaves the speaker and the open page intact.
        if(mode=="Social"&&command=="A"&&lastVoice==CurrentSpeech&&DialogueMode()!="Social")
            EndUnrecordedSpeech();
    }
    void ReplyFrame(string button){
        var person=partner!;
        // Each press advances the current speaker once. Any handoff to the
        // other controller starts with that button released.
        delta=1f/30;scale=1;
        key=button;
        if(root.Int("Interaction")!=0){
            playerSpeaking=true;
            try{Run("YandereScript","UpdateTalking",root);}
            finally{playerSpeaking=false;key="";}
        }
        if(person.Int("Interaction")!=0)Run("TalkingScript","Update",person.Child("Talk"));
        key="";
    }
    string FinishDialogue(){
        conversation=null;conversationPartner=null;
        var person=partner!;
        // Closing a mandatory dismissal must also revoke the club benefits.
        if(root.Read("TargetStudent")==person&&person.Int("Interaction")==DialogueConstant("StudentInteractionType","ClubKick"))
            ReplyFrame("A");
        if(wheel.Int("Show")!=0||root.Read("TargetStudent")==person)Run("DialogueWheelScript","End",wheel);
        // End clears the label on a manual interruption. Stop its audio
        // too, but let an impatient student's parting warning play out.
        if(dialogueSubtitle.Child("Label").Read("text") is not string {Length:>0})Silence("subtitle");
        root["CanMove"]=1;
        root.Child("ShoulderCamera")["Repositioning"]=0;
        root["Interaction"]=0;
        controls["Show"]=0;
        return CloseConversation(person);
    }

    public string SchoolDialogue(int id,string input){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        fuel=1500000;delta=.1f;horizontal=vertical=0;key="";notification=null;
        // The port builds its own roster, bypassing StudentManager's
        // tutorial setup. Let the original wheel apply its own restrictions
        // and pause impatience without changing any other school update.
        if(manager.Int("Eighties")==0||manager.Int("Week")>=11||
           !Truth(Run("GameGlobals","get_EightiesTutorial",null)))return DialogueInput(id,input);
        var prior=manager.Read("TutorialActive");
        manager["TutorialActive"]=1;
        try{return DialogueInput(id,input);}
        finally{manager["TutorialActive"]=prior;}
    }

    string DialogueInput(int id,string input){
        int before=socialWrites,serial=nextLine;
        string? compliment=null;
        if(input=="Cancel"&&partner!=null){
            Silence("subtitle");
            return FinishDialogue();
        }
        if(input=="Report")return JsonSerializer.Serialize(new {done=true,ended=StaffReport(id)});
        if(input is "Open" or "Club"){
            if(id>=90)return "{\"done\":true}";
            if(people.TryGetValue(id,out var target)&&!CanOpenConversation(target,input=="Club",true))return "{\"done\":true}";
            if(target!=null&&target.Script.Int("Talking")!=0)BeginStudentReply(target.Script);
            else{
                OpenWheel(id,input=="Club");
                WheelFrame("",0);
                TickWheelSpeaker(0);
            }
        }else{
            if(partner==null||partner.Int("StudentID")!=id)throw new InvalidOperationException("Conversation target changed.");
            string mode=DialogueMode();
            if(mode=="Compliment"&&input=="A"){
                // SocialScript resets Selected as it returns to the main list.
                // Only the confirmed compliment is a spoken player statement.
                var lines=SchoolData.GetProperty("choices").GetProperty("ComplimentButton");
                int index=social.Int("Selected")-1;
                if((uint)index<lines.GetArrayLength())compliment=lines[index].GetString();
            }
            switch(mode){
                case "Social" when input=="ResumeSocial":
                    conversation=null;conversationPartner=null;
                    break;
                case "Wheel" when input=="Tick":
                    // The dialogue wheel is paused in the browser. Let the
                    // actual speaker and subtitle clocks continue to run.
                    TickWheelSpeaker(.1f);
                    break;
                // Back normally selects Goodbye. That sector is locked
                // during the tutorial, even when no apology is available.
                case "Wheel" when input=="B"&&manager.Int("TutorialActive")!=0&&WheelPrefix()==""&&
                    wheel.Child("LockerWindow").Int("active")==0:return FinishDialogue();
                case "Wheel":SelectWheel(input);break;
                case "Club":ClubFrame(input);break;
                case "Activity":if(input=="A")return FinishClubActivity();break;
                case "Practice":PracticeFrame(input);break;
                case "Topics":case "Social":case "Compliment":case "Study":SocialFrame(mode,input);break;
                case "Students":case "Student":PhonePageFrame(mode,input);break;
                case "Task":Control(taskWindow,input);Run("TaskWindowScript","Update",taskWindow);break;
                case "Complete":AdvanceTaskBanner(input);break;
                case "Reply":
                    if(input=="B")return FinishDialogue();
                    ReplyFrame(input);
                    break;
            }
            if(mode!="Reply"&&mode!="Complete"&&DialogueMode()=="Reply")ReplyFrame("");
            if(mode!="Complete"&&taskWindow.Int("TaskComplete")!=0)AdvanceTaskBanner("");
            if(practice.Int("FadeOut")!=0)return BeginPractice();
            if(police.Int("ClubActivity")!=0&&membership.Int("PerformingActivity")==0)BeginClubActivity();
            if(root.Read("TargetStudent")!=partner&&membership.Int("PerformingActivity")==0)return FinishDialogue();
        }
        var page=DialogueMode();
        if(page=="Club")ClubFrame("");
        if(page=="Practice"&&practice.Int("ButtonUp")==0)PracticeFrame("A");
        if(page=="Wheel"&&wheel.Child("transform").Child("localScale").Num("x")<.1f)WheelFrame("",0);
        if(page is "Social" or "Compliment" or "Study")SocialFrame(page,"");
        if(page is "Students" or "Student"){
            StartPhonePage(page);
            PhoneFrame("");
            PhonePageFrame(page,"");
        }
        SettlePromptBar();
        var person=partner!;
        // The original social menu sometimes writes directly to its own
        // UILabel. Only a new, visible answer is speech. Scrolling through
        // topics, descriptions and choices must remain silent.
        if(page is "Social" or "Study" or "Compliment" && (before!=socialWrites||input=="ResumeSocial") &&
           social.Child("DialogueLabel").Read("text") is string answer){
            if(serial==nextLine)SayText(person,answer,"normal",compliment);
            else if(Pronounceable(compliment)&&speechChannels.TryGetValue("subtitle",out var reaction)&&
                    reaction.Serial>serial&&reaction.Fill is {cue:"Persona"} reply&&reply.person==id){
                // A matched persona can generate the reply before the final
                // social caption is set. Keep one utterance for both turns.
                reaction.Fill=reply with {text=answer,lead=compliment,before=compliment};
            }
        }
        string prefix=WheelPrefix();
        key="";
        return JsonSerializer.Serialize(new{
            page,id,voice=CurrentSpeech,name=person.Read("Name"),prefix,club=root.Int("Club"),clubPhase=person.Int("ClubPhase"),
            activity=page=="Activity"?ActivityScene():null,
            line=page switch{
                "Social" or "Study" or "Compliment"=>social.Child("DialogueLabel").Read("text"),
                "Task"=>taskWindow.Child("TaskDescLabel").Read("text"),
                "Club"=>membership.Child("ClubDesc").Read("text"),
                "Activity"=>membership.Child("ActivityLabel").Read("text"),
                "Practice"=>((Slot)practice.ArrayOf("Label")[practice.Int("Selected")]!).Read("text"),
                "Topics"=>topics.Read("Statement"),
                _=>dialogueSubtitle.Child("Label").Read("text")
            },
            buttons=page switch{
                "Social"=>SchoolData.GetProperty("choices").GetProperty("Button"),
                "Compliment"=>SchoolData.GetProperty("choices").GetProperty("ComplimentButton"),
                "Study"=>SchoolData.GetProperty("choices").GetProperty("ShowOffButton"),
                "Topics"=>(object)topics.ArrayOf("TopicNames").Skip(1),
                _=>null
            },
            sideways=phone.Int("Sideways")!=0,student=directory.Int("StudentID"),
            clip=person.Child("CharacterAnimation").Read("clip"),
            text=wheel.Child("CenterLabel").Read("text"),subtitle=dialogueSubtitle.Child("Label").Read("text"),
            selected=page switch{
                "Wheel"=>wheel.Int("Selected"),"Topics"=>topics.Int("TopicSelected"),
                "Practice"=>practice.Int("Selected"),
                "Students"=>directory.Int("StudentID"),_=>social.Int("Selected")
            },
            options=page=="Wheel"?wheel.ArrayOf(prefix+"Text").Skip(1).ToArray():null,
            enabled=page=="Wheel"?wheel.ArrayOf(prefix+"Shadow").Skip(1).OfType<Slot>().Select(w=>w.Child("color").Num("a")==0):null,
            task=taskManager.ArrayOf("TaskStatus")[id],phase=person.Int("TaskPhase"),
            action=person.Int("Interaction"),player=root.Int("Interaction"),
            seconds=root.Int("Interaction")!=0?root.Num("TalkTimer"):person.Num("TalkTimer"),
            prompt=controls.ArrayOf("Label").OfType<Slot>().Select(l=>l.Read("text")),
            portraits=page=="Students"?PortraitState():null,
            friendship=social.ArrayOf("StudentFriendships")[id],friend=person.Int("Friend")!=0,
            notice=notification
        });
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolDialogue(int id,string input)=>live!.SchoolDialogue(id,input);
}
