using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;
using Mono.Cecil;

sealed partial class Player
{
    // This scene type has both an interactive 3D camera and a UI camera. Bind
    // each component to the actual scene object before running its lifecycle.
    bool side;
    Slot? sideCamera;
    float lookX,lookY;
    readonly HashSet<string> heldSide=[];
    readonly HashSet<string> liftedSide=[];
    readonly Dictionary<string,Slot> sceneObjects=new();
    readonly Dictionary<string,List<Slot>> sideScripts=new();
    void BindSide(){
        side=false;
        heldSide.Clear();liftedSide.Clear();
        sceneObjects.Clear();sideScripts.Clear();
        sideCamera=null;
        lookX=lookY=0;
        if(!data.TryGetProperty("story",out var stories)||!stories.TryGetProperty(scene,out var info)||
            !info.TryGetProperty("components",out var components))return;
        side=true;scale=1;horizontal=vertical=0;
        if(preferences.Int("Profile_0_Sensitivity")==0)preferences["Profile_0_Sensitivity"]=3;
        foreach(var pair in info.GetProperty("objects").EnumerateObject()){
            var tr=Node(0,long.Parse(pair.Name));
            var go=tr.Child("gameObject");
            string name=pair.Value[0].GetString()!;
            go["name"]=tr["name"]=name;
            go["layer"]=pair.Value[1].GetInt32();
            if(ActivePart(tr)||!sceneObjects.ContainsKey(name))sceneObjects[name]=go;
        }
        foreach(var pair in info.GetProperty("children").EnumerateObject()){
            var transform=Node(0,long.Parse(pair.Name));
            transform["children"]=pair.Value.EnumerateArray().Select(r=>(object?)Node(0,r.GetInt64())).ToArray();
        }
        foreach(var pair in components.EnumerateObject()){
            var part=Node(0,long.Parse(pair.Name));
            var tr=Node(0,pair.Value[0].GetInt64());
            var go=tr.Child("gameObject");
            string name=pair.Value[1].GetString()!;
            part["transform"]=tr;
            part["gameObject"]=go;
            part["name"]=go["name"];
            part["kind"]=name;
            if(!part.ContainsKey("enabled"))part["enabled"]=1;
            tr[name]=go[name]=part;
            if(!sideScripts.TryGetValue(name,out var group))sideScripts[name]=group=[];
            group.Add(part);
        }
        foreach(var pair in info.GetProperty("cameras").EnumerateObject()){
            var camera=Node(0,long.Parse(pair.Name));
            camera["fieldOfView"]=pair.Value[1].GetSingle();
            camera["enabled"]=I(pair.Value[2].GetBoolean());
            camera["nearClipPlane"]=pair.Value.GetArrayLength()>3?pair.Value[3].GetSingle():.1f;
            camera["farClipPlane"]=pair.Value.GetArrayLength()>4?pair.Value[4].GetSingle():100f;
            camera["aspect"]=(float)width/height;
            if(camera.Read("name") is "Main Camera" or "MainCamera" or "RenderCamera")sideCamera=camera;
        }
        if(Stealth){
            // The stage binds the skinned mesh to the live character skeleton.
            // Keep its renderer on the same accessory for the outfit scripts.
            foreach(var accessory in SideGroup("RiggedAccessoryAttacher")){
                var renderer=accessory.Child("newRenderer");
                renderer["gameObject"]=accessory["gameObject"];
                renderer["transform"]=accessory["transform"];
                renderer["materials"]=new object[]{renderer.Child("material"),new Slot(),new Slot(),new Slot()};
                renderer["enabled"]=1;
            }
        }
        SideGeometry(info);
        BindSequence(info);
        if(script=="CustomModeScript"){
            foreach(var key in new[]{"StudentChanCosmetic","StudentKunCosmetic"}){
                var cosmetic=root.Child(key);
                var renderer=cosmetic.Child("MyRenderer");
                cosmetic["DefaultMaterials"]=renderer["materials"]=new object[]{renderer.Child("material"),new Slot(),new Slot(),new Slot()};
            }
        }
        if(script=="DreamYandereScript"&&items.TryGetValue("GlassShardSpawnerScript",out var glass)){
            root["GlassShardSpawner"]=glass;
            if(glass.Int("enabled")!=0&&ActivePart(glass.Child("transform"))){
                foreach(Slot child in glass.Child("BrokenGlassParent").ArrayOf("children").OfType<Slot>())
                    child.Child("gameObject")["storyPart"]=child.Int("storyId");
                fuel=3500000;
                Run("GlassShardSpawnerScript","Start",glass);
            }
        }
        fuel=1500000;
    }
    object? SideBinding(string id,MethodReference fn,Slot? self,object?[] args){
        object? a=args.ElementAtOrDefault(0);
        if(Stealth){
            var tool=AimBinding(id,self,args);
            if(!ReferenceEquals(tool,unbound))return tool;
        }
        if(script=="PortraitSceneManagerScript"){
            var capture=PortraitBinding(id,self,a);
            if(!ReferenceEquals(capture,unbound))return capture;
        }
        string button=a?.ToString()??"";
        switch(id){
            case "Color.op_Equality":case "Color.op_Inequality":
                var ca=(Slot)a!;var cb=(Slot)args[1]!;
                bool same=new[]{"r","g","b","a"}.All(component=>MathF.Abs(ca.Num(component)-cb.Num(component))<1e-5f);
                return I(same==(id=="Color.op_Equality"));
            case "Application.get_loadedLevel" when Stealth:
                return Array.IndexOf(data.GetProperty("scenes").EnumerateArray().Select(e=>e.GetString()).ToArray(),scene);
            case "SceneManager.LoadScene" when Stealth&&a is int number:
                requested=data.GetProperty("scenes")[number].GetString()!;
                return null;
            case "Highlighter.ConstantOnImmediate" when Stealth:
                self!["color"]=a;self["enabled"]=1;return null;
            case "MonoBehaviour.StartCoroutine" when self?.Read("kind") is "OutlineScript":
                // UpdateOutline repeats the same color after a delay.
                return new Slot();
            case "Debug.DrawLine":case "Debug.DrawRay":return null;
            case "Vector3.Angle":{
                var left=PointOf((Slot)a!);var right=PointOf((Slot)args[1]!);
                float d=left.Length()*right.Length();
                return d<1e-7?0f:MathF.Acos(Math.Clamp(Vector3.Dot(left,right)/d,-1f,1f))/ToRadians;
            }
            case "Physics.Linecast" when args.Length>=3&&args[2] is LocalAddress or Slot:{
                var from=PointOf((Slot)a!);var to=PointOf((Slot)args[1]!);
                int mask=args.Length>3?I(args[3]):-1;
                float distance=BlockDistance(from,to,out var collision,0,mask);
                var result=args[2] as Slot??new Slot();
                if(distance>=0){
                    result["distance"]=distance;
                    result["point"]=Values(from+Vector3.Normalize(to-from)*distance);
                    result["collider"]=collision!.Collider;
                }else if(Stealth&&mask==-1&&Vector3.Distance(to,WorldPart(StealthActor.Child("transform")).Position)<1.7f){
                    result["distance"]=Vector3.Distance(from,to);
                    result["point"]=Values(to);
                    result["collider"]=StealthActor["MyController"];
                }else return 0;
                if(args[2] is LocalAddress hit)hit.Values[hit.Index]=result;return 1;
            }
            case "Mathf.SmoothDamp":return ArcadeRuntime.SmoothDamp(args,delta*scale);
            case "Mathf.Tan":return MathF.Tan(Convert.ToSingle(a));
            case "RPG_Camera.CharacterFade":return null;
            case "Physics.Linecast" when args.Length==2:return I(BlockDistance(PointOf((Slot)a!),PointOf((Slot)args[1]!))>=0);
            case "Bounds.Contains" when self!=null&&sideBounds.TryGetValue(self,out var bounds):return I(bounds.Contains(PointOf((Slot)a!)));
            case "Quaternion.Euler":
                var ang=a as Slot??Vec(Convert.ToSingle(a),Convert.ToSingle(args[1]),Convert.ToSingle(args[2]));
                return new Slot{{"angles",ang},{"yaw",ang.Num("y")*ToRadians}};
            case "Quaternion.op_Multiply" when args[1] is Slot vector&&a is Slot quat:
                var r=quat.Read("angles") as Slot??Vec(0,quat.Num("yaw")/ToRadians,0);
                return Values(Vector3.Transform(PointOf(vector),Quaternion.CreateFromYawPitchRoll(r.Num("y")*ToRadians,r.Num("x")*ToRadians,r.Num("z")*ToRadians)));
            case "Input.GetMouseButtonDown":return I(key=="Click"+button);
            case "Input.GetMouseButton":return I(heldSide.Contains("Click"+button));
            case "Input.GetMouseButtonUp":return I(liftedSide.Contains("Click"+button));
            case "RuntimeWorldLabels.HideLabels":return null;
            case "YandereScript.LoadOriginalTextures" or "YandereScript.SaveOriginalTextures" or "YandereScript.GrabCustomTextures"
              or "YandereScript.UpdateHair" or "YandereScript.UpdateHairColor" or "YandereScript.UpdateEyeType"
              or "YandereScript.UpdateEyeColor" or "YandereScript.UpdateEyewear" or "YandereScript.UpdateAccessory"
              or "YandereScript.UpdateBust" or "YandereScript.UpdateStockings" or "CosmeticScript.Start"
              or "CosmeticScript.GrabCustomTextures" or "CosmeticScript.LoadOriginalTextures" or "UniformSetterScript.Start" or "YandereScript.SetUniform" or "YandereScript.BecomeRyoba" or "StudentScript.DisableProps" or "StudentScript.DisableMaleProps" or "StudentScript.DisableFemaleProps" or "StudentScript.SetSplashes" or "CustomModeScript.DestroyComponentsInChildren" or "CosmeticScript.SaveOriginalTextures" or "CustomModeScript.UpdateDOF" when script=="CustomModeScript":skipped.Add(id);return null;
            case "Array.Sort" when args.Length==4:
                Array.Sort((Array)a!,(Array)args[1]!,I(args[2]),I(args[3]));return null;
            case "Transform.Rotate" when script=="CustomModeScript"&&self?.Int("story")==1&&a is Slot euler:
                MovePart(self,"localEulerAngles",AnglesOf(PartRotation(self)*Quaternion.CreateFromYawPitchRoll(
                    euler.Num("y")*ToRadians,euler.Num("x")*ToRadians,euler.Num("z")*ToRadians)));return null;
            case "Input.GetKey" when script=="CustomModeScript"&&button is "up" or "down" or "left" or "right":
                var label=char.ToUpperInvariant(button[0])+button[1..];
                return I(heldSide.Contains(label)||key==label);
            case "Input.GetButton":
            case "Input.GetKey":
                return I(button!=""&&(button==key||heldSide.Contains(button)));
            case "Input.GetButtonUp":case "Input.GetKeyUp":return I(liftedSide.Contains(button));
            case "Input.GetKeyDown" when button=="27":return I(key=="B"||key=="Escape");
            case "GameObject.GetComponent" when script=="CustomModeScript"&&fn is GenericInstanceMethod optional&&optional.GenericArguments[0].Name=="UIInputOnGUI":
                return null;
            case "GameObject.Find":return sceneObjects.GetValueOrDefault(button);
            case "Component.GetComponent" when fn is GenericInstanceMethod get&&self?.Read("gameObject") is Slot parent&&parent.Read(get.GenericArguments[0].Name) is Slot other:
                return other;
            case "Object.Instantiate" when script=="CustomModeScript"&&a is Slot model:{
                var go=(Slot)SpawnDisplay(model,args.ElementAtOrDefault(1) as Slot,args.ElementAtOrDefault(2) as Slot)!;
                go["gameObject"]=go;
                var tr=go.Child("transform");
                tr["gameObject"]=go;
                var child=new Slot();
                child.Child("UILabel")["transform"]=child;
                tr["children"]=new object?[]{child};
                tr["transform"]=tr;
                var marker=go.Child("MapIconScript");
                marker.Child("ArrowParent");
                marker.Child("Label");
                return go;
            }
            case "GameObject.get_activeInHierarchy" when self?.Read("transform") is Slot part:
                return I(ActivePart(part));
            case "Camera.get_main":return sideCamera;
            case "Transform.get_right" when self?.Int("story")==1:return Values(Vector3.Transform(Vector3.UnitX,WorldPart(self).Rotation));
            case "Transform.get_forward" when self?.Int("story")==1:return Values(Vector3.Transform(Vector3.UnitZ,WorldPart(self).Rotation));
            case "Transform.get_up" when self?.Int("story")==1:return Values(Vector3.Transform(Vector3.UnitY,WorldPart(self).Rotation));
            case "Transform.TransformDirection" when self?.Int("story")==1&&a is Slot v:return Values(Vector3.Transform(PointOf(v),WorldPart(self).Rotation));
            case "CharacterController.Move" when self?.Read("transform") is Slot tr && a is Slot motion:
                MoveSide(tr,motion);
                return 0;
            case "Input.GetAxis":case "Input.GetAxisRaw":
                if(button=="LT"||button=="RT")return heldSide.Contains(button)?1f:0f;
                if(button=="Mouse ScrollWheel")return key=="WheelUp"?.1f:key=="WheelDown"?-.1f:0f;
                if(button=="Mouse X")return lookX;
                if(button=="Mouse Y")return lookY;
                break;
            case "Screen.get_currentResolution":return new Slot{{"width",width},{"height",height}};
            case "RenderSettings.set_ambientIntensity":
            case "CamShotHandler.UpdateDOF":
            case "StalkerIntroScript.UpdateDOF":case "AsylumIntroScript.UpdateDOF":
            case "StalkerIntroScript.SetVignetteBlack":case "AsylumIntroScript.SetVignetteBlack":
            case "DreamYandereScript.UpdateDOF":
                skipped.Add(id);return null;
            case "Object.Instantiate" when script=="DreamYandereScript" && a is Slot original:
                return SpawnDisplay(original,args.ElementAtOrDefault(1) as Slot,args.ElementAtOrDefault(2) as Slot);
        }
        return unbound;
    }
    void MoveSide(Slot tr,Slot motion){
        var p=WorldPart(tr).Position;
        var movement=new Vector3(motion.Num("x"),0,motion.Num("z"));
        if(movement.LengthSquared()>0)
            MovePart(tr,"position",Values(Stealth?SideMove(p,movement,tr.Child("CharacterController")):p+movement));
    }
    void StepSide(){
        if(Stealth){StealthStep();return;}
        if(script=="PortraitSceneManagerScript"){
            Run(script,"Update",root);
            if(requested=="")Run("StudentManagerScript","Update",items["StudentManagerScript"]);
            return;
        }
        if(script=="CamShotHandler"){
            Sequence();
            // The fade is clamped by UISprite on each assignment. The early
            // exit needs the same fade direction as the final camera shot.
            if(root.Int("EndEarly")!=0)root["FadeOut"]=1;
        }
        Run(script,"Update",root);
        if(script is "DreamYandereScript" or "CustomModeScript")Run(script,"LateUpdate",root);
    }
    void SideState(Slot state){
        state["side"]=true;
        if(script=="PortraitSceneManagerScript"){
            PortraitState(state);
        }
        if(script=="DreamYandereScript"){
            var spawner=root.Child("GlassShardSpawner");
            state["glass"]=spawner.Int("enabled")!=0&&ActivePart(spawner.Child("transform"));
            state["environment"]=Coords(root.Child("Environment").Child("localPosition"));
        }
        state["timer"]=root.Num("Timer");
        state["dark"]=root.Child("Darkness").Num("alpha");
        state["circle"]=root.Child("Circle").Num("fillAmount");
        if(sideCamera?.Read("transform") is Slot cam){
            state["view"]=Basis(cam);
            state["fov"]=sideCamera.Num("fieldOfView");
        }
        if(root.Read("transform") is Slot tr)state["body"]=Basis(tr);
        if(script=="CustomModeScript"){
            var prompt=root.Child("PromptBar");
            state["prompts"]=prompt.Int("Show")==0?Array.Empty<string>():prompt.ArrayOf("Label").Select(l=>(l as Slot)?.Read("text") as string??"").ToArray();
            PreviewCustom(state);
            state["initial"]=root.Int("InitialSelected");
            state["selected"]=root.Int("Selected");
            state["field"]=root.Int("OptionSelected");
            state["female"]=root.Int("FemaleUniform");
            state["male"]=root.Int("MaleUniform");
            state["typing"]=root.Int("PlayerIsTyping")!=0;
            state["edit"]=new[]{"Initializing","ViewingStudents","EditingStudent","EditingCosmetic","EditingDetails","EditingOpinions","EditingPortrait","EditingSchedule","EditingLocations","EditingMisc","EditingReputation","ViewingRivals","EditingRivals","Miscellaneous","Finalizing"}.Where(k=>root.Int(k)!=0).ToArray();
            state["confirm"]=root.Child("ConfirmResetPanel").Num("alpha");
            state["zoom"]=root.Int("Zoom")!=0;
            state["club"]=root.Child("ClubLabel").Read("text");
        }
        if(Stealth)StealthState(state);
        if(script=="CamShotHandler")SwordSequenceState(state);
        state["parts"]=storyNodes.Where(p=>p.Value.Int("positionSet")!=0||p.Value.Int("eulerAnglesSet")!=0)
            .ToDictionary(p=>p.Key,p=>new object?[]{
                p.Value.Int("positionSet")!=0?Coords(p.Value.Child("localPosition")):null,
                p.Value.Int("eulerAnglesSet")!=0?Coords(p.Value.Child("localEulerAngles")):null,
                p.Value.Int("parentSet")!=0?(p.Value.Read("parent") as Slot)?.Int("storyId"):null});
    }
    public string SideFrame(string pressed,string held,int count,float seconds,float x,float z,float mx,float my){
        if(side){
            count=Math.Clamp(count,1,180);
            liftedSide.UnionWith(heldSide);
            heldSide.Clear();
            heldSide.UnionWith(held.Split(',',StringSplitOptions.RemoveEmptyEntries));
            liftedSide.ExceptWith(heldSide);
            horizontal=Math.Clamp(x,-1,1);vertical=Math.Clamp(z,-1,1);
            lookX=mx/count;lookY=my/count;
            string start=scene;
            for(int i=0;i<count&&scene==start;i++){
                Step(i==0?pressed:"",seconds);
                liftedSide.Clear();
            }
            horizontal=vertical=lookX=lookY=0;
        }
        return JsonSerializer.Serialize(Snapshot());
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable]public static string SideFrame(string pressed,string held,int count,float seconds,float x,float z,float mx,float my)
        =>live!.SideFrame(pressed,held,count,seconds,x,z,mx,my);
}
