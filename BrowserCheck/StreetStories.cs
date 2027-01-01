using Microsoft.JSInterop;
using System.Text.Json;

sealed partial class Player
{
    Slot barber=>items["CreepyCutsceneScript"];
    bool VisitingBarber=>market.Int("TransitionToCreepyCutscene")!=0;
    bool BarberDialogue=>market.Child("CreepyCutscene").Int("active")!=0;

    void BindStreetStories(){
        var go=barber.Child("m_GameObject");
        barber["gameObject"]=go;
        go["active"]=0;
        var writer=barber.Child("Typewriter");
        writer["mLabel"]=barber.Child("Label");
        writer["mFullText"]=barber.ArrayOf("Lines")[0];
        writer["mCurrentOffset"]=0;
        writer["charsPerSecond"]=data.GetProperty("panels").GetProperty(scene).GetProperty("barberRate").GetInt32();
        barber.Child("Jukebox")["AudioSource"]=market.Read("Jukebox");
    }

    void BarberFrame(string button){
        Control(market,button);
        Run("StreetShopInterfaceScript","Update",market);
        if(!BarberDialogue)return;
        var writer=barber.Child("Typewriter");
        var line=barber.Int("ID");
        Run("CreepyCutsceneScript","Update",barber);
        if(!BarberDialogue)return;
        if(line!=barber.Int("ID"))writing=0;
        string text=writer.Read("mFullText") as string??"";
        writing+=delta*writer.Int("charsPerSecond");
        int count=Math.Min(text.Length,writer.Int("mCurrentOffset")+(int)writing);
        writing-=(int)writing;
        writer["mCurrentOffset"]=count;
        barber.Child("Label")["text"]=text[..count];
    }

    void StreetStoryState(Slot state){
        if(browsing==DealerId){DealerView(state);return;}
        if(VisitingBarber){
            state["streetStory"]="Barber";
            state["timer"]=market.Num("TransitionTimer");
            state["dialogue"]=BarberDialogue;
            state["id"]=barber.Int("ID");
            state["line"]=barber.Child("Label").Read("text");
        }else if(market.Int("ShowMaid")!=0)state["streetStory"]="Cafe";
        else if(market.Int("Show")!=0){
            state["streetStory"]="Store";
            state["timer"]=market.Num("Timer");
        }
    }

    public string StreetLayout()=>data.GetProperty("panels").GetProperty("StreetScene").GetRawText();
    public string StreetStory(string button,int frames){
        if(scene!="StreetScene")throw new InvalidOperationException(scene);
        delta=1f/30;
        fuel=2000000;
        for(int i=0;i<Math.Clamp(frames,1,30)&&requested=="";i++){
            StoryTime();
            if(browsing==DealerId)DealerFrame(i==0?button:"");
            else if(VisitingBarber)BarberFrame(i==0?button:"");
            else if(market.Int("Show")!=0||market.Int("ShowMaid")!=0){
                Control(market,"");
                Run("StreetShopInterfaceScript","Update",market);
                Run("PromptBarScript","Update",market.Child("PromptBar"));
            }else break;
        }
        Control(market,"");
        return JsonSerializer.Serialize(Snapshot());
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string StreetLayout()=>live!.StreetLayout();
    [JSInvokable] public static string StreetStory(string button,int frames)=>live!.StreetStory(button,frames);
}
