using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player {
    Slot social=>items["SocialScript"];
    Slot topics=>items["TopicInterfaceScript"];
    Slot wheel=>items["DialogueWheelScript"];
    Slot rep=>items["ReputationScript"];
    Slot inventory=>items["InventoryScript"];
    Slot? partner;
    string? notification;
    string? gossipLine;
    void PrepareConversations(){
        partner=null;notification=null;
        fuel=1000000;
        PrepareFavors();
        var json=manager.Child("JSON");
        if(manager.Int("CustomMode")==0)json["topics"]=Run("TopicJson","LoadFromJson",null,Run("TopicJson","get_FilePath",null));
        Run("SocialScript","Start",social);
        Run("DialogueWheelScript","Start",wheel);
        RememberReactions();
        Run("SubtitleScript","Awake",dialogueSubtitle);
        Run("SubtitleScript","Start",dialogueSubtitle);
        dialogueSubtitle.Child("Yandere")["YandereScript"]=root;
        dialogueSubtitle.Child("Jukebox")["Yandere"]=root;
        StartTasks();
        Run("TopicInterfaceScript","Start",topics);
        wheel["Eighties"]=manager.Int("Eighties");
        foreach(var student in pupils){
            var id=student.Int("StudentID");
            student["Reputation"]=rep;
            RestoreGrudge(student);
            student["Subtitle"]=items["SubtitleScript"];
            student["DialogueWheel"]=wheel;
            student["Yandere"]=root;
            student["Friend"]=manager.ArrayOf("StudentBefriended")[id];
            var talking=student.Child("Talk");
            talking["S"]=student;
            Run("TalkingScript","Start",talking);
        }
    }
    object? ShowNotification(Slot source,int kind){
        if((script!="YandereScript"&&!Stealth)||!items.ContainsKey("NotificationManagerScript")||notices.Read("NotificationMessages")==null)return null;
        // Some controllers hold an unbound reference until their Start runs.
        if(source!=notices){
            foreach(string field in new[]{"CustomText","PersonaName","TopicName"})
                if(source.Read(field) is string value)notices[field]=value;
        }
        int before=notifications.Count;
        Run("NotificationManagerScript","DisplayNotification",notices,kind);
        if(notifications.Count>before){
            // Keep the original category through animation and save/load.
            // Localized captions and custom messages need no string matching.
            notifications[^1]["noticeKind"]=module.GetType("NotificationType").Fields
                .FirstOrDefault(f=>f.HasConstant&&I(f.Constant)==kind)?.Name;
        }
        notification=notifications.LastOrDefault()?.Child("Label").Read("text") as string;
        return null;
    }
    void BeginConversation(int id){
        if(id<2||id>=90||manager.ArrayOf("Students")[id] is not Slot person)
            throw new ArgumentOutOfRangeException(nameof(id));
        partner=person;
        gossipLine=null;
        root["Talking"]=1;
        root["TargetStudent"]=person;
        person["Talking"]=1;
        person["Blind"]=1;
        social["StudentID"]=id;
        social["Student"]=person;
        social["Show"]=1;
        social["enabled"]=1;
        social["Selected"]=1;
        social["Row"]=social["Column"]=1;
        social["Socialized"]=social["ShowingOff"]=social["Complimenting"]=0;
        social.Child("gameObject")["active"]=1;
        social.Child("DialogueLabel")["text"]=social.ArrayOf("Dialogue")[0];
        social["Patience"]=1f;
        topics["StudentID"]=id;
        topics["Student"]=person;
        topics["Socializing"]=1;
        topics.Child("gameObject")["active"]=0;
        topics["Column"]=topics["Row"]=1;
        Run("SocialScript","UpdateButtons",social);
    }
    void Respond(Slot person,int interaction){
        person["Interaction"]=interaction;
        person["TalkTimer"]=3f;
        var talk=person.Child("Talk");
        var subtitle=person.Child("Subtitle").Child("Label");
        subtitle["text"]="";
        key="";
        Run("TalkingScript","Update",talk);
        var line=subtitle.Read("text")?.ToString();
        if(interaction==3){
            gossipLine=line;
            person["Interaction"]=0;
            topics["Socializing"]=1;
            social.Child("gameObject")["active"]=1;
            return;
        }
        key="A";
        Run("TalkingScript","Update",talk);
        key="";
        if(!string.IsNullOrWhiteSpace(line))social.Child("DialogueLabel")["text"]=line;
    }
    string CloseConversation(Slot person){
        person["Talking"]=person["Blind"]=person["Interaction"]=0;
        root["Talking"]=0;
        root["TargetStudent"]=null;
        social["Show"]=0;
        wheel["Show"]=0;
        topics.Child("gameObject")["active"]=0;
        partner=null;
        scale=1f;key="";
        return "{\"done\":true}";
    }
    public string Converse(int id,string command){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        fuel=450000;delta=1f/30;key="";notification=null;
        if(command=="Open")BeginConversation(id);
        var person=partner??throw new InvalidOperationException("No active conversation");
        if(person.Int("StudentID")!=id)throw new InvalidOperationException("Conversation target changed");
        bool topic=topics.Child("gameObject").Int("active")!=0;
        if(!topic && command.StartsWith("Gossip:")&&person.Int("Gossiped")==0){
            int target=int.Parse(command[7..]);
            if(target==id ||target<=1||target>=90 || manager.ArrayOf("Students")[target] is not Slot victim)
                throw new ArgumentOutOfRangeException(nameof(command));
            topics["Socializing"]=0;
            wheel["Victim"]=topics["TargetStudentID"]=target;
            topics["TargetStudent"]=victim;
            topics["Positive"]=1;
            topics.Child("gameObject")["active"]=1;
            Run("TopicInterfaceScript","UpdateOpinions",topics);
            Run("TopicInterfaceScript","UpdateTopicHighlight",topics);
        }else if(command!="Open"&&command!=""){
            if(!topic&&social.Int("Complimenting")==0&&social.Int("ShowingOff")==0&&command=="B")
                return CloseConversation(person);
            var active=topic?topics:social;
            Control(active,command);
            Run(topic?"TopicInterfaceScript":"SocialScript","Update",active);
            if(social.Int("Show")==0)return CloseConversation(person);
            if(topic && command=="A" && topics.Child("gameObject").Int("active")==0)
                Respond(person,topics.Int("Socializing")!=0?2:3);
            if(topic && command=="B"&&topics.Int("Socializing")==0){
                topics["Socializing"]=1;
                root["Interaction"]=0;
                social.Child("gameObject")["active"]=1;
            }
        }
        topic=topics.Child("gameObject").Int("active")!=0;
        string mode=gossipLine!=null?"reaction":topic?"topics":social.Int("Complimenting")!=0?"compliment":social.Int("ShowingOff")!=0?"study":"main";
        int selected=topic?topics.Int("TopicSelected"):social.Int("Selected");
        var state=new Slot{
            {"mode",mode},{"name",person.Read("Name")},{"selected",selected},{"id",id},
            {"line",gossipLine??(topic?topics.Read("Statement"):social.Child("DialogueLabel").Read("text"))},
            {"canGossip",person.Int("Gossiped")==0 && person.Int("Club")!=14},
            {"gossip",topics.Int("Socializing")==0},
            {"rival",manager.Int("RivalID")},
            {"friendship",social.ArrayOf("StudentFriendships")[id]},{"friend",person.Int("Friend")!=0},
            {"threshold",MathF.Round(Convert.ToSingle(social.ArrayOf("StudentThresholds")[id])*100)},
            {"reputation",rep.Num("Reputation")},{"pending",rep.Num("PendingRep")},{"money",inventory.Num("Money")},
            {"notice",notification},{"bonus",social.Int("Multiplier")}
        };
        if(topic){
            state["positive"]=topics.Int("Positive")!=0;
            state["names"]=topics.ArrayOf("TopicNames").Skip(1).ToArray();
            state["known"]=topics.ArrayOf("OpinionIcons").Skip(1).OfType<Slot>().Select(l=>l.Read("spriteName")).ToArray();
            state["enabled"]=topics.ArrayOf("TopicIcons").Skip(1).OfType<Slot>().Select(l=>l.Num("alpha")==1f).ToArray();
        } else if(mode=="main"){
            state["enabled"]=social.ArrayOf("Button").Skip(1).OfType<Slot>().Select((l,i)=>i==5||l.Num("alpha")==1f).ToArray();
        }
        if(mode is "study" or "compliment" or "main"){
            string name=mode=="main"?"Button":mode=="study"?"ShowOffButton":"ComplimentButton";
            state["names"]=SchoolData.GetProperty("choices").GetProperty(name);
        }
        if(mode=="reaction"){
            int target=wheel.Int("Victim");
            var victim=(Slot)manager.ArrayOf("Students")[target]!;
            state["target"]=victim.Read("Name");
            state["targetRep"]=manager.ArrayOf("StudentReps")[target];
        }
        key="";
        return JsonSerializer.Serialize(state);
    }
}
public static partial class BrowserPlayer{
    [JSInvokable]public static string Converse(int id,string command)=>live!.Converse(id,command);
}
