using System.Numerics;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        readonly Slot photograph=new();
        bool tookPhoto;
        void BeginYanvania()
        {
            var perLine=player.data.GetProperty("panels").GetProperty(player.scene).GetProperty("voices");
            root["NewBlood"]=null;
            var textbox=Item("YanvaniaTextBoxScript");
            textbox["NewLabel"]=textbox["NewLabelScript"]=textbox["NewTypewriter"]=null;
            var clips=textbox.ArrayOf("Voices");
            for(int i=0;i<clips.Length;i++)
                if(clips[i] is Slot clip)clip["length"]=perLine[i].GetSingle();
            foreach(var obj in behaviours)
                if(obj.Type is "YanvaniaCandlestickScript" or "YanvaniaJarScript")
                    effects.Add(obj.Value.Child("gameObject"));
            mainCamera=Item("YanvaniaCameraScript").Child("gameObject").Child("Camera");
        }
        void FixedYanvania()
        {
            if(player.scale<=0)return;
            foreach(var name in new[]{"YanvaniaYanmontScript","YanvaniaCameraScript"}){
                var owner=Item(name);
                if(Enabled(owner))Call(name,"FixedUpdate",owner);
            }
        }
        void SpawnYanvania(Slot go,int firstAnimation)
        {
            if(go.Read("UILabel") is Slot label){
                label["fontSize"]=label.Read("mFontSize");label["trueTypeFont"]=label.Read("mTrueTypeFont");
                label["width"]=label.Read("mWidth");label["height"]=label.Read("mHeight");
                label["depth"]=label.Read("mDepth");label["color"]=label.Read("mColor");
                widgets.Add((label,-label.Int("componentId")));
                var writer=new Behaviour("TypewriterEffect",go.Child("TypewriterEffect"));
                behaviours.Add(writer);Lifecycle(writer,"OnEnable");
                return;
            }
            LinkClones(firstAnimation);
            if(animations.Count==firstAnimation&&Descendants(go.Child("transform")).Any(t=>t.Child("gameObject").ContainsKey("Renderer"))){
                effects.Add(go);
            }
        }
        void CheckYanvania()
        {
            if(player.scale<=0)return;
            SampleJoints();
            StepBodies();
            StepWhip();
            var next=new HashSet<(Slot,Slot)>();
            var hero=root.Child("MyController");
            var actors=behaviours.Where(b=>b.Type.StartsWith("Yanvania")&&Enabled(b.Value)&&
                Method(b.Type,"OnTriggerEnter",1)!=null).ToArray();
            var hearts=boxes.Where(b=>root.Int("Attacking")==1&&b.Child("gameObject").Int("layer")==19&&Enabled(b))
                .Select(Volume.Of).Where(v=>v.Half.LengthSquared()>.00001f).ToList();
            if(Enabled(hero))hearts.Add(Volume.Of(hero));
            foreach(var actor in actors){
                var go=actor.Value.Child("gameObject");
                if(go.Read("Collider") is not Slot collider||!Enabled(collider))continue;
                var volume=Volume.Of(collider);
                foreach(var other in hearts){
                    if(!volume.Intersects(other)||other.Part==collider||!Enabled(collider))continue;
                    if(!next.Add((collider,other.Part))||overlapping.Contains((collider,other.Part)))continue;
                    Call(actor.Type,"OnTriggerEnter",actor.Value,other.Part);
                }
            }
            overlapping.Clear();overlapping.UnionWith(next);
        }
        bool Ground(Vector3 start,float max,out Vector3 normal,out Vector3 point,out Slot? hit)
        {
            float best=float.NegativeInfinity;
            hit=null;normal=Vector3.UnitY;point=start;
            foreach(var wall in obstacles){
                if(!Enabled(wall.Part)||start.X<wall.Low.X||start.X>wall.High.X||
                    start.Z<wall.Low.Z||start.Z>wall.High.Z)continue;
                var n=Vector3.Transform(Vector3.UnitY,Orientation(wall.Part.Child("transform")));
                if(n.Y<=.02f)continue;
                var top=Vector3.Transform(V(wall.Part.Child("center"))+Vector3.UnitY*wall.Part.Child("size").Num("y")*.5f,
                    Matrix(wall.Part.Child("transform")));
                float y=top.Y-((start.X-top.X)*n.X+(start.Z-top.Z)*n.Z)/n.Y;
                if(y>start.Y+.0002f||start.Y-y>max||y<=best)continue;
                best=y;normal=n;hit=wall.Part;point=new Vector3(start.X,y,start.Z);
            }
            return hit!=null;
        }
        object? YanvaniaCall(string id,Slot? self,object?[] args)
        {
            var a=args.ElementAtOrDefault(0);
            var b=args.ElementAtOrDefault(1);
            switch(id){
                case "GameObject.Find" when a is "YanmontChan":return root.Child("gameObject");
                case "GameObject.Find" when a is "YandereChan":return null;
                case "Renderer.get_isVisible":return I(Enabled(self!));
                case "Material.SetTextureOffset":self!["uv"]=b;return null;
                case "Vector3.op_UnaryNegation":return Point(-V((Slot)a!));
                case "Vector3.Angle":{
                    var u=V((Slot)a!);var v=V((Slot)b!);
                    float length=u.Length()*v.Length();
                    return length<1e-8f?0f:MathF.Acos(Math.Clamp(Vector3.Dot(u,v)/length,-1f,1f))/Deg;
                }
                case "Physics.Raycast" when args.ElementAtOrDefault(2) is Slot info:{
                    float range=Convert.ToSingle(args.ElementAtOrDefault(3)??float.MaxValue);
                    bool found=Ground(V((Slot)a!),range,out var n,out var p,out var target);
                    info["normal"]=Point(n);info["point"]=Point(p);info["collider"]=target;
                    return I(found);
                }
                case "Color.op_Equality":case "Color.op_Inequality":{
                    var c=RGBA((Slot)a!);var d=RGBA((Slot)b!);
                    return I(c.SequenceEqual(d)==(id=="Color.op_Equality"));
                }
                case "Object.Instantiate" when a is Slot effect&&!prefabs.ContainsKey(effect):
                    return player.SpawnDisplay(effect,b as Slot,args.ElementAtOrDefault(2) as Slot);
                case "Mathf.Max" when a is int left&&b is int right:return Math.Max(left,right);
                // Destroying the previous line also invalidates its UILabel.
                // The next voice waits for the portrait to finish rotating.
                case "Object.op_Implicit":return I(!Missing(a));
                case "Object.op_Equality":case "Object.op_Inequality":
                    return I((a==b||Missing(a)&&Missing(b))==(id=="Object.op_Equality"));
                case "UILabel.get_processedText":return self!.Read("text");
                case "UILabel.get_supportEncoding":return 0;
                case "RealTime.get_time":return time;
                case "BetterList`1.Clear":self!["size"]=0;return null;
                case "EventDelegate.Execute" when a is object?[] {Length:0}:return 0;
                case "AudioClip.get_length":return self!.Num("length");
                case "AudioClipPlayer.Play2D":return null;
                case "ScreenCapture.CaptureScreenshot":tookPhoto=true;return null;
                case "WWW..ctor":self!["texture"]=photograph;return null;
                case "WWW.get_texture":return photograph;
            }
            return unbound;
        }
        void YanvaniaView(Slot state)
        {
            var hero=Matrix(root.Child("transform")).Translation;
            state["x"]=hero.X;state["y"]=hero.Y;state["canMove"]=root.Int("CanMove");
            state["health"]=root.Num("Health");state["experience"]=root.Num("EXP");state["rank"]=root.Int("Level");
            state["pose"]=root.Child("MyAnimation").Read("clip");state["ground"]=root.Int("grounded");
            state["attack"]=root.Int("Attacking");state["dangle"]=root.Int("Dangling");
            state["zombies"]=behaviours.Count(b=>b.Type=="YanvaniaZombieScript");
            var tip=Matrix((Slot)root.ArrayOf("WhipChain")[^1]!).Translation;
            state["tip"]=tip.X;state["lift"]=tip.Y;
            state["witch"]=Item("YanvaniaWitchScript").Num("HP");
            state["boss"]=Item("YanvaniaDraculaScript").Num("Health");
            state["line"]=Item("YanvaniaTextBoxScript").Int("LineID");
            state["clouds"]=Item("ScrollingTexture").Num("Offset");
            state["photo"]=tookPhoto;state["black"]=Live(root.Child("BlackBG"));
            state["menu"]=Item("YanvaniaTryAgainScript").Int("Selected");
            state["finished"]=!Live(mainCamera!.Child("gameObject"));
        }
    }
}
