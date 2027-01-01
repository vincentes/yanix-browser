using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    bool practiceResumed;

    string BeginPractice(){
        if(practice.Int("Club")==DialogueConstant("ClubType","MartialArts"))return BeginSparring();
        delta=1f/30;scale=1;key="";
        for(int n=0;n<40&&practice.Int("FadeOut")!=0&&requested=="";n++)
            Run("PracticeWindowScript","Update",practice);
        if(requested is "BeatEmUpScene" or "RhythmMinigameScene"){
            FinishDialogue();
            return SettleTransition();
        }
        return FinishDialogue();
    }
    partial void ResumePractice(string completedScene){
        if(practice.Int("FadeIn")==0)return;
        delta=1f/30;scale=1;key="";
        for(int n=0;n<72&&practice.Int("FadeIn")!=0;n++){
            fuel=1500000;
            Run("PracticeWindowScript","Update",practice);
        }
        practiceResumed=true;
    }

    public string SchoolReturn(string cameraState){
        if(scene!="SchoolScene"||!practiceResumed)return "null";
        practiceResumed=false;
        var view=JsonSerializer.Deserialize<float[]>(cameraState);
        if(view is not {Length:8}||!view.All(float.IsFinite))throw new ArgumentException("Invalid camera");
        root.Child("transform")["position"]=Vec(view[0],view[1],view[2]);
        return CampusView(view);
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolReturn(string view)=>live!.SchoolReturn(view);
}
