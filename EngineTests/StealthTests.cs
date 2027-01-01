using System.Numerics;

// Move the controller to serialized interaction anchors for focused tests.
// No trigger is fired directly. The same Update methods check range and input.
sealed partial class Player
{
    public void StealthTest(string name,string[] commands)
    {
        fuel=1500000;
        bool retro=name=="Asylum";
        Run("GameGlobals","set_Profile",null,retro?11:1);
        Run("GameGlobals","set_Eighties",null,retro?1:0);
        Run("DateGlobals","set_Week",null,retro?6:name=="RivalBakery"?2:1);
        Load(name+"Scene");
        var actor=StealthActor;
        var tr=actor.Child("transform");
        var prompts=SideGroup("StalkerPromptScript").OrderBy(n=>n.Int("ID")).ThenBy(n=>n.Int("BagID")).ToArray();
        string Pos(Slot part)=>string.Join(",",Coords(PartValue(part,"position")).Select(v=>v.ToString("F2")));
        void Frame(string command="",int count=1,string held="",float x=0,float z=0){
            while(count>0&&scene==name+"Scene"&&requested==""){
                SideFrame(command,held,Math.Min(180,count),1/30f,x,z,0,0);count-=180;command="";
            }
        }
        if(!commands.Contains("full")&&name!="BurazaTown")Frame("",65,"X");
        Frame("",40);
        void Status(){
            if(scene!=name+"Scene"||requested!=""){Console.WriteLine("exit "+scene+" "+requested);return;}
            var flags=actor.Where(p=>p.Value is int n&&n==1&&!p.Key.StartsWith("m_")&&p.Key.Length>=5).Select(p=>p.Key);
            var inv=actor.Child("StealthInventory");
            var possessions=inv.Where(p=>p.Value is int n&&n>0&&!p.Key.StartsWith("m_")&&!p.Key.Contains("story")).Select(p=>p.Key+"="+p.Value);
            Console.WriteLine($"{name} at {Pos(tr)} {string.Join(",",flags)} inv:{string.Join(",",possessions)} loss:{SideGroup("HeartbrokenScript").Any(SideEnabled)}");
            foreach(var e in SideGroup("EvilPhotographerScript").Where(e=>e.Num("Alpha")>0||e.Int("GameOver")!=0))
                Console.WriteLine($"{e["name"]} enabled:{SideEnabled(e)} alpha:{e.Num("Alpha")} phase:{e.Int("GameOverPhase")} time:{e.Num("Timer")} playing:{e.Child("MyAudio").Int("isPlaying")} active:{ActivePart(e.Child("Heartbroken").Child("transform"))} scale:{scale}");
            foreach(var e in SideGroup("HeartbrokenScript").Where(SideEnabled))
                Console.WriteLine($"end phase:{e.Int("Phase")} timer:{e.Num("Timer")} options:{e.Child("Cursor").Int("Options")} selected:{e.Child("Cursor").Int("Selected")} ready:{e.Child("Cursor").Child("MyLabel").Child("color").Num("a")} fade:{e.Child("Cursor").Int("FadeOut")}");
            if(items.TryGetValue("PickpocketMinigameScript",out var pk)&&pk.Int("Show")!=0)
                Console.WriteLine($"Pickpocket {pk.Int("ID")}");
        }
        Status();
        foreach(string cmd in commands){
            if(scene!=name+"Scene"||requested.Length!=0)break;
            if(cmd=="list"){
                foreach(var p in prompts)
                    Console.WriteLine($"{p.Int("ID")}.{p.Int("BagID")} {p.Read("name")} {SideEnabled(p)} {Pos(p.Child("transform"))} {p.Num("MinimumDistance")} {p.Child("Label").Read("text")}");
                foreach(string kind in new[]{"StalkerScript","EvilPhotographerScript","StealthCinematicScript","HeartbrokenScript"}){
                    foreach(var p in SideGroup(kind))Console.WriteLine($"{kind} {SideEnabled(p)} {p.Read("name")} {Pos(p.Child("transform"))}");
                }
            }else if(cmd.StartsWith("@")){
                var token=cmd[1..].Split(".");
                var p=prompts.Where(f=>f.Int("ID")==int.Parse(token[0])).ElementAt(token.Length>1?int.Parse(token[1]):0);
                var at=WorldPart(p.Child("transform")).Position;
                MovePart(tr,"position",Values(at));
                Console.WriteLine($"{cmd} {p.Read("name")} enabled {SideEnabled(p)}");
                Frame("A");Frame("",3);
                Console.WriteLine($"served {p.Int("ServedPurpose")} open {p.Int("OpenDoor")} alpha {p.Num("Alpha")} ");
                Status();
            }else if(cmd=="photos"){
                foreach(var board in sideBounds.Values.Where(f=>f.Collider.Read("tag") is "RivalEvidence")){
                    var t=board.Transform;
                    var norm=Vector3.Transform(Vector3.UnitZ,WorldPart(t).Rotation);
                    foreach(int dir in new[]{-2,-1,1,2}){
                        if(!board.Enabled)break;
                        Frame("",2);
                        var eye=board.Origin+norm*dir;
                        var at=eye-Vector3.UnitY*1.481f;
                        MovePart(tr,"position",Values(at));
                        var camera=actor.Child("MainCamera").Child("transform");
                        MovePart(camera,"position",Values(eye));
                        AimPart(camera,Values(board.Origin));
                        Frame("",6,"Click1");
                        var phone=actor.Child("FirstPersonCamera").Child("transform");
                        var lens=WorldPart(phone);
                        var dis=BlockDistance(lens.Position,lens.Position+Vector3.Transform(Vector3.UnitZ,lens.Rotation)*10,out var obstacle,0,-1,true);
                        Console.WriteLine($"hit {obstacle?.Collider.Child("gameObject").Read("name")} at {dis}");
                        Console.WriteLine($"board {board.Origin} phone {Pos(phone)} forward {Vector3.Transform(Vector3.UnitZ,WorldPart(phone).Rotation)} aiming {actor.Int("Aiming")}");
                        Frame("Click0",1,"Click1");
                        Console.WriteLine($"photos {actor.Int("PhotoEvidence")} available {board.Enabled}");
                        Frame("",6);
                    }
                }
                Status();
            }else if(cmd.StartsWith("held=")){
                var args=cmd[5..].Split(",");
                Frame(args.Length>2?args[2]:"",int.Parse(args[1]),args[0]);
                Console.WriteLine($"aim {actor.Int("Aiming")} throw {actor.Int("PreparingThrow")} stones {actor.Int("Pebbles")} flight {thrown.Count} speed {actor.Child("NewArc").Num("ForwardMomentum")} photo {actor.Int("PhotoEvidence")}");
                Status();
            }else if(cmd=="pocket"){
                var game=items["PickpocketMinigameScript"];
                for(int tick=0;tick<240&&game.Int("Show")!=0;tick++)
                    Frame(game.Int("ButtonID")>0?(string)game["CurrentButton"]!:"");
                Frame("",5);
                Console.WriteLine($"success {game.Int("Success")} failure {game.Int("Failure")}");
                Status();
            }else if(cmd.StartsWith("guard")){
                int i=int.Parse(cmd[5..]);
                var p=SideGroup("EvilPhotographerScript")[i];
                var at=WorldPart(p.Child("transform"));
                MovePart(tr,"position",Values(at.Position+Vector3.Transform(Vector3.UnitZ,at.Rotation)*.8f));
                Frame("",20);
                Status();
            }else{
                if(cmd.StartsWith("/"))Frame("",int.Parse(cmd[1..]));
                else if(cmd=="full")Frame("",900);
                else Frame(cmd);
                Status();
            }
        }
    }
}
