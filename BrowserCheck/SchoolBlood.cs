using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    const int PoolAddress=4_000_000;
    Slot? activeSpawner;
    Slot BloodFloor=>police.Child("BloodParent");
    object?[] Pools=>BloodFloor.Read("children") as object?[]??[];

    void PoolFields(JsonElement fields,Slot script){
        foreach(var entry in fields.EnumerateObject())
            if(entry.Value.ValueKind is JsonValueKind.Number or JsonValueKind.String)
                script[entry.Name]=Decode(entry.Value);
    }

    void StartBlood(Resident p){
        var student=p.Script;
        var body=student.Child("Ragdoll");
        var spawner=body.Child("BloodPoolSpawner");
        if(spawner.Int("bound")!=0)return;
        var template=SchoolData.GetProperty("templates")[student.Int("Male")].GetProperty("blood");
        var saved=fuel;
        try{
            fuel=300000;
            PoolFields(template.GetProperty("spawner"),spawner);
            spawner["bound"]=1;
            spawner["Ragdoll"]=body;spawner["Hips"]=student.Read("Hips");
            spawner["BloodPool"]=new Slot();
            var sensor=body.Child("BloodSpawnerCollider");
            sensor["enabled"]=template.GetProperty("enabled").GetInt32();
            sensor["radius"]=template.GetProperty("sensor").GetSingle();
            spawner["MyCollider"]=sensor;
            var emitter=spawner.Child("gameObject");
            spawner["transform"]=emitter.Child("transform");
            // RagdollScript.Start decides which incidents activate the spawner.
            ContactBlock("RagdollScript","Start",body,0x00c4,0x0173);
            if(emitter.Int("active")==0)return;
            BloodFloor.Child("gameObject")["transform"]=BloodFloor;
            Run("BloodPoolSpawnerScript","Start",spawner);
        }finally{fuel=saved;}
    }

    Slot SpawnPool(Slot point){
        var spec=SchoolData.GetProperty("templates")[0].GetProperty("blood");
        var floor=BloodFloor;
        int serial=floor.Int("poolSerial")+1;
        floor["poolSerial"]=serial;
        var transform=new Slot{{"position",point},{"rotation",Rotation(0)},{"poolId",PoolAddress+serial}};
        var game=new Slot{{"name",spec.GetProperty("name").GetString()+"(Clone)"},{"layer",spec.GetProperty("layer").GetInt32()},
            {"tag","Puddle"},{"active",1},{"transform",transform},{"poolId",PoolAddress+serial}};
        var collider=new Slot{{"gameObject",game},{"transform",transform},{"tag","Puddle"},{"enabled",1},
            {"radius",spec.GetProperty("radius").GetSingle()}};
        var script=new Slot{{"gameObject",game},{"transform",transform},{"BloodPool",new Slot()},{"Flower",new Slot()},
            {"MyRenderer",new Slot()}};
        PoolFields(spec.GetProperty("fields"),script);
        transform["transform"]=transform;
        transform["parent"]=floor;
        transform["gameObject"]=game;
        transform["Collider"]=game["Collider"]=collider;
        transform["BloodPoolScript"]=game["BloodPoolScript"]=collider["BloodPoolScript"]=script;
        floor["children"]=Pools.Append(transform).ToArray();
        return game;
    }

    // The trigger messages compare the two original sphere radii. A stationary
    // source stays in its first pool and does not generate a second one.
    void PoolContacts(Slot spawner){
        var at=At(spawner.Child("transform"));
        var prior=spawner.Read("contacts") as object?[]??[];
        var contacts=new List<object?>();
        foreach(Slot? tr in Pools){
            if(tr==null||tr.Int("destroyed")!=0||tr.Int("foot")!=0)continue;
            var hit=tr.Child("Collider");
            float radius=spawner.Child("MyCollider").Num("radius")+hit.Num("radius")*tr.Child("localScale").Num("x");
            if(Vector3.DistanceSquared(at,At(tr))>radius*radius)continue;
            contacts.Add(hit);
            if(!prior.Contains(hit))Run("BloodPoolSpawnerScript","OnTriggerEnter",spawner,hit);
        }
        foreach(var hit in prior)
            if(!contacts.Contains(hit))Run("BloodPoolSpawnerScript","OnTriggerExit",spawner,hit);
        spawner["contacts"]=contacts.ToArray();
    }

    void AdvanceBlood(float dt){
        if(dt<=0)return;
        if(fallenStudents.Count==0&&Pools.Length==0){
            TickCleanup(dt);
            return;
        }
        var saved=(delta,scale,fuel,activeSpawner);
        try{
            delta=dt;scale=1;fuel=500000;
            foreach(var p in fallenStudents){
                var spawner=p.Script.Child("Ragdoll").Child("BloodPoolSpawner");
                if(spawner.Child("gameObject").Int("active")==0)continue;
                var marker=spawner.Child("transform");
                var position=At(p.Script.Child("Hips"));
                if(spawner.Int("NearbyBlood")>0&&spawner.Num("Timer")<=0&&spawner.Int("Falling")==0&&
                    spawner.Read("LastBloodPool") is Slot last&&last.Int("destroyed")==0&&
                    marker.Read("position") is Slot prior&&Pos(prior)==position)continue;
                marker["position"]=Values(position);
                PoolContacts(spawner);
                activeSpawner=spawner;
                Run("BloodPoolSpawnerScript","Update",spawner);
                activeSpawner=null;
            }
            foreach(Slot? tr in Pools){
                if(tr==null||tr.Int("destroyed")!=0)continue;
                if(tr.Read("overlap") is Slot detector){
                    if(detector.Int("enabled")!=0)Run("DuplicateFootprintDetectorScript","Update",detector);
                    continue;
                }
                var pool=tr.Child("BloodPoolScript");
                if(pool.Int("started")==0){
                    Run("BloodPoolScript","Start",pool);
                    pool["started"]=1;
                }
                if(pool.Int("Grow")!=0)Run("BloodPoolScript","Update",pool);
                CheckPoolEntry(tr);
            }
            TickCleanup(dt);
            if(Pools.Any(x=>x is Slot t&&t.Int("destroyed")!=0)){
                BloodFloor["children"]=Pools.Where(x=>x is Slot t&&t.Int("destroyed")==0).ToArray();
                Array.Clear(manager.ArrayOf("Blood"));
                Run("StudentManagerScript","UpdateBlood",manager);
            }
        }finally{(delta,scale,fuel,activeSpawner)=saved;}
    }

    bool CanSeePool(Resident p,Slot game){
        int key=game.Int("poolId");
        if(game.Int("destroyed")!=0||game.Int("active")==0||blockedEyes.Contains(key*256+p.Id)||
           p.Finished||p.Script.Int("Blind")!=0||p.Script.Int("TemporarilyBlind")!=0)return false;
        var to=At(game.Child("transform"))-p.Position;
        var facing=EyeForward(p,out var height);
        to.Y-=height;
        float range=p.Script.Num("VisionDistance");
        return to.LengthSquared()<=range*range&&Vector3.Dot(to,facing)>=0;
    }

    object? PoolView(){
        if(Pools.Length==0)return null;
        return Pools.OfType<Slot>().Select(tr=>{
            if(tr.Int("foot")>0)return MarkView(tr);
            var pool=tr.Child("BloodPoolScript");
            return new{id=tr.Int("poolId"),at=Coords(tr.Child("position")),size=tr.Child("localScale").Num("x"),
                radius=tr.Child("Collider").Num("radius"),turn=tr.Child("localEulerAngles").Num("y"),flower=pool.Child("MyRenderer").Read("material")==pool.Read("Flower")};
        });
    }
}
