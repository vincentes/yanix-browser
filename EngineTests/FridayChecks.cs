using System.Text.Json;

sealed partial class Player
{
    void FridayCheck(string[] args){
        EventClass();
        EventClass();
        bool reject=args.Contains("reject"),skip=args.Contains("skip");
        bool modern=manager.Int("Eighties")==0&&manager.Int("CustomMode")==0;
        if(args.Contains("allfive"))manager["SabotageProgress"]=5;
        JsonElement Parse(string input)=>JsonDocument.Parse(input).RootElement;
        var gate=Parse(EndSchool("Gate"));
        bool meeting=gate.GetProperty("confession").GetBoolean();
        if(args.Contains("allfive")){
            EventRequire(!meeting&&manager.Int("RivalEliminated")==1,"Five disruptions should bypass the meeting.");
            return;
        }
        EventRequire(meeting,"The gate did not schedule the meeting.");
        // Isolate the rejection branch after the gate's own outcome check.
        if(reject)manager["SabotageProgress"]=5;
        if(args.Contains("male"))people[manager.Int("RivalID")].Script["Male"]=1;
        var state=Parse(EndSchool("Continue"));
        var phases=new HashSet<int>();
        var lines=new HashSet<string>();
        var dialogue=new HashSet<int>();
        bool panelChecked=false;
        for(int tick=0;tick<650&&state.TryGetProperty("confession",out _);tick++){
            int phase=state.GetProperty("stage").GetInt32();
            phases.Add(phase);
            if(args.Contains("male")&&phase==2)EventRequire(state.GetProperty("clip").GetString()=="MaleOsanaConfession","Wrong rival clip.");
            if(state.GetProperty("line").GetString() is string line&&line!=""){
                lines.Add(line);
                if(!panelChecked){
                    var ui=Parse(Panel("Friday"));
                    var widget=ui.EnumerateArray().Single(x=>x.GetProperty("t").GetInt32()==190271);
                    EventRequire(widget.GetProperty("widgets")[0].GetProperty("text").GetString()==line,"Caption is disconnected from its UILabel.");
                    panelChecked=true;
                }
            }
            var cues=Parse(Dialogue());
            if(phase is 2 or 3&&cues.ValueKind==JsonValueKind.Array){
                foreach(var cue in cues.EnumerateArray())
                    if(cue.GetProperty("gain").GetSingle()>0&&cue.GetProperty("clock").GetBoolean())dialogue.Add(cue.GetProperty("id").GetInt32());
            }
            state=Parse(Confession(skip&&state.GetProperty("ready").GetBoolean()?"A":"",15));
        }
        Console.WriteLine($"Friday phases {phases.Count}, captions {lines.Count}, spoken takes {dialogue.Count}.");
        EventRequire(!state.TryGetProperty("confession",out _)&&phases.Contains(5),"The Friday scene did not finish.");
        EventRequire(!skip||phases.Contains(3),"Skipping did not reach the response.");
        if(!skip)EventRequire(panelChecked&&lines.Count>=2,"Missing confession subtitles.");
        if(!skip)EventRequire(dialogue.Count==(modern?2:0),"Unexpected voiced takes for this era.");
        bool lost=state.TryGetProperty("confessed",out var loss)&&loss.GetBoolean();
        EventRequire(lost!=reject,"Incorrect confession result.");
    }
}
