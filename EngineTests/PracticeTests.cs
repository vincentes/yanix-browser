using System.Numerics;

sealed partial class Player
{
    public void PracticeTest(string sceneName,string[] args)
    {
        for(int difficulty=1;difficulty<=5;difficulty++)
            if(args.Contains("tier"+difficulty)||difficulty==1&&args.Contains("first"))
                Run("GameGlobals","set_BeatEmUpDifficulty",null,difficulty);
        Load("SchoolScene");
        var original=root;
        var clock=items["ClockScript"];
        Load(sceneName);
        bool play=!args.Contains("idle");
        if(sceneName=="RhythmMinigameScene"){
            arcade!.PerformPractice(play);
            Console.WriteLine("Won "+root.Int("Won")+" health "+root.Num("Health")+" bonus "+preferences.Num("TempReputation"));
            if((play&&root.Num("Health")<=100)||!play&&root.Int("GameOver")==0)
                throw new InvalidOperationException("Rhythm input did not produce the expected result");
        }
        if(sceneName=="BeatEmUpScene"){
            arcade!.PerformFight(play);
            bool won=Truth(Run("GameGlobals","get_BeatEmUpSuccess",null));
            Console.WriteLine("Won "+won+" enemies "+root.Int("Enemies")+" health "+root.Num("Health")+" phase "+Run("GameGlobals","get_YakuzaPhase",null));
            if(play!=won||play&&args.Contains("1989")&&I(Run("GameGlobals","get_YakuzaPhase",null))!=1)
                throw new InvalidOperationException("Unexpected fight result");
        }
        if(requested!="SchoolScene")throw new InvalidOperationException("Practice never returned");
        SettleTransition();
        if(scene!="SchoolScene"||root!=original||items["ClockScript"]!=clock)
            throw new InvalidOperationException("Campus state was lost");
        Console.WriteLine("Resumed "+scene+" at "+clock.Num("HourTime"));
    }
    sealed partial class ArcadeRuntime
    {
        public void PerformFight(bool play){
            // Observe the same targets as the on-screen ring. Steering, combos
            // and cutscene skips are all button presses from the virtual pad.
            int n=2;
            for(int step=0;step<60*240&&player.requested=="";step+=n){
                string keys="";
                if(root.Int("Cutscene")!=0)keys="A";
                else if(play&&root.Int("Victory")==0&&root.Read("Enemy") is Slot foe){
                    var pos=Matrix(root.Child("transform")).Translation;
                    var d=Matrix(foe.Child("transform")).Translation-pos;
                    bool threat=false;
                    foreach(var actor in behaviours){
                        if(actor.Type!="BeatEmUpEnemyScript")continue;
                        var e=actor.Value;
                        if(e.Int("Defeated")!=0||e.Int("ArcSpecial")==0&&e.Int("StraightSpecial")==0)continue;
                        var distance=(Matrix(e.Child("transform")).Translation-pos).Length();
                        var clip=e.Child("MyAnimation");
                        var motion=clip.Child(clip.Read("clip") as string??"");
                        float phase=motion.Num("time")/Math.Max(.001f,motion.Num("length"));
                        if(e.Int("StraightSpecial")!=0&&phase>.32f&&phase<.8f&&distance<4)threat=true;
                        if(e.Int("ArcSpecial")!=0&&Equals(clip.Read("clip"),e.Read("ArcSpecialAnimB"))&&
                           phase>.28f&&phase<.45f&&distance<2.25f)threat=true;
                    }
                    if(threat&&root.Int("Super")==0&&root.Int("Rolling")==0)keys="A";
                    else if(d.Length()>1.09f&&root.Int("Attacking")==0){
                        var forward=Vector3.Transform(Vector3.UnitZ,Orientation(mainCamera!.Child("transform")));
                        forward.Y=0;forward=Vector3.Normalize(forward);
                        float x=Vector3.Dot(d,Vector3.Cross(Vector3.UnitY,forward))/d.Length();
                        float y=Vector3.Dot(d,forward)/d.Length();
                        keys=(x<-.38f?"Left,":x>.38f?"Right,":"")+(y<-.38f?"Down":y>.38f?"Up":"");
                    }else if(root.Num("SuperMeter")>=100&&root.Int("Attacking")==0)keys="B";
                    else keys="X";
                }
                for(int j=0;j<n&&player.requested=="";j++)Frame(j==0||keys.Length!=1?keys:"");
                if(step%600==0)Console.WriteLine("time "+(int)time+" health "+root.Int("Health")+" enemies "+root.Int("Enemies"));
            }
        }
        public void PerformPractice(bool play){
            // Follow the symbols after the original controller has spawned them.
            for(int step=0;step<60*360&&player.requested=="";step++){
                string key="";
                if(play&&step%2==0)
                    foreach(var obj in behaviours)
                        if(obj.Type=="MusicNoteScript"&&obj.Value.Int("ID")==root.Int("CurrentNote")&&
                            obj.Value.Child("transform").Child("localPosition").Num("x")<-.46f){
                            key=Key(obj.Value.Read("Direction"));
                            break;
                        }
                Frame(key);
            }
        }
    }
}
