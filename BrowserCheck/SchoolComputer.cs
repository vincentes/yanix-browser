using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    Slot clubTypewriter=>items["TypewriterScript"];
    Slot clubComputer=>items["ComputerGamesScript"];
    Slot gamePrompt=>(Slot)clubComputer.ArrayOf("ComputerGames")[1]!;
    Slot powerIndicator=>root.Child("PowerUp");
    Slot powerPanel=>powerIndicator.Child("transform").Child("parent").Child("gameObject");
    void PrepareClubComputer(){
        var pc=clubComputer;
        foreach(var pair in SchoolData.GetProperty("computers").EnumerateObject()){
            var prompt=PreparePrompt(Node(0,long.Parse(pair.Name)));
            prompt["transform"]=Node(0,pair.Value.GetProperty("point").GetInt64());
            prompt["Yandere"]=root;
            prompt["action"]=pair.Value.GetProperty("text").GetString();
            prompt["range"]=pair.Value.GetProperty("distance").GetSingle();
            prompt["offset"]=pair.Value.GetProperty("offset").GetSingle();
        }
        clubTypewriter.Child("Prompt")["enabled"]=0;
        root.Child("Character")["Animation"]=root.Read("CharacterAnimation");
        powerPanel["active"]=0;
        Run("ComputerGamesScript","Start",pc);
    }
    bool CanUseComputer()=>manager.Int("Eighties")==0&&gamePrompt.Int("enabled")!=0&&clubComputer.Num("Timer")<5&&
        !dayEnded&&root.Int("Chased")==0&&root.Int("Chasers")==0&&root.Int("Club")==DialogueConstant("ClubType","Gaming");

    bool CanWriteArticle()=>manager.Int("Eighties")!=0&&clubTypewriter.Child("Prompt").Int("enabled")!=0&&
        !dayEnded&&root.Int("Club")==DialogueConstant("ClubType","Newspaper");

    string TypewriterInput(string command){
        var machine=clubTypewriter;
        var prompt=machine.Child("Prompt");
        if(command=="Open"){
            if(!CanWriteArticle())return "{\"blocked\":true}";
            ((Slot)prompt.ArrayOf("Circle")[0]!)["fillAmount"]=0f;
        }else if(command is not ("A" or "B" or "X" or "Y")||machine.Child("Window").Int("active")==0)
            return "{\"blocked\":true}";
        fuel=400000;
        key=command=="Open"?"":command;
        Run("TypewriterScript","Update",machine);
        key="";
        bool show=machine.Child("Window").Int("active")!=0;
        return JsonSerializer.Serialize(new{show,done=!show,article=endOfDay.Int("ArticleID")});
    }

    void ComputerFrame(string input,float seconds){
        var pc=clubComputer;
        delta=seconds;
        scale=1;fuel=1500000;
        dx=dz=horizontal=vertical=0;
        Control(pc,input);
        bool moving=pc.Int("Gaming")!=0;
        Run("ComputerGamesScript","Update",pc);
        if(moving){
            var t=root.Child("transform");
            t["position"]=Sum(t.Child("position"),Vec(dx,0,dz));
        }
        dx=dz=0;
    }
    public string SchoolComputer(string command,float seconds){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var pc=clubComputer;
        const float step=1f/30;
        if(command=="Info"){
            bool typewriter=manager.Int("Eighties")!=0;
            var prompt=typewriter?clubTypewriter.Child("Prompt"):gamePrompt;
            string controller=typewriter?"TypewriterScript":"ComputerGamesScript";
            var console=SchoolData.GetProperty("computers").EnumerateObject().Single(c=>c.Value.GetProperty("controller").GetString()==controller).Value;
            return JsonSerializer.Serialize(new{typewriter,at=Location(prompt.Child("transform")),label=prompt.Read("action"),
                matrix=console.GetProperty("matrix"),
                texture=!typewriter&&pc.Num("Timer")>5&&pc.Child("MyTexture").Read("mainTexture") is Slot result?guiResources.GetValueOrDefault(result):null,
                range=prompt.Num("range"),offset=prompt.Num("offset"),enabled=typewriter?CanWriteArticle():CanUseComputer()});
        }
        if(manager.Int("Eighties")!=0)return TypewriterInput(command);
        if(command=="Open"){
            if(!CanUseComputer())return "{\"blocked\":true}";
            ((Slot)gamePrompt.ArrayOf("Circle")[0]!)["fillAmount"]=0f;
            ComputerFrame("",step);
            for(int k=0;k<18&&pc.Int("ShowWindow")!=0;k++)ComputerFrame("",step);
        }else if(command=="Tick"){
            if(pc.Int("Gaming")!=0||powerPanel.Int("active")!=0)
                ComputerFrame("",Math.Clamp(seconds,0,.1f));
        }else if(command is "A" or "B" or "Up" or "Down"){
            if(pc.Int("ShowWindow")==0)return "{\"blocked\":true}";
            ComputerFrame(command,step);
            Control(pc,"");
        }else throw new ArgumentException(command);
        if(command!="Tick")SettlePromptBar();
        bool active=pc.Int("Gaming")!=0,power=powerPanel.Int("active")!=0,show=pc.Int("ShowWindow")!=0;
        return JsonSerializer.Serialize(new{active,power,show,done=!active&&!power&&!show,selected=pc.Int("Subject"),
            description=pc.Child("DescLabel").Read("text"),time=pc.Num("Timer"),
            position=Location(root.Child("transform")),clip=root.Child("CharacterAnimation").Read("clip"),
            texture=pc.Child("MyTexture").Read("mainTexture") is Slot image?guiResources.GetValueOrDefault(image):null});
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolComputer(string command,float seconds)=>live!.SchoolComputer(command,seconds);
}
