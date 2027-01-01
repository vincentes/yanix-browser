using System.Text.Json;

sealed partial class Player{
    public void SetEnding(){
        fuel=200000;
        Run("GameGlobals","set_Eighties",null,1);
        Run("DateGlobals","set_Week",null,11);
    }
}

static class Scenes
{
    public static void Check(byte[] bytes,string data,string selection){
        foreach(string test in selection.Split(',')){
            try{
                using var p=new Player(bytes,data);
                p.Load("NewTitleScene");
                JsonElement Step(string key,int n=1)=>JsonSerializer.Deserialize<JsonElement>(p.Tick(key,n,1f/30));
                Step("",120);Step("Start",60);Step("",120);
                void Send(params string[] keys){foreach(var k in keys){Step(k,2);Step("",130);}}
                if(test.StartsWith("classic")){Send("Right","A","A","A","A");}
                else if(test.StartsWith("week")){Send("A","A","Y","A");}
                else if(test=="credits"){Send("A","Up","Up","Up","A");}
                else if(test is "custom" or "multi" or "loadmission" or "mission" or "interaction" or "objective" or "failedMission"){Send("A","Down","Down","A");}
                else if(test=="extras"){Send("A","Up","Up","A");}
                else if(test=="settings"){Send("A","Down","Down","Down","Down","A");}
                else if(test=="intro"){Send("A","A","A","A");p.Load("NewIntroScene");}
                else if(test=="introSkip"){Send("A","A","A","A");p.Load("NewIntroScene");}
                else {
                    Send("A","A","A","A","Y","A","A");
                    if(test is "AbductionScene" or "ConfessionScene")p.SetEnding();
                    p.Load(test);
                    if(test=="AbductionScene")p.Load(test);
                }
                var snap=Step("",135);
                string Scene()=>snap.GetProperty("scene").GetString()!;
                void Record()=>Console.WriteLine(test+" -> "+Scene()+" next "+snap.GetProperty("next")+" phase "+snap.GetProperty("phase")+" index "+snap.GetProperty("id"));
                Record();
                if(test is "court" or "classicCourt" or "CourtroomScene" or "GenocideScene" or "TrueEndingScene" or "AbductionScene" or "ConfessionScene" or "MaidMenuScene" or "MaidGameScene"){
                    if(test=="classicCourt"){
                        Send("Y","A","X");
                        p.SetEnding();p.Load("SchoolScene");snap=Step("",120);
                    }
                    for(int j=0;j<240&&snap.GetProperty("next").GetString()=="";j++){
                        var host=snap.GetProperty("controller").GetString();
                        if(host is "NewTitleScreenScript" or "CreditsScript" or "YandereScript" or "CalendarScript")break;
                        if(j%8==0||snap.GetProperty("phase").GetInt32()>=68)Console.WriteLine("State "+test+" "+snap);
                        snap=Step("A",host is "CourtroomScript" or "EightiesCutsceneScript"?28:158);
                    }
                    Console.WriteLine("Result "+test+" "+snap);
                }
                if(test is "custom" or "multi" or "loadmission"){
                    var commands=test switch{
                        "custom"=>new[]{"Down","A","A","Down","X","A","Right","A","Left","Up","Up","A"},
                        "multi"=>new[]{"Down","Down","A","X","Down","X","Up","Up","Right","A","Left","A"},
                        _=>new[]{"Down","Down","Down","A","ID:2400000000000000000","A","Up","A"}
                    };
                    foreach(var command in commands){
                        Send(command);snap=Step("",50);Console.WriteLine("Result "+command+" "+snap);
                        if(Scene()=="SchoolScene")break;
                    }
                }
                if(test is "objective" or "interaction" or "failedMission"){Send("A","A");snap=Step("",155);}
                if(test=="mission"){
                    Console.WriteLine("Menu "+snap);
                    foreach(var key in new[]{"A","Right","Up","X","A"}){
                        Send(key);snap=Step("",130);Console.WriteLine("Result "+key+" "+snap);
                        if(Scene()=="SchoolScene")break;
                    }
                }
                if(test=="interaction"){
                    p.Carry("Take",277223);
                    Console.WriteLine("Impact "+p.Encounter(snap.GetProperty("mission").GetProperty("target").GetInt32(),[]));
                    Console.WriteLine("Outcome "+p.MissionButton("Exit"));
                }
                if(Scene()=="SchoolScene"&&snap.TryGetProperty("mission",out _))p.CheckObjectives(test);
                if(test is "settings" or "extras"){
                    Console.WriteLine("Menu "+snap);
                    for(int j=1;j<=(test=="settings"?6:5);j++){
                        Send("A");snap=Step("",10);
                        Console.WriteLine("Result "+snap.GetProperty("submenu")+" option "+snap.GetProperty("choice")+" "+snap.GetProperty(test=="settings"?"values":"entries"));
                        Send("Right","Down","Left","B");
                        snap=Step("",80);
                        if(snap.GetProperty("submenu").GetInt32()!=0)throw new Exception("Back did not close the panel");
                        if(test=="settings"){for(int k=1;k<=j;k++)Send("Down");}
                        else Send("Down");
                    }
                    Send("B");snap=Step("",130);
                }
                if(test=="PhoneScene"||test=="KokonaTutorialScene"){
                    for(int j=0;j<8&&Scene()==test;j++)snap=Step("",140);
                    Record();
                    if(test=="PhoneScene") for(int j=0;j<135 && Scene()==test;j++)snap=Step("A",30);
                    else if(snap.GetProperty("phase").GetInt32()==5){snap=Step("B",140);snap=Step("",180);snap=Step("",180);}
                }
                if(test=="classic"){
                    for(int i=0;i<80 && Scene()=="EightiesCutsceneScene";i++){
                        snap=Step("A",3);
                        if(snap.GetProperty("phase").GetInt32()>1){snap=Step("",120);break;}
                    }
                }
                if(test is "classicWin" or "classicWeek" or "week2"){
                    if(test.StartsWith("classic"))Send("Y","A","X");else Send("Right","A","A","A");
                    snap=Step("",150);Record();Send("A");snap=Step("",130);Record();
                    if(Scene()=="HomeScene"){
                        Console.WriteLine("Departure "+p.Depart());
                        if(test=="classicWin")Campaign.Walk(p,51,JsonSerializer.Deserialize<JsonElement>(data).GetProperty("school").GetProperty("old_topics"));
                        else Campaign.Walk(p,5);
                    }
                }
                if(test=="classicSkip"){
                    Send("Y","A","X");
                    snap=Step("",150);Record();
                    Send("A");snap=Step("",130);
                    if(Scene()=="HomeScene")Console.WriteLine("Classic departure "+p.Depart());
                }
                if(test is "intro" or "introSkip"){
                    if(test=="introSkip")for(int j=0;j<62&&Scene()=="NewIntroScene";j++)snap=Step("X");
                    for(int j=0;j<51&&Scene()=="NewIntroScene";j++)snap=Step("",175);
                }
                if(test=="week"){Send("Right","A","A");snap=Step("",160);Console.WriteLine(snap);Send("A");snap=Step("",160);}
                if(test is "BusStopScene" or "VisualNovelScene" or "PostAmaiScene"){
                    for(int j=0;j<80&&Scene()==test&&snap.GetProperty("next").GetString()=="";j++){
                        snap=Step(test=="VisualNovelScene"?"A":"",test=="VisualNovelScene"?30:130);
                        if(j%4==0)Record();
                    }
                }
                if(test=="credits"){Send("X");snap=Step("",150);}
                Record();
            } catch(Exception e){Console.WriteLine(test+" failed "+e.Message);}
        }
    }
}
