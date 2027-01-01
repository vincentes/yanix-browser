using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void TestWeaponCase(string[] args){
        JsonElement Use(int command=-1)=>JsonDocument.Parse(
            Carry(command<0?"List":"Case",command)).RootElement.GetProperty("weaponCase");
        void Save(){
            var snapshot=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[0,8,-32,0,-0.2,3,0,1]"))!;
            SchoolResume(1,snapshot);
        }
        var initial=Use();
        EventRequire(!initial.GetProperty("open").GetBoolean()&&initial.GetProperty("steal").GetBoolean(),"Initial case");
        EventRequire(!Use(1).GetProperty("open").GetBoolean()&&!Use(2).GetProperty("open").GetBoolean(),"Missing case lock");
        if(args.Contains("legacy")){
            inventory.Remove("weaponCase");
            Save();
            EventRequire(Use().GetProperty("steal").GetBoolean(),"Older inventory not upgraded");
        }
        bool pick=args.Contains("pick");
        if(pick)inventory["LockPicks"]=1;
        else{
            var found=Use(0);
            EventRequire(found.GetProperty("unlocked").GetBoolean()&&!found.GetProperty("visible").GetBoolean(),"Case key");
            Save();
            EventRequire(Use().GetProperty("unlocked").GetBoolean(),"Key on resume");
        }
        var opened=Use(pick?2:1);
        EventRequire(opened.GetProperty("open").GetBoolean()&&!opened.GetProperty("steal").GetBoolean()&&
            opened.GetProperty("rotation").GetSingle()<=-179.9f&&inventory.Int("LockPicks")==0,"Case latch");
        Save();
        EventRequire(Use().GetProperty("open").GetBoolean(),"Open latch on resume");
        inventory["LockPicks"]=1;
        Use(2);
        EventRequire(inventory.Int("LockPicks")==1,"Consumed a pick twice");
        Console.WriteLine($"WEAPON CASE {(pick?"pick":"key")} {opened}");
    }

    void TestToolPhysics(){
        var body=root.Child("transform");
        const int knife=277223,bat=275676;
        var tool=props[knife].Script;
        var home=At(tool.Child("transform"));
        var bag=JsonDocument.Parse(Carry("List",0)).RootElement.GetProperty("props").EnumerateArray();
        var reach=bag.Where(p=>p.GetProperty("active").GetBoolean()).ToDictionary(
            p=>p.GetProperty("id").GetInt32(),p=>p.GetProperty("distance").GetSingle());
        EventRequire(reach[knife]==1&&reach.Values.Any(r=>r==.5f)&&reach.Values.All(r=>r>0),"Pickup radii");
        void AtPose(Vector3 position,float yaw=0){
            body["position"]=Values(position);
            body["rotation"]=Rotation(yaw);
        }
        Vector3 Drop(int key=knife){
            Carry("Take",key);
            Carry("Drop",0);
            EventRequire(OnFloor(props[key]),"Dropped object unavailable");
            return At(props[key].Script.Child("transform"));
        }
        AtPose(home-Vector3.UnitZ*.2f);
        EventRequire(Drop()==home&&tool.Child("MyRigidbody").Int("isKinematic")==1&&
            tool.Child("MyCollider").Int("isTrigger")==1&&!Detectable(props[knife]),"Rack snap was overwritten");
        var upper=new Vector3(-29.25f,4,-36.25f);
        AtPose(upper);
        var high=Drop();
        EventRequire(Vector3.Distance(high,upper+new Vector3(0,.08f,.75f))<.001f&&Detectable(props[knife]),"Upper storey");
        var wall=new Vector3(-13.25f,0,-36.25f);
        AtPose(wall);
        var clipped=Drop();
        EventRequire(clipped.Z<wall.Z+.3f&&nav!.CanWalk(wall,clipped),"Dropped through wall");
        var ramp=new Vector3(-25.25f,1.831f,-21.25f);
        AtPose(ramp,MathF.PI/2);
        var slope=Drop();
        EventRequire(MathF.Abs(slope.X+24.5f)<.001f&&MathF.Abs(slope.Y-1.4955f)<.003f,"Ramp support "+slope);
        var hall=new Vector3(-4,0,-25);
        AtPose(hall);
        root["h"]=.5f;
        var moving=Drop();
        root["h"]=0f;
        EventRequire(Vector3.Distance(moving,hall+Vector3.UnitY*.08f)<.001f,"Running drop at feet");
        Carry("Take",knife);
        CarryInput("Drop",0,0,[.24f,1,1]);
        EventRequire(MathF.Abs(At(tool.Child("transform")).Z-hall.Z-.24f)<.001f,"Closed panel");
        EventRequire(MathF.Abs(Drop().Z-hall.Z-.75f)<.001f,"Stale panel contact");
        AtPose(wall);
        Carry("Take",bat);
        Carry("Menu",1);
        var longDrop=At(props[bat].Script.Child("transform"));
        EventRequire(OnFloor(props[bat])&&longDrop.Z<wall.Z+.3f&&nav!.CanWalk(wall,longDrop),"Long tool menu release");
        AtPose(upper);
        Carry("Take",knife);
        int slot=root.Int("Equipped");
        for(int i=0;i<6;i++)WeaponHold(slot,.1f);
        EventRequire(OnFloor(props[knife])&&At(tool.Child("transform"))==high,"Number-key release disagrees with direct drop");
        foreach(var (from,to) in new (Vector3,Vector2)[]{
            (new(-65,0,-32),new(-63,-26.5f)),(new(6,0,110),new(0,99.5f)),(new(-25,4,72),new(-16,72))
        }){
            AtPose(from);
            var relocated=Drop();
            EventRequire(new Vector2(relocated.X,relocated.Z)==to&&
                nav!.FloorBelow(relocated) is float level&&MathF.Abs(relocated.Y-level-.08f)<.001f,
                "Unrecoverable drop "+relocated);
        }
        Console.WriteLine($"TOOLS pickup {reach.Count}, rack {home}, wall {clipped}, upper {high}, ramp {slope}, moving {moving}");
    }
}
