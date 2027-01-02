using Microsoft.JSInterop;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    readonly List<Resident> fallenStudents=[];
    // Colliders are addressed in the same namespace as the student roster.
    // A sight query for a body uses a lower endpoint than one for the player.
    void RegisterEvidence(Resident resident){
        var student=resident.Script;
        // A tranquil student shares the ragdoll and carrying controls, but
        // must not be reported as a corpse or generate a blood pool.
        if(student.Int("DeathType")==0&&student.Int("Tranquil")==0||fallenStudents.Contains(resident))return;
        if(student.Read("FallMotion")==null&&student.Child("CharacterAnimation").Read("clip") is string reply){
            student["FallMotion"]=reply;
            student["FallTime"]=student.Child("CharacterAnimation").Child(reply).Num("time");
        }
        var body=student.Child("Ragdoll");
        var hitboxes=body.Read("AllColliders") as object?[]??[];
        if(hitboxes.Length==0)body["AllColliders"]=hitboxes=new object?[1];
        if(hitboxes[0] is not Slot collider)hitboxes[0]=collider=new Slot();
        body["StudentID"]=resident.Id;
        body["Student"]=student;
        var game=collider.Child("gameObject");
        game["evidenceStudent"]=resident.Id;
        var marker=collider.Child("transform");
        body["Yandere"]=root;
        body.Child("Prompt")["transform"]=marker;
        game["transform"]=marker;
        marker["gameObject"]=game;
        // Reloading a carried or moving body reuses the sampled hip marker.
        if(body.Int("handlingBound")==0||marker.Read("position")==null)
            marker["position"]=Vec(resident.Position.X,resident.Position.Y+.3f,resident.Position.Z);
        marker.Child("parent").Child("parent").Child("parent")["RagdollScript"]=body;
        student.Child("Hips")["position"]=marker["position"];
        fallenStudents.Add(resident);
        StartBlood(resident);
        BindFallen(resident);
    }
    // RagdollScript contributes once on entry to the two metre radius. The
    // vision code uses this count when an observer finds a suspicious player
    // beside a body, even if they missed the earlier incident.
    void UpdateBodyProximity(){
        if(fallenStudents.Count==0)return;
        int saved=fuel;
        try{
            foreach(var resident in fallenStudents){
                if(resident.Script.Int("Tranquil")!=0||!VisibleBody(resident.Script.Child("Ragdoll")))continue;
                fuel=30000;
                ContactBlock("RagdollScript","Update",resident.Script.Child("Ragdoll"),0x124d,0x12e0);
            }
        }finally{fuel=saved;}
    }
    bool CanSeeEvidence(Resident p,Resident subject){
        if(subject.Script.Int("Tranquil")!=0||p==subject||p.Finished||p.Script.Int("Blind")!=0||p.Script.Int("TemporarilyBlind")!=0)return false;
        if(!VisibleBody(subject.Script.Child("Ragdoll"))||blockedEyes.Contains(subject.Id*256+p.Id))return false;
        var to=At(subject.Script.Child("Hips"))-p.Position;
        var forward=EyeForward(p,out var height);
        to.Y-=height;
        float sight=p.Script.Num("VisionDistance");
        return to.LengthSquared()<=sight*sight&&Vector3.Dot(to,forward)>=0;
    }
    public string SchoolWitnesses(float x,float y,float z,int stance,int[] blocked){
        playerPosition=new Vector3(x,y,z);
        playerStance=stance;
        blockedEyes.Clear();
        foreach(var id in blocked)blockedEyes.Add(id);
        return JsonSerializer.Serialize(order.Where(p=>p.Script.Int("WaterAway")==0&&SeesPlayer(p)).Select(p=>p.Id));
    }
    void WitnessAction(Slot target,int[] witnesses){
        var old=(delta,fuel,scale,reacting,visualStimulus);
        var wasAttacking=root.Read("Attacking");
        var prior=root.Read("TargetStudent");
        try{
            root["TargetStudent"]=target;
            root["Attacking"]=1;
            visualStimulus=true;
            foreach(int observer in witnesses.Distinct()){
                if(!people.TryGetValue(observer,out var person)||person.Finished||person.Script==target||
                    person.Script.Int("WitnessedMurder")!=0||!SeesPlayer(person))continue;
                TickReaction(person,1f/30);
            }
        }finally{
            root["TargetStudent"]=prior;
            root["Attacking"]=wasAttacking;
            (delta,fuel,scale,reacting,visualStimulus)=old;
        }
    }
}
public static partial class BrowserPlayer{
    [JSInvokable]public static string SchoolWitnesses(float x,float y,float z,int stance,int[] blocked)=>live!.SchoolWitnesses(x,y,z,stance,blocked);
}
