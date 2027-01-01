using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void TestStruggle(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        int number=args.Length>1&&int.TryParse(args[1],out int arg)?arg:76;
        var p=people[number];var a=p.Script;
        var at=new Vector3(0,0,args.Contains("field")?-45:-25);
        p.Position=at;p.Yaw=0;p.Transform["position"]=Values(at);p.Transform["rotation"]=Rotation(0);
        var where=at+new Vector3(0,0,2f);
        ObservePlayer(where.X,where.Y,where.Z,MathF.PI,0,0,false,0,false,[]);
        if(args.Contains("weapon"))Carry("Take",277223);
        if(args.Contains("martial"))root["Club"]=6;
        root["Attacking"]=1;root["TargetStudent"]=people[22].Script;
        float step=args.Contains("slow")?.11f:.05f;
        if(args.Contains("trained")){
            root["PhysicalGrade"]=root.Child("Class")["PhysicalGrade"]=1;
            manager.Child("ChallengeManager")["InvincibleRaibaru"]=0;
        }
        if(args.Contains("invincible"))manager.Child("ChallengeManager")["InvincibleRaibaru"]=1;
        if(args.Contains("defend")){
            root["Attacking"]=0;
            var response=JsonSerializer.Deserialize<JsonElement>(Encounter(number,[]));
            EventRequire(response.TryGetProperty("defended",out _),"Target did not defend.");
            // Simulate one stale browser sample immediately after the command.
            ObservePlayer(where.X,where.Y,where.Z,MathF.PI,0,0,false,0,false,[]);
        }
        if(args.Contains("direct")){
            reacting=p;fuel=300000;
            root["Attacking"]=0;
            Run("StudentScript","BeginStruggle",a);
            if(!args.Contains("weapon"))Run("StruggleBarScript","HeroWins",StruggleBar);
            reacting=null;
        }
        var bar=StruggleBar;
        Console.WriteLine($"Struggle test {number} {a.Read("Name")} S={a.Int("Strength")} hero={a.Int("Persona")} armed={Equipped!=null} camera={root.Child("RPGCamera").Int("enabled")} bar={bar.Read("CurrentButton")}");
        int started=-1,changes=0;
        string lastButton="";
        bool buttonVisible=false,paired=false,sawCounter=false,usedRoom=false;
        for(int frame=0;frame*step<60;frame++){
            if(frame*step>=3.9f&&!CounterActive)root["Attacking"]=0;
            BeginObservation(step);
            TickReaction(p,step);
            string current=bar.Read("CurrentButton") as string??"";
            if(root.Int("Struggling")!=0){
                if(started==-1)started=frame;
                if(current!=lastButton){lastButton=current;changes++;}
                if(bar.Int("Struggling")!=0){
                    var prompts=bar.ArrayOf("ButtonPrompts").OfType<Slot>().ToArray();
                    EventRequire(prompts.Count(x=>x.Child("gameObject").Int("active")!=0)==1,"Unexpected button visibility.");
                    buttonVisible=true;
                }
                if(!args.Contains("idle")&&(frame-started)%Math.Max(1,(int)MathF.Round(.1f/step))==0)
                    SchoolStruggleInput(args.Contains("wrong")?(current=="A"?"B":"A"):current);
            }
            if(CounterActive&&started<0)started=frame;
            var result=TickCounter(step)??TickStruggle(step);
            if(frame%15==0||frame==started||ContactDefeat!=null||p.Finished)
                Console.WriteLine($"Frame {frame}: at={p.Position} {reactions.GetValueOrDefault(number).Clip} {root.Child("CharacterAnimation").Read("clip")} meter={bar.Num("Victory"):F1} button={current} active={root.Int("Struggling")} won={root.Int("Won")} lost={root.Int("Lost")} defeat={ContactDefeat} death={a.Int("DeathType")}");
            if(result!=null){
                var packet=JsonSerializer.SerializeToElement(result);
                var pos=packet.GetProperty("position");
                if(packet.TryGetProperty("counter",out var counter)&&counter.GetBoolean()){
                    if(!sawCounter&&a.Int("Teacher")==0){
                        float entry=packet.GetProperty("time").GetSingle();
                        EventRequire(args.Contains("defend")?entry<.3f:entry>=6f,"Incorrect protective response entry.");
                    }
                    sawCounter=true;
                    if(packet.GetProperty("room").ValueKind==JsonValueKind.Object){
                        usedRoom=true;
                        var center=packet.GetProperty("room").GetProperty("at");
                        EventRequire(center[1].GetSingle()>95&&center[0].GetSingle()==pos[0].GetSingle()&&center[2].GetSingle()==pos[2].GetSingle(),"Camera room failed to follow.");
                    }
                }
                if(packet.TryGetProperty("loop",out var loop)&&loop.GetBoolean()){
                    var primary=packet.GetProperty("clip").GetString()!;
                    var witness=reactions.GetValueOrDefault(number).Clip;
                    paired=root.Child("CharacterAnimation").Child(primary).Num("length")>0&&
                        a.Child("CharacterAnimation").Child(witness).Num("length")>0;
                }
                ObservePlayer(pos[0].GetSingle(),pos[1].GetSingle(),pos[2].GetSingle(),packet.GetProperty("yaw").GetSingle(),0,0,false,0,false,[]);
            }
            if(ContactDefeat!=null||p.Finished&&!ReturningFromStruggle)break;
        }
        EventRequire(started>=0,"Struggle did not start.");
        if(args.Contains("counter")){
            EventRequire(sawCounter&&CounterActive&&CounterDefeat=="Apprehended"&&a.Int("DeathType")==0&&Equipped==null,"Counter did not complete.");
            var hero=root.Child("CharacterAnimation");
            var reply=a.Child("CharacterAnimation");
            var primary=hero.Child((string)hero["clip"]!);
            var partner=reply.Child((string)reply["clip"]!);
            EventRequire(primary.Num("length")>0&&partner.Num("length")>0,"Missing counter motion.");
            if(args.Contains("field"))EventRequire(!usedRoom,"Open-ground counter entered the wall fallback.");
            else if(a.Int("Teacher")==0)EventRequire(usedRoom,"Missing wall fallback near the lockers.");
            Console.WriteLine($"Counter completed {number} {hero.Read("clip")} {reply.Read("clip")} {root.Child("ShoulderCamera").Num("Timer"):F3}s at {p.Position}.");
            return;
        }
        bool loss=!args.Contains("weapon")||!args.Contains("martial")&&(args.Contains("idle")||args.Contains("wrong"));
        if(args.Contains("weapon")&&!args.Contains("martial"))EventRequire(buttonVisible&&paired,"Missing paired animations or prompt.");
        if(loss)EventRequire(ContactDefeat=="Apprehended"&&police.Int("Corpses")==0,"Expected an apprehension.");
        else EventRequire(fallenStudents.Contains(p)&&police.Int("Corpses")==1,"Evidence missing after resolution.");
        if(loss&&args.Contains("weapon"))EventRequire(changes>1,"The active button did not change.");
        if(!loss)EventRequire(p.Finished&&a.Int("DeathType")!=0&&root.Int("Struggling")==0&&root.Int("CanMove")!=0,"Control did not return after a win.");
        Console.WriteLine($"Struggle complete. Button selections={changes} corpses={police.Int("Corpses")} result={(ContactDefeat??"escaped")}");
    }
}
