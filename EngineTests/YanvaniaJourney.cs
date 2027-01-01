using System.Numerics;
sealed partial class Player
{
    public void JourneyTest(string[] args){
        bool retry=args.Contains("retry"),lose=retry||args.Contains("exit");
        arcade!.Journey(lose,retry,args.Contains("dialogue"));
        Console.WriteLine("Next "+requested);
        if(requested!=(retry?"YanvaniaScene":"YanvaniaTitleScene")||
            Truth(Run("YanvaniaGlobals","get_DraculaDefeated",null))==lose)
            throw new InvalidOperationException("Castle run failed");
    }
    sealed partial class ArcadeRuntime
    {
        public void Journey(bool lose,bool retry,bool listen){
            var witch=Item("YanvaniaWitchScript");
            var boss=Item("YanvaniaDraculaScript");
            var text=Item("YanvaniaTextBoxScript");
            var previous="";
            bool climbing=false;
            int frames=0;
            for(int step=0;step<60*360&&player.requested=="";step++){
                var p=Matrix(root.Child("transform")).Translation;
                string input="";

                bool waiting=Live(text.Child("gameObject"))&&text.Int("Leave")==0;
                bool swing=root.Int("Attacking")!=0;
                if(lose){
                    if(root.Num("Health")<=0){
                        if(root.Num("DeathTimer")>11f)input=retry?"z":"Right,z";
                    }else if(p.X>8f)input="Left";
                }else if(waiting){
                    if(!listen&&text.Num("NewLineTimer")>.65f&&step%20==0)input="z";
                }else if(root.Int("CanMove")!=0&&root.Int("Injured")==0&&root.Int("Cutscene")==0){
                    if(root.Int("Level")<4){
                        if(p.X>44.5f)input="Left";
                        else if(!swing)input="z";
                    }else if(witch.Num("HP")>0){
                        if(p.X>9.25f)input="Left";
                        else if(!swing)input="z";
                    }else if(!climbing&&p.X>-31.2f)input="Left";
                    else{
                        climbing=true;
                        var enemy=Matrix(boss.Child("transform")).Translation;
                        float d=enemy.X-p.X;
                        if(boss.Num("Health")>0&&enemy.Y>0){
                            if(Math.Abs(d)>1.8f)input=d>0?"Right":"Left";
                            else if(!swing)input=d>0?"Right,z":"Left,z";
                        }
                    }
                }
                if(input is "Left" or "Right"&&previous!=input)frames=0;
                if(input is "Left" or "Right"&&frames++==1){Frame("");continue;}
                previous=input;
                Frame(input);
                if(step%(60*5)==0)Console.WriteLine(
                    "t {0:0} x {1:0.0} y {2:0.0} hp {3} lvl {4} xp {5} witch {6} line {7} boss {8} mobs {9}",
                    time,p.X,p.Y,root.Num("Health"),root.Int("Level"),root.Num("EXP"),witch.Num("HP"),text.Int("LineID"),boss.Num("Health"),behaviours.Count);
            }
        }
    }
}
