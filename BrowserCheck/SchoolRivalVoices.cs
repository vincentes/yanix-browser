sealed partial class Player
{
    // The event instructions create a short-lived prefab with both an
    // AudioSourceScript and an AudioSource component. Keep the real source
    // cursor so SyncAnimToAudio reads exactly the time sent to the browser.
    Slot NewRivalAudio(Slot position){
        var owner=SoundObject(Values(Pos(position)));
        var script=owner.Child("AudioSourceScript");
        script["gameObject"]=owner;
        script["transform"]=owner.Child("transform");
        return owner;
    }

    void StartRivalLine(Slot episode,Slot voice){
        var owner=voice.Child("gameObject");
        var source=voice.Child("MyAudioSource");
        float resume=source.Num("time");
        var spec=data.GetProperty("rival").GetProperty("emitter");
        owner["AudioSource"]=source;
        source["gameObject"]=owner;
        source["episodeSource"]=1;
        source["linePosition"]=owner.Child("transform").Read("position");
        source["speechNear"]=spec.GetProperty("near").GetSingle();
        source["speechFar"]=spec.GetProperty("far").GetSingle();
        voice["MyAudioType"]=spec.GetProperty("kind").GetInt32();
        voice["Pitch"]=spec.GetProperty("pitch").GetSingle();
        Run("AudioSourceScript","Start",voice);
        // The first visit can precede construction of the settings panel and
        // its volume defaults. Keep an explicitly muted profile muted.
        if(!preferences.ContainsKey("Profile_"+I(Run("GameGlobals","get_Profile",null))+"_EffectVolume"))
            source["volume"]=spec.GetProperty("volume").GetSingle();
        if(resume>0)source["time"]=resume;
        episode["VoiceClip"]=owner;
        BindEventVoice(episode,owner,source);
    }

    void TickRivalEpisode(Slot episode,float dt){
        var voice=episode.Read("TimeRespectingAudioSource") as Slot;
        if(voice!=null){
            var source=voice.Child("MyAudioSource");
            if(source.Int("episodeSource")==0)StartRivalLine(episode,voice);
            source["time"]=source.Num("time")+dt;
            if(source.Num("time")>=voice.Child("MyClip").Num("length"))source["isPlaying"]=0;
            Run("AudioSourceScript","Update",voice);
            if(voice.Child("gameObject").Int("destroyed")!=0){
                episode["TimeRespectingAudioSource"]=episode["VoiceClip"]=null;
                voice=null;
            }
        }
        Run("ModernRivalEventScript","Update",episode);
        if(episode.Read("TimeRespectingAudioSource") is Slot next&&next!=voice&&next.Read("MyClip")!=null)
            StartRivalLine(episode,next);
    }
}
