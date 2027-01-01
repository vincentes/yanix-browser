using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void TestVent(string[] args,bool supplied=false){
        var row=data.GetProperty("locations").GetProperty(scene).GetProperty("278490").GetProperty("at");
        var pos=new Vector3(row[0].GetSingle(),MathF.Floor(row[1].GetSingle()/4)*4,row[2].GetSingle());
        var vent=items["VentilationSystemScript"];
        JsonElement Step(string button="")=>JsonDocument.Parse(SchoolRival(button,.05f,pos.X,pos.Y,pos.Z,0,false)).RootElement;
        void Tap(string button){Step();Step(button);}
        var prompt=Step();
        Console.WriteLine($"Vent {prompt}");
        EventRequire(prompt.GetProperty("available").GetBoolean()&&prompt.GetProperty("key").GetString()=="Q","No rooftop control");
        for(int i=0;i<22&&vent.Int("Show")==0;i++)Step("B");
        Step();
        Console.WriteLine($"Vent opening {vent.Int("Show")} room {vent.Int("RoomID")} available {vent.Int("CanStink")} floor {vent.Int("Floor")} at {pos}");
        EventRequire(vent.Int("Show")!=0&&root.Int("CanMove")==0&&vent.Int("RoomID")==3,"Ventilation UI");
        EventRequire((vent.Int("CanStink")!=0)==supplied,"Supply check");
        Tap("X");Tap("X");
        EventRequire(vent.Int("Floor")==3,"Change floor");
        bool classic=manager.Int("Eighties")!=0;
        if(classic)EventRequire(vent.ArrayOf("Floor3RoomNames")[3]?.ToString()=="Newspaper Club","Classic newspaper room");
        if(supplied)EventRequire((vent.Int("CanStink")!=0)==classic,"Third floor restriction");
        if(!classic||!supplied){
            Tap("A");
            EventRequire(vent.Int("Show")!=0&&Clouds.Length==0,"Disallowed room emitted cloud");
        }
        Tap("Left");
        EventRequire(vent.Int("RoomID")==2,"Room highlight");
        Tap("Down");
        EventRequire(vent.Int("RoomID")==6,"West wing room");
        Tap("X");
        EventRequire(vent.Int("Floor")==1&&vent.Int("CanStink")==0,"Counselor restriction");
        Tap("Up");Tap("Right");Tap("X");
        EventRequire(vent.Int("RoomID")==3&&vent.Int("Floor")==2,"Second floor selection");
        Tap(supplied?"A":"B");
        EventRequire(root.Int("CanMove")!=0&&vent.Int("Show")==0,"Ventilation did not close");
        if(!supplied)return;
        EventRequire(Clouds.Length==1&&root.Read("PickUp")==null,"Missing rooftop delivery");
        var cloud=(Slot)Clouds[0]!;
        var tr=cloud.Child("transform");
        var at=At(tr);
        var target=At((Slot)vent.ArrayOf("Rooms")[3]!)+Vector3.UnitY*4;
        Console.WriteLine($"Vent location {at} expected {target} size {Pos(cloud.Child("halfSize"))} rotation {tr.Child("localRotation").Num("y")}");
        EventRequire(at.LengthSquared()>40&&Vector3.Distance(target,at)<1e-4f,"Room position");
        var item=JsonDocument.Parse(SchoolWorkbench("",.05f,[pos.X,pos.Y,pos.Z,0],[])).RootElement;
        EventRequire(!item.GetProperty("carrying").GetBoolean()&&item.GetProperty("pose").ValueKind==JsonValueKind.Null,"Consumed supply still available");
        var sensor=people[22];
        SetPhase(sensor,2);
        sensor.Position=at+Vector3.UnitX*5;
        sensor.Transform["position"]=SoundPoint(sensor.Position);
        Destination(sensor);
        ReactionFrame(.05f,[pos.X,pos.Y,pos.Z,0,0,0,0,0,0],[]);
        EventRequire(sensor.Script.Int("SmeltIt")!=0,"Room collider orientation");
        TestCloud([..args,"room"],cloud);
    }
}
