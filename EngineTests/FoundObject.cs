using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void TestFoundObject(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        var id=int.TryParse(args.ElementAtOrDefault(1),out int n)?n:21;
        var p=people[id];var s=p.Script;
        var wm=root.Child("WeaponManager");
        var choices=props.Values.Where(q=>q.Type=="WeaponScript").ToArray();
        var item=choices.First(q=>q.Key==(int.TryParse(args.ElementAtOrDefault(2),out int itemId)?itemId:277223));
        var weapon=item.Script;
        if(args.Contains("list")){
            foreach(var q in choices)Console.WriteLine($"Item {q.Key} {q.Name} {At(q.Script.Child("transform"))}");
            return;
        }
        var start=At(weapon.Child("transform"));
        var at=new Vector3(-4,0,-25);
        var eye=at-Vector3.UnitZ*2;
        p.Position=eye;p.Yaw=0;p.Path.Clear();p.Next=0;p.Paused=true;
        p.Transform["position"]=Values(eye);p.Transform["rotation"]=Rotation(0);
        s["Indoors"]=1;
        ObservePlayer(at.X,at.Y,at.Z,0,0,0,false,0,false,[]);
        Carry("Take",item.Key);
        if(args.Contains("dirty")){weapon.Child("Blood")["enabled"]=1;weapon["Bloody"]=weapon["Evidence"]=1;}
        if(!args.Contains("held"))Carry("Drop",0);
        EventRequire(Detectable(item)!=args.Contains("held"),"Unexpected initial detection state");
        if(!args.Contains("held"))EventRequire(Vector3.Distance(At(weapon.Child("transform")),at)<1f,
            "Dropped tool did not reach the student's floor");
        manager["CurrentID"]=p.Id-1;
        float[] player=[25,4,25,0,0,0,0,0,0];
        var blocked=order.Where(q=>q.Id!=id||args.Contains("wall")).Select(q=>item.Key*256+q.Id).ToArray();
        bool seen=false,inspected=false,carried=false,held=false,reported=false;
        // A walk all the way out to the sports field is longer than the
        // classroom route. Allow time for detours and stop on actual return.
        int budget=args.Contains("long")?1400:340;
        if(args.Contains("long")&&weapon.Int("Dangerous")==0&&!args.Contains("dirty"))
            budget=Math.Max(budget,500+(int)MathF.Ceiling(40*Vector3.Distance(start,at)));
        for(int frame=0;frame<budget;frame++){
            if(args.Contains("take")&&frame==22){
                Carry("Take",item.Key);
                EventRequire(InHand(weapon),"The player could not remove a tool before the inspection");
            }
            if(args.Contains("save")&&frame==25){
                var data=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[25,4,25,0,-0.3,3,0,1]"))!;
                SchoolResume(1,data);p=people[id];s=p.Script;
            }
            string result=ReactionFrame(.05f,player,blocked);
            if(ToolHolder(weapon)!=0)EventRequire(!OnFloor(item),"A carried tool was still on the floor");
            if(result.Contains("\"holder\":"+p.Id+","))
                EventRequire(ToolHolder(weapon)==p.Id,"Incorrect holder sent to browser");
            held|=ToolHolder(weapon)==p.Id;
            reported|=s.Int("ReportingBlood")!=0||s.Int("Fleeing")!=0;
            seen|=s.Int("WitnessedWeapon")!=0;
            inspected|=s.Int("InvestigatingBloodPool")!=0;
            carried|=s.Int("ReturningMisplacedWeapon")!=0;
            if(held&&frame>=1400&&ToolHolder(weapon)==0&&OnFloor(item)&&wm.Int("MisplacedWeapons")==0)break;
            if(args.Contains("verbose")&&frame%20==0)
                Console.WriteLine($"Evidence {frame} id={manager.Int("CurrentID")} noticed={s.Int("WitnessedWeapon")} blood={s.Int("WitnessedBloodyWeapon")} investigating={s.Int("InvestigatingBloodPool")} return={s.Int("ReturningMisplacedWeapon")} report={s.Int("ReportingBlood")} flee={s.Int("Fleeing")} alarm={s.Int("Alarmed")} waiting={s.Int("Distracted")} goal={s.Num("DistanceToDestination"):F1} pos={p.Position} {reactions.GetValueOrDefault(id).Clip} {s.Child("CharacterAnimation").Child((string)s["InspectBloodAnim"]!).Num("time"):F1}/{s.Child("CharacterAnimation").Child((string)s["InspectBloodAnim"]!).Num("length"):F1}");
        }
        bool restored=Vector3.Distance(start,At(weapon.Child("transform")))<.25f;
        bool invisible=args.Contains("wall")||args.Contains("held")||id==76;
        if(invisible)EventRequire(!seen&&!inspected&&!held,"A hidden or held tool was inspected");
        else {
            EventRequire(seen&&inspected,"The resident did not investigate the visible tool");
            if(args.Contains("take"))EventRequire(!carried&&!held&&!Examining(s),"Inspection did not end after pickup");
            // StudentScript checks Dangerous, not Suspicious. A clean
            // baseball bat and the scissors can both be returned.
            else if(id==21&&weapon.Int("Dangerous")==0&&weapon.Read("Origin")!=null&&!args.Contains("dirty")){
                EventRequire(carried&&held,$"The student never took {item.Name}");
                if(args.Contains("long"))EventRequire(restored&&wm.Int("MisplacedWeapons")==0&&
                    ToolHolder(weapon)==0&&OnFloor(item),$"{item.Name} never reached its original location");
            }else if(id==21)EventRequire(reported&&!held&&!carried,"A dangerous tool was picked up instead of reported");
        }
        Console.WriteLine($"Evidence checked seen={seen} inspect={inspected} carried={carried} restored={restored} count={wm.Int("MisplacedWeapons")} reported={reported} hand={held} report={police.Int("Called")}");
    }
}
