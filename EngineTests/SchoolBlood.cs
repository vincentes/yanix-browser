using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void TestFootprints(string[] args){
        fuel=300000;
        if(args.Contains("flower"))Run("GameGlobals","set_CensorBlood",null,1);
        bool bare=args.Contains("bare");
        if(bare)root["Hungry"]=1;
        var spill=SpawnPool(Vec(0,.012f,-42));
        spill.Child("BloodPoolScript")["StudentBloodID"]=22;
        float[] frame=[0,0,-44,0,0,0,0,0,0];
        var blocked=order.SelectMany(p=>new[]{p.Id,(PoolAddress+1)*256+p.Id}).ToArray();
        for(int i=0;i<42;i++)ReactionFrame(.1f,frame,blocked);
        EventRequire(SchoolFootfall(true,0,0,-44,0)=="false","Wet foot before contact");
        int Damp(bool left)=>root.Child(left?"LeftFootprintSpawner":"RightFootprintSpawner").Int("Bloodiness");
        frame[2]=-42;
        ReactionFrame(.05f,frame,blocked);
        int amount=Damp(true);
        EventRequire(amount>0&&amount==Damp(false),"Pool did not mark both shoes");
        EventRequire(SchoolFootfall(true,0,0,-42,0)=="true"&&Pools.Length==1&&Damp(true)==amount,"Duplicate inside pool");
        frame[2]=-41.4f;ReactionFrame(.05f,frame,blocked);
        EventRequire(SchoolFootfall(true,.08f,0,-41.4f,.2f)=="true"&&Pools.Length==2&&Damp(true)==amount-1,"No left print");
        EventRequire(SchoolFootfall(true,.08f,0,-41.4f,.6f)=="true"&&Pools.Length==2&&Damp(true)==amount-1,"Duplicate print");
        if(args.Contains("save")){
            var file=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[0,0,-41.4,0,-0.3,3,0,1]"))!;
            SchoolResume(1,file);
        }
        frame[2]=-40.8f;ReactionFrame(.05f,frame,blocked);
        EventRequire(SchoolFootfall(false,-.08f,0,-40.8f,-.2f)=="true"&&Pools.Length==3&&Damp(false)==amount-1,"No right print");
        var marks=JsonSerializer.SerializeToElement(PoolView());
        for(int i=1;i<=2;i++){
            var tr=(Slot)Pools[i]!;
            var graphic=tr.Child("mark");
            EventRequire(graphic.Int("StudentBloodID")==22&&marks[i].GetProperty("foot").GetInt32()==i,"Lost side or origin");
            EventRequire(marks[i].GetProperty("flower").GetBoolean()==args.Contains("flower"),"Wrong censorship setting");
            EventRequire(marks[i].GetProperty("bare").GetBoolean()==(bare&&!args.Contains("flower")),"Wrong shoe texture");
        }
        var viewer=people[21];
        viewer.Paused=true;viewer.Position=new(0,0,-44);viewer.Yaw=0;
        viewer.Transform["position"]=Values(viewer.Position);viewer.Transform["rotation"]=Rotation(0);
        var selected=(Slot)Pools[1]!;
        manager["CurrentID"]=97;
        var hidden=order.SelectMany(p=>Pools.OfType<Slot>().Where(t=>t!=selected||p.Id!=21)
            .Select(t=>t.Int("poolId")*256+p.Id).Append(p.Id)).ToArray();
        frame[0]=14;
        for(int i=0;i<58;i++)ReactionFrame(.05f,frame,hidden);
        EventRequire(viewer.Script.Read("BloodPool")==selected,"Visible footprint did not register");
        Console.WriteLine($"Footprints left={Damp(true)} right={Damp(false)} identified={selected.Int("poolId")} {marks}");
    }

    public void TestPool(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if(args.Contains("steps")){TestFootprints(args);return;}
        int id=int.TryParse(args.ElementAtOrDefault(2),out int n)?n:21;
        var p=people[id];var s=p.Script;
        var origin=new Vector3(-4,0,-25);
        var target=people[22];
        if(args.Contains("garden")){
            var bounds=manager.Child("GardenArea").Child("bounds");
            origin=.5f*(Pos(bounds.Child("lower"))+Pos(bounds.Child("upper")));
            origin.Y=0;
        }
        p.Paused=true;p.Position=origin-2*Vector3.UnitZ;p.Yaw=0;
        p.Transform["position"]=Values(p.Position);p.Transform["rotation"]=Rotation(0);
        s["Indoors"]=1;
        target.Position=origin+Vector3.UnitZ;target.Transform["position"]=Values(target.Position);
        root.Child("transform")["position"]=Values(origin);
        if(args.Contains("class")||args.Contains("removed")){
            SpawnPool(Values(origin+Vector3.UnitY*.012f));
        }else{
            Carry("Take",277223);
            Encounter(22,[]);
            Carry("Slot",0);
            root["WeaponTimer"]=root["bloodiness"]=root["MurderousActionTimer"]=0f;
            EventRequire(target.Finished&&fallenStudents.Contains(target),"No incident");
        }
        bool wall=args.Contains("wall");
        var hidden=order.SelectMany(q=>new[]{22*256+q.Id,q.Id,(PoolAddress+1)*256+q.Id})
            .Where(v=>wall||v!=(PoolAddress+1)*256+id).ToArray();
        float[] sensor=[25,4,25,0,0,0,0,0,0];
        manager["CurrentID"]=97;
        bool saw=false,inspection=false,reported=false,noticed=false;
        string old="";
        int teacher=0;
        bool guarded=false;
        for(int i=0;i<(args.Contains("long")||args.Contains("confirm")?1900:475);i++){
            if(teacher==0&&s.Read("MyTeacher") is Slot guide){
                teacher=guide.Int("StudentID");
                if(teacher>0&&args.Contains("confirm"))
                    hidden=hidden.Where(v=>v!=(PoolAddress+1)*256+teacher).ToArray();
            }
            ReactionFrame(.05f,sensor,hidden);
            var pool=(Pools.FirstOrDefault() as Slot)?.Child("BloodPoolScript");
            saw|=s.Int("WitnessedBloodPool")!=0;
            inspection|=s.Int("InvestigatingBloodPool")!=0;
            reported|=s.Int("ReportingBlood")!=0;
            noticed|=s.Int("Alarmed")!=0;
            var t=teacher==0?null:people[teacher].Script;
            guarded|=s.Int("Guarding")!=0||t?.Int("Guarding")==1;
            var status=$"phase={s.Int("ReportPhase")} staff={teacher}/{t?.Int("ReportPhase")} pool={Pools.Length} under={pool?.Int("UnderInvestigation")} spotted={s.Int("WitnessedBloodPool")} alarm={s.Int("Alarmed")} inspected={s.Int("InvestigatingBloodPool")} report={s.Int("ReportingBlood")} flee={s.Int("Fleeing")} guard={s.Int("Guarding")} called={police.Int("Called")}";
            if(status!=old||i%150==1){
                old=status;
                Console.WriteLine($"Pool {i} {id} {status} size={pool?.Child("transform").Child("localScale").Num("x")} at={p.Position} pose={reactions.GetValueOrDefault(id).Clip}");
            }
            if(i==228&&args.Contains("removed")){
                var stain=(Slot)Pools[0]!;
                stain["destroyed"]=stain.Child("gameObject")["destroyed"]=1;
            }
            if(i==230&&args.Contains("class")){
                var warning=JsonSerializer.Deserialize<JsonElement>(ClassChoice("Attend"));
                Console.WriteLine($"Pool warning {warning}");
                EventRequire(warning.TryGetProperty("evidence",out _),"No class warning");
                EndSchool("Stay");
                EventRequire(root.Int("CanMove")!=0&&BloodFloor.ArrayOf("children").Length==1,"Cancel lost evidence or player control");
                ClassChoice("Attend");
                var report=JsonSerializer.Deserialize<JsonElement>(EndSchool("Confirm"));
                Console.WriteLine($"Pool results {report}");
                EventRequire(!report.TryGetProperty("blocked",out _),"Did not respond to evidence");
                return;
            }
            if(i==40&&args.Contains("save")){
                var image=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[25,4,25,0,-0.3,3,0,1]"))!;
                SchoolResume(1,image);
                p=people[id];s=p.Script;
            }
        }
        var emitter=people[22].Script.Child("Ragdoll").Child("BloodPoolSpawner");
        Console.WriteLine($"Pool result count={Pools.Length} actor={id} activated={emitter.Child("gameObject").Int("active")} active={emitter.Int("CanSpawn")} nearby={emitter.Int("NearbyBlood")} height={emitter.Num("Height")} saw={saw} alarm={noticed} inspection={inspection} reported={reported}");
        bool expected=!args.Contains("garden");
        EventRequire(Pools.Length==(expected&&!args.Contains("removed")?1:0),"Wrong number of pools");
        if(args.Contains("removed"))EventRequire(!Examining(s)&&s.Int("WitnessedBloodPool")==0,"Investigating a removed pool");
        EventRequire((expected&&!wall)==saw,"Unexpected sight");
        if(saw)EventRequire(inspection&&noticed,"No investigation");
        if(args.Contains("confirm")){
            EventRequire(police.Int("Called")==1&&guarded,"Missing teacher response");
            var guard=teacher>0?people[teacher]:p;
            var where=guard.Position;guard.Paused=false;
            for(int i=0;i<20;i++)ReactionFrame(.05f,sensor,hidden);
            EventRequire(guard.Script.Int("Guarding")!=0&&Vector3.Distance(guard.Position,where)<.1f&&
                !CanOpenConversation(guard)&&reactions.ContainsKey(guard.Id),"Guard left position or lost pose");
        }
    }
}
