using System.Text.Json;
using System.Numerics;
using System.Security.Cryptography;

var bytes=File.ReadAllBytes("../DisplayPatch/Backup/Assembly-CSharp.dll");
if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()!=RuntimeCheck.Expected) throw new InvalidDataException();
if(args.FirstOrDefault()=="il"){
    using var m=Mono.Cecil.ModuleDefinition.ReadModule(new MemoryStream(bytes));
    var code=m.GetType(args[1]).Methods.First(x=>x.Name==args[2]).Body.Instructions;
    int offset=Convert.ToInt32(args[3],16);
    foreach(var ins in code.Where(i=>Math.Abs(i.Offset-offset)<(args.Length==5?int.Parse(args[4]):36)))Console.WriteLine(ins);
    return;
}
var data=Console.In.ReadToEnd();
if(args.Length>=2&&args[0]=="scenes"){Scenes.Check(bytes,data,args[1]);return;}
if(args.FirstOrDefault()=="movie"){
    foreach(string test in args.Skip(1)){
        using var run=new Player(bytes,data);
        try{run.Movie(test);}catch(Exception e){Environment.ExitCode=1;Console.WriteLine("Movie error "+test+" "+e.Message);}
    }
    return;
}
using var player = new Player(bytes, data);
if(args.FirstOrDefault()=="introcheck"){player.TestStoryIntro();return;}
if(args.FirstOrDefault()=="leavecheck"){player.NormalLeaveTest();return;}
if(args.FirstOrDefault()=="stealth"){player.StealthTest(args[1],args.Skip(2).ToArray());return;}
if(args.FirstOrDefault()=="customcheck"){CustomTests.Verify(player,args);return;}
if(args.FirstOrDefault()=="side"){
    player.Load(args[1]);
    foreach(string input in args.Skip(2)){
        var keys=input.Split(':','/');
        string pick(int n)=>keys.ElementAtOrDefault(n)??"";
        float axis(int n)=>float.TryParse(pick(n),System.Globalization.CultureInfo.InvariantCulture,out float v)?v:0;
        Console.WriteLine(player.SideFrame(pick(0)=="-"?"":pick(0),input.Contains('/')?"":pick(1),Math.Max(1,(int)axis(input.Contains('/')?1:2)),1f/30,axis(3),axis(4),axis(5),axis(6)));
    }
    return;
}
if(args.FirstOrDefault()=="displayprefs"){player.VerifyPreferences(bytes,data);return;}
if(args.FirstOrDefault()=="panels"){
    player.Load(args[1]);
    foreach(string input in args.Skip(2)){
        var key=input.Split('/');
        var result=player.Tick(key[0],key.Length>1?int.Parse(key[1]):2,1f/30);
        Console.WriteLine(result);
    }
    Console.WriteLine(player.Panel());
    return;
}
player.Load("NewTitleScene");
string Step(string button,int count=1)=>player.Tick(button,count,1f/30);
Step("",120);
Step("Start",60);
Step("",120);
var startRoute=args.Contains("--classic")?new[]{"Right","A","A","A","A","Y","A","X","A"}:new[]{"A","A","A","A","Y","A","A"};
// X skips only the prologue cutscene, leaving 1989 in Saturday's tutorial.
// Use the Monday calendar for checks that require a regular social wheel.
if(args.Contains("--classic")&&!args.Contains("tutorial")&&
   args.FirstOrDefault() is "schooltasks" or "schooltalk" or "schoolfavor" or "studentvoice" or "voicebank" or "smalltalk" or "clubpractice" or "schoollife" or "campusactions" or "itemhints" or "incidentresults" or "homeroutes" or "indirectactions" or "weaponmethods" or "contextactions" or "snapactions" or "deviceactions" or "mealactions")
    startRoute=[..startRoute[..^2],"Y","A","","X","A"];
