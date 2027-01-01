sealed partial class Player
{
    const int DealerId=20875;
    Slot dealer=>items["YakuzaMenuScript"];
    Slot dealerSequence=>items["AnimationSequenceController"];
    float dealerTime;
    bool DealerClosing=>browsing==DealerId&&!DealerPlaying&&dealer.Int("Show")==0;
    bool DealerPlaying=>browsing==DealerId&&dealer.Int("Cutscene")!=0;

    void BindDealer(){
        dealerTime=0;
        if(!Night||!Truth(Run("GameGlobals","get_Eighties",null)))return;
        bool custom=Truth(Run("GameGlobals","get_CustomMode",null));
        if(!custom&&I(Run("GameGlobals","get_YakuzaPhase",null))<=0)return;
        if(custom)Run("JsonScript","Start",dealer.Child("JSON"));
        var go=dealer.Child("m_GameObject");
        dealer["gameObject"]=go;
        dealer["transform"]=go.Read("transform");
        storyCamera=dealerSequence.Child("mainCamera").Child("transform");
        dealerSequence["currentSequenceIndex"]=-1;
        Run("YakuzaMenuScript","Start",dealer);
        if(go.Int("active")==0)return;
        Run("YakuzaMenuScript","Update",dealer);
        var stop=dealer.Child("Yakuza");
        shops[DealerId]=new Prop(DealerId,"YakuzaMenuScript","Yakuza",stop.Int("storyId"),stop.Child("gameObject"));
    }

    void DealerFrame(string button){
        dealerTime+=delta*scale;
        Control(dealer,button);
        if(DealerPlaying){
            Run("AnimationSequenceController","Update",dealerSequence);
            Control(dealer,"");
        }
        bool speaking=DealerPlaying;
        Run("YakuzaMenuScript","Update",dealer);
        if(speaking||DealerPlaying)DealerVoice();
        // The shipped reset entry for the hair has no target.
        if(!speaking&&DealerPlaying)Node(0,5593)["visible"]=1;
        Run("PromptBarScript","Update",dealer.Child("PromptBar"));
        Control(dealer,"");
        if(DealerClosing&&dealer.Num("Alpha")==0)browsing=0;
    }

    // Each camera sheet splits DialogueText into smaller subtitle frames.
    // Pair the first frame of each utterance with its individual voice take.
    static readonly (int First, int[] Frames)[] dealerCaptions=[
        (1,[1,3,5,6,10,12,15]), (8,[1,2]), (10,[1,2]), (12,[1,3,4,6]),
        (16,[1,2,3,4,5,6,8,9]), (24,[1,2,5,7]), (28,[1,2,3,4,5]), (33,[1,2,3,4,5,6,7,11])
    ];

    void DealerVoice(){
        var clock=dealerSequence.Child("audioSource");
        int index=dealerSequence.Int("currentSequenceIndex");
        if(DealerPlaying&&index>=0&&index<dealerCaptions.Length&&
           dealerSequence.ArrayOf("subtitleSequences")[index] is Slot sheet){
            var captions=sheet.ArrayOf("subtitles");
            var (first,frames)=dealerCaptions[index];
            float now=dealerSequence.Num("sequenceTimer");
            for(int i=frames.Length-1;i>=0;i--){
                if(captions[frames[i]] is not Slot cue)continue;
                float start=cue.Num("frame")/30f;
                if(now<start)continue;
                StoryLine(clock,dealer.ArrayOf("DialogueClip")[first+i] as Slot,now-start);
                return;
            }
        }
        StoryLine(clock,null,0);
    }

    void DealerInput(string command){
        bool open=command is "Open" or "Enter";
        if(open&&browsing==0)browsing=DealerId;
        if(browsing!=DealerId)return;
        StoryTime();
        DealerFrame(open?"A":DealerClosing?"":command);
    }

    void DealerView(Slot state){
        state["streetStory"]=DealerPlaying?"Conversation":"Services";
        state["menu"]=dealer.Int("Menu");
        state["closing"]=DealerClosing;
        state["timer"]=dealerTime;
        state["itemConfirm"]=dealer.Child("ItemConfirmationWindow").Int("active")!=0;
        state["selected"]=dealer.Int("Selected");
        state["itemSelected"]=dealer.Int("ItemSelected");
        state["targetSelected"]=dealer.Int("TargetSelected");
        state["confirm"]=dealer.Child("ConfirmationWindow").Int("active")!=0;
        state["ransom"]=dealer.Child("RansomConfirmationWindow").Int("active")!=0;
        state["result"]=dealer.Child("ResultWindow").Int("active")!=0;
        state["alpha"]=dealer.Num("Alpha");
        if(!DealerPlaying)return;
        state["motion"]=dealerSequence.Num("sequenceTimer");
        state["sequenceId"]=dealerSequence.Int("currentSequenceIndex");
        state["line"]=dealerSequence.Child("Subtitle").Read("text");
        state["visible"]=new[]{9814,7105,5738,7870,5593,5669}.ToDictionary(id=>id,id=>Node(0,id).Read("visible")??1);
    }
}
