using System.Text.Json;
sealed partial class Player
{
    public void TestStudentSpeech(){
        static JsonElement Parse(string str)=>JsonSerializer.Deserialize<JsonElement>(str);
        static void Need(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
        JsonElement Cue(){
            var result=Parse(BrowserAudio());
            if(result.ValueKind==JsonValueKind.Object)result=result.GetProperty("lines");
            if(result.ValueKind!=JsonValueKind.Array)throw new InvalidOperationException("No speech cue");
            return result.EnumerateArray().Single(c=>c.GetProperty("channel").GetString()=="subtitle");
        }
        JsonElement Unrecorded(JsonElement line,int id,string? label=null){
            var fill=line.GetProperty("fill");
            Need(line.GetProperty("id").GetInt32()==0&&fill.ValueKind==JsonValueKind.Object,"Unexpected recording");
            Need(fill.GetProperty("person").GetInt32()==id,"Wrong speaker "+fill.GetRawText());
            Need(fill.GetProperty("classic").GetBoolean()==(manager.Int("Eighties")!=0),"Wrong era");
            if(label!=null)Need(fill.GetProperty("text").GetString()==label,"Caption and sound differ");
            return fill;
        }
        if(manager.Int("Eighties")==0){
            fuel=400000;
            Run("DateGlobals","set_Week",null,2);
            Load("SchoolScene");
            Clock(30);
        }
        var initial=Parse(SchoolDialogue(2,"Open"));
        Unrecorded(Cue(),0,initial.GetProperty("subtitle").GetString());
        SchoolDialogue(2,"Select2");
        var socialOpen=Parse(SchoolDialogue(2,"A"));
        var salutation=Cue();
        Unrecorded(salutation,2,socialOpen.GetProperty("line").GetString());
        SchoolDialogue(2,"Down");
        Need(Cue().GetProperty("serial").GetInt32()==salutation.GetProperty("serial").GetInt32(),
            "Moving the cursor replayed the student's greeting");
        SchoolDialogue(2,"Up");
        var opening=Parse(Conversation(2,0));
        var who=manager.ArrayOf("Students")[2] as Slot??throw new Exception("Missing pupil");
        var answer=Unrecorded(Cue(),2,opening.GetProperty("line").GetString());
        Need(answer.GetProperty("male").GetBoolean()==(who.Int("Male")!=0),"Wrong voice");
        var reply=Parse(Conversation(2,1));
        var follow=Unrecorded(Cue(),2,reply.GetProperty("line").GetString());
        Need(follow.GetProperty("lead").GetString()==opening.GetProperty("options")[0].GetString(),"Missing player turn");
        SchoolDialogue(2,"Cancel");
        Need(!BrowserAudio().Contains("\"fill\":{"),"Speech outlived cancellation");
        foreach(int id in new[]{22,23}){
            JsonElement Input(string key)=>Parse(SchoolDialogue(id,key));
            Input("Open");Input("Select2");var menu=Input("A");
            Need(menu.GetProperty("page").GetString()=="Social","Missing social menu for "+id);
            for(int k=0;k<6&&menu.GetProperty("selected").GetInt32()!=3;k++)menu=Input("Down");
            menu=Input("A");
            Need(menu.GetProperty("page").GetString()=="Compliment","Compliment unavailable for "+id+" "+menu.GetRawText());
            int before=nextLine;
            Input("Right");Input("B");
            Need(before==nextLine,"Reading a choice on cursor movement or Back");
            menu=Input("A");
            var pupil=(Slot)manager.ArrayOf("Students")[id]!;
            int persona=pupil.Int("Persona");
            int choice=id==22?persona:persona%18+1;
            for(int step=0;menu.GetProperty("selected").GetInt32()!=choice&&step<10;step++){
                int pos=menu.GetProperty("selected").GetInt32();
                menu=Input((pos-1)%3==(choice-1)%3?"Down":"Right");
            }
            Need(menu.GetProperty("selected").GetInt32()==choice&&before==nextLine,"Wrong compliment selection");
            string? selected=menu.GetProperty("buttons")[choice-1].GetString();
            var response=Input("A");
            var said=Unrecorded(Cue(),id,response.GetProperty("line").GetString());
            Need(before+1==nextLine&&said.GetProperty("lead").GetString()==selected&&
                 said.GetProperty("before").GetString()==selected,"Missing or duplicated compliment");
            Need(said.GetProperty("cue").GetString()==(choice==persona?"Persona":"Social"),"Lost response type");
            Input("A");
            Need(CurrentSpeech==before+1&&nextLine==before+1,"Disabled compliment interrupted the reply");
            Input("Cancel");
        }
        var greeting=Parse(PassingLine(3,"hello"));
        Unrecorded(Cue(),3,greeting.GetProperty("line").GetString());
        var track=dialogueSubtitle;
        void Say(string type,int value,Slot speaker){
            fuel=500000;
            track["Speaker"]=speaker;
            track["Timer"]=0f;
            Run("SubtitleScript","UpdateLabel",track,DialogueConstant("SubtitleType",type),value,3f);
        }
        if(manager.Int("Eighties")!=0){
            Need(sharedReactions.Count>=90,$"Missing shared recordings ({sharedReactions.Count})");
            var first=(Slot)manager.ArrayOf("Students")[76]!;
            var second=(Slot)manager.ArrayOf("Students")[81]!;
            Say("DelinquentAnnoy",0,first);
            var shared=Cue();
            var words=track.Child("Label").Read("text") as string??"";
            Need(shared.GetProperty("id").GetInt32()==sharedReactions[("DelinquentAnnoy",words)].Int("recording")
                &&shared.GetProperty("speaker").GetInt32()==76&&shared.GetProperty("fill").ValueKind==JsonValueKind.Null,
                "Original group reaction did not reach its 1989 speaker.");
            Need(!SharedReaction(first,"DelinquentAnnoy",words+" changed")&&
                 !SharedReaction(second,"DelinquentAnnoy",words)&&!SharedReaction(who,"DelinquentAnnoy",words),
                "A mismatched text or speaker borrowed an unrelated recording.");
            Say("DelinquentShove",0,second);
            Unrecorded(Cue(),81);
            Console.WriteLine($"Matched {sharedReactions.Count} supplied group reactions by speaker, cue and caption.");
        }
        Say("WeaponReaction",1,who);
        Unrecorded(Cue(),2,track.Child("Label").Read("text") as string);
        int seq=Cue().GetProperty("serial").GetInt32();
        Run("SubtitleScript","UpdateLabel",track,DialogueConstant("SubtitleType","WeaponReaction"),1,3f);
        Need(Cue().GetProperty("serial").GetInt32()==seq,"Suppressed duplicate reaction replayed");
        Say("WeaponApology",0,who);
        Unrecorded(Cue(),0);
        Say("TeacherWeaponReaction",0,(Slot)manager.ArrayOf("Students")[94]!);
        var warning=Cue();
        if(manager.Int("Eighties")==0){
            Need(warning.GetProperty("id").GetInt32()>0&&warning.GetProperty("fill").ValueKind==JsonValueKind.Null,"Covered real teacher performance");
            var rival=(Slot)manager.ArrayOf("Students")[12]!;
            foreach(var key in new[]{"AmaiReact","AmaiBusy"}){
                var recording=rival.Child("Talk").Child(key).Int("recording");
                Need(recording>0,"Missing prefab recording "+key);
                track["CustomClip"]=rival.Child("Talk")[key];
                track["CustomText"]="Testing original recording";
                Say("Custom",0,rival);
                var line=Cue();
                Need(line.GetProperty("id").GetInt32()==recording&&line.GetProperty("speaker").GetInt32()==12,"Missing prefab line "+key);
            }
        }
        Need(who.Child("PepperSpraySFX").Read("foley") as string=="PepperSpray","Unbound pepper spray");
        var laugh=(Slot)who.ArrayOf("BullyGiggles")[1]!;
        PlayStudentSound(who,laugh,0,true);
        Need(Dialogue().Contains("\"student-"),"Bully giggle missing");
        StepDialogue(20);
        Need(!Dialogue().Contains("\"student-"),"Bully giggle outlived source");
        var classic=manager.Int("Eighties")!=0;
        var task=classic?79:22;
        var takes=track.ArrayOf("Task"+task+"Clips"+(classic?"Eighties":""));
        SchoolDialogue(task,"Open");
        var preloaded=Cue().GetProperty("nextRecording");
        SchoolDialogue(task,"Select5");
        for(int phase=1;phase<=3;phase++){
            SchoolDialogue(task,"A");
            var line=Cue();
            int current=line.GetProperty("id").GetInt32();
            Need(current>0&&current==((Slot)takes[phase]!).Int("recording")&&
                preloaded.ValueKind==JsonValueKind.Number&&preloaded.GetInt32()==current,
                "Missing or incorrect task recording hint for phase "+phase);
            preloaded=line.GetProperty("nextRecording");
        }
        SchoolDialogue(task,"Cancel");
        Load("HomeScene");
        Need(!BrowserAudio().Contains("\"fill\":{"),"Scene leak");
        Console.WriteLine("Conversation, reply, passing line, apology, original voice priority and reactions passed.");
    }
}
