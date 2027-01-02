using Mono.Cecil;
using System.Numerics;

sealed partial class Player
{
    // Preferences and menu state are tab-local. There is no access to desktop saves or files.
    readonly Slot preferences = new();
    string key = "", requested = "";
    float delta, scale = 1;
    int width = 1280, height = 720, quality;
    bool fullscreen;
    readonly HashSet<string> skipped = [];
    sealed class CallInfo{public string Type="",Name="",Id="",Member="";public int Arity;public bool HasThis,IsVoid,IsToString,Audio,DeleteAll,ObjectOperator,Engine,Setter,Getter;public MethodDefinition? Definition;}
    readonly Dictionary<MethodReference,CallInfo> callCache=new(ReferenceEqualityComparer.Instance as IEqualityComparer<MethodReference>);
    CallInfo DescribeCall(MethodReference fn){
        if(callCache.TryGetValue(fn,out var c))return c;
        string type=fn.DeclaringType.Name,name=fn.Name,id=type+"."+name;
        var def=fn is GenericInstanceMethod gi?gi.ElementMethod as MethodDefinition:fn as MethodDefinition;
        return callCache[fn]=new(){Type=type,Name=name,Id=id,Member=name.Length>4?name[4..]:"",Arity=fn.Parameters.Count,HasThis=fn.HasThis,
            IsVoid=fn.ReturnType.MetadataType==MetadataType.Void,IsToString=name=="ToString",
            Audio=type=="AudioSource",DeleteAll=name=="DeleteAll",ObjectOperator=type=="Object"&&name.StartsWith("op_"),
            Engine=type.StartsWith("UI")||fn.DeclaringType.FullName.StartsWith("UnityEngine.")||type is "Behaviour" or "AIPath" or "AIBase",
            Setter=name.StartsWith("set_"),Getter=name.StartsWith("get_"),Definition=def!=null&&def.Module==module&&def.HasBody?def:null};
    }
    object? Invoke(MethodReference fn, object? obj, object?[] args)
    {
        var call=DescribeCall(fn);
        string type=call.Type,name=call.Name,id=call.Id;
        if(obj is LocalAddress lv) obj=lv.Values[lv.Index];
        if(obj is FieldAddress fv) obj=fv.Target.Read(fv.Key);
        var self = obj as Slot;
        object? a=args.Length>0?args[0]:null,b=args.Length>1?args[1]:null,c=args.Length>2?args[2]:null;
        // Format lazily. Most engine calls never read their first argument as text.
        object? source0=a;string? firstText=null;
        string First()=>firstText??=source0?.ToString()??"";
        if(call.Audio)HearController(name,self,a,b,c);
        if(snapFrame){
            var value=SnapBinding(id,self,a,b,c);
            if(!ReferenceEquals(value,unbound))return value;
        }
        if(id=="StudentManagerScript.AttendClass"&&scene=="SchoolScene"&&nav!=null)AttendClassFromGate();
        if(script=="YandereScript"&&(reacting!=null||id=="StudentScript.CanSeeObject")){
            var observed=ReactionBinding(id,obj,self,a,b);
            if(!ReferenceEquals(observed,unbound))return observed;
        }
        if (call.DeleteAll && type != "Globals" && type.EndsWith("Globals"))
        {
            // The outer initializer still runs the game's default settings and week setup.
            skipped.Add(id); return null;
        }
        if(call.ObjectOperator){
            if(a is Slot left && left.Int("destroyed")!=0)a=null;
            if(b is Slot right && right.Int("destroyed")!=0)b=null;
        }
        if(side){
            var result=SideBinding(id,fn,self,args);
            if(!ReferenceEquals(result,unbound))return result;
        }
        if(arcade!=null){
            var result=arcade.Bind(id,fn,obj,args);
            if(!ReferenceEquals(result,unbound))return result;
        }
        if(scene=="SchoolScene"&&requested is "BeatEmUpScene" or "RhythmMinigameScene"){
            if(id=="SceneManager.GetActiveScene")return new Slot();
            if(id=="Scene.GetRootGameObjects")return Array.Empty<object?>();
        }
        if(scene is "MaidMenuScene" or "MaidGameScene"){
            if(id=="List`1.IndexOf"&&obj is object?[] list)return Array.IndexOf(list,a);
            var result=CafeBinding(id,fn,self,args);
            if(!ReferenceEquals(result,unbound))return result;
        }
        if(script=="GenericAnimationSequenceController"||script=="StreetManagerScript"&&browsing==DealerId&&id!="Int32.Parse"){
            var value=SequenceBinding(id,self,obj,a,b);
            if(!ReferenceEquals(value,unbound))return value;
        }
        switch (id)
        {
            case "AstarPath.Scan" when script=="YandereScript":RefreshStudentRoutes();return null;
            case "AlarmDiscScript.PlayClip" when inHearing&&self!=null&&a is Slot reactionClip&&b is Slot alarmPosition:
                PlayAlarmReaction(self,reactionClip,alarmPosition);return null;
            // The first entry in the installed laugh bank is deliberately empty.
            case "StudentScript.SpawnTimeRespectingAudioSource" when a==null:return null;
            case "StudentScript.SpawnTimeRespectingAudioSource" when self!=null&&a is Slot shout&&shout.Int("recording")>0:
                PlayStudentSound(self,shout,Convert.ToSingle(b),Truth(c));return null;
            case "SubtitleScript.PlayVoice" when script!="YandereScript":skipped.Add(id);return null;
            case "SubtitleScript.PlayClip" when script=="YandereScript":
                // DialogueWheel and witnesses use the original response duration.
                var speech=new Slot();
                speech.Child("AudioSource")["clip"]=a is Slot source&&source.Num("length")>0?source:new Slot{{"length",3f}};
                self!["CurrentClip"]=speech;
                SpeakSubtitle(self,a as Slot,speech);
                return null;
            case "DebugEnablerScript.EnableDebug" when mechConsole!=null&&self==mechConsole.Read("debug"):
                RevealMechaKeys();return null;
            case "Object.Instantiate" when Riding&&a is Slot shell&&(shell==Vehicle.Read("MechaShell")||shell==Vehicle.Read("DestructiveShell")):
                return SpawnMechaRound(shell,(Slot)b!,(Slot)c!);
            case "StudentManagerScript.RemovePoolFromRoutines" when scene=="SchoolScene":
                ClosePool();return null;
            case "StudentScript.get_Alive" when checkingPool:
                signReader=self;return Run("StudentScript","get_Alive",self);
            case "SubtitleScript.UpdateLabel" when checkingPool:
                self!["Speaker"]=signReader;
                Run("SubtitleScript","UpdateLabel",self,args);
                StudentFarewell();return null;
            case "StudentManagerScript.ForgetAboutSunbathing" when checkingPool:
                TurnBackFromPool(I(a));return null;
            case "NotificationManagerScript.DisplayNotification":return ShowNotification(self!,I(a));
            case "JsonData.Deserialize" when First()=="/JSON/CustomTopics.json":
                return Decode(System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(ReadCustom(First())));
            case "JsonConvert.DeserializeObject":return CustomDeserialize(fn,First());
            case "JsonConvert.SerializeObject" when script=="CustomModeScript":return CustomSerialize(a);
            case "File.Exists" or "File.ReadAllText" or "File.ReadAllLines" when script!="EightiesCutsceneScript" && First().StartsWith("/CustomMode/",StringComparison.Ordinal):
                string path=First().Replace("//","/",StringComparison.Ordinal);
                bool presentText=data.GetProperty("customText").TryGetProperty(path,out var text);
                if(id=="File.Exists")return I(presentText);
                if(!presentText)throw new FileNotFoundException("Missing local dialogue "+path);
                if(id=="File.ReadAllText")return text.GetString();
                var rows=new List<string>();
                using(var reader=new System.IO.StringReader(text.GetString()!)){
                    while(reader.ReadLine() is string line)rows.Add(line);
                }
                return rows.ToArray();
            case "File.ReadAllText" when CustomPath(First()):return ReadCustom(First());
            case "File.WriteAllText" when script=="CustomModeScript"&&CustomPath(First()):
                WriteCustom(First(),(string)b!);return null;
            case "Char.ToString":return ((char)I(obj)).ToString();
            case "Object.FindObjectOfType" when scene=="SchoolScene"&&fn is GenericInstanceMethod find:
                return items.GetValueOrDefault(find.GenericArguments[0].Name);
            case "JsonData.Deserialize": return ReadRoster(First());
            case "TFUtils.LoadString": return ((Slot)a!).Read((string)b!)?.ToString()??"";
            case "TFUtils.LoadInt": return int.TryParse(((Slot)a!).Read((string)b!)?.ToString(),out var num)?num:0;
            case "TFUtils.LoadFloat": return float.TryParse(((Slot)a!).Read((string)b!)?.ToString(), System.Globalization.CultureInfo.InvariantCulture, out var amount)?amount:0f;
            case "Single.TryParse" when args[^1] is LocalAddress reference:
                var valid=float.TryParse(First(),System.Globalization.CultureInfo.InvariantCulture,out var parsed);
                reference.Values[reference.Index]=parsed;
                return I(valid);
            case "StudentManagerScript.CanAnyoneSeeYandere" when checkingSight:return null;
            case "Object.Instantiate" when script=="HomeClockScript"&&scene=="HomeScene"&&a==boardAlbum.Read("Photograph"):return SpawnBoardItem(false);
            case "Object.Instantiate" when script=="HomeClockScript"&&scene=="HomeScene"&&a==boardAlbum.Read("StringSet"):return SpawnBoardItem(true);
            case "MonoBehaviour.StartCoroutine" when script=="HomeClockScript"&&scene=="HomeScene"&&a is Slot pins&&pins.Read("<>4__this")==boardAlbum:
                return ReadSchoolImages(pins,"PhotoGalleryScript","GetPhotos");
            case "Input.GetMouseButton" when adjustingBoard:return 0;
            case "Input.get_mousePosition" when script=="HomeClockScript":return Vec(0,0,0);
            case "Object.Instantiate" when script=="YandereScript"&&a==serviceMessages.Read("Message"):return SpawnServiceMessage();
            case "Object.Instantiate" when (script=="YandereScript"||script=="HomeClockScript")&&a==directory.Read("StudentPortrait"):return SpawnStudentPortrait();
            case "MonoBehaviour.StartCoroutine" when (script=="YandereScript"||script=="HomeClockScript") && a is Slot enumerator && enumerator.Read("<>4__this")==directory:
                return ReadSchoolImages(enumerator,"StudentInfoMenuScript","UpdatePortraits");
            case "MonoBehaviour.StartCoroutine" when (script=="YandereScript"||script=="HomeClockScript") && a is Slot thumbnails && thumbnails.Read("<>4__this")==fileMenu:
                return ReadSchoolImages(thumbnails,"SaveLoadMenuScript","GetThumbnails");
            case "ScreenCapture.CaptureScreenshot" when script=="YandereScript"&&fileMenu.Int("Saving")!=0:return null;
            case "Physics.OverlapSphere" when pinCheck:return pinColliders.ToArray();
            case "LayerMask.NameToLayer" when pinCheck&&First()=="Default":return 0;
            case "Collider.ClosestPoint" when pinCheck&&self?.Read("pinClosest") is Slot point:return point;
            case "LayerMask.NameToLayer" when testingPhoto&&First()=="Miyuki":return 24;
            case "Application.get_targetFrameRate" when inStruggle:return 60;
            case "JukeboxScript.GameOver" when CounterProbe:return null;
            case "Transform.get_worldToLocalMatrix" when CounterProbe&&self==reacting?.Transform:
                return new Slot{{"counterYaw",-Angle(self!)}};
            case "Matrix4x4.MultiplyVector" when self?.Read("counterYaw") is float counterTurn:
                return Values(Vector3.Transform(Pos((Slot)a!),Quaternion.CreateFromAxisAngle(Vector3.UnitY,counterTurn)));
            case "Transform.TransformDirection" when CounterProbe&&self==reacting?.Script.Read("Hips"):
                return CounterDirection((Slot)a!);
            case "Transform.get_position" when CounterProbe&&self==reacting?.Script.Read("Hips"):
                return CounterHips();
            case "StudentScript.CheckForWallInFront" when self?.Int("IndirectMotion")==1:
                CheckAssignmentWall(self,Convert.ToSingle(a));return null;
            case "Debug.DrawRay":
            case "Debug.DrawLine":return null;
            case "Physics.Raycast" when CounterProbe&&args.Length==5:
                return StruggleWall((Slot)a!,(Slot)b!,Convert.ToSingle(args[3]));
            case "Physics.Linecast" when scene=="SchoolScene"&&a is Slot fromPos&&b is Slot toPos:{
                bool blocked=nav!=null&&!nav.CanWalk(Pos(fromPos),Pos(toPos));
                if(blocked&&args.Length>=3){
                    var hit=new Slot{{"point",toPos},{"collider",new Slot{{"gameObject",new Slot{{"layer",8}}}}}};
                    if(args[2] is LocalAddress addr)addr.Values[addr.Index]=hit;
                    else if(args[2] is Slot outHit){outHit["point"]=toPos;outHit["collider"]=hit["collider"];}
                }
                return I(blocked);
            }
            case "Physics.OverlapSphere": return Array.Empty<object?>();
            case "Physics.Raycast" when scene=="SchoolScene"&&!CounterProbe&&!testingPhoto&&a is Slot rayOrigin&&b is Slot rayDir:{
                var o=Pos(rayOrigin);
                var d=Pos(rayDir);
                float maxDist=args.Length>=4&&args[3] is float or double or int?Convert.ToSingle(args[3]):
                    args.Length>=3&&args[2] is float or double or int?Convert.ToSingle(args[2]):10f;
                var end=o+(d.LengthSquared()>1e-6f?Vector3.Normalize(d):Vector3.UnitZ)*MathF.Min(maxDist,25f);
                bool blocked=nav!=null&&!nav.CanWalk(o,end);
                if(blocked&&args.Length>=3){
                    var endSlot=Values(end);
                    var hit=new Slot{{"point",endSlot},{"distance",Vector3.Distance(o,end)},{"collider",new Slot{{"gameObject",new Slot{{"layer",8}}}}}};
                    if(args[2] is LocalAddress addr)addr.Values[addr.Index]=hit;
                    else if(args[2] is Slot outHit){outHit["point"]=endSlot;outHit["distance"]=hit["distance"];outHit["collider"]=hit["collider"];}
                }
                return I(blocked);
            }
            case "Object.Instantiate" when inStruggle&&a==reacting?.Script.Read("StabBloodEffect"):
                return SpawnDisplay((Slot)a!,b as Slot,c as Slot);
            case "Transform.LookAt" when inSchoolEvent&&calling!=null&&calling==friendMeeting&&a is Slot friendPoint:{
                var offset=Pos(friendPoint)-At(self!);
                self!["rotation"]=Rotation(MathF.Atan2(offset.X,offset.Z));
                return null;
            }
            case "Transform.LookAt" when inStruggle&&self==root.Child("ShoulderCamera").Read("transform"):
                self!["target"]=a;return null;
            case "Transform.Translate" when inStruggle&&self?.Read("target") is Slot focus:
                var direction=At(focus)-At(self);
                if(direction.LengthSquared()>1e-7f)self["position"]=Values(At(self)+Vector3.Normalize(direction)*((Slot)a!).Num("z"));
                return null;
            case "Physics.Raycast" when testingPhoto&&c is Slot ray:return PhotoRay(ray,I(args[^1]));
            case "ScreenCapture.CaptureScreenshot" when testingPhoto:
                photoSlot=shutter.Int("Slot");
                return null;
            case "StudentManagerScript.Save" when script=="YandereScript"&&fileMenu.Int("Saving")!=0:
                fileAction="save";
                return null;
            case "File.Delete" when (script=="YandereScript"||script=="HomeClockScript")&&fileMenu.Child("gameObject").Int("active")!=0:
                fileAction="delete";
                return null;
            case "MonoBehaviour.StartCoroutine" when (script=="YandereScript"||script=="HomeClockScript") && a is Slot photos && photos.Read("<>4__this")==gallery:
                return ReadSchoolImages(photos,"PhotoGalleryScript","GetPhotos");
            case "Input.get_mousePosition" when script=="YandereScript":return Vec(0,0,0);
            case "WeaponManagerScript.Censor" when script=="YandereScript":
            case "WeaponManagerScript.Uncensor" when script=="YandereScript":
            case "DebugMenuScript.Censor" when script=="YandereScript":
            case "QualityManagerScript.UpdateOutlinesAndRimlight" when script=="YandereScript":
                skipped.Add(id);return null;
            case "Object.Instantiate" when scene=="SchoolScene"&&a!=null&&a==memorial.Read("FlowerVase"):return MemorialFlowers();
            // These meshes are selected by the live, customized rigs at scene load.
            case "CosmeticScript.SetMaleUniform" or "CosmeticScript.SetFemaleUniform" when scene=="SchoolScene"&&memorial.Int("enabled")!=0:
                return null;
            case "MonoBehaviour.StartCoroutine" when scene=="SchoolScene"&&(wearFrame||memorial.Int("enabled")!=0)&&a is Slot uniform&&uniform.Read("<>4__this")==root:
                return new Slot();
            case "Object.Instantiate" when script=="YandereScript" && a==items["VoidGoddessScript"].Read("Portrait"):
                return SpawnDisplay((Slot)a!,b as Slot,c as Slot);
            case "Object.Instantiate" when (script=="YandereScript"||Stealth)&&items.ContainsKey("NotificationManagerScript") && a==notices.Read("Notification"):return SpawnNotice();
            case "Object.Instantiate" when a is Slot can && cans.Contains(can):return Dispense(can,b as Slot,c as Slot);
            case "ParticleSystem.Clear":self!["isPlaying"]=0;return null;
            case "ParticleSystem.Play":self!["isPlaying"]=1;return null;
            case "ParticleSystem.Stop":self!["isPlaying"]=0;return null;
            case "PromptScript.Hide":
                self!["Hidden"]=1;self["NoCheck"]=0;
                if(self.Read("Yandere") is Slot holder && holder.Read("NearestPrompt")==self)holder["NearestPrompt"]=null;
                return null;
            case "SWP_HeartRateMonitor.SetHeartRateColour":
            case "Highlighter.ConstantOnImmediate":
            case "Highlighter.ReinitMaterials":
            case "StudentManagerScript.ChangeAllBloodTextures":
            case "AttackManagerScript.CheckForWalls":
            case "StudentScript.SetOutlineColor":
            case "CosmeticScript.ResetBlendshapes":
            case "Physics.IgnoreCollision":
            case "Physics.IgnoreLayerCollision":
            case "WeaponManagerScript.UpdateLabels" when self?.Int("weaponMenuBound")!=1:
            case "WeaponMenuScript.UpdateSprites" when self?.Int("weaponMenuBound")!=1:
                skipped.Add(id);return null;
            case "LayerMask.op_Implicit" when scene=="SchoolScene":return a is Slot bits?bits.Int("m_Bits"):new Slot{{"m_Bits",I(a)}};
            case "Object.Instantiate" when activeShoe!=null&&a==activeShoe.Read("BloodyFootprint")&&b is Slot stamp:return SpawnMark(stamp);
            case "Object.Instantiate" when activeSpawner!=null&&a==activeSpawner.Read("BloodPool")&&b is Slot spill:return SpawnPool(spill);
            case "Object.Instantiate" when inHearing&&IsSoundObject(a):return SpawnSoundObject(a,(Slot)b!);
            case "Object.Instantiate" when inSchoolEvent&&a!=null&&calling==poolTrip&&b is Slot alarm&&a==poolTrip.Child("Rival").Read("AlarmDisc"):
                return QueueActionAlarm(alarm);
            case "Object.Instantiate" when inSchoolEvent&&a!=null&&b is Slot point&&(a==communal.Read("SteamCloud")||a==poolTrip.Read("BigSplash")):
                return PoolEffect(a==communal.Read("SteamCloud"),point,c as Slot);
            case "Object.Instantiate" when scene=="SchoolScene"&&nav!=null&&a!=null&&a==root.Read("AlarmDisc")&&b is Slot pos:return QueueActionAlarm(pos);
            case "Object.Instantiate" when script=="YandereScript"&&a!=null&&attacks.Read("Victim")!=null&&
                    (a==attacks.Read("BloodEffect")||a==attacks.Read("LargeBloodEffect")):
                effectCount++;
                return SpawnDisplay((Slot)a!,b as Slot,c as Slot);
            case "Object.Instantiate" when script=="YandereScript"&&a==root.Read("PhysicsActivator"):return SpawnDisplay((Slot)a!,b as Slot,c as Slot);
            case "Animation.Sample":return null;
            case "Object.Instantiate" when script==ChatController && a==root.Read("MessagePrefab"):return NewChatMessage((Slot)b!);
            case "Transform.set_position" when script==ChatController:
                LocateChatMessage(self!,(Slot)a!);return null;
            case "Object.Instantiate" when script=="HomeClockScript":return SpawnDisplay((Slot)a!,b as Slot,c as Slot);
            case "Object.Instantiate" when script is "TimelineScript" or "BusStopScript" or "CreditsScript" or "EightiesCutsceneScript" or "PhoneScript" or "IntroScript":return SpawnDisplay((Slot)a!,b as Slot,c as Slot);
            case "Object.Instantiate" when inSchoolEvent&&a is Slot effect&&effect==Headmaster?.Read("LightningEffect"):
                // The two particle bursts follow the animated hand and spine in WebGL.
                Headmaster["sparks"]=Headmaster.Int("sparks")+1;
                return new Slot();
            case "Object.Instantiate" when script=="OsanaJokeScript":return new Slot();
            case "Object.Instantiate" when contextAction=="RoofPush"&&a is Slot shoes&&shoes==root.Read("ShoePair")&&b is Slot shoeAt:
                return SpawnRoofShoes(shoes,shoeAt);
            case "Object.Instantiate" when script=="YandereScript"&&a is Slot pair&&pair.Int("NewStudentShoes")!=0:return SpawnShoePair();
            case "Object.Instantiate" when script=="YandereScript"&&sportEffect!=null&&a==sportEffect:
                return SpawnDisplay((Slot)a!,b as Slot,c as Slot);
            case "Object.Instantiate" when inSchoolEvent&&calling==null&&a is Slot page&&b is Slot paperAt&&
                (page==selectedLocker.Read("Note")||page==selectedLocker.Read("Ball")):
                return SpawnPaper(page,paperAt);
            case "Rigidbody.AddRelativeForce" when self?.Int("paper")==1&&a is Slot push:
                self["velocity"]=Sum(self.Child("velocity"),ScaleVec(push,.02f));
                return null;
            case "Rigidbody.AddRelativeForce" when inSchoolEvent&&rivalDay!=null&&a is Slot force:
                self!["force"]=Sum(self.Child("force"),force);
                self["falling"]=1;
                return null;
            case "Object.Instantiate" when inSchoolEvent&&(cake!=null||rivalDay!=null)&&a==cakeEvent.Read("AudioSourceObject"):
                return NewRivalAudio((Slot)b!);
            // The classic late-arrival branch tries to rebuild its timeline
            // from custom voice files even when every reference is null.
            case "GenericRivalEventScript.PopulateSpeechTimes" when a is object?[] clips&&clips.All(clip=>clip==null):
                return null;
            case "Object.Instantiate" when scene=="SchoolScene"&&a is Slot fx&&
                (disposalAction
                ||root.Read("Mop") is Slot activeMop&&fx==activeMop.Read("Splash")
                ||washers.Values.Any(w=>w.Script.Read("CleanUniform")==fx)
                ||IsDisposalPrefab(fx)||IsEliminationPrefab(fx)):
                return SpawnDisposalObject(fx,b as Slot,c as Slot);
            case "Object.Instantiate" when script=="InfoChanWindowScript"&&a is Slot supply&&supply.Int("mealDelivery")!=0:return supply;
            case "Object.Instantiate": return Instantiate((Slot)a!,b as Slot,c as Slot);
            case "Quaternion.Euler" when inObservationOrbit:return OrbitRotation(Convert.ToSingle(a),Convert.ToSingle(b));
            case "Quaternion.op_Multiply" when inObservationOrbit:return OrbitOffset((Slot)a!,(Slot)b!);
            case "Quaternion.Euler":return Rotation((a is Slot angle?angle.Num("y"):Convert.ToSingle(b))*MathF.PI/180);
            case "Quaternion.get_identity": return Rotation(0);
            case "Transform.GetEnumerator":return (self!.Read("children") as Array??Array.Empty<object>()).GetEnumerator();
            case "IEnumerator.MoveNext":return I(((System.Collections.IEnumerator)obj!).MoveNext());
            case "IEnumerator.get_Current":return ((System.Collections.IEnumerator)obj!).Current;
            case "Transform.Rotate" when introShards.Length>0&&self==introShards[0]&&a is Slot spin:
                // The spawner applies the same local rotation to every shard.
                var turn=Quaternion.CreateFromYawPitchRoll(spin.Num("y")*ToRadians,spin.Num("x")*ToRadians,spin.Num("z")*ToRadians);
                glassSpin=Quaternion.Normalize(glassSpin*turn);
                return null;
            case "Transform.GetChild":{
                int ci=I(a);
                if(self!.Read("children") is object?[] ch&&ci>=0&&ci<ch.Length&&ch[ci]!=null)return ch[ci];
                var kids=self.Read("children") as object?[]??[];
                if(ci>=kids.Length){Array.Resize(ref kids,ci+1);self["children"]=kids;}
                var kid=new Slot();kid["transform"]=kid;kid.Child("gameObject")["transform"]=kid;
                kids[ci]=kid;return kid;
            }
            case "Transform.get_root":{
                var cur=self!;
                int guard=0;
                while(cur.Read("parent") is Slot par&&par!=cur&&guard++<32)cur=par;
                return cur;
            }
            case "Collider.get_bounds":return self!.Child("bounds");
            case "MeshFilter.get_mesh":return self!.Read("mesh");
            case "MeshFilter.set_mesh":self!["mesh"]=a;return null;
            case "Collision.get_gameObject":return self!.Child("gameObject");
            case "Rigidbody.get_linearVelocity":return self!.Read("linearVelocity")??self.Read("velocity")??Vec(0,0,0);
            case "Rigidbody.set_linearVelocity":self!["linearVelocity"]=self["velocity"]=a;return null;
            case "ParticleSystem.get_emission":return self!.Child("emission");
            case "ParticleSystem.get_colorOverLifetime":return self!.Child("colorOverLifetime");
            case "EmissionModule.set_enabled":
            case "ColorOverLifetimeModule.set_enabled":
                if(self!=null)self["enabled"]=I(a);return null;
            case "Rigidbody.AddForce":
                if(self!=null&&a is Slot pushForce)self["force"]=Sum(self.Child("force"),pushForce);
                return null;
            case "WeaponScript.Drop" when scene=="SchoolScene"&&self!=null&&InHand(self):
                ReleaseTool(self);return null;
            // DropSmallPickup has already projected the object onto a clear point.
            case "PickUpScript.CheckForClipping" when scene=="SchoolScene"&&(self?.Int("Tinfoil")==1||self?.Int("Salty")==1||self?.Int("wearable")>0||self?.Int("cleanup")==1||self==Heavy||self==PoolNotice):return 0;
            case "YandereScript.CheckForWall" when scene=="SchoolScene"&&root.Read("PickUp") is Slot small&&(small.Int("Tinfoil")==1||small.Int("Salty")==1||small.Int("wearable")>0||small.Int("cleanup")==1||small==Heavy||small==PoolNotice):
                DropSmallPickup(small);return null;
            case "PickUpScript.Drop" when scene=="SchoolScene"&&bench!=null&&arcade!=bench&&
                (self?.Int("BangSnaps")==1||self?.Int("StinkBombs")==1||self?.Int("SmokeBomb")==1)&&root.Read("PickUp")==self:
                ReleaseBundle();return null;
            case "PickUpScript.Drop" when scene=="SchoolScene"&&portableRadio!=null&&arcade!=portableRadio&&
                self?.Int("Radio")==1&&root.Read("PickUp")==self:
                ReleasePortable();return null;
            case "PickUpScript.Drop" when scene=="SchoolScene"&&arcade==null&&water!=null&&
               self?.Read("Bucket") is Slot bucket&&root.Read("PickUp")==self:
                DropCarriedBucket(bucket);return null;
            case "StudentScript.DropMisplacedWeapon" when scene=="SchoolScene"&&self!=null:
                PlaceReturningTool(self);break;
            case "StudentScript.EmptyHands": skipped.Add(id);return null;
            case "NumberFormatInfo.get_InvariantInfo": return System.Globalization.NumberFormatInfo.InvariantInfo;
            case "Single.ToString": return Convert.ToSingle(obj).ToString(First(), b as IFormatProvider);
            case "DateTime.get_Now": return DateTime.Now;
            case "DateTime.ToString" when script=="YandereScript":return ((DateTime)obj!).ToString();
            case "DateTime.get_Ticks": return ((DateTime)obj!).Ticks;
            case "Int64.GetHashCode": return obj!.GetHashCode();
            case "DateTime.op_Subtraction": return (DateTime)a! - (DateTime)b!;
            case "TimeSpan.get_TotalSeconds": return ((TimeSpan)obj!).TotalSeconds;
            case "String.Format": return string.Format(First(), args.Length==2&&b is object?[] argsToFormat?argsToFormat:args[1..]);
            case "YanSave.SaveData":WeekSave(First(),false);return null;
            case "YanSave.LoadData":WeekSave(First(),true);return null;
            case "YanSave.LoadPrefs":return null;
            case "CalendarScript.SetVignettePink": skipped.Add(id); return null;
            case "GameObject.Find" when First()=="YandereChan":return PlayerObject();
            case "GameObject.Find" when First()=="BloodParent"&&scene=="SchoolScene":return BloodFloor.Child("gameObject");
            case "GameObject.Find" when scene=="NewTitleScene"&&First()=="AchievementPopUp":return null;
            case "GameObject.Find" when First()=="StudentManager"&&scene=="SchoolScene":return new Slot{{"StudentManagerScript",manager}};
            case "GameObject.Find" when First()=="WitnessCamera"&&scene=="SchoolScene":return new Slot{{"WitnessCameraScript",items.TryGetValue("WitnessCameraScript",out var wc)?wc:new Slot()}};
            case "GameObject.Find" when First()=="Police"&&scene=="SchoolScene":return new Slot{{"PoliceScript",police}};
            case "GameObject.Find" when First()=="JSON"&&scene=="SchoolScene":return new Slot{{"JsonScript",manager.Child("JSON")}};
            case "Application.get_loadedLevelName":return scene;
            case "Transform.LookAt" when scene=="SchoolScene"&&self==manager.Read("BloodLocation")&&a is Slot targetPoint:{
                var offset=Pos(targetPoint)-At(self!);
                self!["rotation"]=Rotation(MathF.Atan2(offset.X,offset.Z));
                return null;
            }
            case "Transform.get_childCount":return (self!.Read("children") as Array)?.Length??0;
            case "GameObject..ctor":{
                var created=self??new Slot();
                created["name"]=First();created["active"]=1;
                var tr=created.Child("transform");
                tr["gameObject"]=created;tr["transform"]=tr;
                return created;
            }
            case "GameObject.AddComponent":return self!.Child(((GenericInstanceMethod)fn).GenericArguments[0].Name);
            case "Object.Destroy" when a is Slot thing:
                thing["destroyed"]=1;
                if(thing.Read("transform") is Slot dead)dead["destroyed"]=1;
                return null;
            case "AudioSource.PlayClipAtPoint" when a is Slot line&&line.Int("recording")>0:
                var spoken=NewLine(line,"point-"+(alarmChannel++%8),gain:c==null?1:Convert.ToSingle(c));
                if(spoken!=null&&b is Slot pointSource){
                    spoken.Position=Coords(pointSource);spoken.Near=3;spoken.Far=15;
                }
                return null;
            case "AudioSource.PlayOneShot" when a is Slot once&&once.Int("recording")>0:
                Speak(once,self==null?"once":"once-"+VoiceChannel(self),gain:b==null?1:Convert.ToSingle(b));return null;
            case "Object.Destroy": case "AudioSource.PlayClipAtPoint":case "DoorScript.UpdatePlate":
                skipped.Add(id);return null;
            case "List`1.get_Item" when obj is object?[] list:return list[I(a)];
            case "List`1.set_Item" when obj is object?[] list:list[I(a)]=b;return null;
            case "List`1.get_Count" when obj is Array list:return list.Length;
            case "ArrayWrapper`1.get_Length":return self!.ArrayOf("elements").Length;
            case "ArrayWrapper`1.get_Item":return self!.ArrayOf("elements")[I(a)];
            case "ArrayWrapper`1.set_Item":self!.ArrayOf("elements")[I(a)]=b;return null;
            case "ArrayWrapper`1..ctor":self!["elements"]=a is int size?new object?[size]:a;return null;
            case "SerializableDictionary`2..ctor":
            case "Dictionary`2..ctor":self!["map"]=new Dictionary<object,object?>();return null;
            case "Dictionary`2.Add":((Dictionary<object,object?>)self!["map"]!).Add(a!,b);return null;
            case "Dictionary`2.TryGetValue" when b is LocalAddress output:
                bool present=((Dictionary<object,object?>)self!["map"]!).TryGetValue(a!,out var value);
                output.Values[output.Index]=value;
                return I(present);
            case "Dictionary`2.ContainsKey":return I(((Dictionary<object,object?>)self!["map"]!).ContainsKey(a!));
            case "Dictionary`2.get_Item":return ((Dictionary<object,object?>)self!["map"]!)[a!];
            case "Dictionary`2.set_Item":((Dictionary<object,object?>)self!["map"]!)[a!]=b;return null;
            case "Dictionary`2.get_Count":return ((Dictionary<object,object?>)self!["map"]!).Count;
            case "List`1..ctor":self!["entries"]=new List<object?>();return null;
            case "List`1.Sort":((List<object?>)self!["entries"]!).Sort();return null;
            case "List`1.get_Item":return ((List<object?>)self!["entries"]!)[I(a)];
            case "List`1.set_Item":((List<object?>)self!["entries"]!)[I(a)]=b;return null;
            case "List`1.get_Count":return ((List<object?>)self!["entries"]!).Count;
            case "List`1.Contains":return I(((List<object?>)self!["entries"]!).Contains(a));
            case "List`1.Remove":return I(((List<object?>)self!["entries"]!).Remove(a));
            case "List`1.RemoveAt":((List<object?>)self!["entries"]!).RemoveAt(I(a));return null;
            case "List`1.Clear":((List<object?>)self!["entries"]!).Clear();return null;
            case "List`1.Add":((List<object?>)self!["entries"]!).Add(a);return null;
            case "List`1.ToArray":return ((List<object?>)self!["entries"]!).ToArray();
            case "Object..ctor": return null;
            case "KeyValuePair`2..ctor": self!["Key"] = a; self["Value"] = b; return null;
            case "KeyValuePair`2.get_Key": return self!.Read("Key");
            case "KeyValuePair`2.get_Value": return self!.Read("Value");
            case "Component.GetComponent":
            case "GameObject.GetComponent":
                string component=((GenericInstanceMethod)fn).GenericArguments[0].Name;
                if(self?.Int("poolId")>0||self?.Int("partSight")>0)return self.Read(component=="Transform"?"transform":component);
                if(self?.Read("gameObject") is Slot go&&go.ContainsKey("panelId")&&component is "UITexture" or "UISprite" or "UILabel" or "UIPanel" or "Transform")
                    return go.Read(component=="Transform"?"transform":component);
                return self!.Child(component);
            case "Input.GetAxis" when wearFrame&&First()=="DpadY":return key=="49"?-1f:0f;
            case "Input.GetKeyUp" when wearFrame&&First()=="49":return I(key=="");
            case "Input.GetAxis" when inSchoolMap:
                return First() switch{"Mouse ScrollWheel" or "Joystick Y"=>mapAxes.Z,"Mouse X" or "Horizontal"=>mapAxes.X,_=>mapAxes.Y};
            case "Input.GetAxis" when inObservationOrbit:
                return First()=="Mouse ScrollWheel"?orbitZoom:First()=="Mouse X"?orbitHorizontal:orbitVertical;
            case "Input.GetAxisRaw":
            case "Input.GetAxis": return First() == "Vertical" ? vertical : First() == "Horizontal" ? horizontal : 0f;
            case "TypewriterEffect.ResetToBeginning":self!["mCurrentOffset"]=0;return null;
            case "TypewriterEffect.Finish":self!["mCurrentOffset"]=self.Read("mFullText")?.ToString()?.Length??0;return null;
            case "CosmeticScript.Start" when scene is "WalkToSchoolScene" or "VisualNovelScene" or "LivingRoomScene":
            case "Application.set_targetFrameRate":
            case "Application.set_runInBackground": case "GamePad.SetVibration": skipped.Add(id); return null;
            case "MonoBehaviour.StartCoroutine" when scene == "LoadingScene":
                var load = module.GetType("SceneLoader").NestedTypes.Single(t => t.Name.StartsWith("<LoadNewScene>"));
                Execute(load.Methods.Single(m => m.Name == "MoveNext"), a, []);
                return new Slot();
            case "SceneManager.LoadSceneAsync": requested = First(); return new Slot { { "isDone", 1 } };
            case "SceneUtility.GetBuildIndexByScenePath": return Array.IndexOf(data.GetProperty("scenes").EnumerateArray().Select(e => e.GetString()).ToArray(), First());
            case "Camera.get_main": return camera;
            case "Physics.get_gravity": return Vec(0, -9.81f, 0);
            case "Vector3.get_one": return Vec(1,1,1);
            case "Vector3.get_up":return Vec(0,1,0);
            case "Vector3.get_zero": return Vec(0, 0, 0);
            case "Vector3.get_back":return Vec(0,0,-1);
            case "Vector3.get_left":return Vec(-1,0,0);
            case "Vector3.get_right":return Vec(1,0,0);
            case "Vector3.get_down":return Vec(0,-1,0);
            case "Vector3.get_forward": return Vec(0, 0, 1);
            case "Vector3.get_sqrMagnitude":return Pos(self!).LengthSquared();
            case "Vector3.get_magnitude":return Length(self!);
            case "Vector3.get_normalized": return ScaleVec(self!, 1 / Math.Max(1e-6f, Length(self!)));
            case "Vector3.op_Division":return ScaleVec((Slot)a!,1f/Convert.ToSingle(b));
            case "Vector3.op_Multiply": return a is Slot vec ? ScaleVec(vec, Convert.ToSingle(b)) : ScaleVec((Slot)b!, Convert.ToSingle(a));
            case "Vector3.op_UnaryNegation":return ScaleVec((Slot)a!,-1f);
            case "Vector3.Angle":return ContactAngle((Slot)a!,(Slot)b!);
            case "Vector3.op_Subtraction":return Sum((Slot)a!,ScaleVec((Slot)b!,-1));
            case "Vector2.op_Addition":
            case "Vector3.op_Addition": return Sum((Slot)a!, (Slot)b!);
            case "Vector3.Distance": return Length(Sum((Slot)a!, ScaleVec((Slot)b!, -1)));
            case "Vector3.op_Equality": return I(Length(Sum((Slot)a!,ScaleVec((Slot)b!,-1)))<1e-5f);
            case "Vector3.op_Inequality": return I(Length(Sum((Slot)a!, ScaleVec((Slot)b!, -1))) > 1e-5f);
            case "Transform.TransformDirection": return Facing(yaw);
            case "Transform.get_localRotation" when script=="WalkToSchoolManagerScript"&&self?.Int("story")==1:
                return new Slot{{"angles",self.Child("localEulerAngles")},{"yaw",self.Child("localEulerAngles").Num("y")*ToRadians}};
            case "Quaternion.op_Multiply" when script=="WalkToSchoolManagerScript":
                return WalkProduct((Slot)a!,(Slot)b!);
            case "Quaternion.LookRotation": return Rotation(MathF.Atan2(((Slot)a!).Num("x"), ((Slot)a).Num("z")));
            case "Quaternion.Angle" when scene=="SchoolScene":
                return MathF.Abs(MathF.IEEERemainder(((Slot)a!).Num("yaw")-((Slot)b!).Num("yaw"),MathF.Tau))*180/MathF.PI;
            case "Quaternion.Slerp":
                var startAngle=((Slot)a!).Num("yaw");
                return Rotation(startAngle+MathF.IEEERemainder(((Slot)b!).Num("yaw")-startAngle,MathF.Tau)*Math.Clamp(Convert.ToSingle(c),0f,1f));
            case "Quaternion.Lerp": return Interpolate((Slot)a!, (Slot)b!, Convert.ToSingle(c));
            case "Gamepad.get_current":return null;
            case "Transform.get_up":return Vec(0,1,0);
            case "Transform.get_right":return Facing(self!.Child("rotation").Num("yaw")+MathF.PI/2);
            case "Transform.get_position" or "Transform.get_eulerAngles" or "Transform.get_rotation" when self?.Int("story")==1:
                return PartValue(self,name[4..]);
            case "Transform.get_parent" when self?.Int("story")==1:return self.Read("parent");
            case "Transform.set_parent" when self?.Int("story")==1:
                SetParent(self,a as Slot);return null;
            case "Transform.LookAt" when self?.Int("story")==1&&a is Slot subject:
                AimPart(self,subject);return null;
            case "Transform.Translate" when self?.Int("story")==1&&a is Slot change:
                TranslatePart(self,change);return null;
            case "Transform.Translate":self!["position"]=Sum(self.Child("position"),a as Slot??Vec(Convert.ToSingle(a),Convert.ToSingle(b),Convert.ToSingle(c)));return null;
            case "Transform.get_forward" when self?.Int("story")==1:return Facing(PartValue(self,"rotation").Num("yaw"));
            case "Transform.get_forward": return Facing(self!.Child("rotation").Num("yaw"));
            case "AudioClipPlayer.Play" when scene=="SchoolScene":
                SpeakEvent(args);
                return null;
            case "CharacterController.Move" when inSchoolEvent&&self?.Read("eventActor") is Slot eventActor:
                eventActor["position"]=Sum(eventActor.Child("position"),(Slot)a!);
                return 0;
            case "CharacterController.Move":
                dx += ((Slot)a!).Num("x"); dz += ((Slot)a).Num("z"); return 0;
            // The seated conversation layer must not replace the upper-body gesture.
            case "Animation.Play" when inSchoolEvent&&self?.Read(First()) is Slot layer&&layer.Int("layer")==99:
                return 1;
            case "Animation.CrossFade":
            case "Animation.Play":
                if(!inConfession&&self?.Read("defaultClip") is string original){
                    if(First().Length==0)firstText=original;
                    if(Stealth||script is "BusStopScript" or "VisualNovelScript" or "ThanksForPlayingScript" or "AlternateConfessionScript"||
                       script=="IntroScript"&&self.Child(First()).Int("layer")>0){
                        StoryAction(self,First(),name=="Play"?0f:Convert.ToSingle(b??.3f));
                        return name=="Play"?1:null;
                    }
                    var clip=self.Child(First());
                    if(self.Read("clip") as string!=First())clip["time"]=0f;
                    if(clip.Int("layer")>0){
                        clip["isPlaying"]=1;playing.Add(clip);
                        return name=="Play"?1:null;
                    }
                    self["clip"]=First();
                    self["blend"]=name=="Play"?0f:b??.3f;
                    return name=="Play"?1:null;
                }
                if(inSchoolEvent&&self!.Read("clip") as string!=First()&&!VendingSeek)self.Child(First())["time"]=0f;
                if(scene is "ConfessionScene" or "TrueEndingScene" or "AbductionScene" or "GenocideScene" or "KokonaTutorialScene" or "NewIntroScene" or "BusStopScene" or "VisualNovelScene" or "PostCreditsScene" ||script=="SundayRivalCutsceneScript"|| inConfession){
                    var state=self!.Child(First());if(self.Read("clip") as string!=First())state["time"]=0f;
                    state["isPlaying"]=1;playing.Add(state);
                }
                self!["clip"] = First();
                self["blend"] = name == "Play" ? 0f : b ?? .3f;
                return name=="Play" ? 1 : null;
            case "MonoBehaviour.StartCoroutine" when scene == "HomeScene":
                skipped.Add("HomeYandereScript / external costume overrides"); return new Slot();
            case "SceneManager.GetActiveScene": return new Slot { { "name", scene } };
            case "Scene.GetRootGameObjects" when scene=="SchoolScene":
                return pointers.Values.Where(go=>go.Read("transform") is Slot t&&t.Read("parent")==null&&
                    t.Read("gameObject")==go&&go.Int("destroyed")==0).Cast<object?>().ToArray();
            case "Quaternion..ctor":
                self!["yaw"] = 2 * MathF.Atan2(Convert.ToSingle(b), Convert.ToSingle(args[3]));
                return null;
            case "Mathf.Sin":return MathF.Sin(Convert.ToSingle(a));
            case "Mathf.Cos":return MathF.Cos(Convert.ToSingle(a));
            case "Mathf.Ceil":return MathF.Ceiling(Convert.ToSingle(a));
            case "Mathf.CeilToInt":return (int)MathF.Ceiling(Convert.ToSingle(a));
            case "Mathf.Min" when fn.ReturnType.Name=="Int32":return Math.Min(I(a),I(b));
            case "Mathf.Max" when fn.ReturnType.Name=="Int32":return Math.Max(I(a),I(b));
            case "Mathf.FloorToInt":return (int)MathF.Floor(Convert.ToSingle(a));
            case "Mathf.Floor": return MathF.Floor(Convert.ToSingle(a));
            case "RenderSettings.get_skybox": return new Slot();
            case "Bounds.Contains" when self?.Read("lower") is Slot lower&&self.Read("upper") is Slot upper&&a is Slot point:
                if(self.Int("poolDoor")!=0&&signRelease!=null)point=signRelease;
                return I(point.Num("x")>=lower.Num("x")&&point.Num("x")<=upper.Num("x")&&
                    point.Num("y")>=lower.Num("y")&&point.Num("y")<=upper.Num("y")&&
                    point.Num("z")>=lower.Num("z")&&point.Num("z")<=upper.Num("z"));
            case "RenderSettings.set_fog" when scene=="NewIntroScene":storyFog=Truth(a);return null;
            case "Bounds.Contains": return 0;
            case "RenderSettings.set_fogDensity":
            case "RenderSettings.set_ambientSkyColor":
            case "RenderSettings.set_ambientEquatorColor":
            case "RenderSettings.set_ambientGroundColor":
            case "RenderSettings.set_ambientLight":
            case "Material.SetColor":
            case "YandereScript.FixCamera":
            case "StudentScript.SetSplashes":
            case "StudentScript.ChangeSchoolwear":skipped.Add(id);return null;
            case "Mesh.get_blendShapeCount":return self!.Int("blendShapeCount");
            case "SkinnedMeshRenderer.GetBlendShapeWeight":return self!.Child("shapes").Num(First());
            case "SkinnedMeshRenderer.SetBlendShapeWeight":
                self!.Child("shapes")[First()]=b;
                var shapeModel=self.Child("sharedMesh");
                shapeModel["blendShapeCount"]=Math.Max(shapeModel.Int("blendShapeCount"),I(a)+1);
                return null;
            case "ClockScript.ChangePeriod" when scene=="SchoolScene"&&manager.Int("Week")==2&&bakeSale.Int("Poisoned")!=0:
                ChangeSalePeriod(self!);
                return null;
            case "ClockScript.ActivateTrespassZones":
            case "ClockScript.DeactivateTrespassZones":
                // Drive the bell from the same period transition as the room
                // restrictions. Skip the simulated start-of-day adjustment.
                if(self!=null&&self.Int("Period")>=1&&
                   (id=="ClockScript.ActivateTrespassZones"||self.Child("StudentManager").Int("SpawnNobody")==0))
                    self["bellCue"]=self.Int("bellCue")+1;
                if(self?.Int("roomsBound")==1)
                    Run("ClockScript",id=="ClockScript.ActivateTrespassZones"?"ActivateTrespassZones":"DeactivateTrespassZones",self);
                return null;
            case "YandereScript.StopDismembering" when scene=="SchoolScene"&&self==root&&ChecklistRagdoll is Slot affected:
                FinishChecklistAction(affected);return null;
            case "YandereScript.EmptyHands" when scene=="SchoolScene"&&(handlingInput||HeldStudent!=null||liftingInput||root.Read("PickUp")==Heavy||root.Read("PickUp")==PoolNotice):
                Run("YandereScript","EmptyHands",root);return null;
            case "YandereScript.EmptyHands" when scene=="SchoolScene"&&(OfferingSnack||washingLoad||disposalAction):
                if(root.Read("PickUp") is Slot heldItem)Run("PickUpScript","Drop",heldItem);
                if(disposalAction){
                    if(root.Int("Equipped")>0&&Equipped is Slot heldWep){
                        int slotIdx=root.Int("Equipped");
                        root.ArrayOf("Weapon")[slotIdx]=null;
                        root["Equipped"]=0;root["Armed"]=0;root["EquippedWeapon"]=null;
                        heldWep.Child("transform")["parent"]=null;
                    }
                    if(root.Read("Ragdoll")!=null){
                        root["Carrying"]=0;root["Dragging"]=0;root["Ragdoll"]=null;root["CurrentRagdoll"]=null;
                    }
                }
                return null;
            case "Physics.SyncTransforms":
            case "YandereScript.EmptyHands":

            case "RenderSettings.set_fog":
            case "AudioSource.PlayOneShot":
            case "CameraEffectsScript.UpdateDOF":
            case "CameraEffectsScript.UpdateBloom":
            case "CameraEffectsScript.UpdateBloomKnee":
            case "CameraEffectsScript.UpdateBloomRadius":
            case "ClockScript.GivePlayerBroughtWeapon":
            case "ClockScript.UpdateClockHands":
            case "ClockScript.UpdateLighting":
            case "ClockScript.UpdateLaptopScreens":
            case "ClockScript.ChangePeriod":
            case "ClockScript.ActivateLateStudent":
            case "StudentManagerScript.UpdateDrama" when script!="YandereScript"||police.Int("ClubActivity")==0:
            case "StudentManagerScript.Unstop" when scene!="SchoolScene"||memorial.Int("enabled")==0:
                skipped.Add(id); return null;
            case "Mathf.Abs": return Math.Abs((float)Number(a));
            case "Material.SetTextureOffset" when self?.Int("armband")==1:
                self["uvShift"]=b;return null;
            case "Material.SetTexture": case "Material.SetTextureOffset":case "Material.SetTextureScale":
            case "Material.SetFloat": case "RenderSettings.set_fogColor": skipped.Add(id); return null;
            case "Renderer.get_material":
                return (self??new Slot()).Child("material");
            case "Renderer.get_materials":
                // Temporary material handles only. No mesh or texture data is loaded.
                return self!.Read("materials") ?? (self["materials"] = new object[] { self.Child("material"), new Slot(), new Slot(), new Slot() });
            case "Time.get_deltaTime": return delta * scale;
            case "Time.get_unscaledDeltaTime": return delta;
            case "Time.get_timeScale": return scale;
            case "WWW..ctor" when script is "YandereScript" or "HomeClockScript"&&First().Contains("/Photographs/Profile_"):
                MapPhotograph(self!,First());
                return null;
            case "WWW.get_error" when script=="HomeClockScript":return self!.Read("error");
            case "WWW..ctor" when script=="YandereScript"&&First().Contains("/SaveData/Profile_"):
                var thumbnail=System.Text.RegularExpressions.Regex.Match(First(),@"^file:/+SaveData/Profile_([0-9]{1,2})Slot_([1-9]|10)_Thumbnail\.png$");
                if(thumbnail.Success&&thumbnail.Groups[1].Value==SchoolProfile.ToString())
                    guiResources[self!.Child("texture")]="school-thumb/"+thumbnail.Groups[2].Value;
                else self!["error"]="Thumbnail unavailable";
                return null;
            case "WWW..ctor" when (script=="YandereScript"||script=="HomeClockScript")&&First().EndsWith("/SenpaiPortrait.png",StringComparison.Ordinal):
                guiResources[self!.Child("texture")]="portrait/Live/1";
                return null;
            case "WWW.get_error" when script=="YandereScript":return self!.Read("error");
            case "WWW..ctor" when script is "HomeClockScript" or "StreetManagerScript" or "CourtroomScript" or "NextRivalCutsceneScript" or "MissionModeMenuScript" || script=="YandereScript"&&First().Contains("/Portraits"):
                // The browser keeps Custom Mode portraits with the roster.
                var portrait=System.Text.RegularExpressions.Regex.Match(First(),@"^file:/+Portraits(1989|Custom)?/Student_([0-9]{1,3})\.png$");
                if(portrait.Success&&int.TryParse(portrait.Groups[2].Value,out int student)&&student is >=1 and <=100){
                    guiResources[self!.Child("texture")]="portrait/"+(portrait.Groups[1].Success?portrait.Groups[1].Value:"2026")+"/"+student;
                }
                return null;
            case "File.ReadAllLines" when script=="EightiesCutsceneScript":return ChapterLines(First());
            case "WWW..ctor" when script=="EightiesCutsceneScript":ChapterTexture(self!,First());return null;
            case "MonoBehaviour.StartCoroutine" when script=="EightiesCutsceneScript":
                // Both optional custom clip downloads are silent.
                return new Slot();
            case "RagdollScript.DestroyRigidbodies" when script=="AlternateConfessionScript":
            case "YandereScript.BecomeRyoba" when script=="AlternateConfessionScript":
            case "YandereScript.ClearBlendShapes" when script=="AlternateConfessionScript":
            case "YandereScript.UpdateBust" when script=="AlternateConfessionScript":
            case "YandereScript.UpdateEyeColor" when script=="AlternateConfessionScript":
            case "YandereScript.UpdateStockings" when script=="AlternateConfessionScript":
            case "Int32.Parse":return int.Parse(First(),System.Globalization.CultureInfo.InvariantCulture);
            case "Single.Parse":return float.Parse(First(),System.Globalization.CultureInfo.InvariantCulture);
            case "YandereScript.LoadOriginalTextures" or "YandereScript.SaveOriginalTextures" or "YandereScript.GrabCustomTextures"
              or "YandereScript.UpdateHair" or "YandereScript.UpdateHairColor" or "YandereScript.UpdateEyeType"
              or "YandereScript.UpdateEyeColor" or "YandereScript.UpdateEyewear" or "YandereScript.UpdateAccessory"
              or "YandereScript.UpdateBust" or "YandereScript.UpdateStockings" or "YandereScript.SetUniform"
              when script=="HomeClockScript" || scene=="SchoolScene"&&manager.Int("CustomMode")!=0:
                skipped.Add(id);return null;
            case "YandereScript.Customize" when script=="AlternateConfessionScript":
            case "YandereScript.SetUniform" when script=="AlternateConfessionScript":
            case "StudentScript.DisableProps" when script is "VisualNovelScript" or "AlternateConfessionScript":
            case "Animation.Stop":
                skipped.Add(id);return null;
            case "Time.set_timeScale": scale = (float)Number(a); return null;
            case "Input.get_anyKey":
            case "Input.get_anyKeyDown": return I(key != "");
            case "Input.GetKeyUp" when trailInput:return 0;
            case "Input.GetKeyDown": case "Input.GetKey": return I(key != "" && key == First());
            case "Input.GetButton" when schemeStepHeld&&First()=="A":return 1;
            case "Input.GetButtonDown":
            case "Input.GetButtonUp":
            case "Input.GetButton":
                return I(key == First() && key != "");
            case "Screen.get_width": return width;
            case "Screen.get_height": return height;
            case "Screen.set_fullScreen":fullscreen=Truth(a);return null;
            case "Screen.get_fullScreen": return I(fullscreen);
            case "Screen.SetResolution": width = I(a); height = I(b); fullscreen = Truth(c); return null;
            case "QualitySettings.GetQualityLevel": return quality;
            case "QualitySettings.SetQualityLevel": quality = I(a); return null;
            case "Mathf.Clamp01":return Math.Clamp(Convert.ToSingle(a),0f,1f);
            case "Random.Range":
                if(fn.ReturnType.MetadataType==MetadataType.Int32)return Random.Shared.Next(I(a),I(b));
                return Convert.ToSingle(a)+(Convert.ToSingle(b)-Convert.ToSingle(a))*Random.Shared.NextSingle();
            case "Mathf.Clamp": return Numeric(Math.Clamp(Number(a), Number(b), Number(c)), a, b);
            case "Mathf.Lerp": return (float)(Number(a) + (Number(b) - Number(a)) * Math.Clamp(Number(c), 0, 1));
            case "Mathf.MoveTowards":
                var dif = Number(b) - Number(a);
                return (float)(Math.Abs(dif) <= Number(c) ? Number(b) : Number(a) + Math.Sign(dif) * Number(c));
            case "Mathf.RoundToInt": return (int)Math.Round(Number(a));
            case "Vector3.MoveTowards":
                var diff=Sum((Slot)b!,ScaleVec((Slot)a!,-1));
                var dist=Length(diff);
                return dist<=Convert.ToSingle(c)||dist==0?b:Sum((Slot)a!,ScaleVec(diff,Convert.ToSingle(c)/dist));
            case "Vector3.Lerp":
                {
                    var result = new Slot();
                    foreach (var coord in new[] { "x", "y", "z" })
                    {
                        float from = ((Slot)a!).Num(coord), to = ((Slot)b!).Num(coord);
                        result[coord] = from + (to - from) * Math.Clamp((float)Number(c), 0, 1);
                    }
                    return result;
                }
            case "Color.op_Addition" when a is Slot lhs&&b is Slot rhs:return new Slot{
                {"r",lhs.Num("r")+rhs.Num("r")},{"g",lhs.Num("g")+rhs.Num("g")},
                {"b",lhs.Num("b")+rhs.Num("b")},{"a",lhs.Num("a")+rhs.Num("a")}};
            case "Color.op_Inequality":
            case "Color.op_Equality":
                bool equal=a is Slot leftColor&&b is Slot rightColor&&
                    new[]{"r","g","b","a"}.All(channel=>MathF.Abs(leftColor.Num(channel)-rightColor.Num(channel))<1e-5f);
                return I(name=="op_Equality"?equal:!equal);
            case "Vector3..ctor":
            case "Vector2..ctor":
            case "Color..ctor":
                {
                    string names = type == "Color" ? "rgba" : "xyz";
                    for (int j = 0; j < args.Length; j++) self![names[j].ToString()] = args[j];
                    if (type == "Color" && args.Length == 3) self!["a"] = 1f;
                    return null;
                }
            case "Color.Lerp":
                var startColor=(Slot)a!;
                var endColor=(Slot)b!;
                float mix=Math.Clamp(Convert.ToSingle(c),0f,1f);
                var color=new Slot();
                foreach(var channel in new[]{"r","g","b","a"})color[channel]=startColor.Num(channel)*(1-mix)+endColor.Num(channel)*mix;
                return color;
            case "Color.get_white": return new Slot { { "r", 1f }, { "g", 1f }, { "b", 1f }, { "a", 1f } };
            case "Color.get_grey":case "Color.get_gray":return new Slot{{"r",.5f},{"g",.5f},{"b",.5f},{"a",1f}};
            case "Color.get_red":return new Slot{{"r",1f},{"a",1f}};
            case "Color.get_green":return new Slot{{"g",1f},{"a",1f}};
            case "Color.get_blue":return new Slot{{"b",1f},{"a",1f}};
            case "Color.get_clear":return new Slot{{"a",0f}};
            case "Color.get_yellow":return new Slot{{"r",1f},{"g",.9215686f},{"b",.01568628f},{"a",1f}};
            case "Color.get_black": return new Slot { { "a", 1f } };
            case "TrackedReference.op_Equality":
            case "Object.op_Equality": case "String.op_Equality": return I(Equals(a, b));
            case "Rect..ctor" when scene=="SchoolScene"&&args.Length==4:
                self!["x"]=a;self["y"]=b;self["width"]=c;self["height"]=args[3];return null;
            case "TrackedReference.op_Inequality":
            case "Object.op_Inequality": case "String.op_Inequality": return I(!Equals(a, b));
            case "TrackedReference.op_Implicit":
            case "Object.op_Implicit": return I(a != null);
            case "RadarChart.BecomeEighties" when script is "YandereScript" or "HomeClockScript":
                self!["Eighties"]=1;
                return null;
            case "String.Insert":return ((string)obj!).Insert(I(a),b?.ToString()??"");
            case "String.Contains":return I(((string)obj!).Contains(First()));
            case "String.Replace" when fn.Parameters[0].ParameterType.MetadataType==MetadataType.Char:
                return ((string)obj!).Replace((char)I(a),(char)I(b));
            case "String.Replace":return ((string)obj!).Replace(First(),b?.ToString()??"");
            case "Char.GetNumericValue":return char.GetNumericValue((char)I(a));
            case "String.get_Chars":return (int)((string)obj!)[I(a)];
            case "String.get_Length": return ((string)obj!).Length;
            case "String.IsNullOrWhiteSpace":return I(string.IsNullOrWhiteSpace(a as string));
            case "String.Trim":return ((string)obj!).Trim();
            case "String.ToLower" when args.Length==0:return ((string)obj!).ToLowerInvariant();
            case "String.Split" when a is object[] sep&&sep.FirstOrDefault() is string:
                return ((string)obj!).Split(sep.Cast<string>().ToArray(),(StringSplitOptions)I(b));
            case "String.Split": return ((string)obj!).Split(a is object[] arr ? arr.Select(v => (char)I(v)).ToArray() : [(char)I(a)]);
            case "Predicate`1..ctor" when b is MethodDefinition target&&target.Module==module&&target.HasBody:
                self!["target"]=a;
                self["method"]=target.MetadataToken.ToInt32();
                return null;
            case "Array.Exists" when a is object?[] values&&b is Slot predicate&&fn is GenericInstanceMethod method:
                if(module.LookupToken(predicate.Int("method")) is not MethodDefinition test||test.Module!=module||!test.HasBody||
                    test.ReturnType.MetadataType!=MetadataType.Boolean||test.Parameters.Count!=1||
                    test.Parameters[0].ParameterType.FullName!=method.GenericArguments.Single().FullName)
                    throw new NotSupportedException("Unbound managed predicate.");
                foreach(var item in values)
                    if(Truth(Execute(test,predicate.Read("target"),[item])))return 1;
                return 0;
            case "Enumerable.Contains" when a is object?[] values&&fn is GenericInstanceMethod contains&&
                contains.GenericArguments[0].MetadataType==MetadataType.Int32:
                return I(values.Any(value=>I(value)==I(b)));
            case "Array.IndexOf": return Array.IndexOf((object[])a!, b);
            case "String.Concat": return string.Concat(args.Length==1 && a is object?[] parts?parts:args);
            case "String.IsNullOrEmpty": return I(First().Length == 0);
            case "Int32.ToString":
            case "Boolean.ToString":
            case "Object.ToString":
                return obj?.ToString() ?? "";
            case "PlayerPrefs.SetInt": case "PlayerPrefs.SetFloat": case "PlayerPrefs.SetString": preferences[First()] = b; return null;
            case "PlayerPrefs.GetInt": return preferences.Read(First()) ?? b ?? 0;
            case "PlayerPrefs.GetFloat": return Convert.ToSingle(preferences.Read(First()) ?? b ?? 0f);
            case "PlayerPrefs.GetString": return preferences.Read(First()) ?? b ?? "";
            case "PlayerPrefs.HasKey": return I(preferences.ContainsKey(First()));
            case "PlayerPrefs.DeleteKey": preferences.Remove(First()); return null;
            case "PlayerPrefs.DeleteAll": preferences.Clear(); return null;
            case "Globals.DeleteAll":
                // Fresh sandbox session. No existing campaign files or native preferences.
                var prefix = "Profile_" + preferences.Int("Profile") + "_";
                foreach (var k in preferences.Keys.Where(k => k.StartsWith(prefix)).ToArray()) preferences.Remove(k);
                return Execute((MethodDefinition)fn, obj, args);
            case "PlayerPrefs.Save": return null;
            case "GameObject.SetActive": self!["active"] = a; return null;
            case "Behaviour.get_isActiveAndEnabled":return I(self!.Int("enabled")!=0&&self.Child("gameObject").Int("active")!=0);
            case "GameObject.get_activeInHierarchy" when scene=="SchoolScene"&&root.Read("PowerUp") is Slot effect&&effect.Read("gameObject")==self:
                return I(self!.Int("active")!=0&&powerPanel.Int("active")!=0);
            case "GameObject.get_activeSelf":
            case "GameObject.get_activeInHierarchy":
                return self!.Int("active");
            case "SceneManager.LoadScene": requested = First(); return null;
            case "Application.get_loadedLevel" when script=="FunScript":return scene=="FunScene"?17:18;
            case "Application.LoadLevel" when script=="FunScript":requested=a is string level ? level : scene;return null;
            case "Application.Quit": requested = "Exit"; return null;
            case "Application.CanStreamedLevelBeLoaded": return I(buildScenes.Contains(First()));
            case "Application.get_streamingAssetsPath": return "";
            case "Path.Combine": return First() + "/" + b;
            case "File.Exists" when First()=="/Fun.txt"&&script is "WelcomeScript" or "FunScript":return I(FunSelector()!=null);
            case "File.ReadAllText" when First()=="/Fun.txt"&&script is "WelcomeScript" or "FunScript":return FunSelector()??"";
            case "File.Exists": return I(HasWeek(First()));
            case "PromptBarScript.ClearButtons" or "PromptBarScript.UpdateButtons" when script is "YandereScript" or "StreetManagerScript":
                return Run(type,name,self);
            case "PromptBarScript.ClearButtons":
                foreach (var o in self!.ArrayOf("Label")) if (o is Slot l) l["text"] = "";
                return null;
            case "Animation.get_Item": return self!.Child(First());
            case "Type.GetTypeFromHandle":return a;
            case "RuntimeHelpers.InitializeArray" when a is object?[] array && b is FieldDefinition field && field.Module==module:
                var initial=field.InitialValue;
                if(array.Length==0)return null;
                int stride=initial.Length/array.Length;
                if(stride*array.Length!=initial.Length)throw new InvalidDataException("Array initializer length mismatch");
                for(int j=0;j<array.Length;j++)
                    array[j]=stride switch{1=>(int)initial[j],2=>(int)BitConverter.ToInt16(initial,j*2),4=>BitConverter.ToInt32(initial,j*4),8=>BitConverter.ToInt64(initial,j*8),_=>throw new InvalidDataException("Array width")};
                return null;
            case "Object.FindSceneObjectsOfType":
            case "Object.FindObjectsOfType": case "Component.GetComponentsInChildren":
            case "GameObject.GetComponentsInChildren":
                var kind=fn is GenericInstanceMethod generic?generic.GenericArguments[0].Name:(a as TypeReference)?.Name;
                return PanelObjects(kind,self,fn.Parameters.LastOrDefault()?.ParameterType.Name=="Boolean"&&Truth(args[^1]));
            // Side effects outside the compatibility surface. Never play or fetch media.
            case "AudioSource.Stop" when self!=null:
                self["time"]=0f;self["isPlaying"]=0;StopSpokenSource(self);return null;
            case "AudioSource.Play" when self?.Int("officeAudio")==1:
                self["time"]=0f;self["isPlaying"]=1;BindOfficeVoice(self);return null;
            case "AudioSource.Play" when self?.Int("episodeSource")==1:
                // The event binds its own clock and spatial anchor after Start.
                self["time"]=0f;self["isPlaying"]=1;return null;
            case "AudioSource.Play" when self!=null:
                self["time"]=0f;self["isPlaying"]=1;playing.Add(self);PlaySpokenSource(self);return null;
            case "RadioScript.TurnOff" when !inHearing&&self?.Int("setup")!=1:
            case "AudioSource.Stop":
            case "CameraEffectsScript.UpdateVignette":
            case "VoidGoddessScript.Start":
            case "StudentManagerScript.RemoveLowPolyEffect":
            case "YandereScript.UpdateSlouch":
            case "AudioSource.Play":
            case "Debug.LogError":
            case "Debug.LogWarning":
            case "Debug.Log":
            case "Transform.LookAt":
            case "Transform.Rotate":
            case "Application.OpenURL":
            case "GameObjectUtils.SetLayerRecursively":
            case "NormalBufferView.ApplyNormalView":
            case "NormalBufferView.DisableNormalView":
            case "NewSettingsScript.Start":
            case "NewSettingsScript.UpdateGraphics":
            case "PromptBarScript.UpdateButtons":
            case "CorkboardSchemeScript.UpdateDOF":
            case "CorkboardSchemeScript.UpdateAperture":
            case "HomeCameraScript.UpdateDOF":
            case "HomeCameraScript.UpdateAperture":
            case "HomeCameraScript.ResetChroma":
            case "HomeCameraScript.ResetBloom":
            case "HomeCameraScript.ReduceKnee":
            case "NewTitleScreenScript.ChangeTextOutline":
            case "NewTitleScreenScript.UpdateBloom":
            case "NewTitleScreenScript.UpdateDOF":
            case "NewTitleScreenScript.ResetVignette":
            case "QualitySettings.set_vSyncCount":
            case "Cursor.set_visible":
            case "Cursor.set_lockState":
            case "RenderSettings.set_skybox":
                skipped.Add(id); return null;
        }
        // Browser objects hold the non-rendering portion of the engine property state.
        if (call.Engine)
        {
            if (self != null && call.Setter)
            {
                if(name=="set_text"&&script=="YandereScript"){
                    if(self==dialogueSubtitle.Read("Label"))subtitleWrites++;
                    else if(self==social.Read("DialogueLabel"))socialWrites++;
                }
                if(name=="set_fillAmount" || name=="set_alpha")a=Math.Clamp(Convert.ToSingle(a),0f,1f);
                if(name=="set_alpha")self.Child("color")["a"]=a;
                if(name=="set_color" && a is Slot color)self["alpha"]=color.Read("a");
                if(type=="Transform"&&self.Int("story")==1&&a is Slot vector&&name is "set_position" or "set_localPosition" or "set_eulerAngles" or "set_localEulerAngles" or "set_rotation" or "set_localRotation"){
                    MovePart(self,name[4..],vector);return null;
                }
                self[call.Member] = a; return null;
            }
            if (self != null && call.Getter)
            {
                var field = call.Member;
                if (self.TryGetValue(field, out var found)) return found;
                if (field is "depth" or "loop" or "isPlaying") return 0;
                if (field is "text" or "name") return "";
                if (field == "color") return self[field] = new Slot { { "a", 1f } };
                if (field is "length" or "time" or "radius" or "speed" or "fillAmount" or "focusDistance" or "weight")return 0f;
                if (field is "alpha" or "pitch" or "volume") return 0f;
                if (field is "enabled" or "activeSelf" or "activeInHierarchy") return 0;
                return self.Child(field);
            }
        }
        // Dispatch calls back into the original managed assembly, including global accessors.
        var def=call.Definition;
        if (def != null) return Execute(def, obj, args);
        throw new NotSupportedException(fn.FullName);
    }
}
