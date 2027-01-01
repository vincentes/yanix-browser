using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        readonly HashSet<Slot> contacts=[];

        readonly record struct Bounds2D(Slot Obj,Vector2 Center,Vector2 Half)
        {
            public bool Overlaps(Bounds2D other){
                var distance=Vector2.Abs(Center-other.Center);
                return distance.X<=Half.X+other.Half.X&&distance.Y<=Half.Y+other.Half.Y;
            }
            public static Bounds2D From(Slot collider)
            {
                var m=Matrix(collider.Child("transform"));
                var center=Vector3.Transform(V(collider.Child("center")),m);
                var size=V(collider.Child("size"))*.5f;
                var dx=Math.Abs(m.M11)*size.X+Math.Abs(m.M21)*size.Y+Math.Abs(m.M31)*size.Z;
                var dy=Math.Abs(m.M12)*size.X+Math.Abs(m.M22)*size.Y+Math.Abs(m.M32)*size.Z;
                return new(collider.Child("gameObject"),new(center.X,center.Y),new(dx,dy));
            }
        }
        void MiyukiCollisions()
        {
            var miyuki=Item("MGPMMiyukiScript");
            if(!Enabled(miyuki)||miyuki.Int("Gameplay")==0)return;
            var hero=Bounds2D.From(miyuki.Child("gameObject").Child("BoxCollider"));
            var touching=new HashSet<Slot>();
            var shots=new List<Bounds2D>();
            var enemies=new List<Bounds2D>();
            foreach(var target in boxes.Where(Enabled).ToArray()){
                var hit=Bounds2D.From(target);var go=hit.Obj;
                int layer=go.Int("layer");
                if(layer==8)shots.Add(hit);
                if(layer==9&&go.ContainsKey("MGPMEnemyScript"))enemies.Add(hit);
                if(layer is 9 or 15&&hero.Overlaps(hit)){
                    touching.Add(go);
                    if(!contacts.Contains(go)&&Enabled(miyuki))
                        Call("MGPMMiyukiScript","OnCollisionEnter",miyuki,new Slot{{"gameObject",go}});
                }
            }
            contacts.Clear();contacts.UnionWith(touching);
            foreach(var shot in shots)foreach(var enemy in enemies){
                if(!shot.Overlaps(enemy))continue;
                var obj=enemy.Obj.Child("MGPMEnemyScript");
                if(obj.Int("Health")<=0)continue;
                Call("MGPMEnemyScript","OnCollisionEnter",obj,new Slot{{"gameObject",shot.Obj}});
                break;
            }
        }

        string? Asset(object? value)=>value==photograph?"victory":value is Slot asset?player.guiResources.GetValueOrDefault(asset):null;
        static float[] Pose(Slot t,bool relative=false){
            var m=Matrix(t);
            if(relative)for(Slot? p=t;p!=null;p=p.Read("parent") as Slot)
                if(p.ContainsKey("Camera")&&Matrix4x4.Invert(Matrix(p),out var inv)){m*=inv;break;}
            return [m.M41,m.M42,m.M43,m.M11,m.M12,m.M21,m.M22];
        }
        object[] DrawQuads()
        {
            List<object> output=[];
            foreach(var renderer in quads){
                if(!Enabled(renderer))continue;
                var mat=renderer.Child("material");
                var color=mat.Child("color");
                if(color.Num("a")<=0)continue;
                var go=renderer.Child("gameObject");
                output.Add(new object?[]{go.Read("name"),Asset(mat.Read("mainTexture")),Pose(renderer.Child("transform")),
                    RGBA(color),mat.Read("_EmissionColor") is Slot flash?flash.Num("a"):0,renderer.Int("queue")});
            }
            return output.ToArray();
        }
        object[] DrawWidgets()
        {
            List<object> output=[];
            foreach(var (obj,id) in widgets){
                if(!Enabled(obj)||obj.Int("width")==0||obj.Int("height")==0)continue;
                var t=obj.Child("transform");
                float alpha=obj.Child("color").Num("a");int depth=0;
                for(Slot? p=t;p!=null;p=p.Read("parent") as Slot){
                    if(p.Read("UIPanel") is not Slot panel)continue;
                    alpha*=panel.Num("alpha");
                    if(depth==0)depth=panel.Int("depth");
                }
                if(alpha<=0)continue;
                output.Add(new {
                    id,p=Pose(t,true),alpha,order=depth*10000+obj.Int("depth"),w=obj.Int("width"),h=obj.Int("height"),
                    c=RGBA(obj.Child("color")),text=obj.Read("text") as string,texture=Asset(obj.Read("mainTexture")),
                    sprite=obj.Read("spriteName") as string,size=obj.Int("fontSize"),fill=obj.Num("fillAmount"),
                    font=Asset(obj.Read("trueTypeFont")),uv=obj.Read("uvRect") is Slot uv?new[]{
                        uv.Child("position").Num("x"),uv.Child("position").Num("y"),uv.Child("size").Num("x"),uv.Child("size").Num("y")}:null
                });
            }
            return output.ToArray();
        }
        public Slot View()
        {
            var result=new Slot{
                {"level",level},{"ortho",metadata.GetProperty("ortho")},{"fov",metadata.GetProperty("fov")},{"clock",time},{"pause",player.scale<.01f},{"tiles",DrawQuads()},{"ui",DrawWidgets()}
            };
            if(level is 14 or 41 or 62)StageView(result);
            if(level==14)YanvaniaView(result);
            if(level==62)HnsView(result);
            if(level==41){
                var p=V(root.Child("transform").Child("localPosition"));
                result["x"]=p.X;result["z"]=p.Z;
                result["health"]=root.Num("Health");result["super"]=root.Num("SuperMeter");
                result["enemies"]=root.Int("Enemies");result["enemy"]=(root.Read("Enemy") as Slot)?.Num("Health");
                result["intro"]=root.Int("Intro");result["victory"]=root.Int("Victory");
                result["defeated"]=root.Int("Defeated");result["cutscene"]=root.Int("Cutscene");
                result["pose"]=root.Child("MyAnimation").Read("clip");
            }
            if(level==23){
                result["health"]=root.Num("Health");result["progress"]=root.Int("Note");
                result["lost"]=root.Int("GameOver");result["timer"]=root.Num("Timer");
                result["finished"]=root.Int("Won");result["crowd"]=root.Int("Excitement");
            }
            if(level==13){
                result["menu"]=root.Int("Selected");result["window"]=root.Int("FadeButtons");
                result["buttons"]=root.Child("Buttons").Num("alpha");result["fade"]=root.Child("Darkness").Num("alpha");
            }
            if(level==61){
                result["menu"]=root.Int("selection");result["window"]=root.Int("State");
            }
            if(level==20){
                result["menu"]=root.Int("ID");result["window"]=root.Int("WindowDisplaying");
                result["difficulty"]=Live(root.Child("DifficultySelect"));
                result["hard"]=root.Int("HardMode");
            }
            if(level==21){
                var hero=Item("MGPMMiyukiScript");
                result["score"]=root.Int("Score");result["health"]=hero.Int("Health");
                result["x"]=hero.Num("PositionX");result["y"]=hero.Num("PositionY");
                result["power"]=hero.Int("MagicLevel");result["magic"]=hero.Num("Magic");
                result["intro"]=root.Int("Intro");result["over"]=root.Int("GameOver");result["clear"]=root.Int("StageClear");
                result["enemies"]=behaviours.Count(b=>b.Type=="MGPMEnemyScript");
                result["shots"]=behaviours.Count(b=>b.Type=="MGPMProjectileScript"&&b.Value.Child("gameObject").Int("layer")==8);
                if(root.Int("Eighties")!=0){
                    result["points"]=root.Child("ScoreLabel").Read("text");
                    result["font"]=Asset(root.Child("ScoreLabel").Read("font"));
                }
            }
            return result;
        }
    }
}
