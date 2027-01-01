using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        void PhoneContacts()
        {
            var heart=Phone.Child("Heart");
            var sphere=heart.Child("SphereCollider");
            var center=Matrix(heart.Child("transform")).Translation+V(sphere.Child("center"));
            float radius=sphere.Num("radius");
            foreach(var wall in boxes){
                if(!wall.ContainsKey("size"))continue;
                var matrix=Matrix(wall.Child("transform"));
                if(!Matrix4x4.Decompose(matrix,out var scale,out var rotation,out var position))continue;
                var point=Vector3.Transform(center-position,Quaternion.Inverse(rotation))-V(wall.Child("center"))*scale;
                var half=V(wall.Child("size"))*Vector3.Abs(scale)*.5f;
                if(Vector3.DistanceSquared(point,Vector3.Clamp(point,-half,half))>radius*radius)continue;
                Call("RetroHeartScript","OnTriggerEnter",heart.Child("RetroHeartScript"),wall);
                break;
            }
        }
        string RetroFrame(string buttons,int frames)
        {
            var clock=player.schoolClock;
            var phone=Phone;
            if(clock.Int("TimeSkip")==0)throw new InvalidOperationException("Retro requires an active time skip");
            // After the time picker closes, ClockScript checks the pause menu's
            // offscreen position before it enables the handheld.
            root.Child("PauseScreen").Child("transform").Child("localPosition")["x"]=1351f;
            for(int i=0;i<frames&&clock.Int("TimeSkip")!=0&&!player.dayEnded;i++){
                player.fuel=700000;
                if(held.Count>0)Input("");
                Input(i==0?buttons:"");
                bool open=phone.Int("Show")!=0;
                float elapsed=player.delta*player.scale;
                Call("ClockScript","Update",clock);
                if(clock.Int("TimeSkip")!=0)root["CanMove"]=0;
                player.FacilityTick();
                residentElapsed+=elapsed;
                if(residentElapsed>=.5f||clock.Int("TimeSkip")==0){
                    if(player.nav!=null)
                        foreach(var resident in player.order)
                            player.TickResident(resident,residentElapsed,clock.Num("HourTime"));
                    residentElapsed=0;
                }
                if(!open&&phone.Int("Show")!=0)
                    phone.Child("transform")["localPosition"]=Vec(0,-1155,0);
                if(phone.Int("Show")==0)continue;
                Call("RetroMinigameScript","Update",phone);
                if(phone.Int("GameOver")==0&&phone.Child("MinigameCamera").Int("active")!=0)PhoneContacts();
            }
            bool done=clock.Int("TimeSkip")==0||player.dayEnded;
            if(done){
                player.scale=1;
                root["CanMove"]=1;root["CanMoveTimer"]=0f;
                if(player.nav!=null)player.Advance(0);
            }
            static float[] Position2(Slot go){
                var t=go.Child("transform").Child("localPosition");return [t.Num("x"),t.Num("y")];
            }
            return JsonSerializer.Serialize(new{
                active=!done,ended=player.dayEnded,minute=clock.Num("PresentTime"),
                current=clock.Child("TimeLabel").Read("text")??clock.Read("TimeText"),
                show=phone.Int("Show")!=0,slide=phone.Child("transform").Child("localPosition").Num("y"),
                vintage=player.manager.Int("Eighties")!=0,
                camera=phone.Child("MinigameCamera").Int("active")!=0,
                over=phone.Int("GameOver")!=0,score=phone.Child("ScoreLabel").Read("text"),
                heart=Position2(phone.Child("Heart")),pipes=phone.ArrayOf("PipeSet").OfType<Slot>().Select(Position2)
            });
        }
    }
}
