using System.Text.Json;

sealed partial class Player
{
    public void SparTest(string[] args)
    {
        int tier=5;
        for(int i=1;i<=5;i++)if(args.Contains("tier"+i))tier=i;
        bool idle=args.Contains("idle"),fail=args.Contains("wrong");
        var combat=manager.Child("CombatMinigame");
        var original=root;
        float start=schoolClock.Num("HourTime");
        var members=manager.ArrayOf("Students").Skip(46).Take(5).Cast<Slot>().ToArray();
        if(tier!=5||args.Contains("attire"))foreach(var actor in members)actor["ClubAttire"]=1;
        var rival=members[5-tier];
        void Send(string input)=>SchoolDialogue(46,input);
        foreach(var input in "Club Select2 A A A A".Split(' '))Send(input);
        void Match(bool play){
            foreach(var input in "Club Select6 A A".Split(' '))Send(input);
            for(int i=1;i<tier;i++)Send("Down");
            Send("A");Send("A");
            if(sparring==null)throw new Exception("Practice did not start");
            int presses=0,minHp=10,frame=0;
            bool won=false,lost=false;
            while(sparring!=null&&frame<3800){
                string key="";
                var buttons=combat.ArrayOf("ButtonPrompts");
                for(int n=1;n<buttons.Length;n++){
                    var button=(Slot)buttons[n]!;
                    if(button.Int("enabled")==0||button.Num("alpha")<=0)continue;
                    string label=(string)button["spriteName"]!;
                    key=label switch {"E_Key"=>"A","Q_Key"=>"B","F_Key"=>"X","R_Key"=>"Y",_=>throw new Exception(label)};
                }
                if(frame<180||!play)key="";
                else if(key!=""){
                    if(fail&&presses==1)key=key=="A"?"B":"A";
                    presses++;
                }
                string data=SchoolSparring(key,6);
                var report=JsonSerializer.Deserialize<JsonElement>(data);
                frame+=6;
                minHp=Math.Min(minHp,root.Int("Health"));
                int path=combat.Int("Path");
                won|=path==4;lost|=path==6;
                if(path!=0){
                    if(combat.Read("Delinquent")!=rival||rival.Int("Threatened")!=0&&path>1)throw new Exception("Unexpected partner");
                    string suffix=((char)('A'+path-1)).ToString();
                    var motion=rival.Child("CharacterAnimation");
                    if(!(motion.Read("clip") as string??"").EndsWith("Combat"+suffix))throw new Exception("Detached animation "+motion.Read("clip")+" at "+frame);
                    var camera=report.GetProperty("camera");
                    if(Math.Abs(camera[0].GetSingle()-12)>5||Math.Abs(camera[2].GetSingle()-26)>5)
                        throw new Exception("Camera left the practice area");
                }
                if(args.Contains("trace")&&(frame%60==0||key!=""))
                    Console.WriteLine($"fight {frame} {key} path {path} {rival.Child("CharacterAnimation").Read("clip")} hp {root.Int("Health")}");
            }
            Console.WriteLine($"End {frame} frames vs {rival.Read("Name")} tier {tier}, {presses} inputs, {minHp} minimum health, win={won}, defeat={lost}");
            if(frame>=3800||won!=play||lost==play||play&&practice.Int("DefeatedSho")==0||root!=original||
               root.Int("Health")!=10||root.Int("CanMove")==0||practice.Int("FadeOut")!=0||practice.Int("FadeIn")!=0||
               combat.Int("Practice")!=0||combat.Read("Delinquent")!=null||scale!=1||schoolClock.Num("HourTime")!=start||
               members.Any(actor=>actor.Int("Routine")==0||actor.Int("Fighting")!=0||actor.Int("Distracted")!=0))
                throw new Exception("Practice did not restore the school controllers");
        }
        Match(!idle);
        if(args.Contains("replay"))Match(true);
        Clock(2);Move(12.45f,4,26,-MathF.PI/2,0,1,false,.03f);
    }
}