foreach(string k in startRoute){
    Step(k,2);
    Step("",130);
}
var initialState=Step("");
Console.WriteLine(initialState);
if(args.FirstOrDefault()=="room"){Rooms.Verify(bytes,data,player,args);return;}
if(args.FirstOrDefault()=="evenings"){Evenings.Verify(player);return;}
if(args.FirstOrDefault()=="boardchecks"){if(args.Contains("--classic"))player.Load("HomeScene");BoardTests.Verify(player,args.Contains("--classic"));return;}
if(args.FirstOrDefault()=="board"){
    Console.WriteLine("Album "+player.PhotoSummary("{\"1\":[1,0,0,0,0,0],\"3\":[1,1,0,0,0,0]}"));
    foreach(string command in args.Skip(1).Where(i=>i!="--classic")){
        if(command=="Home"){player.Load("HomeScene");continue;}
        if(command=="UI"){Console.WriteLine(player.Panel("Corkboard"));continue;}
        Console.WriteLine(command+" "+player.Bedroom(command));
    }
    return;
}
if(args.FirstOrDefault()=="resetweek"){
    WeekTests.Verify(bytes,data,player);
    return;
}
if(args.FirstOrDefault()=="saturday"){
   foreach(var w in args.Skip(1)){
       try{player.Weekend(Math.Abs(int.Parse(w)),int.Parse(w)<0);}catch(Exception ex){Console.WriteLine("Problem "+w+" "+ex.Message);}
   }
   return;
}
if(args.FirstOrDefault()=="arcade"){ArcadeTests.Play(player,args[1..]);return;}
if(args.FirstOrDefault()=="cook"){
    CafeTests.Play(player,args.Length>1?int.Parse(args[1]):0);
    return;
}
if(args.FirstOrDefault()=="cafe"){
    player.Load("MaidMenuScene");
    foreach(var command in new[]{"Down","Up","A","Down","Up","A"}){
        Console.WriteLine("Cafe "+command+" "+player.Cafe(command,1));
    }
    for(int j=0;j<50;j++){
        var state=player.Cafe(j==4?"Right":"",60);
        Console.WriteLine("Cafe "+j+" "+state);
        if(state.Contains("\"done\":true"))break;
    }
    Console.WriteLine("Cafe exit "+player.Cafe("A",1));
    return;
}
if(args.FirstOrDefault()=="shop"){
    var state=player.Street();
    Console.WriteLine("Street "+state);
    using var src=JsonDocument.Parse(state);
    Move();
    foreach(var entry in src.RootElement.GetProperty("shops").EnumerateArray().OrderBy(x=>x.GetProperty("exit").GetBoolean()?2:x.GetProperty("scope").GetBoolean()?0:1)){
        int shop=entry.GetProperty("id").GetInt32();
        var p=entry.GetProperty("at");
        player.Move(p[0].GetSingle(),0,p[2].GetSingle(),1.57f,0,0,false,.03f);
        foreach(string cmd in new[]{"Open","Down","Up","A","B"}){
            string output=player.Shop(shop,cmd);
            using var after=JsonDocument.Parse(output);
            var item=after.RootElement;
            Console.WriteLine("Shop "+shop+" "+cmd+" "+item.GetProperty("scene")+" "+item.GetProperty("money")+" "+(item.TryGetProperty("store",out var ui)?ui.GetRawText():output.Contains("\"scope\"")?"scope":""));
            if(entry.GetProperty("exit").GetBoolean()||entry.GetProperty("scope").GetBoolean()&&cmd=="B")break;
        }
    }
    return;
}
void Move(){
    foreach(var (v,run) in new[]{(0,false),(1,false),(1,true),(0,false)})
        Console.WriteLine(player.Move(0,0,-75,0,0,v,run,.03333f));
}
Move();
if(args.FirstOrDefault()=="cake")player.TestCakeSetup(!args.Contains("early"));
// Some opening routes, including the 1989 tutorial skip, already end at school.
using (var opening = JsonDocument.Parse(initialState))
    if (opening.RootElement.GetProperty("scene").GetString()!="SchoolScene")
        Console.WriteLine(player.Depart());
