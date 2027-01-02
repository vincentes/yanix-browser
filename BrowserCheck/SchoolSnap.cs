using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    // Only the loss controller owns this sequence. Do not resume the ordinary
    // timetable, school clock or interaction system after it gives control back.
    bool snapFrame,snapPrepared,snapLive,snapDoorsChanged;
    float snapLook;
    Slot snapHero=new(),snapRig=new(),snapLens=new();
    readonly List<(Resident Person,Slot Script)> snapActors=[];

    void ResetSnap(){
        snapPrepared=snapLive=snapDoorsChanged=false;
        snapActors.Clear();
        snapHero=new Slot();snapRig=new Slot();snapLens=new Slot();
    }

    void PrepareSnap(Slot cursor){
        ResetSnap();
        var sy=cursor.Child("SnappedYandere");
        var description=data.GetProperty("schoolLoss");
        if(!description.TryGetProperty("snapAnchors",out _)||nav==null||!people.TryGetValue(1,out var lead)||lead.Finished){
            sy.TryAdd("Weapons",Array.Empty<object?>());
            lossPanel["NoSnap"]=1;
            return;
        }
        cursor.Child("HeartbrokenCamera")["nearClipPlane"]=description.GetProperty("near").GetSingle();
        sy["StudentManager"]=manager;
        manager["SnappedYandere"]=sy;
    }

    static void SnapPart(Slot part,Slot? parent,Vector3 at,Quaternion rotation){
        part["story"]=1;
        part["parent"]=parent;
        part["localScale"]=Vec(1,1,1);
        MovePart(part,"localPosition",Values(at));
        MovePart(part,"localEulerAngles",AnglesOf(rotation));
    }

    void StartSnap(Slot cursor){
        snapPrepared=true;
        snapHero=cursor.Child("SnappedYandere");
        // Unity rewinds the outgoing non-looping loss clip. Otherwise the loss
        // script would request its old idle animation on every rise frame.
        root.Child("CharacterAnimation").Child(LossFall)["time"]=0f;
        var tr=root.Child("transform");
        snapHero["transform"]=tr;
        snapHero["MyAnim"]=root.Child("CharacterAnimation");
        snapHero["MyController"]=root.Child("MyController");
        SnapPart(snapRig,null,At(tr),Quaternion.CreateFromAxisAngle(Vector3.UnitY,Angle(tr)));
        snapLens=snapHero.Child("MainCamera").Child("transform");
        manager["MainCamera"]=snapLens;
        var pov=Pos(lossPanel.Child("ShoulderCamera").Child("NoticedPOV").Child("localPosition"));
        SnapPart(snapLens,snapRig,pov,Quaternion.Identity);
        AimPart(snapLens,Values(At(tr)+Vector3.UnitY*1.45f));
        foreach(var entry in data.GetProperty("schoolLoss").GetProperty("snapAnchors").EnumerateObject()){
            var v=entry.Value;
            var q=new Quaternion(v[3].GetSingle(),v[4].GetSingle(),v[5].GetSingle(),v[6].GetSingle());
            var owner=entry.Name is "SnapPOV" or "SnapFocus" or "SnapDestination"?cursor:snapHero;
            SnapPart(owner.Child(entry.Name),entry.Name=="SnapFocus"?snapLens:snapRig,Pos(PointOf(v)),q);
        }
        manager["SnappedStudents"]=1;
        var templates=SchoolData.GetProperty("templates");
        foreach(var p in order){
            var s=p.Script;
            if(p.Finished||s.Int("DeathType")!=0)continue;
            var t=templates[s.Int("Male")];
            var seed=t.GetProperty("SnapStudentScript");
            var ss=s.Child("SnapStudent");
            foreach(string field in new[]{"FearAnim","AttackAnims","StudentFear","SenpaiFear"})
                ss[field]=Decode(seed.GetProperty(field));
            var anim=s.Child("CharacterAnimation");
            var durations=t.GetProperty("eventMotions");
            foreach(string clip in ss.ArrayOf("AttackAnims").OfType<string>().Append((string)ss["FearAnim"]!).Append(s.Int("Male")!=0?"snapDie_00":"f02_snapDie_00"))
                if(clip!=""&&durations.TryGetProperty(clip,out var length))anim.Child(clip)["length"]=length.GetSingle();
            ss["Student"]=s;
            ss["MyAnim"]=anim;
            ss["transform"]=p.Transform;
            ss["enabled"]=0;
            snapActors.Add((p,ss));
        }
        // DoorScript.Start lazily registers the browser's doors in this array.
        // The original cursor activates eleven at a time on each confirmation.
        foreach(var d in doors.Values){
            d.TryAdd("enabled",d.Int("m_Enabled"));
            if(d.Int("Initialized")==0&&d.Int("enabled")!=0)Run("DoorScript","Start",d);
        }
    }

    void SnapHandoff(){
        snapLive=true;
        Run("SnappedYandereScript","Start",snapHero);
        foreach(var (p,ss) in snapActors){
            if(ss.Int("enabled")==0)continue;
            Run("SnapStudentScript","Start",ss);
            p.Script.Child("Head")["position"]=Values(At(p.Transform)+Vector3.UnitY*1.5f);
        }
        SnapPart(snapLens,snapRig,Pos(lossPanel.Child("Cursor").Child("SnapPOV").Child("localPosition")),Quaternion.CreateFromAxisAngle(Vector3.UnitX,15*ToRadians));
    }

    void StepSnapClip(Slot animator){
        if(animator.Read("clip") is not string name)return;
        var clip=animator.Child(name);
        float speed=clip.ContainsKey("speed")?clip.Num("speed"):1f;
        float t=clip.Num("time")+delta*scale*speed;
        float length=clip.Num("length");
        if(length>0&&t>=length)t=name.Contains("Idle")||name.Contains("Walk")?t%length:length;
        clip["time"]=t;
    }
    void StepSnapCursor(Slot cursor){
        if(!snapPrepared&&cursor.Int("Selected")==5&&cursor.Int("Options")==5&&key=="A"&&cursor.Child("MyLabel").Child("color").Num("a")>=1)
            StartSnap(cursor);
        if(snapPrepared)StepSnapClip(root.Child("CharacterAnimation"));
        int batch=manager.Int("OpenedDoors");
        Run("HeartbrokenCursorScript","Update",cursor);
        if(snapPrepared&&manager.Int("OpenedDoors")!=batch){
            var list=manager.ArrayOf("Doors");
            for(int i=batch;i<Math.Min(list.Length,manager.Int("OpenedDoors"));i++){
                if(list[i] is not Slot d||d.Int("Open")==0)continue;
                var saved=(delta,key,scale);
                try{
                    key="";scale=1;delta=.1f;
                    for(int k=0;k<24&&d.Num("Timer")<d.Num("TimeLimit");k++)Run("DoorScript","Update",d);
                }finally{(delta,key,scale)=saved;}
                snapDoorsChanged=true;
            }
        }
        if(snapPrepared&&cursor.Int("SnapSequence")!=0&&snapHero.Int("enabled")!=0)SnapHandoff();
    }

    void MoveSnap(Slot transform,Vector3 travel){
        if(nav==null)return;
        var pos=At(transform);
        travel.Y=0;
        if(travel.LengthSquared()<1e-10f)return;
        // The original timeout can place the controller at an elevated item
        // anchor. Rejoin the adjacent walkable floor on the first input.
        if(!nav.CanWalk(pos,pos)){
            int n=nav.Nearest(pos);
            if(n>=0&&Vector3.DistanceSquared(pos,nav.Point(n))<2.25f)pos=nav.Point(n);
        }
        int pieces=Math.Max(1,(int)Math.Ceiling(travel.Length()/.12));
        var step=travel/pieces;
        for(int i=0;i<pieces;i++){
            var target=nav.Ground(pos+step);
            if(nav.CanWalk(pos,target)){pos=target;continue;}
            var sx=nav.Ground(pos+new Vector3(step.X,0,0));
            if(nav.CanWalk(pos,sx))pos=sx;
            var sz=nav.Ground(pos+new Vector3(0,0,step.Z));
            if(nav.CanWalk(pos,sz))pos=sz;
        }
        transform["position"]=Values(pos);
    }

    object? SnapBinding(string id,Slot? self,object? a,object? b,object? c){
        switch(id){
            case "Object.Instantiate" when a==lossPanel.Child("Cursor").Read("ShatterPrefab"):
                return new Slot{{"ShatterSpawner",new Slot()}};
            case "Object.Instantiate" when a==snapHero.Read("BloodEffect")||a==snapHero.Read("StabBloodEffect")||a==snapHero.Read("DoIt"):
                return new Slot();
            case "Input.GetAxis" when a as string=="Mouse X":return snapLook;
            // Only story-camera rotations carry full Euler angles. Ordinary
            // school characters continue using the standard yaw binding.
            case "Quaternion.Slerp" when a is Slot from&&b is Slot to&&
                from.Read("angles") is Slot start&&to.Read("angles") is Slot finish:{
                static Quaternion RotationOf(Slot v)=>Quaternion.CreateFromYawPitchRoll(v.Num("y")*ToRadians,v.Num("x")*ToRadians,v.Num("z")*ToRadians);
                var r=AnglesOf(Quaternion.Slerp(RotationOf(start),RotationOf(finish),Math.Clamp(Convert.ToSingle(c),0,1)));
                return new Slot{{"angles",r},{"yaw",r.Num("y")*ToRadians}};
            }
            case "Transform.TransformDirection" when self==snapHero.Read("transform"):
                return Facing(Angle(self!));
            case "Transform.get_eulerAngles" when self==snapHero.Read("transform"):
                return Vec(0,Angle(self!)/ToRadians,0);
            case "Transform.set_eulerAngles" when self==snapHero.Read("transform")&&a is Slot angles:
                self!["rotation"]=Rotation(angles.Num("y")*ToRadians);
                return null;
            case "Transform.LookAt" when self!=null&&self.Int("story")==0&&a is Slot point:{
                var offset=Pos(point)-At(self);
                self["rotation"]=Rotation(MathF.Atan2(offset.X,offset.Z));
                return null;
            }
            case "Transform.set_parent" when self==snapLens&&a==snapHero.Read("transform"):
                SetParent(snapLens,snapRig);return null;
            case "CharacterController.Move" when self==snapHero.Read("MyController")&&a is Slot movement:
                MoveSnap(snapHero.Child("transform"),Pos(movement));
                return 0;
        }
        return unbound;
    }

    void StepSnap(){
        var tr=snapHero.Child("transform");
        StepSnapClip(snapHero.Child("MyAnim"));
        if(snapHero.Int("Attacking")!=0&&snapHero.Read("TargetStudent") is Slot target)
            target.Child("Student").Child("Head")["position"]=Values(At(target.Child("transform"))+Vector3.UnitY*1.5f);
        Run("SnappedYandereScript","Update",snapHero);
        if(requested!="")return;
        foreach(var (p,ss) in snapActors){
            StepSnapClip(ss.Child("MyAnim"));
            if(ss.Int("enabled")==0)continue;
            var diff=At(tr)-At(p.Transform);
            // Distant students only hold the same pose and turn toward the
            // player. Run the full controller on entry and within its range.
            if(diff.LengthSquared()>=16&&ss.Child("MyAnim").Read("clip") as string==ss.Read("FearAnim") as string){
                if(snapHero.Int("Attacking")==0)p.Transform["rotation"]=Rotation(MathF.Atan2(diff.X,diff.Z));
            }else Run("SnapStudentScript","Update",ss);
        }
        MovePart(snapRig,"position",tr.Child("position"));
        MovePart(snapRig,"eulerAngles",Vec(0,Angle(tr)/ToRadians,0));
    }

    object? SnapView(){
        var cursor=lossPanel.Child("Cursor");
        if(!snapPrepared)return null;
        bool ending=snapHero.Int("KillingSenpai")!=0;
        bool attack=snapHero.Int("Attacking")!=0;
        var tr=snapHero.Child("transform");
        var animation=snapHero.Child("MyAnim");
        string clip=animation.Read("clip") as string??"";
        var (eye,rotation,_)=WorldPart(snapLens);
        int tool=0;
        if(snapHero.Read("Knife") is Slot knife)
            tool=props.Values.FirstOrDefault(p=>p.Script==knife)?.Key??0;
        object? rows=null;
        if(snapDoorsChanged){
            rows=doors.Select(kv=>new object[]{
                kv.Key,kv.Value.Int("Open"),kv.Value.Int("Locked"),
                kv.Value.ArrayOf("Doors").OfType<Slot>().SelectMany(t=>new[]{
                    t.Child("localPosition").Num("x"),t.Child("localPosition").Num("z"),t.Child("localEulerAngles").Num("y")
                }).ToArray(),false
            });
            snapDoorsChanged=false;
        }
        return new {
            phase=ending?"end":attack?"attack":snapLive?"walk":cursor.Int("SnapSequence")!=0?"rise":"cracks",
            stage=snapHero.Int("AttackPhase"),cracks=cursor.Int("CracksSpawned"),timer=cursor.Num("SnapTimer"),live=snapLive,
            at=Coordinates(At(tr)),yaw=Angle(tr),clip,time=animation.Child(clip).Num("time"),
            armed=snapHero.Int("Armed")!=0,tool,doors=rows,
            actors=snapActors.Select(row=>{
                var (person,ss)=row;
                var anim=ss.Child("MyAnim");
                string motion=anim.Read("clip") as string??ss.Read("FearAnim") as string??"";
                bool visible=ss.Int("enabled")!=0||((attack||ending)&&snapHero.Read("TargetStudent")==ss);
                return new {id=person.Id,at=Coordinates(At(person.Transform)),yaw=Angle(person.Transform),clip=motion,time=anim.Child(motion).Num("time"),visible};
            }),
            glitch=snapHero.Child("Glitch1").Int("enabled")!=0?1f:Math.Clamp(snapHero.Child("Static").Num("Fade"),0,1),
            label=snapHero.Child("SNAPLabel").Read("text") as string??"",
            labelAlpha=Math.Clamp(snapHero.Child("SNAPLabel").Num("alpha"),0,1),
            prompt=snapHero.Child("SuicidePrompt").Num("alpha")>0,
            eye=Coordinates(eye),focus=Coordinates(eye+Vector3.Transform(Vector3.UnitZ,rotation))
        };
    }

    public string SchoolSnap(string button,int frames,float x,float z,float look){
        if(!SchoolLost||!snapLive)return "null";
        int count=Math.Clamp(frames,0,30);
        var saved=(horizontal,vertical,key,fuel,delta,scale);
        try{
            snapFrame=true;
            delta=1f/30;
            horizontal=Math.Clamp(x,-1,1);
            vertical=Math.Clamp(z,-1,1);
            snapLook=look/Math.Max(count,1);
            for(int i=0;i<count&&requested=="";i++){
                fuel=750000;
                key=i==0?button:"";
                StepSnap();
            }
        }finally{
            snapFrame=false;snapLook=0;
            (horizontal,vertical,key,fuel,delta,scale)=saved;
        }
        return SchoolLoss("",0);
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolSnap(string button,int frames,float x,float z,float look)=>live!.SchoolSnap(button,frames,x,z,look);
}
