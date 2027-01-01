using System.Numerics;
sealed partial class Player
{
    public void TestArcadeFlags(string[] args){
        if(args.Contains("1989"))Run("GameGlobals","set_Eighties",null,1);
        if(args.Contains("easy"))Run("GameGlobals","set_EasyMode",null,1);
    }
    public void TestFlight(){
        arcade!.TestFlight();
        Console.WriteLine("Next "+requested);
        if(requested!="MiyukiThanksScene"&&requested!="HomeScene")throw new InvalidOperationException("Flight failed");
    }
    sealed partial class ArcadeRuntime
    {
        public void TestFlight(){
            // Choose legal directions and shoot using the same input path as the
            // browser. No writes to the controller's health, score or wave index.
            var hero=Item("MGPMMiyukiScript");
            var last=new Dictionary<Slot,Vector2>();
            int steps=0;
            int frames=hero.Int("Eighties")!=0?2:4;
            while(player.requested==""&&steps<60*355){
                var objects=new Dictionary<Slot,Vector2>();
                var target=new List<(Vector2 p,Vector2 v,int type,int hp,int layer)>();
                foreach(var obj in behaviours){
                    if(obj.Type is not ("MGPMEnemyScript" or "MGPMProjectileScript" or "MGPMPickUpScript"))continue;
                    var go=obj.Value.Child("gameObject");
                    int layer=go.Int("layer");
                    if(layer==8)continue;
                    var point=go.Child("transform").Child("localPosition");
                    var p=new Vector2(point.Num("x"),point.Num("y"));
                    var v=last.TryGetValue(go,out var before)?(p-before)*60/frames:Vector2.Zero;
                    objects[go]=p;
                    target.Add((p,v,obj.Value.Int("Pattern"),obj.Value.Int("Health"),layer));
                }
                last=objects;
                var place=new Vector2(hero.Num("PositionX"),hero.Num("PositionY"));
                float danger=hero.Num("Invincibility");
                float Score(int dx,int dy){
                    var move=new Vector2(dx,dy)*250f;
                    var end=Vector2.Clamp(place+move*frames/60f,new(-110,-224),new(108,224));
                    float score=-Math.Abs(end.Y+130f)*.035f-Math.Abs(end.X)*.004f;
                    var pickup=0f;var shoot=0f;
                    foreach(var (start,v,pattern,hp,layer) in target){
                        if(hp>0&&start.Y>place.Y){
                            float aimTime=Math.Clamp((start.Y-end.Y-40)/(535-v.Y),0,.85f);
                            float offset=Math.Abs(start.X+v.X*aimTime-end.X);
                            if(pattern is 11 or 6)offset=Math.Max(0,offset-16);
                            float desire=(pattern is 11 or 6?50:10)+Math.Min(7,Math.Abs(start.Y-end.Y-300)*.015f);
                            shoot=Math.Max(shoot,desire/(1+offset/20));
                        }
                        if(layer==15&&start.Y>place.Y-25){
                            float dist=Math.Abs(start.Y-place.Y)*.4f+Math.Abs(start.X-end.X);
                            pickup=Math.Max(pickup,(hero.Int("MagicLevel")<3?100:40)/(1+dist/30));
                        }
                        else if(layer==9&&danger<.5f){
                            for(int i=1;i<=6;i++){
                                float t=i*frames/60f;
                                var future=Vector2.Clamp(place+move*t,new(-110,-224),new(108,224));
                                var diff=Vector2.Abs(start+v*t-future);
                                float dxlimit=hp>0?(pattern is 11 or 6 or 9?34:20):16;
                                float dylimit=hp>0?(pattern is 11 or 6 or 9?46:31):27;
                                if(t>danger&&diff.X<dxlimit&&diff.Y<dylimit)score-=800f/(i*i);
                                else if(diff.X<dxlimit+6&&diff.Y<dylimit+6)score-=30f/(i*i);
                            }
                        }
                    }
                    return score+pickup+shoot;
                }
                string buttons="A";
                float best=float.MinValue;
                foreach(int dx in new[]{0,1,-1})foreach(int dy in new[]{0,1,-1}){
                    float score=Score(dx,dy);
                    if(score<=best)continue;
                    best=score;
                    var (h,v)=hero.Int("Eighties")==0?(dx,dy):(dy,-dx);
                    buttons="A"+(h>0?",Right":h<0?",Left":"")+(v>0?",Up":v<0?",Down":"");
                }
                for(int i=0;i<frames&&player.requested=="";i++){Frame(buttons);steps++;}
                if(steps%(60*5)==0||root.Int("GameOver")!=0){
                    Console.WriteLine("{0} hp{1} magic{2} stars{3} score{4} boss{5} obj{6}",steps/60,hero.Int("Health"),hero.Int("MagicLevel"),hero.Num("Magic"),root.Int("Score"),target.FirstOrDefault(x=>x.type==11).hp,objects.Count);
                    if(root.Int("GameOver")!=0)break;
                }
            }
        }
    }
}