if(args.FirstOrDefault()=="cake"&&args.Contains("early"))player.Load("SchoolScene");
Move();
Console.WriteLine(player.Clock(30));
if(args.FirstOrDefault()=="locomotion"){if(args.Contains("routes"))player.DumpCampusRoutes();else player.TestLocomotion();return;}
if(args.FirstOrDefault()=="smalltalk"){if(args.Contains("roster"))player.CheckOpeners();else player.CheckSmallTalk();return;}
if(args.FirstOrDefault()=="schoolui"){SchoolPanels.Check(player,args.Skip(1).Where(a=>a!="--classic"));return;}
if(args.FirstOrDefault()=="attire"){player.TestAccessories();return;}
if(args.FirstOrDefault()=="wardrobe"){player.TestWardrobe();return;}
if(args.FirstOrDefault()=="guides"){player.GuideTest(args);return;}
if(args.FirstOrDefault()=="trail"){
    player.PrepareRoutes(JsonSerializer.Deserialize<JsonElement>(data).GetProperty("scan").GetBytesFromBase64());
    var first=JsonSerializer.Deserialize<JsonElement>(player.SchoolTrail("Open"));
    if(first.GetProperty("index").GetInt32()!=1)throw new Exception("Wrong trail start");
    for(int i=2;i<=16;i++){
        var t=JsonSerializer.Deserialize<JsonElement>(player.SchoolTrail("Down"));
        Console.WriteLine("trail "+t.GetRawText());
        if(t.GetProperty("index").GetInt32()!=(i==16?1:i)||t.GetProperty("point").ValueKind==JsonValueKind.Null)
            throw new Exception("Missing trail destination "+i);
    }
    if(!player.SchoolTrail("Up").Contains("\"index\":15,"))throw new Exception("Broken upward wrap");
    if(!player.SchoolTrail("B").Contains("\"show\":false"))throw new Exception("Trail window still open");
    Console.WriteLine("quit "+player.SchoolPhone("Quit"));
    Console.WriteLine("back "+player.SchoolPhone("B"));
    return;
}
if(args.FirstOrDefault()=="office"){player.TestOffice(args);return;}
if(args.FirstOrDefault()=="voicebank"){player.ExportBrowserVoices(args[1]);return;}
if(args.FirstOrDefault()=="studentvoice"){player.TestStudentSpeech();return;}
if(args.FirstOrDefault()=="speech"){player.TestDialogue();return;}
if(args.FirstOrDefault()=="faces"){player.TestFaces();return;}
if(args.FirstOrDefault()=="poolsign"){player.TestPoolSign(args);return;}
if(args.FirstOrDefault()=="weight"){player.TestWeight(args);return;}
if(args.FirstOrDefault()=="gear"){player.TestWear(args);return;}
if(args.FirstOrDefault()=="snacks"){player.TestSnacks(args);return;}
if(args.FirstOrDefault()=="storage"){player.TestStorage(args);return;}
if(args.FirstOrDefault()=="vision"){player.TestVision();return;}
if(args.FirstOrDefault()=="weaponmenu"){player.TestWeaponMenu(args);return;}
if(args.FirstOrDefault()=="struggle"){player.TestStruggle(args);return;}
if(args.FirstOrDefault()=="found"&&args.Contains("blood")){player.TestPool(args);return;}
if(args.FirstOrDefault()=="found"){player.TestFoundObject(args);return;}
if(args.FirstOrDefault()=="routes"){player.TestSchoolRoutes(args);return;}
if(args.FirstOrDefault()=="timing"){player.TestWitnessTiming(args);return;}
if(args.FirstOrDefault()=="authority"){player.TestAuthority(args);return;}
if(args.FirstOrDefault()=="witnesses"){player.TestCampusWitnesses(args);return;}
if(args.FirstOrDefault()=="report"){player.TestFacultyReport(args);return;}
if(args.FirstOrDefault()=="zones"){player.TestRestrictedRooms(args);return;}
if(args.FirstOrDefault()=="schoollife"){player.TestSchoolLife(args);return;}
if(args.FirstOrDefault()=="reactions"){player.TestReactions(args);return;}
if(args.FirstOrDefault()=="schoolevents"){player.SchoolEventTest(args);return;}
if(args.FirstOrDefault()=="notes"){player.SchoolNoteTest(args);return;}
if(args.FirstOrDefault()=="sleuth"){player.SchoolSleuthTest(args);return;}
if(args.FirstOrDefault()=="desk"){player.SchoolDeskTest(args);return;}
if(args.FirstOrDefault()=="sun"){player.SchoolPoolRoutineTest(args);return;}
if(args.FirstOrDefault()=="pool"){player.SchoolPoolTest(args);return;}
if(args.FirstOrDefault()=="groups"){player.SchoolGroupTest(args);return;}
if(args.FirstOrDefault()=="classicmeet"){player.SchoolClassicMeetingTest(args);return;}
if(args.FirstOrDefault()=="ambient"){player.SchoolAmbientTest(args);return;}
if(args.FirstOrDefault()=="schooltalk"){player.SchoolTalkTest(args);return;}
if(args.FirstOrDefault()=="schoolfavor"){player.SchoolFavorTest(args);return;}
if(args.FirstOrDefault()=="schoolcomputer"){player.SchoolComputerTest(int.Parse(args[1]));return;}
if(args.FirstOrDefault()=="clubactivity"){player.SchoolActivityTest(int.Parse(args[1]));return;}
if(args.FirstOrDefault()=="mop"){player.TestCleaningControls(args);return;}
if(args.FirstOrDefault()=="water"){player.TestWater(args);return;}
if(args.FirstOrDefault()=="cleanup"){player.TestCleanup(args);return;}
if(args.FirstOrDefault()=="bodies"){player.TestBodyHandling(args);return;}
if(args.FirstOrDefault()=="disposal"){player.TestDisposal(args);return;}
if(args.FirstOrDefault()=="eveningrep"){player.TestEveningReputation(args);return;}
if(args.FirstOrDefault()=="schoolending"){player.TestSchoolEnding(args);return;}
if(args.FirstOrDefault()=="mecha"){player.TestMecha(args);return;}
if(args.FirstOrDefault()=="incidentresults"){player.TestIncidentResults(args);return;}
if(args.FirstOrDefault()=="homeroutes"){player.TestHomeRoutes(args);return;}
if(args.FirstOrDefault()=="indirectactions"){player.TestIndirectActions(args);return;}
if(args.FirstOrDefault()=="weaponmethods"){player.TestWeaponMethods(args);return;}
if(args.FirstOrDefault()=="itemhints"){
    if(args.Contains("faculty"))player.TestConfiscatedTool();
    else player.TestItemHints();
    return;
}
if(args.FirstOrDefault()=="campusactions"){player.TestCampusActions(args);return;}
if(args.FirstOrDefault()=="contextactions"){player.TestContextActions(args);return;}
if(args.FirstOrDefault()=="deviceactions"){player.TestDeviceActions(args);return;}
if(args.FirstOrDefault()=="snapactions"){player.TestSnapActions(args);return;}
if(args.FirstOrDefault()=="mealactions"){player.TestMealActions(args);return;}
if(args.FirstOrDefault()=="eliminations"){player.TestEliminations(args);return;}
if(args.FirstOrDefault()=="kidnaphome"){player.TestKidnappingAndHome(args);return;}
if(args.FirstOrDefault()=="socialframe"){player.TestSocialFrame(args);return;}
if(args.FirstOrDefault()=="stealththreats"){player.TestStealthThreats(args);return;}
if(args.FirstOrDefault()=="hearing"){player.TestHearing(args);return;}
if(args.FirstOrDefault()=="handset"){player.TestHandset(args);return;}
if(args.FirstOrDefault()=="cake"){player.TestCake(args);return;}
if(args.FirstOrDefault()=="display"){player.VerifyDisplay();return;}
if(args.FirstOrDefault()=="map"){player.TestSchoolMap(args);return;}
if(args.FirstOrDefault()=="rival"){player.TestRival(args);return;}
if(args.FirstOrDefault()=="activitysave"){player.TestActivitySave(args);return;}
if(args.FirstOrDefault()=="alarm"){player.TestAlarm(args);return;}
if(args.FirstOrDefault()=="pickpocket"){player.TestPocket(args);return;}
if(args.FirstOrDefault()=="augmented"){player.TestAugmented(args);return;}
if(args.FirstOrDefault()=="spar"){player.SparTest(args);return;}
if(args.FirstOrDefault()=="clubpractice"){player.SchoolPracticeTest(args);return;}
if(args.FirstOrDefault()=="schoolclubs"){SchoolClubTests.Verify(player,args.Contains("--classic"));return;}
if(args.FirstOrDefault()=="schoolphotos"){SchoolPanels.VerifyPhotos(player,args.Contains("--classic"));return;}
if(args.FirstOrDefault()=="schoolhud"){SchoolPanels.Verify(player,args.Contains("--classic"));return;}
if(args.FirstOrDefault()=="schooltasks"){SchoolTaskTests.Check(player,args.Contains("--classic"),args.Contains("--all"),args.Contains("tutorial"));return;}
if(args.FirstOrDefault()=="schoolfiles"){SchoolFileTests.Verify(player,JsonSerializer.Deserialize<JsonElement>(data));return;}
if(args.Contains("pass")){
    foreach(var command in new[]{"Open","Up","Up","Up","Right","Up","Right","Up","Left","Left","Up","Up","Up","Up","Up","Up","A"}){
        Console.WriteLine("Time "+command+" "+player.PassTime(command));
    }
    for(int i=0;i<50;i++){
        var r=player.PassTime("Tick");Console.WriteLine("Step "+r);
        if(!r.Contains("\"active\":true"))break;
    }
    Console.WriteLine("Gate "+player.EndSchool("Gate"));
    Console.WriteLine("Home "+player.EndSchool("Continue"));
    return;
}
if(args.Contains("encounters")){player.CheckInteractions();return;}
if(args.Contains("incident")){
    void Try(int id,int choice=0){
        var state=JsonSerializer.Deserialize<JsonElement>(player.Facility(id,choice,[]));
        Console.WriteLine("Facility "+id+" "+state.GetProperty("message")+" "+state.GetProperty("money")+" "+state.GetProperty("equipped"));
    }
    Try(276131);Try(278288);
    player.Carry("Take",281834);Try(280419);
    player.Carry("Take",277223);Console.WriteLine("Impact "+player.Encounter(11,[]));
    Try(275711);Try(276186,3);Try(276186);Try(280540);
    Console.WriteLine("Class Attend "+player.ClassChoice("Attend"));
    Console.WriteLine("Gate "+player.EndSchool("Stay"));
    Console.WriteLine("Class Attend "+player.ClassChoice("Attend"));
    Console.WriteLine("Gate "+player.EndSchool("Confirm"));
    for(int count=0;count<40;count++){
        var screen=player.EndSchool("Continue");Console.WriteLine("Home "+screen);
        if(screen.Contains("\"scene\"")||screen.Contains("\"end\":true"))break;
    }
    return;
}
if(args.Contains("items")){CarryTests.Check(player);return;}
if(args.Contains("socialcheck")){
    Conversations.All(player);return;
}
if(args.Contains("gossip")){
    int id=int.Parse(args[1]);int target=int.Parse(args[2]);
    foreach(var command in new[]{"Open","Gossip:"+target,"X","A","B"})Console.WriteLine("Test "+player.Converse(id,command));
    return;
}
if(args.Contains("talk")){Conversations.Check(player,int.Parse(args[1]));if(!args.Contains("day"))return;}
if(args.Contains("ending")){
    Campaign.Walk(player,11,JsonSerializer.Deserialize<JsonElement>(data).GetProperty("school").GetProperty("topics"));
    return;
}
if(args.Contains("week")){ Campaign.Walk(player,6);return;}
var entries=JsonSerializer.Deserialize<JsonElement>(player.Students());
Console.WriteLine("Students "+entries.GetArrayLength());
foreach(var e in entries.EnumerateArray().Take(1)) Console.WriteLine(e);
var missing=entries.EnumerateArray().SelectMany(e=>e.GetProperty("plan").EnumerateArray().Where(x=>x[3].ValueKind==JsonValueKind.Null).Select(x=>x[1].GetString()));
Console.WriteLine("Missing destinations "+string.Join(", ",missing.GroupBy(s=>s).Select(group=>group.Key+" "+group.Count())));
var json=JsonSerializer.Deserialize<JsonElement>(data);
if(args.Contains("class")||args.Contains("day")){
    foreach(string k in new[]{"Attend","Down","Right","Left","X","A","B","Up","Right","Right","Right","Right","Right","A","Attend","Right","A"}){
        Console.WriteLine("Class "+k+" "+player.ClassChoice(k));
    }
    Console.WriteLine(player.Clock(60));
}
if(args.Contains("day")){
    Console.WriteLine("Gate "+player.EndSchool("Gate"));
    for(int step=0;step<20;step++){
        var result=player.EndSchool("Continue");
        Console.WriteLine("Home "+result);
        if(result.Contains("\"scene\""))break;
    }
    if(args.Contains("validate"))Console.WriteLine("Check "+player.Checkpoint());
    Console.WriteLine("Bed "+player.Sleep());
    Console.WriteLine("Next "+Step("",120));
    Console.WriteLine("Morning "+Step("A",150));
    Console.WriteLine("Morning "+Step("",120));
    string save=player.Checkpoint();
    if(args.Contains("validate"))Console.WriteLine("Check "+save);
    var saved=JsonSerializer.Deserialize<JsonElement>(save);
    Console.WriteLine("Save "+save.Length+" fields "+saved.GetProperty("values").EnumerateObject().Count());
    using(var again=new Player(bytes,data)){
        again.Restore(JsonSerializer.Serialize(new Dictionary<int,JsonElement>{{saved.GetProperty("id").GetInt32(),saved.GetProperty("values")}}));
        again.Load("NewTitleScene");
        string Next(string key,int n=1)=>again.Tick(key,n,1f/30);
        Next("",120);Next("Start",60);Next("",120);
        var loadRoute=args.Contains("--classic")?new[]{"Right","A","A","A","A"}:new[]{"A","A","A","A"};
        foreach(var key in loadRoute){
            Next(key,2);
            var snap=JsonSerializer.Deserialize<JsonElement>(Next("",135));
            Console.WriteLine("Reload "+snap.GetProperty("scene")+" "+snap.GetProperty("phase")+" "+(snap.TryGetProperty("files",out var files)?files.ToString():snap.ToString()));
        }
        Console.WriteLine("Reenter "+again.Depart());
        Console.WriteLine("Progress "+again.ClassChoice("Attend"));
    }
    Console.WriteLine("Return "+player.Depart());
    Console.WriteLine("Study "+player.ClassChoice("Attend"));
}
if(args.Contains("doors")){
    foreach(var door in json.GetProperty("school").GetProperty("doors").EnumerateArray()){
        var id=door.GetProperty("key").GetInt32();
        var point=door.GetProperty("at");
        for(int n=0;n<2;n++){
            try{
                var state=player.Door(id,0,point[0].GetSingle(),point[1].GetSingle(),point[2].GetSingle()-1);
                string sample="";
                for(int i=0;i<30;i++){var frame=player.Panels(.08f);if(i==5)sample=frame;}
                if(id==278994)Console.WriteLine("Door "+id+" "+state+" "+sample);
            }catch(Exception e){throw new Exception("Door "+id+" "+e.Message,e);}
        }
    }
    Console.WriteLine("Door checks complete");
}
if(json.TryGetProperty("scan",out var cells)){
    var nav=new Navigation(json.GetProperty("school").GetProperty("grid"),cells.GetBytesFromBase64());
    Console.WriteLine($"Walkable {nav.Walkable}, connected {nav.Connected}, islands {nav.Islands}");
    var trouble=new Dictionary<string,List<(float d,Vector3 v)>>();
    int n=0;
    var timer=System.Diagnostics.Stopwatch.StartNew();
    foreach(var e in entries.EnumerateArray()){
        Vector3 from=new(0,0,-75);
        foreach(var leg in e.GetProperty("plan").EnumerateArray()){
            var p=leg[3];
            if (p.ValueKind!=JsonValueKind.Array)continue;
            var v=new Vector3(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle());
            var path=nav.Route(from,v);
            float d=path.Count>0?Vector3.Distance(v,path[^1]):999;
            if(d>1.15f){
                var key=leg[1].GetString()!;
                if(!trouble.ContainsKey(key))trouble[key]=new();
                trouble[key].Add((d,v));
            }
            from=v;
            n++;
        }
    }
    Console.WriteLine("Routes "+player.PrepareRoutes(cells.GetBytesFromBase64()));
    Console.WriteLine("To class "+player.Route(0,0,-75,-9.925f,4,-26));
    for(int i=0;i<1000;i++){
        if(i%10==0)player.Clock(60);
        var active=player.Advance(.2f);
        if(i==0||i==99||i==999){
            float[] state=JsonSerializer.Deserialize<float[]>(active)!;
            int count=state.Where((v,i)=>i%6==5&&v>1).Count();
            if(i==999)for(int j=0;j<state.Length/6;j++)if(state[6*j+5]==1)Console.WriteLine("phase1 "+entries[j].GetProperty("id")+" "+string.Join(" ",state.Skip(6*j).Take(6))+" "+entries[j].GetProperty("plan")[1]);
            Console.WriteLine($"Time {i} phase 2+ {count} of {state.Length/6}, id 1 at "+string.Join(" ",state.Take(6)));
        }
    }
    Console.WriteLine($"Routed {n} legs in {timer.ElapsedMilliseconds}ms");
    foreach(var pair in trouble)Console.WriteLine($"Off grid {pair.Key} {pair.Value.Count} {string.Join(", ",pair.Value.Distinct().Take(3))}");
}
Console.WriteLine("Controller checks complete");

static class RuntimeCheck {
    public const string Expected = "c8fdbf338a2082beba0a01815c02c570a322b3349916102013e44ed4d0f17544";
}
