using Microsoft.JSInterop;
using System.Text.Json;

sealed partial class Player
{
    const string LossFall="f02_heartBrokenFall_00", LossLoop="f02_heartBrokenLoop_00";
    Slot lossPanel=>items["HeartbrokenScript"];
    public bool SchoolLost=>scene=="SchoolScene"&&lossPanel.Int("browserOpen")!=0;

    // The school camera, the end-of-day results and the confession all
    // address this same panel. Start the component only once on activation.
    public void TriggerSchoolLoss(string cause){
        if(scene!="SchoolScene"||SchoolLost)return;
        var saved=(fuel,delta,key);
        try{
            fuel=1000000;delta=1f/30;key="";
            var heart=lossPanel;
            var cursor=heart.Child("Cursor");
            var shoulder=heart.Child("ShoulderCamera");
            var student=manager.ArrayOf("Students")[1] as Slot;
            if(student!=null)root.Child("Senpai")["StudentScript"]=student;
            bool noticed=cause is "SenpaiNoticed" or "Weapon" or "Stalking" or "Insanity" or "Murder" or "Blood" or "Violence";
            if(noticed&&student!=null&&cause!="SenpaiNoticed")
                student["GameOverCause"]=DialogueConstant("GameOverType",cause);
            root["Noticed"]=I(noticed);
            if(cause=="Apprehended")root["Lost"]=1;
            if(cause is "Comatose" or "Headmaster")root["Attacked"]=1;
            if(cause=="Headmaster")heart["Headmaster"]=1;
            if(cause=="Expelled")heart.Child("Counselor")["Expelled"]=1;
            if(cause=="Arrested")heart["Arrested"]=1;
            if(cause=="Confessed")heart["Confessed"]=1;
            if(cause=="Exposed")heart["Exposed"]=1;
            if(cause=="ChallengeFailed")heart["ChallengeFailed"]=1;
            if(cause is "Dead" or "Deceased")heart["Dead"]=1;
            if(cause=="Caught")heart["Caught"]=1;
            heart["Noticed"]=I(cause is not ("Confessed" or "EndOfDay" or "Exposed" or "Dead" or "Deceased"));
            if(cause=="EndOfDay")heart["Arrested"]=1;
            var animation=root.Child("CharacterAnimation");
            foreach(var clip in data.GetProperty("schoolLoss").GetProperty("clips").EnumerateObject()){
                var motion=animation.Child(clip.Name);
                motion["length"]=clip.Value.GetSingle();
                motion["time"]=0f;
            }
            var camera=heart.Child("transform").Child("parent");
            var go=shoulder.Child("HeartbrokenCamera");
            go["transform"]=camera;
            camera["gameObject"]=go;
            camera["transform"]=camera;
            camera["position"]=Vec(0,0,0);
            if(heart.Int("Noticed")!=0&&student!=null)Run("ShoulderCameraScript","GameOver",shoulder);
            go["active"]=1;
            PrepareSnap(cursor);
            Run("HeartbrokenScript","Start",heart);
            Run("HeartbrokenCursorScript","Start",cursor);
            heart["browserOpen"]=1;
        }finally{(fuel,delta,key)=saved;}
    }

    string LossFrame(){
        var heart=lossPanel;
        var cursor=heart.Child("Cursor");
        var animation=root.Child("CharacterAnimation");
        var clip=animation.Read("clip") as string;
        var shoulder=heart.Child("ShoulderCamera");
        return JsonSerializer.Serialize(new{
            loss=true,snap=SnapView(),lens=data.GetProperty("schoolLoss"),phase=heart.Int("Phase"),id=heart.Int("LetterID"),
            selected=cursor.Int("Selected"),count=cursor.Int("Options"),
            ready=cursor.Child("MyLabel").Child("color").Num("a")>=1&&cursor.Int("FadeOut")==0,
            fade=cursor.Int("FadeOut")!=0,show=heart.Int("Noticed")!=0,
            background=heart.Child("Background").Child("color").Num("a"),
            eye=Coords(shoulder.Child("NoticedPOV").Child("localPosition")),
            focus=Coords(shoulder.Child("NoticedFocus").Child("localPosition")),
            clip,time=animation.Child(clip??"").Num("time")
        });
    }

    public string SchoolLoss(string button,int frames){
        if(button.StartsWith("Open/",StringComparison.Ordinal)){
            TriggerSchoolLoss(button[5..]);
            button="";
        }
        if(!SchoolLost)return "null";
        var heart=lossPanel;
        var cursor=heart.Child("Cursor");
        if(button=="ResumeFailed"){
            preferences["LoadingSave"]=0;
            cursor["FadeOut"]=0;
            cursor.Child("Darkness").Child("color")["a"]=0f;
            return LossFrame();
        }
        delta=1f/30;if(!snapPrepared)scale=1;
        var animation=root.Child("CharacterAnimation");
        for(int i=0;!snapLive&&i<Math.Clamp(frames,0,30)&&requested=="";i++){
            fuel=500000;
            if(animation.Read("clip") is string name&&name is LossFall or LossLoop){
                var clip=animation.Child(name);
                clip["time"]=clip.Num("time")+delta*(name==LossLoop?clip.Num("speed"):1);
            }
            Control(cursor,i==0?button:"");
            Run("HeartbrokenScript","Update",heart);
            try{snapFrame=snapPrepared;StepSnapCursor(cursor);}finally{snapFrame=false;}
        }
        Control(cursor,"");
        if(requested=="")return LossFrame();
        if(requested=="LoadingScene"&&cursor.Int("Selected")==3){
            requested="";
            return JsonSerializer.Serialize(new{resume=preferences.Int("SaveSlot")});
        }
        ResetSnap();
        if(requested=="LoadingScene"){
            Load(requested);
            for(int i=0;i<15&&requested=="";i++)Run(script,"Update",root);
        }
        return SettleTransition();
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolLoss(string button,int frames)=>live!.SchoolLoss(button,frames);
}
