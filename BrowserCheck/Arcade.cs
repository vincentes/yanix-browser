using Microsoft.JSInterop;
using Mono.Cecil;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    ArcadeRuntime? arcade;
    Action? resumeCampus;
    partial void ResumePractice(string completedScene);

    // Additive games temporarily own the display. Their scripts share PlayerPrefs
    // and global state with school, but Unity object IDs belong to separate scenes.
    static Action PreserveScene<T>(ICollection<T> current)
    {
        var saved=current.ToArray();
        return ()=>{current.Clear();foreach(var v in saved)current.Add(v);};
    }

    bool LoadArcade(string name)
    {
        if(arcade!=null){
            arcade.EndDialogue();
            arcade=null;scale=1;horizontal=vertical=0;
            if(resumeCampus!=null&&name=="SchoolScene"){
                var resume=resumeCampus;resumeCampus=null;resume();
                return true;
            }
        }
        if(!data.TryGetProperty("arcades",out var list)||!list.TryGetProperty(name,out var meta))return false;
        if(scene=="SchoolScene"&&name is "BeatEmUpScene" or "RhythmMinigameScene"){
            Action[] restore=[PreserveScene(pointers),PreserveScene(items),PreserveScene(started),
                PreserveScene(guiTree),PreserveScene(guiResources),PreserveScene(images),
                PreserveScene(playing),PreserveScene(dates),PreserveScene(creditRows)];
            var originalRoot=root;
            var originalScript=script;
            resumeCampus=()=>{
                foreach(var action in restore)action();
                scene="SchoolScene";route.Add(scene);script=originalScript;root=originalRoot;
                requested="";delta=1f/30;fuel=1500000;
                ResumePractice(name);
            };
        }
        arcade=new ArcadeRuntime(this,meta);
        return false;
    }

    public string PlayArcade(string held,int frames)
    {
        if(arcade==null)throw new InvalidOperationException(scene);
        for(int i=0;i<Math.Clamp(frames,1,180)&&requested=="";i++)arcade.Frame(held);
        return SettleTransition();
    }

    sealed partial class ArcadeRuntime
    {
        readonly Player player;
        readonly JsonElement metadata;
        readonly int level,library;
        readonly Dictionary<Slot,JsonElement> prefabs=[];
        readonly List<Behaviour> behaviours=[];
        readonly List<Slot> quads=[],boxes=[],prompts=[];
        readonly List<(Slot Component,long Id)> widgets=[];
        readonly Dictionary<(string,string,int),MethodDefinition?> methods=[];
        readonly Dictionary<string,Slot> resources=[];
        readonly HashSet<Slot> started=[];
        HashSet<string> held=[],previous=[];
        float time;
        string physicalInput="";
        Slot root=>player.root;
        Slot Item(string name)=>player.items[name];
        Slot Local(long id)=>player.Node(0,id);
        public string EntryPoint=>metadata.GetProperty("root").GetString()!;
        record Behaviour(string Type,Slot Value);
        public ArcadeRuntime(Player owner,JsonElement info)
        {
            player=owner;metadata=info;
            level=info.GetProperty("level").GetInt32();
            library=info.GetProperty("source").GetInt32();
        }

        MethodDefinition? Method(string cls,string name,int n=0)
        {
            if(!methods.TryGetValue((cls,name,n),out var method)){
                for(var type=player.module.GetType(cls);type!=null;type=type.BaseType as TypeDefinition){
                    method=type.Methods.FirstOrDefault(m=>m.Name==name&&m.Parameters.Count==n);
                    if(method!=null||level!=62||name==".ctor")break;
                }
                methods[(cls,name,n)]=method;
            }
            return method;
        }
        object? Call(string cls,string name,Slot? target,params object?[] args)
        {
            var method=Method(cls,name,args.Length)??throw new MissingMethodException(cls,name);
            return player.Execute(method,target,args);
        }
        void Lifecycle(Behaviour obj,string method)
        {
            if(Method(obj.Type,method) is {} code)player.Execute(code,obj.Value,[]);
        }
        static bool Live(Slot go)
        {
            if(go.Int("active")==0||go.Int("destroyed")!=0)return false;
            for(var parent=go.Child("transform").Read("parent") as Slot;parent!=null;parent=parent.Read("parent") as Slot){
                var g=parent.Child("gameObject");
                if(g.Int("active")==0||g.Int("destroyed")!=0)return false;
            }
            return true;
        }
        static bool Enabled(Slot component)=>component.Int("enabled")!=0&&Live(component.Child("gameObject"));
        void Start(Behaviour obj)
        {
            if(!Enabled(obj.Value)||!started.Add(obj.Value))return;
            Lifecycle(obj,"Start");
            if(obj.Type=="RPG_Camera"&&obj.Value.Num("sensitivity")==0)obj.Value["sensitivity"]=1f;
        }
        public void Begin()
        {
            player.fuel=1500000;player.delta=1f/60;player.scale=1;
            player.horizontal=player.vertical=0;
            foreach(var (key,value) in player.guiResources)resources[value]=key;
            if(metadata.TryGetProperty("maps",out var textures))
                foreach(var image in textures.EnumerateArray())player.Decode(image);
            foreach(var def in metadata.GetProperty("prefabs").EnumerateObject())
                prefabs[player.Node(library,long.Parse(def.Name))]=def.Value;
            LoadNodes(metadata.GetProperty("nodes"),false);
            if(level is 14 or 41 or 62)LinkStage();
            if(level==14)BeginYanvania();
            if(level==62)BeginHns();
            if(level==41){
                // The practice model has one outfit shared by all school styles.
                foreach(string field in new[]{"Uniforms","UniformTextures"}){
                    var choices=root.ArrayOf(field);
                    if(choices.Length==2&&choices[0]==choices[1])
                        root[field]=Enumerable.Repeat(choices[1],8).ToArray();
                }
                var camera=Item("RPG_Camera");
                camera["mouseYMin"]=-89.5f;camera["mouseYMax"]=89.5f;
                camera.Child("InputDevice")["Type"]=2;
                player.statics.Child("RPG_Animation")["instance"]=null;
            }
            foreach(var swap in prompts){
                if(swap.Read("KeyboardName") is ""&&swap.Read("KeyboardLetter") is "")
                    swap.Child("MySprite")["spriteName"]=swap.Read("GamepadName");
                else Call("PromptSwapScript","UpdateSpriteType",swap,2);
            }
            foreach(var node in player.data.GetProperty("panels").GetProperty(player.scene).GetProperty("nodes").EnumerateArray())
                foreach(var widget in node.GetProperty("widgets").EnumerateArray())
                    if(widget.TryGetProperty("uv",out var uv))
                        Local(widget.GetProperty("id").GetInt64())["uvRect"]=new Slot{
                            {"position",Vec(uv[0].GetSingle(),uv[1].GetSingle(),0)},{"size",Vec(uv[2].GetSingle(),uv[3].GetSingle(),0)}};
            foreach(var row in player.guiTree)
                foreach(var pair in row.Widgets)widgets.Add((pair.Value,pair.Id));
            if(player.data.GetProperty("media").TryGetProperty(player.scene,out var cues)){
                foreach(var source in cues.GetProperty("sources").EnumerateObject()){
                    var audio=Local(long.Parse(source.Name));var a=source.Value;
                    audio["clip"]=player.Node(a[0].GetInt32(),a[1].GetInt64());
                    audio["loop"]=I(a[2].GetBoolean());
                    audio["pitch"]=a[4].GetSingle();
                    if(a[3].GetBoolean()){audio["isPlaying"]=1;player.playing.Add(audio);}
                }
            }
            behaviours.Sort((a,b)=>(a.Value==root?0:1).CompareTo(b.Value==root?0:1));
            foreach(var obj in behaviours.ToArray())if(Live(obj.Value.Child("gameObject")))Lifecycle(obj,"Awake");
            foreach(var obj in behaviours.ToArray())if(Enabled(obj.Value))Lifecycle(obj,"OnEnable");
            foreach(var obj in behaviours.ToArray())Start(obj);
            if(level is 14 or 41 or 62)ReadObstacles();
        }
        void Input(string buttons)
        {
            mouseX=mouseY=wheel=0;
            int pointer=buttons.IndexOf('@');
            if(pointer>=0){
                var axes=buttons[(pointer+1)..].Split('|');
                mouseX=float.Parse(axes[0],System.Globalization.CultureInfo.InvariantCulture);
                mouseY=float.Parse(axes[1],System.Globalization.CultureInfo.InvariantCulture);
                wheel=float.Parse(axes[2],System.Globalization.CultureInfo.InvariantCulture);
                buttons=buttons[..pointer];
            }
            previous=held;
            if(buttons!=physicalInput){
                held=new(buttons.Split(',',StringSplitOptions.RemoveEmptyEntries));
                physicalInput=buttons;
            }
            player.key=held.FirstOrDefault(b=>!previous.Contains(b))??"";
            player.horizontal=I(held.Contains("Right"))-I(held.Contains("Left"));
            player.vertical=I(held.Contains("Up"))-I(held.Contains("Down"));
            if(player.items.TryGetValue("InputManagerScript",out var input)){
                foreach(var direction in new[]{"Up","Down","Left","Right"}){
                    bool pressed=held.Contains(direction);
                    input["Tapped"+direction]=I(pressed&&!previous.Contains(direction));
                    input["DPad"+direction]=input["Stick"+direction]=I(pressed);
                }
            }
        }
        static string Key(object? obj)=>obj switch {
            27=>"Escape",13=>"Enter",32=>"Space", 273=>"Up",274=>"Down",275=>"Right",276=>"Left",
            304=>"LB",303=>"RB",101=>"A",113=>"B",int n when n>=97&&n<=122=>((char)n).ToString(),
            "left"=>"Left","right"=>"Right","up"=>"Up","down"=>"Down","return"=>"Enter",
            "space"=>"Space","escape"=>"Escape",_=>obj?.ToString()??""
        };
        int Pressed(string method,object? value)
        {
            var name=Key(value);
            if(name=="VaniaAttack")name="z";
            if(name=="VaniaJump")name="x";
            bool down=held.Contains(name),old=previous.Contains(name);
            return I(method.EndsWith("Down")?down&&!old:method.EndsWith("Up")?!down&&old:down);
        }
        public void Frame(string buttons)
        {
            player.delta=1f/60;player.fuel=2000000;
            Input(buttons);
            time+=player.delta*player.scale;
            player.StoryTime();
            AdvanceRoutines();
            if(level is 14 or 41 or 62)AdvanceMotion();
            if(level==14)FixedYanvania();
            if(level==62)BeforeHns();
            int n=behaviours.Count;
            for(int i=0;i<n&&player.requested=="";i++){
                var obj=behaviours[i];
                if(!Enabled(obj.Value))continue;
                Start(obj);
                Lifecycle(obj,"Update");
            }
            if(level==62)for(int i=0;i<animations.Count;i++)UpdateAnimator(animations[i],player.scale*player.delta);
            if(emitters.Count!=0)StepParticles();
            if(level==21&&player.scale>.01f)MiyukiCollisions();
            if(level==14)CheckYanvania();
            if(level==41&&player.scale>.001f&&root.Int("Victory")==0)CheckFightTriggers();
            for(int i=0;i<n&&player.requested=="";i++){
                var obj=behaviours[i];
                if(Enabled(obj.Value))Lifecycle(obj,"LateUpdate");
            }
            if(level==62)AfterHns();
            CheckLines();
            bool Removed(Slot s){
                var go=s.Child("gameObject");
                if(go.Int("destroyed")!=0||s.Int("destroyed")!=0)return true;
                if(level!=14&&level!=62)return false;
                for(var p=go.Child("transform").Read("parent") as Slot;p!=null;p=p.Read("parent") as Slot)
                    if(p.Child("gameObject").Int("destroyed")!=0)return true;
                return false;
            }
            behaviours.RemoveAll(b=>{
                if(!Removed(b.Value))return false;
                started.Remove(b.Value);return true;
            });
            quads.RemoveAll(Removed);
            boxes.RemoveAll(Removed);
            if(emitters.Count!=0)emitters.RemoveAll(Removed);
            if(level is 14 or 62){
                animations.RemoveAll(a=>{if(!Removed(a))return false;wardrobe.Remove(a);return true;});
                bodies.RemoveAll(Removed);capsules.RemoveAll(Removed);characters.RemoveAll(Removed);effects.RemoveAll(Removed);
                widgets.RemoveAll(w=>Removed(w.Component));
            }
        }
        readonly List<Slot> routines=[];
        bool Resume(Slot obj){
            if(!Truth(player.Execute((MethodDefinition)obj["iterator"]!,obj,[])))return false;
            var wait=obj.Read("<>2__current") as Slot;
            obj["resumeAt"]=time+(wait?.Num("delay")??0);
            return true;
        }
        void StartRoutine(Slot obj){if(Resume(obj))routines.Add(obj);}
        void AdvanceRoutines(){
            if(routines.Count==0)return;
            foreach(var obj in routines.ToArray()){
                if(level==12&&!Dancing){routines.Clear();break;}
                if(obj.Num("resumeAt")<=time&&!Resume(obj))routines.Remove(obj);
            }
        }
        public object? Bind(string id,MethodReference fn,object? target,object?[] args)
        {
            var a=args.ElementAtOrDefault(0);
            var b=args.ElementAtOrDefault(1);
            var self=target as Slot;
            if(level==12){
                if(player.schoolVents==this&&id=="Object.Instantiate"&&a==ventilation.Read("StinkBombCloud")&&b is Slot room)
                    return player.CreateCloud(metadata.GetProperty("cloud").GetInt32(),room);
                var cabinet=player.guidance==this?GuidanceCall(id,fn,self,args):
                    player.bench==this?BenchCall(id,fn,self,args):
                    player.water==this||player.portableRadio==this?WaterCall(id,fn,self,args):
                    player.cake==this?CakeCall(id,fn,self,args):
                    player.pocket==this?PocketCall(id,fn,self,args):
                    player.sparring==this||player.roofAlarm==this||player.handset==this?SparCall(id,fn,self,args):
                    player.augmented==this?AugmentedCall(id,fn,self,args):CabinetCall(id,fn,target,args);
                if(cabinet!=unbound)return cabinet;
            }
            if(level==62){
                var hackAndSlash=HnsBind(id,fn,target,args);
                if(hackAndSlash!=unbound)return hackAndSlash;
            }
            if(level is 14 or 41 or 62){
                if(id.StartsWith("ParticleSystem.")&&self!=null){
                    var particle=ParticleCall(id,self,args);
                    if(particle!=unbound)return particle;
                }
                var motion=MotionCall(id,fn,self,args);
                if(motion!=unbound)return motion;
            }
            if(level==14){
                if(id=="String.Substring"&&target is string text&&args.Length==2)
                    return text.Substring(I(a),I(b));
                var castle=YanvaniaCall(id,self,args);
                if(castle!=unbound)return castle;
            }
            if(fn.Name==".ctor"&&self!=null&&fn.DeclaringType is TypeDefinition nested&&nested.IsNested&&
                nested.Methods.FirstOrDefault(m=>m.Name=="MoveNext") is {} iterator)self["iterator"]=iterator;
            switch(id){
                case "MonoBehaviour.StartCoroutine" when a is Slot routine&&routine.ContainsKey("iterator"):
                    StartRoutine(routine);return routine;
                case "MonoBehaviour.StopCoroutine" when a is Slot routine:routines.Remove(routine);return null;
                case "WaitForSeconds..ctor":self!["delay"]=a;return null;
                case "InputQuery.get_IsUsingKeyboardMouse":return 1;
                case "Audio.Play" when fn.DeclaringType.Namespace=="HNS":return null;
                case "Vector2.op_Multiply":return a is Slot v?ScaleVec(v,Convert.ToSingle(b)):ScaleVec((Slot)b!,Convert.ToSingle(a));
                case "Vector2.op_Addition":return Sum((Slot)a!,(Slot)b!);
                case "Rect..ctor":self!["position"]=a;self["size"]=b;return null;
                case "Input.GetButton":case "Input.GetButtonDown":case "Input.GetButtonUp":
                case "Input.GetKey":case "Input.GetKeyDown":case "Input.GetKeyUp":return Pressed(id,a);
                case "Input.GetJoystickNames":return Array.Empty<object?>();
                case "Object.FindObjectOfType" when fn is GenericInstanceMethod find:
                    return player.items.GetValueOrDefault(find.GenericArguments[0].Name);
                case "Input.get_anyKey":return I(held.Count!=0);
                case "Input.get_anyKeyDown":return I(player.key!="");
                case "Input.GetAxis":case "Input.GetAxisRaw":
                    return a switch {
                        "Mouse X"=>mouseX,"Mouse Y"=>mouseY,"Mouse ScrollWheel"=>wheel,
                        "Horizontal" or "DpadX" or "VaniaHorizontal"=>player.horizontal,
                        "Vertical" or "DpadY" or "VaniaVertical"=>player.vertical,_=>0f
                    };
                case "SceneManager.GetActiveScene":return new Slot{{"name",player.scene}};
                case "Scene.GetRootGameObjects":return Array.Empty<object?>();
                case "SceneManager.UnloadSceneAsync":player.requested="SchoolScene";return new Slot();
                case "Screen.get_width":return 1280;
                case "Screen.get_height":return 720;
                case "Time.get_time":return time;
                case "Behaviour.get_isActiveAndEnabled":return I(Enabled(self!));
                case "GameObject.get_activeInHierarchy":return I(Live(self!));
                case "GameObject.GetComponent":case "Component.GetComponent":{
                    var go=self!.Read("gameObject") as Slot??self;
                    var name=fn is GenericInstanceMethod gi?gi.GenericArguments[0].Name:(a as TypeReference)?.Name;
                    return name==null?null:go.Read(name);
                }
                case "Object.Instantiate" when level==13&&a==root.Read("ButtonEffect"):
                    return player.SpawnDisplay((Slot)a!,b as Slot,args[2] as Slot);
                case "Object.Instantiate" when a is Slot prefab&&prefabs.TryGetValue(prefab,out var description):{
                    int firstAnim=animations.Count,firstBehaviour=behaviours.Count;
                    var go=LoadNodes(description,true);
                    if(level==41&&go.Read("BeatEmUpHitboxScript")==null)effects.Add(go);
                    if(b is Slot pos)go.Child("transform")["localPosition"]=pos;
                    if(args.ElementAtOrDefault(2) is Slot rotation)go.Child("transform")["localRotation"]=rotation;
                    if(level==14)SpawnYanvania(go,firstAnim);
                    if(level==62)SpawnHns(go,firstBehaviour,firstAnim);
                    return go;
                }
                case "Material.GetColor":return self!.Read((string)a!)??new Slot();
                case "Material.SetColor":self![(string)a!]=b;return null;
                case "AudioSource.PlayClipAtPoint":case "AudioSource.PlayOneShot":return null;
                case "GameObject.SetActive" when level==13&&self?.Read("AudioSource") is Slot voice&&voice.Int("playOnAwake")!=0:
                    if(self.Int("active")==0&&Truth(a)&&voice.Int("enabled")!=0)StartLine(voice);
                    else if(!Truth(a))EndLine(voice);
                    return unbound;
                case "AudioSource.Stop" when self!=null&&speaking.Contains(self):
                    EndLine(self);return null;
                case "AudioSource.Play":
                    if(level is 13 or 14 or 20 or 21 or 22 or 41&&self!=null&&StartLine(self))return null;
                    if(self!.Read("clip") is not Slot clip||clip.Num("length")<=0){self["isPlaying"]=0;return null;}
                    return unbound;
            }
            if(id.StartsWith("Transform.")||id.StartsWith("Quaternion."))
                return TransformCall(id,self!,args);
            return unbound;
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable]public static string PlayArcade(string keys,int frames)=>live!.PlayArcade(keys,frames);
}
