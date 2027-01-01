sealed partial class Player
{
    // Don't advance a newly entered conversation in an unrelated menu's
    // fade batch. Other users of the same levels keep normal timing.
    bool VoicedStory => script is ("PhoneScript" or "IntroScript" or "EightiesCutsceneScript"
        or "KokonaTutorialIntroScript" or "WalkToSchoolManagerScript" or "VisualNovelScript"
        or "LifeNoteScript" or "FunCutsceneScript" or "SundayRivalCutsceneScript"
        or "LivingRoomCutsceneScript" or "NextRivalCutsceneScript" or "BusStopScript"
        or "CourtroomScript" or "EightiesEndCutsceneScript" or "PostCreditsScript"
        or "TrueEndingScript" or "GenocideEndingScript" or "GenericAnimationSequenceController")
        && data.TryGetProperty("dialogue",out var voices) && voices.TryGetProperty(scene,out _);

    // The two cinematics below advance a long audio cursor and contain
    // separate voice takes for the same subtitles. Follow the scene clock
    // exactly, including jumps, without starting the composite recording.
    void StoryLine(Slot clock,Slot? take,float offset,bool paused=false)
    {
        var source=root.Child("storyVoice");
        if(clock.Int("isPlaying")==0||clock.Read("clip") is Slot live&&live.Int("recording")!=0||
           take==null||take.Int("recording")==0||offset<0||offset>=take.Num("length")){
            if(source.Int("isPlaying")!=0){
                source["isPlaying"]=0;
                StopSpokenSource(source);
            }
            return;
        }
        bool changed=source.Read("clip")!=take||source.Int("isPlaying")==0;
        source["clip"]=take;
        source["time"]=offset;
        source["pitch"]=paused?0:clock.ContainsKey("pitch")?clock.Num("pitch"):1f;
        source["volume"]=clock.ContainsKey("volume")?clock.Num("volume"):1f;
        source["isPlaying"]=1;
        if(changed)PlaySpokenSource(source);
    }

    // The camera animation, not a subtitle, enables the kitchen speech
    // object at frame 1260. This FixedFrameAnimation is sampled manually.
    void KitchenVoice()
    {
        var clock=root.Child("Cutscene");
        var source=Node(0,3782);
        if(source.Read("clip") is not Slot clip||clip.Int("recording")==0)return;
        float time=clock.Num("elapsedTime")-1260f/clock.Num("targetFrameRate");
        if(time<0||time>=clip.Num("length")||clock.Int("isPlaying")==0){
            if(source.Int("isPlaying")!=0){
                source["isPlaying"]=0;
                StopSpokenSource(source);
            }
            return;
        }
        source["time"]=time;
        if(source.Int("isPlaying")!=0)return;
        Run("AudioHandler_AmaiEndOfTheWeek","LDOTW_Amai_AyanoStartTalk",root.Child("AudioHandler"));
        source["isPlaying"]=1;
        PlaySpokenSource(source);
    }

    void EndingVoice()
    {
        var clock=root.Child("MyAudio");
        int n=root.Int("Phase");
        // The last take is played directly by TrueEndingScript.
        if(n is >=1 and <=15)
            StoryLine(clock,root.ArrayOf("Clip")[n] as Slot,
                clock.Num("time")-Convert.ToSingle(root.ArrayOf("Times")[n-1]),root.Int("Pause")!=0);
        else StoryLine(clock,null,0);
    }

    // Splitting one utterance into several on-screen captions must not
    // restart its recording. These are the first caption indices for each
    // of SpeechText[0..8] on the supplied courtyard timeline.
    static readonly int[] courtyardCaptions=[1,4,5,6,7,8,10,11,12];
    void CourtyardVoice()
    {
        var audio=root.Child("audioSource");
        if(root.Int("currentSequenceIndex")==0&&root.ArrayOf("subtitleSequences")[0] is Slot sheet){
            var lines=sheet.ArrayOf("subtitles");
            var speech=items["GenocideEndingScript"].ArrayOf("SpeechClip");
            float fps=root.Num("cutsceneFPS"),now=root.Num("sequenceTimer");
            for(int i=courtyardCaptions.Length-1;i>=0;i--){
                if(lines[courtyardCaptions[i]] is not Slot cue)continue;
                float start=cue.Num("frame")/fps;
                if(now<start)continue;
                StoryLine(audio,speech[i] as Slot,now-start);
                return;
            }
        }
        StoryLine(audio,null,0);
    }
}
