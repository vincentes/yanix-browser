sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        readonly HashSet<Slot> speaking=[];
        static string ArcadeChannel(Slot source)=>"arcade-"+source.Int("componentId");

        bool StartLine(Slot source){
            // The title switches the same source from an opening voice line
            // to its background track. Only indexed recordings are dialogue.
            if(source.Read("clip") is not Slot clip||clip.Int("recording")==0){
                EndLine(source);
                return false;
            }
            float gain=source.ContainsKey("volume")?source.Num("volume"):1;
            if(gain>0){
                player.Speak(clip,ArcadeChannel(source),gain:gain,pitch:source.Num("pitch"));
                speaking.Add(source);
            }else EndLine(source);
            source["time"]=0f;
            source["isPlaying"]=1;
            player.playing.Add(source);
            return true;
        }

        void EndLine(Slot source){
            if(!speaking.Remove(source))return;
            player.Silence(ArcadeChannel(source));
            source["time"]=0f;
            source["isPlaying"]=0;
        }

        void CheckLines(){
            // A skipped final line can yield directly to gameplay.
            if(speaking.Count==0)return;
            if(level==14){
                var textbox=Item("YanvaniaTextBoxScript");
                if(textbox.Int("Display")==0||textbox.Int("Leave")!=0)
                    EndLine(textbox.Child("gameObject").Child("AudioSource"));
            }
            if(level==41&&(root.Int("Cutscene")==0||root.Int("CutsceneID")>=root.ArrayOf("DialogueClips").Length))
                EndLine(root.Child("Dialogue"));
        }

        public void EndDialogue(){
            foreach(var source in speaking)player.Silence(ArcadeChannel(source));
            speaking.Clear();
        }
    }
}
